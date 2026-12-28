param([switch]$Restore,[switch]$Test,[switch]$Publish,[switch]$BundleRuntimes)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:DOTNET_CLI_HOME=Join-Path $PSScriptRoot 'tools\home'
$env:NUGET_PACKAGES=Join-Path $PSScriptRoot 'tools\nuget'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
$dotnet=if(Test-Path -LiteralPath '.\tools\dotnet\dotnet.exe'){'.\tools\dotnet\dotnet.exe'}else{'dotnet'}
if($Restore){
  & $dotnet restore src/Dlss5Pilot.csproj --source https://api.nuget.org/v3/index.json -p:NuGetAudit=false
  if($LASTEXITCODE){exit $LASTEXITCODE}
  if(!$Test -and !$Publish){exit 0}
}
$pack = "-p:PilotRuntimePack=$($BundleRuntimes.IsPresent)"
& $dotnet build $pack src/Dlss5Pilot.csproj --configuration Release --no-restore --nologo
if($LASTEXITCODE){exit $LASTEXITCODE}
if($Test){
  & $dotnet '.\src\bin\Release\net10.0-windows\win-x64\DLSS5 Pilot.dll' --self-test $PSScriptRoot
  if($LASTEXITCODE){exit $LASTEXITCODE}
}
if($Publish){
  & $dotnet publish $pack src/Dlss5Pilot.csproj --no-restore --configuration Release --output '.\tools\publish'
  if($LASTEXITCODE){exit $LASTEXITCODE}
  Copy-Item -LiteralPath '.\tools\publish\DLSS5 Pilot.exe' -Destination '.\DLSS5 Pilot.exe'
  $publicHash=if ($BundleRuntimes) { 'PRIVATE' } else { (Get-FileHash -LiteralPath '.\DLSS5 Pilot.exe').Hash }
  Set-Content -LiteralPath '.\tools\source-publish.txt' -Value $publicHash -Encoding ascii
}
