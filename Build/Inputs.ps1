$modCache = $env:NEURO_CACHE ?? "$env:APPDATA/Thunderstore Mod Manager/DataFolder/LethalCompany/cache"
$env:MODEL_API = "$modCache/BunyaPineTree-ModelReplacementAPI/2.4.20/ModelReplacementAPI.dll"
$playerModel = "$modCache/plytha-Neuro_Player_Model/0.1.2"
$more = "$modCache/x753-More_Suits/1.5.4/BepInEx/plugins"
$duo = $env:NEURO_DUO_DIR ?? "$modCache/Koryaga-NeuroDuo/1.2.0"
if (!(Test-Path -LiteralPath $env:MODEL_API)) { throw 'Set NEURO_CACHE to your Thunderstore cache directory' }
$expected = @{
    'icon.png' = 'D93C114A0E86809FED6DD4AC04FACA8CBA70894EF03B71F7AB45DDDB141DEE38'
    'BepInEx/plugins/NeuroDuo.dll' = 'F272579D285544E87568E9CB4EAC918E744BD3FF4B726EF8DCB7AE4B2407CB63'
    'BepInEx/plugins/moresuits/Neuro Fz3D.png' = 'ADAE490B16F8BC5C79EFBBC9B4C435F7EF5CE5BD64406889058E1A717CEE563B'
    'BepInEx/plugins/moresuits/Evil Neuro Fz3D.png' = 'E954555EBC9EC623BF842BED7292DD8F9B7721704D51EE35F0348BD87D03E5BE'
}
$duoFiles = [ordered]@{}
foreach ($part in $expected.Keys) {
    $source = "$duo/$part"
    if ((Get-FileHash -LiteralPath $source).Hash -ne $expected[$part]) { throw "Unexpected NeuroDuo 1.2.0 file $part" }
    $duoFiles[$part] = $source
}
$env:NEURO_GAME = $Game
if (!(Test-Path "$cache/packs/lib/plugins/LethalLib/LethalLib.dll")) { $null = Get-NeuroPackage lib }
if (!(Test-Path "$cache/packs/bep/BepInExPack/BepInEx/core/BepInEx.dll")) { $null = Get-NeuroPackage bep }
