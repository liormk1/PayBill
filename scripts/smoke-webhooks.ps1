param([string] $Gateway = 'http://127.0.0.1:5100', [switch] $VerifyStorage)

$ErrorActionPreference = 'Stop'
$envFile = Join-Path (Split-Path -Parent $PSScriptRoot) '.env'
$settings = Get-Content -LiteralPath $envFile -Raw | ConvertFrom-StringData
$token = (Invoke-RestMethod "$Gateway/_dev/tokens/customer-a" -Method Post).accessToken
$auth = @{ Authorization = "Bearer $token" }

function New-Payment([string] $Bill, [int] $Expected = 202) {
    $headers = $auth.Clone()
    $headers['Idempotency-Key'] = [guid]::NewGuid().ToString('N')
    $request = @{ billId = $Bill; amountMinor = 12000; currency = 'ILS'; instrumentId = 'card-demo-4242' } | ConvertTo-Json -Compress
    $result = Invoke-WebRequest "$Gateway/payments" -Method Post -Headers $headers -ContentType 'application/json' -Body $request -SkipHttpErrorCheck
    if ($result.StatusCode -ne $Expected) { throw "Payment returned $($result.StatusCode), expected $Expected." }
    $result.Content | ConvertFrom-Json
}

function New-ProviderEvent($Payment, [string] $Outcome, [bool] $ValidSignature = $true,
    [long] $Amount = $Payment.amountMinor, [string] $EventId) {
    $attempt = [guid] $Payment.attemptId
    if (!$EventId) { $EventId = "$($attempt.ToString('N'))-$Outcome" }
    $json = @{
        attemptId = $attempt; eventId = $EventId; outcome = $Outcome
        currency = $Payment.currency; amountMinor = $Amount; providerReference = "demo-$($attempt.ToString('N'))"
    } | ConvertTo-Json -Compress
    $key = [Text.Encoding]::UTF8.GetBytes($settings.PAYBILL_WEBHOOK_KEY)
    $digest = [Security.Cryptography.HMACSHA256]::HashData($key, [Text.Encoding]::UTF8.GetBytes($json))
    $signature = if ($ValidSignature) { [Convert]::ToHexString($digest) } else { '0' * 64 }
    @{ Body = $json; Signature = $signature }
}

function Send-ProviderEvent($Payment, [string] $Outcome, [int] $Expected = 200,
    [bool] $ValidSignature = $true, [long] $Amount = $Payment.amountMinor, [string] $EventId) {
    $event = New-ProviderEvent $Payment $Outcome $ValidSignature $Amount $EventId
    $webhookHeaders = @{ 'X-PayBill-Signature' = $event.Signature }
    $result = Invoke-WebRequest "$Gateway/webhooks/payment-provider" -Method Post -ContentType 'application/json' -Body $event.Body -Headers $webhookHeaders -SkipHttpErrorCheck
    if ($result.StatusCode -ne $Expected) { throw "Webhook returned $($result.StatusCode), expected $Expected." }
}

function Send-ConcurrentCharges($Payment) {
    $client = [Net.Http.HttpClient]::new()
    $requests = @()
    try {
        $event = New-ProviderEvent $Payment 'charged'
        $distinct = New-ProviderEvent $Payment 'charged' -EventId "$($Payment.attemptId)-second-charge"
        foreach ($delivery in @($event, $event, $distinct)) {
            $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Post, "$Gateway/webhooks/payment-provider")
            $requests += $request
            $request.Headers.Add('X-PayBill-Signature', $delivery.Signature)
            $request.Content = [Net.Http.StringContent]::new($delivery.Body, [Text.Encoding]::UTF8, 'application/json')
        }
        $pending = @($requests | ForEach-Object { $client.SendAsync($_) })
        foreach ($task in $pending) {
            $response = $task.GetAwaiter().GetResult()
            try {
                if ([int] $response.StatusCode -ne 200) { throw "Concurrent callback returned $($response.StatusCode)." }
            } finally {
                $response.Dispose()
            }
        }
    } finally {
        $requests | ForEach-Object { $_.Dispose() }
        $client.Dispose()
    }
}

