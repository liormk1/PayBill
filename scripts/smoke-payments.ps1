param(
    [string] $Gateway = 'http://127.0.0.1:5100',
    [string] $PaymentsEndpoint = 'http://127.0.0.1:5101',
    [switch] $VerifyProviderLog,
    [switch] $VerifyRestart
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

function Read-PaymentResponse($Response) {
    $Response.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
}

try {
    $bill = "BILL-DEMO-$([guid]::NewGuid().ToString('N'))"
    $key = [guid]::NewGuid().ToString('N')
    Assert-Status ((Send-Payment $bill $key '').GetAwaiter().GetResult()) 401 'Unauthenticated request'
    Assert-Status ((Send-Payment $bill $key $tokenA 11999).GetAwaiter().GetResult()) 409 'Amount mismatch'
    Assert-Status ((Send-Payment 'BILL-UNAVAILABLE' $key).GetAwaiter().GetResult()) 503 'Core timeout'
    $recovered = Invoke-RestMethod "$Gateway/checkouts" -Method Post -Headers @{ Authorization = "Bearer $tokenA" } `
        -ContentType 'application/json' -Body '{"billId":"BILL-RECOVERABLE"}'
    if ($recovered.billAmountMinor -ne 12000 -or $recovered.billId -ne 'BILL-RECOVERABLE') {
        throw 'A recoverable read timeout did not return the payable bill.'
    }

    $sameBill = "BILL-DEMO-$([guid]::NewGuid().ToString('N'))"
    $sameKey = [guid]::NewGuid().ToString('N')
    $sameFirst = Send-Payment $sameBill $sameKey
    $sameSecond = Send-Payment $sameBill $sameKey
    $sameResponses = @($sameFirst.GetAwaiter().GetResult(), $sameSecond.GetAwaiter().GetResult())
    $sameStatuses = ($sameResponses | ForEach-Object { [int] $_.StatusCode } | Sort-Object) -join ','
    if ($sameStatuses -ne '200,202') { throw "Concurrent identical requests returned $sameStatuses." }
    $samePayment = Read-PaymentResponse $sameResponses[0]
    $sameReplay = Read-PaymentResponse $sameResponses[1]
    if ($samePayment.id -ne $sameReplay.id -or $samePayment.attemptId -ne $sameReplay.attemptId) {
        throw 'Concurrent identical requests returned different payments or attempts.'
    }

    $first = Send-Payment $bill $key
    $second = Send-Payment $bill ([guid]::NewGuid().ToString('N')) $tokenB
    $responses = @($first.GetAwaiter().GetResult(), $second.GetAwaiter().GetResult())
    $accepted = @($responses | Where-Object { [int] $_.StatusCode -eq 202 })
    $conflict = @($responses | Where-Object { [int] $_.StatusCode -eq 409 })
    if ($accepted.Count -ne 1 -or $conflict.Count -ne 1) {
        throw 'Expected one payment and one conflict from concurrent requests.'
    }
    $payment = Read-PaymentResponse $accepted[0]
    $winner = if ([int] $responses[0].StatusCode -eq 202) { $tokenA } else { $tokenB }
    $loser = if ($winner -eq $tokenA) { $tokenB } else { $tokenA }
    $winnerKey = $accepted[0].RequestMessage.Headers.GetValues('Idempotency-Key') | Select-Object -First 1
    if ($payment.status -ne 'WaitingForProvider') { throw "Unexpected payment status $($payment.status)." }

    $replay = (Send-Payment $bill $winnerKey $winner).GetAwaiter().GetResult()
    Assert-Status $replay 200 'Identical replay'
    $replayed = Read-PaymentResponse $replay
    if ($replayed.id -ne $payment.id) { throw 'The replay returned a different payment.' }
    Assert-Status ((Send-Payment $bill $winnerKey $winner 10000).GetAwaiter().GetResult()) 409 'Changed replay'

    $owned = Invoke-WebRequest "$Gateway/payments/$($payment.id)" -Headers @{ Authorization = "Bearer $winner" }
    Assert-Status $owned 200 'Owner reads payment'
    $denied = Invoke-WebRequest "$Gateway/payments/$($payment.id)" -Headers @{ Authorization = "Bearer $loser" } -SkipHttpErrorCheck
    Assert-Status $denied 404 'Non-owner reads payment'

    if ($VerifyRestart) {
        docker compose restart payments | Out-Null
        if ($LASTEXITCODE) { throw 'Could not restart the local Payments service.' }
        Wait-Ready $PaymentsEndpoint
        $restartedReplay = (Send-Payment $sameBill $sameKey).GetAwaiter().GetResult()
        Assert-Status $restartedReplay 200 'Persisted replay after Payments restart'
        $persisted = Read-PaymentResponse $restartedReplay
        if ($persisted.id -ne $samePayment.id -or $persisted.status -ne 'WaitingForProvider') {
            throw 'A restart lost the payment reservation or its state.'
        }
        $conflictAfterRestart = (Send-Payment $sameBill ([guid]::NewGuid().ToString('N'))).GetAwaiter().GetResult()
        Assert-Status $conflictAfterRestart 409 'Persisted bill reservation after restart'
    }

    if ($VerifyProviderLog) {
        $logs = docker compose logs --no-color payments
        if ($LASTEXITCODE) { throw 'Could not read Payments logs.' }
        foreach ($fixture in @($payment, $samePayment)) {
            $entries = @($logs | Select-String -SimpleMatch "Demo provider submission accepted for payment $($fixture.id) attempt")
            if ($entries.Count -ne 1) { throw "Expected one provider submission for $($fixture.id), found $($entries.Count)." }
        }
    }

    Write-Output 'Payment smoke passed: recoverable and persistent read timeouts, concurrent same-key replay, competing bill reservation, and ownership.'
    if ($VerifyRestart) { Write-Output 'Payments restart preserved the reservation and replay identity.' }
} finally {
    $client.Dispose()
}
