param(
    [string] $Gateway = 'http://127.0.0.1:5100',
    [string] $PaymentsEndpoint = 'http://127.0.0.1:5101',
    [switch] $VerifyProviderLog
)

$ErrorActionPreference = 'Stop'
function Wait-Ready([string] $BaseUrl) {
    for ($attempt = 0; $attempt -lt 20; $attempt++) {
        try {
            $health = Invoke-WebRequest "$BaseUrl/health/ready" -TimeoutSec 2 -SkipHttpErrorCheck
            if ($health.StatusCode -eq 200) { return }
        } catch {
            # Compose may report the process running before the HTTP listener binds.
        }
        Start-Sleep -Milliseconds 350
    }
    throw "$BaseUrl did not become ready."
}

Wait-Ready $Gateway
Wait-Ready $PaymentsEndpoint
$tokenA = (Invoke-RestMethod "$PaymentsEndpoint/_dev/tokens/customer-a" -Method Post).accessToken
$tokenB = (Invoke-RestMethod "$PaymentsEndpoint/_dev/tokens/customer-b" -Method Post).accessToken
$client = [Net.Http.HttpClient]::new()

function Send-Payment(
    [string] $Bill,
    [string] $Key,
    [string] $Token = $tokenA,
    [long] $Amount = 12000
) {
    $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Post, "$Gateway/payments")
    if ($Token) {
        $request.Headers.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $Token)
    }
    [void] $request.Headers.TryAddWithoutValidation('Idempotency-Key', $Key)
    $json = @{ billId = $Bill; amountMinor = $Amount; currency = 'ILS'; instrumentId = 'card-demo-4242' } |
        ConvertTo-Json -Compress
    $request.Content = [Net.Http.StringContent]::new($json, [Text.Encoding]::UTF8, 'application/json')
    $client.SendAsync($request)
}

function Assert-Status($Response, [int] $Expected, [string] $Scenario) {
    $actual = [int] $Response.StatusCode
    if ($actual -ne $Expected) { throw "$Scenario returned $actual. Expected $Expected." }
}

try {
    $bill = "BILL-DEMO-$([guid]::NewGuid().ToString('N'))"
    $key = [guid]::NewGuid().ToString('N')
    Assert-Status ((Send-Payment $bill $key '').GetAwaiter().GetResult()) 401 'Unauthenticated request'
    Assert-Status ((Send-Payment $bill $key $tokenA 11999).GetAwaiter().GetResult()) 409 'Amount mismatch'
    Assert-Status ((Send-Payment 'BILL-UNAVAILABLE' $key).GetAwaiter().GetResult()) 503 'Core timeout'

    $first = Send-Payment $bill $key
    $second = Send-Payment $bill ([guid]::NewGuid().ToString('N')) $tokenB
    $responses = @($first.GetAwaiter().GetResult(), $second.GetAwaiter().GetResult())
    $accepted = @($responses | Where-Object { [int] $_.StatusCode -eq 202 })
    $conflict = @($responses | Where-Object { [int] $_.StatusCode -eq 409 })
    if ($accepted.Count -ne 1 -or $conflict.Count -ne 1) {
        throw 'Expected one payment and one conflict from concurrent requests.'
    }
    $payment = $accepted[0].Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
    $winner = if ([int] $responses[0].StatusCode -eq 202) { $tokenA } else { $tokenB }
    $loser = if ($winner -eq $tokenA) { $tokenB } else { $tokenA }
    $winnerKey = $accepted[0].RequestMessage.Headers.GetValues('Idempotency-Key') | Select-Object -First 1
    if ($payment.status -ne 'WaitingForProvider') { throw "Unexpected payment status $($payment.status)." }

    $replay = (Send-Payment $bill $winnerKey $winner).GetAwaiter().GetResult()
    Assert-Status $replay 200 'Identical replay'
    $replayed = $replay.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
    if ($replayed.id -ne $payment.id) { throw 'The replay returned a different payment.' }
    Assert-Status ((Send-Payment $bill $winnerKey $winner 10000).GetAwaiter().GetResult()) 409 'Changed replay'

    $owned = Invoke-WebRequest "$Gateway/payments/$($payment.id)" -Headers @{ Authorization = "Bearer $winner" }
    Assert-Status $owned 200 'Owner reads payment'
    $denied = Invoke-WebRequest "$Gateway/payments/$($payment.id)" -Headers @{ Authorization = "Bearer $loser" } -SkipHttpErrorCheck
    Assert-Status $denied 404 'Non-owner reads payment'

    if ($VerifyProviderLog) {
        $logs = docker compose logs --no-color payments
        $entries = @($logs | Select-String -SimpleMatch "Demo provider submission accepted for payment $($payment.id) attempt")
        if ($LASTEXITCODE -ne 0 -or $entries.Count -ne 1) {
            throw "Expected one provider submission, found $($entries.Count) in Payments logs."
        }
    }

    Write-Output "Payment smoke passed. Payment ID: $($payment.id)"
} finally {
    $client.Dispose()
}
