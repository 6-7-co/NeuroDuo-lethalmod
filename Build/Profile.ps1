param([string]$Game)
. "$PSScriptRoot/Environment.ps1"
$profilePath = "$cache/E0"
if (Test-Path $profilePath) { throw 'Profile exists. Preserve it and choose a fresh checkout for a new baseline.' }
New-Item $profilePath -ItemType Directory | Out-Null
# Only stock files. No user mods, Doorstop overrides or save files.
foreach ($item in 'Lethal Company.exe','UnityCrashHandler64.exe','UnityPlayer.dll','NVUnityPlugin.dll','nvngx_dlss.dll','MonoBleedingEdge','Lethal Company_Data') {
    Copy-Item -LiteralPath "$Game/$item" -Destination $profilePath -Recurse
}
$loader = Get-NeuroPackage bep
Copy-Item "$loader/BepInExPack/*" $profilePath -Recurse
$cfg = "$profilePath/BepInEx/config/BepInEx.cfg"
(Get-Content $cfg -Raw).Replace('HideManagerGameObject = false','HideManagerGameObject = true') -replace '(?s)(\[Logging.Console\][^\[]*?Enabled = )true','${1}false' | Set-Content $cfg -Encoding utf8NoBOM
foreach ($key in 'MonoDetour','MonoDetour_BepInEx_5','HookGenPatcher','lib') {
    $folder = Get-NeuroPackage $key
    foreach ($sub in 'core','patchers','plugins') {
        if (Test-Path "$folder/$sub") { Copy-Item "$folder/$sub" "$profilePath/BepInEx" -Recurse -Force }
    }
}
Set-Content "$profilePath/.neuro-profile" $lock.build
Write-Host "Prepared local-only profile $profilePath"
