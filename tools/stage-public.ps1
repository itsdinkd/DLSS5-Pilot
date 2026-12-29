# Stage only public build outputs. Never enumerate the local package library.
[CmdletBinding()]
param([switch]$Preview,[string]$Zip,[string]$LibraryRoot)
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath (Join-Path $PSScriptRoot '..')).FullName
$stamp = Join-Path $PSScriptRoot 'public-publish.txt'
$packPath=Join-Path $PSScriptRoot 'public-runtime-pack.zip'
$expected=(Get-FileHash -LiteralPath (Join-Path $root 'DLSS5 Pilot.exe')).Hash+' '+(Get-FileHash -LiteralPath $packPath).Hash
if (!(Test-Path -LiteralPath $stamp) -or (Get-Content -LiteralPath $stamp -Raw).Trim() -ne $expected) {
    throw 'Public staging requires a fresh -PublicRuntimes publish.'
}
$files = @(
    'DLSS5 Pilot.exe'
    'THIRD-PARTY-NOTICES.md'
    'data\components.json'
    'data\options.json'
    'data\strings.json'
    'data\shortfuse-presets.png'
    'data\launchpad.json'
    'data\compatibility.json'
)
$folders = 'AMD','Components','DFC','HSF','Lecram','Lecram15','Lecram16','MFG','NVIDIA','Packages','PresentMon','Runtimes','ShortFuse','Turkey'
$dirs = @('data') + @($folders | ForEach-Object { "required\$_" })
foreach ($relative in @('data') + $files) {
    $item = Get-Item -LiteralPath (Join-Path $root $relative)
    if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        ($item.PSIsContainer -ne ($relative -eq 'data'))) {
        throw "Unexpected source type for $relative"
    }
}
$licenses=@(
    'Components/Streamline/nis.license.txt'
    'Components/Streamline/nvngx_dlss.license.txt'
    'Components/Streamline/reflex.license.txt'
    'Runtimes/Pilot/notices/dlss-license.txt'
    'Runtimes/Pilot/notices/reshade-license.md'
    'Runtimes/Pilot/notices/streamline-license.txt'
    'Runtimes/Pilot/notices/streamline-3rd-party-licenses.md'
    'Runtimes/Pilot/notices/NVIDIA Nsight Graphics SDK License (Apache 2.0).txt'
    'Runtimes/Pilot/notices/NVIDIA Nsight Perf SDK License (28Sept2022).pdf'
)
$pack=[IO.Compression.ZipFile]::OpenRead($packPath)
try {
    $assets=@($pack.Entries.FullName)
    if($assets.Count -ne 33 -or ($assets | Where-Object {
        $_ -notmatch '^(Components/(ReShade|Streamline|Feeder)/|NVIDIA/|Runtimes/Pilot/(RTX50|notices)/)' -or
        $_ -match '(\\|:|(^|/)\.\.?/|latewarp|nr-host|\.exe$)'
    })){throw 'Unexpected public runtime pack'}
} finally { $pack.Dispose() }
if(!$LibraryRoot){$LibraryRoot=Join-Path $root 'required'}
$engines=& "$PSScriptRoot/public-engines.ps1" -RuntimeEntries $assets
if($engines.Count -ne 220){throw 'Unexpected public engine inventory'}
$extraTerms=@{
    'PresentMon-license.txt'='4C949341B1893C8C6AD82F7FB4EEDF622CD1FD9C22A9AF8F19B2DAC19D1947B6'
    'DXVK-license.txt'='A5CB1A6DED7D2D7E92D550BA28EDD21BE2D1D4044662B399887351023E30CE64'
    'Bridge-license.txt'='813B2964A4AB9AA6C41E00C7094A389D61FEEB918FCF690CB9B3E454B678770E'
}
if ($Preview) {
    $engines.Keys | Sort-Object | ForEach-Object { "required/$_" }
    $extraTerms.Keys | ForEach-Object { "licenses/$_" }
    $assets | ForEach-Object { "required/$_" }
    $licenses | ForEach-Object { "licenses\$([io.path]::GetFileName($_))" }
    $files
    $dirs | ForEach-Object { "$_\" }
    return
}
$destination = Join-Path $root ('public-stage-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $destination | Out-Null
foreach ($relative in $dirs) {
    [IO.Directory]::CreateDirectory((Join-Path $destination $relative)) | Out-Null
}
foreach ($relative in $files) {
    $source = Join-Path $root $relative
    $target = Join-Path $destination $relative
    [IO.File]::Copy($source, $target, $false)
    if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath $target).Hash) {
        throw "Copy verification failed for $relative. Discard this stage."
    }
}
$pack=[IO.Compression.ZipFile]::OpenRead((Join-Path $PSScriptRoot 'public-runtime-pack.zip'))
try {
    [IO.Compression.ZipFileExtensions]::ExtractToDirectory($pack,(Join-Path $destination 'required'))
    $terms=[IO.Directory]::CreateDirectory((Join-Path $destination 'licenses'))
    foreach($name in $licenses){
        $entry=$pack.GetEntry($name)
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $terms.FullName $entry.Name),$false)
    }
} finally { $pack.Dispose() }
function Copy-ReviewedInput($source,$target,$digest){
    if((Get-FileHash -LiteralPath $source).Hash -ne $digest){throw "Missing or changed input $source"}
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
    [IO.File]::Copy($source,$target,$false)
}
foreach($name in $engines.Keys){
    Copy-ReviewedInput (Join-Path $LibraryRoot $name) (Join-Path $destination "required/$name") $engines[$name]
}
foreach($name in $extraTerms.Keys){
    Copy-ReviewedInput (Join-Path $PSScriptRoot "vendor-check/$name") (Join-Path $destination "licenses/$name") $extraTerms[$name]
}
if($Zip){
    # Verify the finished download independently of what exists in the staging tree.
    [IO.Compression.ZipFile]::CreateFromDirectory($destination,$Zip,[IO.Compression.CompressionLevel]::Fastest,$false)
    $archive=[IO.Compression.ZipFile]::OpenRead($Zip)
    $pack=[IO.Compression.ZipFile]::OpenRead($packPath)
    function Get-EntryDigest($entry){
        $stream=$entry.Open()
        try { [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) }
        finally { $stream.Dispose() }
    }
    try {
        foreach($folder in $folders){
            if(!($archive.Entries.FullName -like "required/$folder/*")){throw "Missing release folder $folder"}
        }
        foreach($item in $pack.Entries){
            $copy=$archive.GetEntry("required/"+$item.FullName)
            if(!$copy -or $copy.Length -eq 0 -or (Get-EntryDigest $copy) -ne (Get-EntryDigest $item)){
                throw "Missing or changed release file $($item.FullName)"
            }
        }
        foreach($group in 'required','licenses'){
            $expectedFiles=if($group -eq 'required'){$engines}else{$extraTerms}
            foreach($name in $expectedFiles.Keys){
                $entry=$archive.GetEntry("$group/$name")
                if(!$entry -or (Get-EntryDigest $entry) -ne $expectedFiles[$name]){throw "Missing or changed $group/$name"}
            }
        }
        $included=@($archive.Entries | Where-Object {$_.FullName.StartsWith('required/') -and $_.Name})
        if($included.Count -ne ($assets.Count+$engines.Count)){throw 'Unexpected release files'}
    } finally { $archive.Dispose(); $pack.Dispose() }
}
Write-Output $destination
