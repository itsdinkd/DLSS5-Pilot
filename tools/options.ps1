# Local builds only. The HSF archive is matched against the publisher's release digest.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath "$PSScriptRoot\..\required files").Path
$zip=Join-Path $root 'HSF v0.13\HSF-0.13.zip'
if((Get-FileHash -LiteralPath $zip).Hash -ne '16A26A0D9ECA20694B22618125EF9F7F97A1F3FC1AE9331C5C733D3834349243'){throw 'HSF archive mismatch'}
$folder=Join-Path $root 'HSF v0.13\official'
if(!(Test-Path -LiteralPath $folder)){Expand-Archive -LiteralPath $zip -DestinationPath $folder}
$hashes=[ordered]@{}
$archive=[System.IO.Compression.ZipFile]::OpenRead($zip)
try {
    foreach ($item in $archive.Entries) {
        if (!$item.Name){continue}
        $stream=$item.Open()
        try {$hash=(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash} finally {$stream.Dispose()}
        if ((Get-FileHash -LiteralPath (Join-Path $folder $item.FullName)).Hash -ne $hash){throw 'Published HSF file mismatch'}
        $hashes['HSF v0.13/official/'+$item.FullName]=$hash
    }
} finally {$archive.Dispose()}
# These are user-supplied binaries. Pin the inspected version, without implying upstream verification.
$turkey='Stuffed Turkey v0.0700.75/'
foreach($file in 'stuffed-turkey.addon32','stuffed-turkey.addon64','DLLs-SideDish/nvngx.dll','host64/nvngx.dll','host64/stuffed-turkey-host64.exe','ReShade-Shaders/Shaders/StuffedTurkey.fx','ReShade-Shaders/Shaders/TurkeyMotion.fx','TurkeyVK/x64/d3d9.dll','TurkeyVK/x86/d3d9.dll'){
    $hashes[$turkey+$file]=(Get-FileHash -LiteralPath (Join-Path $root ($turkey+$file))).Hash
}
$proxy=$turkey+'stuffed-turkey-native-ngx-proxy.dll'
$hashes[$proxy]=(Get-FileHash -LiteralPath (Join-Path $root $proxy)).Hash
$out=Join-Path $PSScriptRoot '..\data\options.json'
$hashes | ConvertTo-Json | Set-Content -LiteralPath $out -Encoding utf8
(Get-FileHash -LiteralPath $out).Hash
