param(
    [Parameter(Mandatory)]
    [ValidateSet('gateway', 'payments', 'webhooks', 'operations', 'web')]
    [string] $Service
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot

if (Test-Path -LiteralPath (Join-Path $projectRoot '.tools/dotnet/dotnet.exe')) {
    . (Join-Path $PSScriptRoot 'use-local-toolchain.ps1')
}

if ($Service -eq 'web') {
    npm.cmd --prefix (Join-Path $projectRoot 'web') run dev -- --hostname 127.0.0.1
    exit $LASTEXITCODE
}

$projects = @{
    gateway    = @{ Name = 'PayBill.Gateway'; Port = 5100 }
    payments   = @{ Name = 'PayBill.Payments.Api'; Port = 5101 }
    webhooks   = @{ Name = 'PayBill.Webhooks.Api'; Port = 5102 }
    operations = @{ Name = 'PayBill.Operations.Api'; Port = 5103 }
}
$app = $projects[$Service]

$envFile = Join-Path $projectRoot '.env'
$devSettings = if (Test-Path -LiteralPath $envFile) {
    Get-Content -LiteralPath $envFile -Raw | ConvertFrom-StringData
} else { @{} }

if ($Service -in @('payments', 'operations', 'webhooks') -and !$env:Auth__DemoSigningKey) {
    $env:Auth__DemoSigningKey = $devSettings.PAYBILL_DEMO_SIGNING_KEY
}
if ($Service -in @('payments', 'webhooks') -and !$env:Internal__ServiceKey) {
    $env:Internal__ServiceKey = $devSettings.PAYBILL_SERVICE_KEY
}
if ($Service -eq 'webhooks' -and !$env:Provider__WebhookKey) {
    $env:Provider__WebhookKey = $devSettings.PAYBILL_WEBHOOK_KEY
}
if ($Service -eq 'payments' -and !$env:Operations__ReaderPassword) {
    $env:Operations__ReaderPassword = $devSettings.PAYBILL_OPERATIONS_PASSWORD
}

if ($Service -in @('payments', 'operations') -and !$env:ConnectionStrings__PayBill) {
    $password = if ($Service -eq 'operations') { $devSettings.PAYBILL_OPERATIONS_PASSWORD } else { $devSettings.PAYBILL_POSTGRES_PASSWORD }
    if (!$password) {
        throw 'Set PAYBILL_POSTGRES_PASSWORD in .env, or supply ConnectionStrings__PayBill.'
    }
    $port = $devSettings.PAYBILL_POSTGRES_PORT ?? '5433'
    $connection = [Data.Common.DbConnectionStringBuilder]::new()
    $connection['Host'] = '127.0.0.1'
    $connection['Port'] = $port
    $connection['Database'] = 'paybill'
    $connection['Username'] = if ($Service -eq 'operations') { 'paybill_operations' } else { 'paybill' }
    $connection['Password'] = $password
    $env:ConnectionStrings__PayBill = $connection.ConnectionString
}

$env:ASPNETCORE_ENVIRONMENT = 'Development'
$path = Join-Path $projectRoot "src/$($app.Name)/$($app.Name).csproj"
dotnet run --project $path --no-launch-profile -- --urls "http://127.0.0.1:$($app.Port)"
exit $LASTEXITCODE
