# Stage only Pilot and its metadata. No uploads, downloads or package installation.
[CmdletBinding()]
param([switch]$Preview)
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath (Join-Path $PSScriptRoot '..')).FullName
$stamp = Join-Path $PSScriptRoot 'source-publish.txt'
if (!(Test-Path -LiteralPath $stamp) -or (Get-Content -LiteralPath $stamp -Raw).Trim() -ne (Get-FileHash -LiteralPath (Join-Path $root 'DLSS5 Pilot.exe')).Hash) {
    throw 'Public staging requires a fresh source-only publish without -BundleRuntimes.'
}
$files = @(
    'DLSS5 Pilot.exe'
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
if ($Preview) {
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
Write-Output $destination
