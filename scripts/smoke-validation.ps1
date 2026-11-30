param([string] $Gateway = 'http://127.0.0.1:5100')

$ErrorActionPreference = 'Stop'
$databaseProject = Split-Path -Parent $PSScriptRoot
$settings = Get-Content -LiteralPath (Join-Path $databaseProject '.env') -Raw | ConvertFrom-StringData
$customer = (Invoke-RestMethod "$Gateway/_dev/tokens/customer-a" -Method Post).accessToken
$otherCustomer = (Invoke-RestMethod "$Gateway/_dev/tokens/customer-b" -Method Post).accessToken
$operator = (Invoke-RestMethod "$Gateway/_dev/tokens/operator" -Method Post).accessToken
$bill = "BILL-DEMO-$([guid]::NewGuid().ToString('N').ToUpperInvariant())"
$payment = @{ billId = $bill; amountMinor = 12000; currency = 'ILS'; instrumentId = 'card-demo-4242' }
$key = [guid]::NewGuid().ToString('N')
$passed = [System.Collections.Generic.List[string]]::new()

function Assert-Response(
    [string] $Name, [int] $Status, [string] $Path, [string] $Token = $customer,
    [string] $Method = 'GET', [string] $Body, [string] $Field, [hashtable] $Headers = @{}
) {
    $requestHeaders = $Headers.Clone()
    if ($Token) { $requestHeaders.Authorization = "Bearer $Token" }
    $request = @{ Uri = "$Gateway$Path"; Method = $Method; Headers = $requestHeaders; SkipHttpErrorCheck = $true; TimeoutSec = 15 }
    if ($Method -eq 'POST') {
        $request.ContentType = 'application/json'
        $request.Body = $Body
    }
    $response = Invoke-WebRequest @request
    if ($response.StatusCode -ne $Status) {
        throw "$Name returned $($response.StatusCode), expected $Status."
    }
    $json = if ($response.Content -and $response.Headers['Content-Type'] -match 'json') {
        $content = $response.Content
        if ($content -is [byte[]]) { $content = [Text.Encoding]::UTF8.GetString($content) }
        $content | ConvertFrom-Json
    }
    if ($Field -and (!$json.errors -or !$json.errors.PSObject.Properties[$Field])) {
        throw "$Name did not return a validation error for $Field."
    }
    $passed.Add($Name)
    $json
}

function Assert-PaymentCount([int] $Expected) {
    # The reference is generated locally from a GUID, and is never supplied by a caller.
    $sql = "SELECT COUNT(*) FROM payments WHERE `"BillId`" = '$bill';"
    $count = docker compose --project-directory $databaseProject exec -T postgres psql -U paybill -d paybill -Atc $sql
    if ($LASTEXITCODE -ne 0 -or $count -ne "$Expected") {
        throw "Expected $Expected persisted payments for the validation fixture, got $count."
    }
}

function Assert-SignedWebhook([string] $Name, [int] $Status, [string] $Body) {
    $secret = [Text.Encoding]::UTF8.GetBytes($settings.PAYBILL_WEBHOOK_KEY)
    $digest = [Security.Cryptography.HMACSHA256]::HashData($secret, [Text.Encoding]::UTF8.GetBytes($Body))
    $signature = [Convert]::ToHexString($digest)
    $null = Assert-Response $Name $Status '/webhooks/payment-provider' -Token '' -Method POST -Body $Body `
        -Headers @{ 'X-PayBill-Signature' = $signature }
}