function Assert-SettlementCount($Payment, [int] $Expected) {
    $attempt = [guid] $Payment.attemptId
    $sql = "SELECT COUNT(*) FROM demo_core_settlements WHERE ""Id"" = '$attempt';"
    $count = docker compose exec -T postgres psql -U paybill -d paybill -Atc $sql
    if ($LASTEXITCODE -ne 0 -or $count -ne "$Expected") {
        throw "Expected $Expected legacy settlements for attempt $attempt, got $count."
    }
}

function Assert-PaymentStatus($Payment, [string] $Expected) {
    $current = Invoke-RestMethod "$Gateway/payments/$($Payment.id)" -Headers $auth
    if ($current.status -ne $Expected) { throw "Payment status was $($current.status), expected $Expected." }
}

$good = New-Payment "BILL-DEMO-$([guid]::NewGuid().ToString('N'))"
Send-ProviderEvent $good charged -Expected 401 -ValidSignature $false
Send-ProviderEvent $good charged -Expected 409 -Amount 1
Assert-PaymentStatus $good WaitingForProvider
if ($VerifyStorage) { Assert-SettlementCount $good 0 }
Send-ConcurrentCharges $good
Send-ProviderEvent $good declined
Assert-PaymentStatus $good Completed
$null = New-Payment $good.billId -Expected 409

$declined = New-Payment "BILL-DEMO-$([guid]::NewGuid().ToString('N'))"
$earlierEventId = "$(([guid] $good.attemptId).ToString('N'))-charged"
Send-ProviderEvent $declined charged -EventId $earlierEventId -Expected 409
Assert-PaymentStatus $declined WaitingForProvider
Send-ProviderEvent $declined declined
Send-ProviderEvent $declined declined
Send-ProviderEvent $declined charged
Assert-PaymentStatus $declined Declined

$bill = "BILL-SLOW-$([guid]::NewGuid().ToString('N'))"
$slow = New-Payment $bill
Send-ProviderEvent $slow charged
Send-ProviderEvent $slow charged
Assert-PaymentStatus $slow ChargedAwaitingCore
$null = New-Payment $bill -Expected 409

$unauthorized = Invoke-WebRequest "$Gateway/operations/payments" -Headers $auth -SkipHttpErrorCheck
if ($unauthorized.StatusCode -ne 403) { throw 'Operations must reject the customer token.' }

if ($VerifyStorage) {
    Assert-SettlementCount $good 1
    Assert-SettlementCount $declined 0
    Assert-SettlementCount $slow 1
    $attempt = [guid] $slow.attemptId
    $paymentLogs = docker compose logs --no-color payments
    if ($LASTEXITCODE) { throw 'Could not read Payments logs.' }
    foreach ($fixture in @($good, $slow)) {
        $writes = @($paymentLogs | Select-String -SimpleMatch "operation $($fixture.attemptId)")
        $committed = @($writes | Where-Object { $_.Line.Contains('Demo core write committed') })
        if ($committed.Count -ne 1) { throw "Expected one core write call for $($fixture.attemptId), got $($committed.Count)." }
    }
    $traceSql = "SELECT ""TraceId"" FROM payment_audit WHERE ""AttemptId"" = '$attempt' AND ""Event"" = 'ChargeConfirmed';"
    $traceId = docker compose exec -T postgres psql -U paybill -d paybill -Atc $traceSql
    if ($LASTEXITCODE -ne 0 -or $traceId -notmatch '^[0-9a-f]{32}$') { throw 'Missing audit trace identifier.' }
    $logged = docker compose logs --no-color webhooks |
        Where-Object { $_.Contains($traceId) -and $_.Contains('Verified event') }
    if ($LASTEXITCODE -ne 0 -or !$logged) { throw 'The audit trace was not correlated with the Webhooks log.' }
}

'Webhook smoke passed: signature, concurrent duplicate and distinct callbacks, both event orders, and timeout after committed write.'
