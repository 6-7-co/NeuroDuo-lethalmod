#requires -Version 7.2
param([Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw 'Expected a semantic version' }
$root = Split-Path $PSScriptRoot -Parent
$base = "Koryaga_x_Mrogurchik515-NeuroWardrobe-$Version.zip"
$inputPath = "$root/Release/$base"
$output = "$root/Release/Public"
New-Item $output -ItemType Directory -Force | Out-Null
$stage = "$root/.local/public-$([guid]::NewGuid())"
$prefix = 'BepInEx/plugins/NeuroWardrobe'
New-Item "$stage/$prefix" -ItemType Directory -Force | Out-Null
$parts = @('NeuroWardrobe.dll')
$hasToy = [version]$Version -ge [version]'1.4.0'
if ($hasToy) { $parts += 'Vedal987.mesh','Terry.png','Toy.png' }
$source = [IO.Compression.ZipFile]::OpenRead($inputPath)
try {
    foreach ($part in $parts) {
        $entry = $source.GetEntry("$prefix/$part")
        if (!$entry) { throw "Missing $part" }
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,"$stage/$prefix/$part")
    }
    $reader = [IO.StreamReader]::new($source.GetEntry('manifest.json').Open())
    try { $meta = $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Dispose() }
} finally { $source.Dispose() }
if ($meta.version_number -ne $Version -or $meta.name -ne 'NeuroWardrobe') { throw 'Version mismatch' }
$meta.description = 'Neuro Wardrobe patch by Koryaga x Mrogurchik515. Requires a separate local installation of Koryaga NeuroDuo 1.2.0.'
$meta | ConvertTo-Json | Set-Content "$stage/manifest.json" -Encoding utf8NoBOM
Copy-Item "$root/Art/Plush/Toy.png" "$stage/icon.png"
$extra = if ($hasToy) { 'Версия также добавляет игрушку Vedal987 в лом. Нужна Evaisa LethalLib 1.2.0 со всеми зависимостями.' } else { '' }
@"
# Neuro Wardrobe $Version · Koryaga x Mrogurchik515

Дополнение для обеих форм Neuro Fz3D и Evil Neuro Fz3D. Корректирует положение юбки, пояса и кардигана во время движения. $extra

1. Установите исходный локальный пакет Koryaga NeuroDuo 1.2.0 отдельно. Его DLL, значок и текстуры не входят в это обновление. Нужны BepInExPack 5.4.2305, More Suits 1.5.4, ModelReplacementAPI 2.4.20 и Neuro_Player_Model 0.1.2.
2. Удалите старую версию дополнения или сборку CrewTrio. Если уже используете полную локальную сборку NeuroWardrobe этой версии, ставить это дополнение не нужно.
3. Импортируйте ZIP через Settings → Import local mod в Thunderstore Mod Manager. Установите одинаковые версии на всех компьютерах. Выбор формы на стойке на корабле.

Персонажи Neuro и Evil принадлежат Vedal. Исходная модель и текстуры Taprieiko, игровой порт plytha, базовый мод Koryaga.
"@ | Set-Content "$stage/README.md" -Encoding utf8NoBOM
$zip = "$stage.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip)
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $expected = @('README.md','manifest.json','icon.png') + @($parts | ForEach-Object { "$prefix/$_" })
    if (Compare-Object $expected $archive.Entries.FullName) { throw 'Unexpected public contents' }
    foreach ($entry in $archive.Entries) {
        $stream = $entry.Open()
        try { $hash = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
        if ($hash -ne (Get-FileHash "$stage/$($entry.FullName)").Hash) { throw 'Archive mismatch' }
        Write-Host "Verified $($entry.FullName)"
    }
} finally { $archive.Dispose() }
Copy-Item -LiteralPath $zip -Destination "$output/$base" -Force
Get-FileHash -LiteralPath "$output/$base"
