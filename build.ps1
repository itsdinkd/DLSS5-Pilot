param([switch]$Restore,[switch]$Test,[switch]$Publish,[switch]$BundleRuntimes,[switch]$PublicRuntimes,[switch]$Offline)
if($Offline){
  if($PublicRuntimes){throw 'Personal engine archives cannot be staged for public releases.'}
  $BundleRuntimes=$true
}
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
if($Offline){
  & "$PSScriptRoot\tools\pack-engines.ps1"
  & "$PSScriptRoot\tools\pack-runtime.ps1"
}
if($PublicRuntimes){
  if($BundleRuntimes){throw 'Select one runtime pack.'}
  & "$PSScriptRoot\tools\pack-runtime.ps1" -Public
}
if($BundleRuntimes){
  # Paid hosts belong only to user-supplied add-ons, even in a private runtime build.
  $archive=[IO.Compression.ZipFile]::OpenRead((Join-Path $PSScriptRoot 'tools\runtime-pack.zip'))
  try {
    foreach($entry in $archive.Entries){
      if($entry.FullName -match '(^|[\\/])(nr-host64\.exe$|dlss5-nr-host[\\/]|(?:Lecram Paid DLSS5 NR v|Lecram)1[56][\\/])'){
        throw 'Paid Lecram files cannot be embedded in Pilot. Rebuild the runtime pack.'
      }
    }
  } finally { $archive.Dispose() }
}
$pack = "-p:PilotOffline=$($Offline.IsPresent)", "-p:PilotRuntimePack=$($BundleRuntimes.IsPresent)", "-p:PilotPublicPack=$($PublicRuntimes.IsPresent)"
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
  $publicHash=if (!$PublicRuntimes) { 'LOCAL' } else { (Get-FileHash -LiteralPath '.\DLSS5 Pilot.exe').Hash }
  if($PublicRuntimes){$publicHash+=' '+(Get-FileHash -LiteralPath '.\tools\public-runtime-pack.zip').Hash}
  Set-Content -LiteralPath '.\tools\public-publish.txt' -Value $publicHash -Encoding ascii
}
