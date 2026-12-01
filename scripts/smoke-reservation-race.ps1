# Run from the PayBill checkout against its local Docker Compose stack.
param([switch] $DifferentKeys)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$gateway = 'http://127.0.0.1:5100'
$fixture = [guid]::NewGuid().ToString('N')
$secondKey = if ($DifferentKeys) { "$fixture-second" } else { $fixture }
$bill = "BILL-DEMO-$($fixture.ToUpperInvariant())"
$gate = "reservation_gate_$fixture"
$lockNamespace = 905010
$lockId = [Random]::Shared.Next(1, [int]::MaxValue)
$callback = "public.$gate"
$sqlTag = '$reservation_gate$'

function Invoke-Postgres([string] $Sql) {
    $lines = @(docker compose --project-directory $project exec -T postgres psql -X -qAt -v ON_ERROR_STOP=1 -U paybill -d paybill -c $Sql)
    if ($LASTEXITCODE -ne 0) { throw 'PostgreSQL test command failed.' }
    $lines
}

function New-PaymentRequest([string] $Token, [string] $Body, [string] $Key) {
    $request = [Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Post, "$gateway/payments")
    $request.Headers.Authorization = [Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $Token)
    $request.Headers.Add('Idempotency-Key', $Key)
    $request.Content = [Net.Http.StringContent]::new($Body, [Text.Encoding]::UTF8, 'application/json')
    $request
}

$token = (Invoke-RestMethod "$gateway/_dev/tokens/customer-a" -Method Post -TimeoutSec 5).accessToken
$body = @{ billId = $bill; amountMinor = 12000; currency = 'ILS'; instrumentId = 'card-demo-4242' } |
    ConvertTo-Json -Compress
$start = [Diagnostics.ProcessStartInfo]::new('docker')
foreach ($argument in @('compose', '--project-directory', $project, 'exec', '-T', 'postgres',
    'psql', '-X', '-qAt', '-v', 'ON_ERROR_STOP=1', '-U', 'paybill', '-d', 'paybill')) {
    $start.ArgumentList.Add($argument)
}
$start.RedirectStandardInput = $true
$start.RedirectStandardOutput = $true
$start.UseShellExecute = $false
$holder = [Diagnostics.Process]::new()
$holder.StartInfo = $start
$client = [Net.Http.HttpClient]::new()
$client.Timeout = [TimeSpan]::FromSeconds(25)
$triggerInstalled = $false
$holderStarted = $false
$requests = @()

