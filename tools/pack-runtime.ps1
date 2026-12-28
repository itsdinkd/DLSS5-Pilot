# Private builds only. Never wildcard the local library.
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\required files'
$cache = Join-Path $PSScriptRoot 'vendor-check'
$catalog = Get-Content "$PSScriptRoot\..\data\components.json" -Raw | ConvertFrom-Json
$outFile = Join-Path $PSScriptRoot 'runtime-pack.zip'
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
        if ($name -match '^NVIDIA 310\.9\.16/|^Components/ReShade/|^Components/Streamline/(?!nvngx_dlss|sl\.latewarp)' -or $name -eq 'Components/Streamline/nvngx_dlss.license.txt') {
            Add-PilotEntry (Join-Path $root $name) $name $entry.Value
        }
    }
    Add-PilotEntry "$root\nvngx_dlssnr.dll" 'Runtimes/Pilot/RTX20-40/nvngx_dlssnr.dll' 'CDFA6C1EC784867182164C7836F324F087B5C9F374D0C9FE46F54999FEABF3ED'
    Add-PilotEntry "$root\Runtimes\Pilot\RTX50\nvngx_dlssnr.dll" 'Runtimes/Pilot/RTX50/nvngx_dlssnr.dll' '2BC19BC09A7B89DD44F73E2AC0108FCC586E2154BDD0830F242F4F040E28789F'
    foreach ($notice in $notices.Keys) {
        Add-PilotEntry "$cache\$notice" "Runtimes/Pilot/notices/$notice" $notices[$notice]
    }
} finally { $zip.Dispose() }
[IO.File]::Move($archive,$outFile,$true)