$requestCases = @(
    @{ Name = 'Empty bill reference'; Field = 'billId'; Value = '' }
    @{ Name = 'Bill reference with punctuation'; Field = 'billId'; Value = 'BILL/100' }
    @{ Name = 'Bill reference over 64 characters'; Field = 'billId'; Value = ('B' * 65) }
    @{ Name = 'Unsupported currency'; Field = 'currency'; Value = 'GBP' }
    @{ Name = 'Missing currency'; Field = 'currency'; Omit = $true }
    @{ Name = 'Zero amount'; Field = 'amountMinor'; Value = 0 }
    @{ Name = 'Negative amount'; Field = 'amountMinor'; Value = -1 }
    @{ Name = 'Amount exceeds supported maximum'; Field = 'amountMinor'; Value = 100000000001 }
    @{ Name = 'Missing amount'; Field = 'amountMinor'; Omit = $true }
    @{ Name = 'Missing instrument'; Field = 'instrumentId'; Omit = $true }
    @{ Name = 'Instrument with punctuation'; Field = 'instrumentId'; Value = 'card/demo' }
    @{ Name = 'Unknown well-formed instrument'; Field = 'instrumentId'; Value = 'card-unknown' }
)
$paymentHeaders = @{ 'Idempotency-Key' = $key }
foreach ($case in $requestCases) {
    $body = $payment.Clone()
    if ($case.Omit) { $body.Remove($case.Field) } else { $body[$case.Field] = $case.Value }
    $null = Assert-Response $case.Name 400 '/payments' -Method POST -Body ($body | ConvertTo-Json -Compress) `
        -Field $case.Field -Headers $paymentHeaders
}

$validJson = $payment | ConvertTo-Json -Compress
$headerCases = @(
    @{ Name = 'Missing idempotency key'; Headers = @{} }
    @{ Name = 'Whitespace in idempotency key'; Headers = @{ 'Idempotency-Key' = 'invalid key' } }
    @{ Name = 'Idempotency key over 128 characters'; Headers = @{ 'Idempotency-Key' = ('K' * 129) } }
    @{ Name = 'Multiple idempotency keys'; Headers = @{ 'Idempotency-Key' = @('first', 'second') } }
)
foreach ($case in $headerCases) {
    $null = Assert-Response $case.Name 400 '/payments' -Method POST -Body $validJson `
        -Field 'Idempotency-Key' -Headers $case.Headers
}
$jsonCases = @(
    @{ Name = 'Malformed JSON'; Body = '{"billId":' }
    @{ Name = 'Fractional minor units'; Body = $validJson.Replace('"amountMinor":12000', '"amountMinor":12000.5') }
    @{ Name = 'Amount outside Int64'; Body = $validJson.Replace('"amountMinor":12000', '"amountMinor":9223372036854775808') }
    @{ Name = 'Invalid Checkout identifier'; Body = $validJson.TrimEnd('}') + ',"checkoutId":"invalid"}' }
)
foreach ($case in $jsonCases) {
    $null = Assert-Response $case.Name 400 '/payments' -Method POST -Body $case.Body -Headers $paymentHeaders
}
Assert-PaymentCount 0

$null = Assert-Response 'Malformed Checkout reference' 400 '/checkouts' -Method POST -Body '{"billId":"BILL/100"}' -Field 'billId'
$null = Assert-Response 'Checkout for a closed bill' 409 '/checkouts' -Method POST -Body '{"billId":"BILL-CLOSED"}'
$checkout = Assert-Response 'Create owned Checkout' 200 '/checkouts' -Method POST -Body (@{ billId = $bill } | ConvertTo-Json)
$quotePath = "/checkouts/$($checkout.id)/quotes"
$null = Assert-Response 'Unknown quote currency' 400 $quotePath -Method POST -Body '{"currency":"GBP"}'
$null = Assert-Response 'Quote access by another customer' 404 $quotePath -Token $otherCustomer -Method POST -Body '{"currency":"ILS"}'
$quote = Assert-Response 'Create valid quote' 200 $quotePath -Method POST -Body '{"currency":"ILS"}'
$expired = Assert-Response 'Create quote fixture for expiry' 200 $quotePath -Method POST -Body '{"currency":"ILS"}'
$expiredId = [guid] $expired.id
$expireSql = "UPDATE quotes SET `"ExpiresAt`" = CURRENT_TIMESTAMP - INTERVAL '1 minute' WHERE `"Id`" = '$expiredId';"
$expiredRows = docker compose --project-directory $databaseProject exec -T postgres psql -U paybill -d paybill -Atc $expireSql
if ($LASTEXITCODE -ne 0 -or $expiredRows -ne 'UPDATE 1') { throw 'Could not expire the test quote.' }
$separateCheckout = Assert-Response 'Create a second Checkout for the same bill' 200 '/checkouts' -Method POST -Body (@{ billId = $bill } | ConvertTo-Json)
$separateQuote = Assert-Response 'Create quote for another Checkout' 200 "/checkouts/$($separateCheckout.id)/quotes" -Method POST -Body '{"currency":"ILS"}'

$quotedPayment = $payment.Clone()
$quotedPayment.checkoutId = $checkout.id
$quotedPayment.quoteId = $quote.id
$quoteCases = @(
    @{ Name = 'Checkout needs a quote'; Field = 'quoteId'; Value = $null }
    @{ Name = 'Random quote ID'; Field = 'quoteId'; Value = [guid]::NewGuid() }
    @{ Name = 'Expired quote'; Field = 'quoteId'; Value = $expiredId }
    @{ Name = 'Quote belongs to a different Checkout'; Field = 'quoteId'; Value = $separateQuote.id }
    @{ Name = 'Changed quoted amount'; Field = 'amountMinor'; Value = 11999 }
    @{ Name = 'Changed quoted currency'; Field = 'currency'; Value = 'EUR' }
)
foreach ($case in $quoteCases) {
    $body = $quotedPayment.Clone()
    $body[$case.Field] = $case.Value
    $null = Assert-Response $case.Name 409 '/payments' -Method POST -Body ($body | ConvertTo-Json -Compress) -Headers $paymentHeaders
}
$quotedJson = $quotedPayment | ConvertTo-Json -Compress
$null = Assert-Response 'Payment using a quote owned by another customer' 409 '/payments' -Token $otherCustomer -Method POST -Body $quotedJson -Headers $paymentHeaders