try {
    # PostgreSQL itself stops both INSERTs before the uniqueness check. The guard applies only to this synthetic bill.
    $install = @"
BEGIN;
SET LOCAL lock_timeout = '5s';
CREATE FUNCTION $callback() RETURNS trigger LANGUAGE plpgsql AS $sqlTag
BEGIN
    PERFORM set_config('application_name', NEW."Id"::text, true);
    PERFORM pg_advisory_xact_lock_shared($lockNamespace, $lockId);
    RETURN NEW;
END;
$sqlTag;
CREATE TRIGGER $gate BEFORE INSERT ON payments FOR EACH ROW
    WHEN (NEW."BillId" = '$bill') EXECUTE FUNCTION $callback();
COMMIT;
"@
    Invoke-Postgres $install
    $triggerInstalled = $true

    $holderStarted = $holder.Start()
    if (!$holderStarted) { throw 'Could not start the PostgreSQL barrier session.' }
    $holder.StandardInput.WriteLine("SET statement_timeout = '5s'; SET idle_session_timeout = '30s'; SELECT pg_advisory_lock($lockNamespace, $lockId);")
    $holder.StandardInput.WriteLine('\echo reservation-gate-ready')
    $holder.StandardInput.Flush()
    $signal = $holder.StandardOutput.ReadLineAsync().WaitAsync([TimeSpan]::FromSeconds(10)).GetAwaiter().GetResult()
    if ($signal -eq '') {
        $signal = $holder.StandardOutput.ReadLineAsync().WaitAsync([TimeSpan]::FromSeconds(5)).GetAwaiter().GetResult()
    }
    if ($signal -ne 'reservation-gate-ready') { throw 'The exclusive barrier lock was not acquired.' }

    $requests = @((New-PaymentRequest $token $body $fixture), (New-PaymentRequest $token $body $secondKey))
    $pending = @($requests | ForEach-Object { $client.SendAsync($_) })
    $waiterQuery = @"
SELECT DISTINCT activity.application_name
FROM pg_locks AS locks JOIN pg_stat_activity AS activity USING (pid)
WHERE locktype = 'advisory' AND classid = $lockNamespace AND objid = $lockId
    AND objsubid = 2 AND mode = 'ShareLock' AND NOT granted;
"@
    $deadline = [Diagnostics.Stopwatch]::StartNew()
    do {
        $candidates = @(Invoke-Postgres $waiterQuery)
        if ($candidates.Count -eq 2) { break }
        if ($pending[0].IsCompleted -or $pending[1].IsCompleted) {
            throw 'A payment request completed before both reached the reservation.'
        }
        Start-Sleep -Milliseconds 100
    } while ($deadline.Elapsed.TotalSeconds -lt 12)
    if ($candidates.Count -ne 2) { throw "Expected two blocked reservations, observed $($candidates.Count)." }
    $paymentIds = @($candidates | ForEach-Object { [guid]::Parse($_) })
    $before = Invoke-Postgres "SELECT count(*) FROM payments WHERE ""BillId"" = '$bill';"
    if ($before -ne '0') { throw 'A reservation was written before the barrier opened.' }
    Write-Output 'Barrier held: two distinct payment INSERTs blocked, zero reservations persisted.'

    # Closing psql releases its session lock, allowing both INSERTs to contend normally.
    $holder.StandardInput.Close()
    if (!$holder.WaitForExit(5000) -or $holder.ExitCode -ne 0) { throw 'Could not release the PostgreSQL barrier.' }
    $responses = @($pending | ForEach-Object { $_.GetAwaiter().GetResult() })
    try {
        $statuses = ($responses | ForEach-Object { [int] $_.StatusCode } | Sort-Object) -join ','
        $expected = if ($DifferentKeys) { '202,409' } else { '200,202' }
        if ($statuses -ne $expected) { throw "Expected HTTP $expected, got $statuses." }
        $accepted = $responses | Where-Object { [int] $_.StatusCode -eq 202 }
        $other = $responses | Where-Object { [int] $_.StatusCode -ne 202 }
        $payment = $accepted.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
        $outcome = $other.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
        if ($DifferentKeys) {
            if ($outcome.title -ne 'Bill already reserved') { throw "Unexpected conflict: $($outcome.title)." }
        } elseif ($payment.id -ne $outcome.id -or $payment.attemptId -ne $outcome.attemptId) {
            throw 'The two responses did not identify the same payment and attempt.'
        }
        $persisted = Invoke-Postgres "SELECT ""Id"" FROM payments WHERE ""BillId"" = '$bill';"
        if (@($persisted).Count -ne 1 -or $persisted -ne $payment.id) {
            throw 'Expected exactly one persisted reservation matching the accepted response.'
        }
    } finally {
        $responses | ForEach-Object { $_.Dispose() }
    }

    $logs = docker compose --project-directory $project logs --no-color payments
    if ($LASTEXITCODE -ne 0) { throw 'Could not read demo provider logs.' }
    $submissions = @($logs | Select-String -SimpleMatch @($paymentIds | ForEach-Object {
        "Demo provider submission accepted for payment $_ attempt"
    }))
    if ($submissions.Count -ne 1 -or !$submissions[0].Line.Contains("payment $persisted attempt")) {
        throw "Expected one provider submission across both candidates, observed $($submissions.Count)."
    }
    Write-Output "Passed: HTTP $statuses, one persisted reservation, one demo provider submission."
} finally {
    if ($holderStarted -and !$holder.HasExited) {
        $holder.StandardInput.Dispose()
        if (!$holder.WaitForExit(5000)) { $holder.Kill(); $holder.WaitForExit() }
    }
    $holder.Dispose()
    $client.Dispose()
    $requests | ForEach-Object { $_.Dispose() }
    if ($triggerInstalled) {
        Invoke-Postgres "SET lock_timeout = '5s'; DROP TRIGGER $gate ON payments; DROP FUNCTION $callback();"
    }
}
