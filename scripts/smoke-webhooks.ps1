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

function Send-ProviderEvent($Payment, [string] $Outcome, [int] $Expected = 200,
    [bool] $ValidSignature = $true, [long] $Amount = $Payment.amountMinor) {
    $attempt = [guid] $Payment.attemptId
    $json = @{
        attemptId = $attempt; eventId = "$($attempt.ToString('N'))-$Outcome"; outcome = $Outcome
        currency = $Payment.currency; amountMinor = $Amount; providerReference = "demo-$($attempt.ToString('N'))"
    } | ConvertTo-Json -Compress
    $key = [Text.Encoding]::UTF8.GetBytes($settings.PAYBILL_WEBHOOK_KEY)
    $digest = [Security.Cryptography.HMACSHA256]::HashData($key, [Text.Encoding]::UTF8.GetBytes($json))
    $signature = if ($ValidSignature) { [Convert]::ToHexString($digest) } else { '0' * 64 }
    $webhookHeaders = @{ 'X-PayBill-Signature' = $signature }
    $result = Invoke-WebRequest "$Gateway/webhooks/payment-provider" -Method Post -ContentType 'application/json' -Body $json -Headers $webhookHeaders -SkipHttpErrorCheck
    if ($result.StatusCode -ne $Expected) { throw "Webhook returned $($result.StatusCode), expected $Expected." }
}

function Assert-PaymentStatus($Payment, [string] $Expected) {
    $current = Invoke-RestMethod "$Gateway/payments/$($Payment.id)" -Headers $auth
    if ($current.status -ne $Expected) { throw "Payment status was $($current.status), expected $Expected." }
}

$good = New-Payment "BILL-DEMO-$([guid]::NewGuid().ToString('N'))"
Send-ProviderEvent $good charged -Expected 401 -ValidSignature $false
Send-ProviderEvent $good charged -Expected 409 -Amount 1
Assert-PaymentStatus $good WaitingForProvider
Send-ProviderEvent $good charged
Send-ProviderEvent $good charged
Send-ProviderEvent $good declined
Assert-PaymentStatus $good Completed

$bill = "BILL-SLOW-$([guid]::NewGuid().ToString('N'))"
$slow = New-Payment $bill
Send-ProviderEvent $slow charged
Send-ProviderEvent $slow charged
Assert-PaymentStatus $slow ChargedAwaitingCore
$null = New-Payment $bill -Expected 409

$unauthorized = Invoke-WebRequest "$Gateway/operations/payments" -Headers $auth -SkipHttpErrorCheck
if ($unauthorized.StatusCode -ne 403) { throw 'Operations must reject the customer token.' }

if ($VerifyStorage) {
    $attempt = [guid] $slow.attemptId
    $sql = "SELECT COUNT(*) FROM demo_core_settlements WHERE ""Id"" = '$attempt';"
    $count = docker compose exec -T postgres psql -U paybill -d paybill -Atc $sql
    if ($LASTEXITCODE -ne 0 -or $count -ne '1') { throw 'Expected exactly one committed legacy write despite timeout and replay.' }
    $traceSql = "SELECT ""TraceId"" FROM payment_audit WHERE ""AttemptId"" = '$attempt' AND ""Event"" = 'ChargeConfirmed';"
    $traceId = docker compose exec -T postgres psql -U paybill -d paybill -Atc $traceSql
    if ($LASTEXITCODE -ne 0 -or $traceId -notmatch '^[0-9a-f]{32}$') { throw 'Missing audit trace identifier.' }
    $logged = docker compose logs --no-color webhooks |
        Where-Object { $_.Contains($traceId) -and $_.Contains('Verified event') }
    if ($LASTEXITCODE -ne 0 -or !$logged) { throw 'The audit trace was not correlated with the Webhooks log.' }
}

'Webhook smoke passed.'
