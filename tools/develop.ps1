[CmdletBinding()]
param([ValidateSet('Build','Run')][string]$Action='Build')
$ErrorActionPreference='Stop'
$repository=Split-Path $PSScriptRoot -Parent
$localSdk=Join-Path $repository '.tools\dotnet\dotnet.exe'
$dotnetCommand=if(Test-Path -LiteralPath $localSdk){$localSdk}else{'dotnet'}
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_HOME=Join-Path $repository '.tools\cli'
if($Action -eq 'Build'){ & $dotnetCommand build (Join-Path $repository 'src\TyperMan\TyperMan.csproj') --configuration Debug }
else { & $dotnetCommand run --project (Join-Path $repository 'src\TyperMan') --configuration Debug }
exit $LASTEXITCODE
