[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$projectRoot = $PSScriptRoot
$localSdk = Join-Path $projectRoot '.tools\dotnet\dotnet.exe'
$dotnetCommand = if (Test-Path -LiteralPath $localSdk) { $localSdk } else { 'dotnet' }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
& $dotnetCommand publish (Join-Path $projectRoot 'src\TyperMan\TyperMan.csproj') `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:PublishTrimmed=false -p:DebugType=None -p:DebugSymbols=false `
    -o (Join-Path $projectRoot 'publish\win-x64')
if ($LASTEXITCODE -ne 0) { throw 'TyperMan publishing failed.' }
Write-Host ('Published: ' + (Join-Path $projectRoot 'publish\win-x64\TyperMan.exe'))
