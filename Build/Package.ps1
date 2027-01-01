param([string]$Game)
. "$PSScriptRoot/Environment.ps1"
. "$PSScriptRoot/Inputs.ps1"

dotnet restore "$root/Source/NeuroWardrobe/NeuroWardrobe.csproj" --locked-mode
if($LASTEXITCODE){throw 'NeuroWardrobe restore failed'}
dotnet build "$root/Source/NeuroWardrobe/NeuroWardrobe.csproj" -c Release --no-restore
if($LASTEXITCODE){throw 'NeuroWardrobe build failed'}
$meta="$root/Packaging"
$manifest=Get-Content "$meta/manifest.json" -Raw | ConvertFrom-Json
$name="Koryaga_x_Mrogurchik515-$($manifest.name)-$($manifest.version_number)"
$dst="$root/Release"
New-Item $dst -ItemType Directory -Force | Out-Null
$file="$dst/$name.zip"
$items=[ordered]@{
    'manifest.json'="$meta/manifest.json"
    'README.md'="$meta/README.md"
    'BepInEx/plugins/NeuroWardrobe/Vedal987.mesh'="$root/Art/Plush/Vedal987.mesh"
    'BepInEx/plugins/NeuroWardrobe/Terry.png'="$root/Art/Plush/Terry.png"
    'BepInEx/plugins/NeuroWardrobe/Toy.png'="$root/Art/Plush/Toy.png"
    'BepInEx/plugins/NeuroWardrobe/NeuroWardrobe.dll'="$root/Source/NeuroWardrobe/bin/Release/netstandard2.1/NeuroWardrobe.dll"
}
$items+=$duoFiles
foreach($path in $items.Values){if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "Missing $path"}}
$temp="$cache/$([guid]::NewGuid()).zip"
$archive=[IO.Compression.ZipFile]::Open($temp,'Create')
try{
    foreach($entry in $items.GetEnumerator()){
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$entry.Value,$entry.Key)
    }
}finally{$archive.Dispose()}
$archive=[IO.Compression.ZipFile]::OpenRead($temp)
try{
    if($archive.Entries.Count -ne $items.Count){throw 'Unexpected file'}
    foreach($entry in $archive.Entries){
        $stream=$entry.Open()
        try{$hash=(Get-FileHash -InputStream $stream).Hash}finally{$stream.Dispose()}
        if($hash -ne (Get-FileHash -LiteralPath $items[$entry.FullName]).Hash){throw 'Mismatch'}
        Write-Host "Verified $($entry.FullName)"
    }
}finally{$archive.Dispose()}
Copy-Item -LiteralPath $temp -Destination $file -Force
Get-FileHash -LiteralPath $file | Format-List
