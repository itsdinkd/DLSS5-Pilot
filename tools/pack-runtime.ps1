# Only pinned catalog files. Never wildcard the local library.
param([switch]$Public)
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\required'
$cache = Join-Path $PSScriptRoot 'vendor-check'
if ((Get-FileHash -LiteralPath "$PSScriptRoot\..\data\components.json").Hash -ne 'ED5A2A3D431B0A89E08D945D055E204A0E9CF703F16EE87A01A6EB45E57FC6C9') { throw 'Unreviewed component catalog.' }
$catalog = Get-Content "$PSScriptRoot\..\data\components.json" -Raw | ConvertFrom-Json
$outFile = Join-Path $PSScriptRoot $(if($Public){'public-runtime-pack.zip'}else{'runtime-pack.zip'})
$archive = "$outFile.$([guid]::NewGuid().ToString('N')).part"
$notices = @{
    'dlss-license.txt'='D4216E39EBEF5F9B50A6712EBB37BEEB5379862A67733A9999C651F21592AAF0'
    'reshade-license.md'='237DED5B8344F820113EFAB1E65E91E1F159D9202C5B4856606A0590D3FFDAB0'
    'streamline-license.txt'='7B6F23E7D6F3AD6292F9308D2B42CDC3D82AE4E9B2ABB55F230279D83BEDD43D'
    'streamline-3rd-party-licenses.md'='CB251639994465F31D2178C16ACEDF1FF4F9CEF1C370A09782ED36D4C86C1DCA'
}
$zip = [IO.Compression.ZipFile]::Open($archive,'Create')
function Add-PilotEntry($file,$name,$digest) {
    if ((Get-FileHash -LiteralPath $file).Hash -ne $digest) { throw "Unexpected runtime $name" }
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file,$name,[IO.Compression.CompressionLevel]::NoCompression)
}
try {
    foreach ($entry in $catalog.PSObject.Properties) {
        $name=$entry.Name
        if ($name -match '^NVIDIA/|^Components/ReShade/|^Components/Streamline/(?!nvngx_dlss|sl\.latewarp)' -or $name -eq 'Components/Streamline/nvngx_dlss.license.txt') {
            Add-PilotEntry (Join-Path $root $name) $name $entry.Value
        }
    }
    if (!$Public) { Add-PilotEntry "$root\nvngx_dlssnr.dll" 'Runtimes/Pilot/RTX20-40/nvngx_dlssnr.dll' 'CDFA6C1EC784867182164C7836F324F087B5C9F374D0C9FE46F54999FEABF3ED' }
    Add-PilotEntry "$root\Runtimes\Pilot\RTX50\nvngx_dlssnr.dll" 'Runtimes/Pilot/RTX50/nvngx_dlssnr.dll' '2BC19BC09A7B89DD44F73E2AC0108FCC586E2154BDD0830F242F4F040E28789F'
    foreach ($notice in $notices.Keys) {
        Add-PilotEntry "$cache\$notice" "Runtimes/Pilot/notices/$notice" $notices[$notice]
    }
    if ($Public) {
        $header='Components/Feeder/reshade-shaders/Shaders/ReShade.fxh'
        Add-PilotEntry (Join-Path $root $header) $header $catalog.$header
        # License files referenced by the production Streamline plug-ins.
        $terms=@{
            'NVIDIA Nsight Graphics SDK License (Apache 2.0).txt'='44595E5FF02A0F1F0FAE737E63ECB6FB70A3E9AFAC4E8878F9B083565013B893'
            'NVIDIA Nsight Perf SDK License (28Sept2022).pdf'='03145B655C109264409F6EC5C170CD3A3C093DE1C5E13F7B59B0935FEFD4725F'
        }
        $sl=[IO.Compression.ZipFile]::OpenRead("$cache\streamline.zip")
        try {
            foreach($name in $terms.Keys){
                $entry=$sl.GetEntry($name)
                $inputStream=$entry.Open()
                try {
                    if([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($inputStream)) -ne $terms[$name]){throw "Unexpected $name"}
                } finally { $inputStream.Dispose() }
                $inputStream=$entry.Open()
                $target=$zip.CreateEntry("Runtimes/Pilot/notices/$name").Open()
                try { $inputStream.CopyTo($target) } finally { $inputStream.Dispose(); $target.Dispose() }
            }
        } finally { $sl.Dispose() }
    }
} finally { $zip.Dispose() }
[IO.File]::Move($archive,$outFile,$true)
if($Public){
    # Keep the public binaries in the release folder. Only their verification data goes into Pilot.
    $source=[IO.Compression.ZipFile]::OpenRead($outFile)
    $pins=[ordered]@{}
    try {
        foreach($entry in $source.Entries){
            $stream=$entry.Open()
            try {$pins.Add($entry.FullName,@{Length=$entry.Length;Hash=(Get-FileHash -InputStream $stream).Hash})}
            finally {$stream.Dispose()}
        }
    } finally {$source.Dispose()}
    $pins | ConvertTo-Json | Set-Content -LiteralPath "$PSScriptRoot/public-runtimes.json" -Encoding utf8
}
