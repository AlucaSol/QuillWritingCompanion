[CmdletBinding()]
param([ValidateSet('Import','Rebuild','Validate','Preview','ImportAndRun')][string]$Mode='Import', [string]$Animation)
$ErrorActionPreference='Stop'
$repository=Split-Path $PSScriptRoot -Parent
$localSdk=Join-Path $repository '.tools\dotnet\dotnet.exe'
$dotnetCommand=if(Test-Path -LiteralPath $localSdk){$localSdk}else{'dotnet'}
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_CLI_HOME=Join-Path $repository '.tools\cli'
$installedSdks = & $dotnetCommand --list-sdks
if ($LASTEXITCODE -ne 0 -or -not ($installedSdks -match '^10\.')) {
 throw 'The .NET 10 SDK is required. Install it, or restore the workspace SDK in .tools/dotnet. Python is not used.'
}
Write-Host "TyperMan C# artwork importer: $dotnetCommand"
Write-Host "Mode: $Mode | Repository: $repository"
$arguments=@('run','--project',(Join-Path $PSScriptRoot 'TyperMan.ArtworkImporter'),'--configuration','Release','--','--root',$repository)
switch($Mode) {
 'Rebuild' { $arguments+='--rebuild' }
 'Validate' { $arguments+='--validate' }
 'Preview' { $arguments+='--preview'; if($Animation){$arguments+=@('--animation',$Animation)} }
}
& $dotnetCommand @arguments
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
if($Mode -eq 'ImportAndRun'){
 & $dotnetCommand run --project (Join-Path $repository 'src\TyperMan') --configuration Debug
 exit $LASTEXITCODE
}
