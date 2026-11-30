$project = Split-Path -Parent $PSScriptRoot
$tools = Join-Path $project '.tools'
$nodeVersion = (Get-Content -Raw -LiteralPath (Join-Path $project '.node-version')).Trim()
$nodePath = Join-Path $tools "node-v$nodeVersion-win-x64"
$dotnetPath = Join-Path $tools 'dotnet'
if (!(Test-Path -LiteralPath (Join-Path $nodePath 'node.exe')) -or
    !(Test-Path -LiteralPath (Join-Path $dotnetPath 'dotnet.exe'))) {
    throw 'The project-local Node.js and .NET installations are required under .tools.'
}

$env:DOTNET_ROOT = $dotnetPath
$env:DOTNET_CLI_HOME = $tools
$env:NUGET_PACKAGES = Join-Path $tools 'nuget'
$separator = [IO.Path]::PathSeparator.ToString()
$env:Path = (@($dotnetPath, $nodePath) + ($env:Path -split [regex]::Escape($separator)) |
    Select-Object -Unique) -join $separator
