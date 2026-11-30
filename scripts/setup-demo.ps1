$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$envFile = Join-Path $root '.env'
foreach ($name in 'PAYBILL_POSTGRES_PASSWORD', 'PAYBILL_OPERATIONS_PASSWORD', 'PAYBILL_DEMO_SIGNING_KEY', 'PAYBILL_SERVICE_KEY', 'PAYBILL_WEBHOOK_KEY') {
    if (!(Test-Path -LiteralPath $envFile) -or !(Select-String -LiteralPath $envFile -Pattern "^$name=" -Quiet)) {
        $value = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)).ToLowerInvariant()
        Add-Content -LiteralPath $envFile -Value "$name=$value"
    }
}
Write-Output 'Local demo settings are ready.'
