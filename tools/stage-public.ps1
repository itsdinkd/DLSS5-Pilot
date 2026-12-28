# Stage only Pilot and its metadata. No uploads, downloads or package installation.
[CmdletBinding()]
param([switch]$Preview)
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath (Join-Path $PSScriptRoot '..')).FullName
$stamp = Join-Path $PSScriptRoot 'public-publish.txt'
if (!(Test-Path -LiteralPath $stamp) -or (Get-Content -LiteralPath $stamp -Raw).Trim() -ne (Get-FileHash -LiteralPath (Join-Path $root 'DLSS5 Pilot.exe')).Hash) {
    throw 'Public staging requires a fresh -PublicRuntimes publish.'
}
$files = @(
    'DLSS5 Pilot.exe'
    'THIRD-PARTY-NOTICES.md'
    'data\components.json'
    'data\options.json'
    'data\strings.json'
    'data\launchpad.json'
    'data\compatibility.json'
)
$dirs = @(
    'data'
    'required files\Runtimes'
    'required files\Components'
    'required files\Packages'
    'required files\NVIDIA 310.9.16'
    'required files\ShortFuse DLSS5'
    'required files\Lecram DLSS5 NR'
    'required files\Lecram Paid DLSS5 NR v15'
    'required files\Lecram Paid DLSS5 NR v16'
)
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
if ($Preview) {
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
    $terms=[IO.Directory]::CreateDirectory((Join-Path $destination 'licenses'))
    foreach($name in $licenses){
        $entry=$pack.GetEntry($name)
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $terms.FullName $entry.Name),$false)
    }
} finally { $pack.Dispose() }
Write-Output $destination
