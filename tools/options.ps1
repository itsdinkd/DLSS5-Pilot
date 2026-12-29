# Local builds only. The HSF archive is matched against the publisher's release digest.
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath "$PSScriptRoot\..\required").Path
$zip=Join-Path $root 'HSF\HSF-0.14.zip'
if((Get-FileHash -LiteralPath $zip).Hash -ne 'C75ED03DA3B818624B34634CFF6433F133E154FEC4B65B5A98819E344BEF3E72'){throw 'HSF archive mismatch'}
$folder=Join-Path $root 'HSF\official'
if(!(Test-Path -LiteralPath $folder)){Expand-Archive -LiteralPath $zip -DestinationPath $folder}
$hashes=[ordered]@{}
$archive=[System.IO.Compression.ZipFile]::OpenRead($zip)
try {
    foreach ($item in $archive.Entries) {
        if (!$item.Name){continue}
        $stream=$item.Open()
        try {$hash=(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash} finally {$stream.Dispose()}
        if ((Get-FileHash -LiteralPath (Join-Path $folder $item.FullName)).Hash -ne $hash){throw 'Published HSF file mismatch'}
        $hashes['HSF/official/'+$item.FullName]=$hash
    }
} finally {$archive.Dispose()}
# Keep only the verified ANR provider and its metadata. Never invoke the upstream installers.
$anr=Join-Path $PSScriptRoot 'vendor-check/anr-fg-V.B20-addon.zip'
if((Get-FileHash -LiteralPath $anr).Hash -ne '750885D982B0E58E815004DA698999F3B85F20C84A28C33CC15AE54E555F70AE'){throw 'Unexpected ANR provider'}
$archive=[IO.Compression.ZipFile]::OpenRead($anr)
try {
    foreach($item in $archive.Entries){
        if($item.FullName -notmatch '^(Apex Neural Rendering FG/dlssg/.+\.(dll|nrx|json|ini)|nr_fg_package\.json)$'){continue}
        $relative='HSF/ANR/'+$item.FullName
        $target=Join-Path $root $relative
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        if(!(Test-Path -LiteralPath $target)){[IO.Compression.ZipFileExtensions]::ExtractToFile($item,$target,$false)}
        $stream=$item.Open()
        try {$hash=(Get-FileHash -InputStream $stream).Hash} finally {$stream.Dispose()}
        if((Get-FileHash -LiteralPath $target).Hash -ne $hash){throw "Unexpected $relative"}
        $hashes[$relative]=$hash
    }
} finally {$archive.Dispose()}
# These are user-supplied binaries. Pin the inspected version, without implying upstream verification.
$turkey='Turkey/'
foreach($file in 'stuffed-turkey.addon32','stuffed-turkey.addon64','DLLs-SideDish/nvngx.dll','host64/nvngx.dll','host64/stuffed-turkey-host64.exe','ReShade-Shaders/Shaders/StuffedTurkey.fx','ReShade-Shaders/Shaders/TurkeyMotion.fx','TurkeyVK/x64/d3d9.dll','TurkeyVK/x86/d3d9.dll'){
    $hashes[$turkey+$file]=(Get-FileHash -LiteralPath (Join-Path $root ($turkey+$file))).Hash
}
$proxy=$turkey+'stuffed-turkey-native-ngx-proxy.dll'
$hashes[$proxy]=(Get-FileHash -LiteralPath (Join-Path $root $proxy)).Hash
$out=Join-Path $PSScriptRoot '..\data\options.json'
$hashes | ConvertTo-Json | Set-Content -LiteralPath $out -Encoding utf8
(Get-FileHash -LiteralPath $out).Hash
