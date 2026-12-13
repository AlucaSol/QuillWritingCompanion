[CmdletBinding()]
param([switch]$DesktopSmoke)
$ErrorActionPreference = 'Stop'
$localSdk = Join-Path $PSScriptRoot '.tools\dotnet\dotnet.exe'
$dotnetCommand = if (Test-Path -LiteralPath $localSdk) { $localSdk } else { 'dotnet' }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$testArguments = @('run', '--project', (Join-Path $PSScriptRoot 'tests\TyperMan.Tests'), '-c', 'Release')
if ($DesktopSmoke) { $testArguments += @('--', '--desktop-smoke') }
& $dotnetCommand @testArguments
if ($LASTEXITCODE -ne 0) { throw 'TyperMan tests failed.' }
