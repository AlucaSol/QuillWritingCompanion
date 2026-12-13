[CmdletBinding()]
param([switch]$Snapshots)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$localSdk=Join-Path $root '.tools\dotnet\dotnet.exe'
$dotnetCommand=if(Test-Path -LiteralPath $localSdk){$localSdk}else{'dotnet'}
$env:DOTNET_CLI_HOME=Join-Path $root '.tools\cli'
$mode=if($Snapshots){'--library-snapshots'}else{'--library-preview'}
& $dotnetCommand run --project (Join-Path $root 'tests\TyperMan.Tests') -c Release -- $mode
exit $LASTEXITCODE
