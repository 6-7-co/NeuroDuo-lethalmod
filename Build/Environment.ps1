#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$cache = Join-Path $root '.local'
$lock = Get-Content "$PSScriptRoot/Dependencies.lock.json" -Raw | ConvertFrom-Json -AsHashtable
if (!$Game) { $Game = $env:NEURO_GAME }
if (!$Game) {
    $Game = Get-PSDrive -PSProvider FileSystem | ForEach-Object {
        Join-Path $_.Root 'SteamLibrary/steamapps/common/Lethal Company'
        Join-Path $_.Root 'Program Files (x86)/Steam/steamapps/common/Lethal Company'
    } | Where-Object { Test-Path "$_/Lethal Company.exe" } | Select-Object -First 1
}
if (!$Game) { throw 'Set NEURO_GAME to the Steam game folder.' }
$Game = (Resolve-Path -LiteralPath $Game).Path
$managed = "$Game/Lethal Company_Data/Managed"
$manifest = Get-Content "$Game/../../appmanifest_1966720.acf" -Raw
if ($manifest -notmatch '"buildid"\s+"(\d+)"' -or $Matches[1] -ne $lock.build) { throw 'Review Steam build and update lock after retesting.' }
if ((Get-Item "$Game/UnityPlayer.dll").VersionInfo.ProductVersion.Split(' ')[0] -ne $lock.unity) { throw 'Unity mismatch' }
foreach ($name in $lock.managed.Keys) {
    if ((Get-FileHash "$managed/$name").Hash -ne $lock.managed[$name]) { throw "Changed game reference $name" }
}
New-Item $cache -ItemType Directory -Force | Out-Null
function Get-NeuroPackage([string]$Name) {
    $id, $hash = $lock.packages[$Name]
    $zip = "$cache/$Name.zip"
    if (!(Test-Path $zip)) { Invoke-WebRequest "https://thunderstore.io/package/download/$id/" -OutFile $zip }
    if ((Get-FileHash $zip).Hash -ne $hash) { throw "Wrong SHA256 for $id" }
    $folder = "$cache/packs/$Name"
    Expand-Archive $zip $folder -Force
    return $folder
}
Write-Host "Verified Steam $($lock.build), Unity $($lock.unity), $($lock.managed.Count) reference hashes."
