# Personal offline builds only. No directory scans or installer executables.
$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot '..\required files'
$pack=Join-Path $PSScriptRoot 'offline-engines.zip'
$tmp=$pack+'.'+[guid]::NewGuid().ToString('N')+'.part'
function Read-PinnedCatalog($path,$hash){
    if((Get-FileHash -LiteralPath $path).Hash -ne $hash){throw "Unreviewed catalog $path"}
    Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -AsHashtable
}
function Add-EngineAsset($name,$hash){
    if($name -match 'Paid|nr-host|latewarp|\.\.|:|^[/\\]'){throw "Unexpected asset $name"}
    $path=Join-Path $root $name
    if((Get-FileHash -LiteralPath $path).Hash -ne $hash){throw "Unexpected asset $name"}
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$path,$name,[IO.Compression.CompressionLevel]::Fastest)
}
$archive=[IO.Compression.ZipFile]::Open($tmp,'Create')
try {
    $catalogs=@{
        components='786304388DD8DE526CEB9EC81AD9DB92802B12E43D4F13C64FD430725887A7EA'
        options='64A4F2E4F5ADD5C989C8137A828942D3A415B7D512962F9C62A8DCCDD71BB99B'
        launchpad='98B561BC4AAECB44397DD63415F6F13818B2CFEA6C69AD9924ACD8E77E479605'
    }
    foreach($key in $catalogs.Keys){
        $catalog=Read-PinnedCatalog "$PSScriptRoot\..\data\$key.json" $catalogs[$key]
        foreach($name in $catalog.Keys){
            if($name -match '^(NVIDIA |Components/(ReShade|Streamline)/|nvngx_dlssnr.dll$)'){continue}
            Add-EngineAsset $name $catalog[$name]
        }
    }
    $dfc='Deep Fried Chicken v7.0.1/'
    $manifest=$dfc+'payload/dfc-payload.json'
    $pin='BACF853E489549832968ACD42A9F30126025FE94BE1ED34D2B57158D4809CDC6'
    $payload=Read-PinnedCatalog (Join-Path $root $manifest) $pin
    foreach($name in $payload.files.Keys){Add-EngineAsset ($dfc+'payload/'+$name) $payload.files[$name]}
    Add-EngineAsset ($dfc+'LICENSE-Deep-Fried-Chicken.md') '99afc23a576beee9577f19e64f1fe9c4dc5cf8c7468a4d20c91bb4759190c6a8'
    Add-EngineAsset ($dfc+'README.txt') 'a798bb33aa338f7369245d4d57d296aa3e67ea2aee9592927c924b60654125c4'
    Add-EngineAsset $manifest $pin
    Add-EngineAsset 'Stuffed Turkey v0.0700.75/README.txt' 'd89df1989ffda4caf1cb8281d3572677216787b5923e22b03fad398bd7fe1c18'
    Add-EngineAsset 'MFG Unlocker/MFGUnlocker-v1.8.2.zip' 'B8CD74E4AED75478E0A93E81E66C26FCB3E4EE22EA4533E3D95DF4B2F16C1A35'
    Add-EngineAsset 'PresentMon/PresentMon-2.6.1-x64.exe' '809C339627136CB618B1C702A330045614D90BED42A9A4C74F0D817D8142845A'
} finally { $archive.Dispose() }
[IO.File]::Move($tmp,$pack,$true)