$blockPath = "/operations/checkouts/$($checkout.id)/block"
$null = Assert-Response 'Customer cannot block a Checkout' 403 $blockPath -Method POST -Body '{"reason":"validation"}'
$null = Assert-Response 'Blank block reason' 400 $blockPath -Token $operator -Method POST -Body '{"reason":"  "}'
$null = Assert-Response 'Block reason over 240 characters' 400 $blockPath -Token $operator -Method POST -Body (@{ reason = 'x' * 241 } | ConvertTo-Json)
Assert-PaymentCount 0

foreach ($filter in @(
    'status=Unexpected', 'status=99', 'method=bank', 'sort=method',
    'from=not-a-date', 'from=2026-11-30T00:00:00Z&to=2026-11-29T00:00:00Z',
    "search=$('x' * 65)"
)) {
    $null = Assert-Response "Invalid operations filter $filter" 400 "/operations/payments?$filter" -Token $operator
}
$null = Assert-Response 'Unsupported sort for summary' 400 '/operations/summary?sort=method' -Token $operator
$null = Assert-Response 'Supported operations sort' 200 '/operations/payments?sort=createdAt' -Token $operator

$boundaryKey = 'K' * 120 + $key.Substring(0, 8)
$accepted = Assert-Response 'Valid payment with exactly 128 key characters' 202 '/payments' -Method POST -Body $quotedJson `
    -Headers @{ 'Idempotency-Key' = $boundaryKey }
Assert-PaymentCount 1

$event = @{
    eventId = [guid]::NewGuid().ToString('N'); attemptId = $accepted.attemptId
    outcome = 'charged'; currency = 'ILS'; amountMinor = 12000
    providerReference = "demo-$($accepted.attemptId.ToString().Replace('-', ''))"
}
$eventJson = $event | ConvertTo-Json -Compress
$null = Assert-Response 'Webhook without a signature' 401 '/webhooks/payment-provider' -Token '' -Method POST -Body $eventJson
Assert-SignedWebhook 'Signed malformed webhook' 400 '{"attemptId":'
Assert-SignedWebhook 'Webhook body over 16 KiB' 413 ($eventJson + (' ' * 16385))
$eventCases = @(
    @{ Name = 'Unknown webhook outcome'; Field = 'outcome'; Value = 'pending'; Status = 400 }
    @{ Name = 'Blank webhook event ID'; Field = 'eventId'; Value = ''; Status = 400 }
    @{ Name = 'Webhook event ID over 128 characters'; Field = 'eventId'; Value = ('e' * 129); Status = 400 }
    @{ Name = 'Empty webhook attempt ID'; Field = 'attemptId'; Value = [guid]::Empty; Status = 400 }
    @{ Name = 'Unknown webhook attempt'; Field = 'attemptId'; Value = [guid]::NewGuid(); Status = 404 }
    @{ Name = 'Webhook currency mismatch'; Field = 'currency'; Value = 'EUR'; Status = 409 }
    @{ Name = 'Webhook provider reference mismatch'; Field = 'providerReference'; Value = 'unknown'; Status = 409 }
)
foreach ($case in $eventCases) {
    $body = $event.Clone()
    $body[$case.Field] = $case.Value
    Assert-SignedWebhook $case.Name $case.Status ($body | ConvertTo-Json -Compress)
}
$current = Assert-Response 'Read payment after rejected webhooks' 200 "/payments/$($accepted.id)"
if ($current.status -ne 'WaitingForProvider') { throw 'Rejected webhooks changed the payment state.' }
Assert-SignedWebhook 'Accept the unmodified signed webhook' 200 $eventJson
$current = Assert-Response 'Read payment after valid webhook' 200 "/payments/$($accepted.id)"
if ($current.status -ne 'Completed') { throw 'A valid callback did not complete the payment.' }

$passed | ForEach-Object { "[PASS] $_" }
"Validation integration passed: $($passed.Count) named HTTP cases, plus PostgreSQL and state assertions."
