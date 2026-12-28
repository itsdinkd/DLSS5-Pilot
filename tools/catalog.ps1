# For developers who have verified fresh upstream archives. Never run on game files.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath "$PSScriptRoot\..\required files").Path
$catalog = [ordered]@{}
$folders = @('NVIDIA 310.9.16','ShortFuse DLSS5','Lecram DLSS5 NR','Components')
$files = foreach($d in $folders){Get-ChildItem -LiteralPath (Join-Path $root $d) -File -Recurse}
$files += Get-Item -LiteralPath "$root\nvngx_dlssnr.dll","$root\Packages\dlss5-bridge.addon64","$root\Packages\renodx-mfgunlock.addon64"
foreach($f in ($files | Sort-Object FullName)){
    $name = $f.FullName.Substring($root.Length + 1).Replace('\','/')
    if ($name -match '^Components/(F5|OptiHost)/' -and $name -notmatch '^Components/(F5|OptiHost)/(OptiScaler/|OptiScaler\.(dll|ini)$|nvngx.dll_dlssnr.dll$|LICENSE$)') {continue}
    if ($name -eq 'Components/Streamline/sl.latewarp.dll') {continue}
    if ($name -match '^Components/Feeder/(layer-|Verify-|READ-)') {continue}
    $catalog[$name] = (Get-FileHash -LiteralPath $f.FullName).Hash
}
$catalog | ConvertTo-Json | Set-Content -LiteralPath "$PSScriptRoot\..\data\components.json" -Encoding utf8
Write-Output "$($catalog.Count) pinned library files."
