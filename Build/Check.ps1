#requires -Version 7.2
param([string]$Game, [switch]$Hem)
. "$PSScriptRoot/Environment.ps1"
if(Get-Process 'Lethal Company' -ErrorAction SilentlyContinue){throw 'Close the game before testing'}
$dir="$cache/E0"
if(!(Test-Path $dir)){ & "$PSScriptRoot/Profile.ps1" -Game $Game }
if((Get-Content "$dir/.neuro-profile") -ne $lock.build){throw 'Unexpected test profile'}
. "$PSScriptRoot/Package.ps1" -Game $Game
dotnet build "$root/Tests/Suit/SuitChecks.csproj" -c Release -p:RestoreLockedMode=true
if($LASTEXITCODE){throw 'Tests failed to build'}
$plugins="$dir/BepInEx/plugins"
New-Item "$plugins/x753-More_Suits","$plugins/plytha/moresuits" -ItemType Directory -Force | Out-Null
Copy-Item "$more/MoreSuits.dll","$more/moresuits" "$plugins/x753-More_Suits" -Recurse -Force
Copy-Item "$env:MODEL_API","$playerModel/Nwero.dll" $plugins -Force
Copy-Item "$playerModel/BepInEx/plugins/moresuits/*" "$plugins/plytha/moresuits" -Force
Copy-Item "$root/Tests/Suit/bin/Release/netstandard2.1/SuitChecks.dll" $plugins -Force
[IO.Compression.ZipFile]::ExtractToDirectory($file,$dir,$true)
Set-Content "$dir/.neuro-loopback" 'test'
if($Hem){
    # Geometry test exits during startup, before network or save selection.
    $log="$dir/fit-$([guid]::NewGuid()).log"
    $p=Start-Process -FilePath "$dir/Lethal Company.exe" -WorkingDirectory $dir -WindowStyle Hidden -ArgumentList "-batchmode -nographics -noaudio -logFile ""$log"" -crew-hem-check" -PassThru
    if(!$p.WaitForExit(120000)){throw 'Cloth test timeout'}
    $report=Get-Content $log | Where-Object {$_ -match '^(PROBE |HEM_CHECK )'}
    $report
    if($p.ExitCode -ne 0 -or !($report -match '^HEM_CHECK PASS ') -or ($report -match 'HEM_CHECK FAIL')){throw "Failed hem test. See $log"}
    return
}
$run="$cache/runs/pair-$(Get-Date -Format yyyyMMdd-HHmmss)"
New-Item $run -ItemType Directory | Out-Null
Write-Host $run
function Start-NeuroCheck([string]$Role) {
    Start-Process -FilePath "$dir/Lethal Company.exe" -WorkingDirectory $dir -WindowStyle Hidden -ArgumentList "-batchmode -logFile ""$run/$Role.log"" -screen-fullscreen 0 -screen-width 640 -screen-height 360 -noaudio -neuro-test -neuro-$Role" -PassThru
}
$server=Start-NeuroCheck 'host'
for($i=0;$i -lt 78;$i++){
    Start-Sleep -Milliseconds 500
    if($server.HasExited -or ((Test-Path "$run/host.log") -and (Select-String -Path "$run/host.log" -Pattern 'NEURO_TEST HOST (FAIL|PASS loopback)' -Quiet))){break}
}
if(!(Select-String -Path "$run/host.log" -Pattern 'NEURO_TEST HOST FAIL' -Quiet)){
    $client=Start-NeuroCheck 'client'
}
foreach($proc in @($server,$client)){
    if($null -eq $proc){continue}
    if(!$proc.WaitForExit(168000)){[void]$proc.CloseMainWindow();throw 'Loopback timeout'}
}

foreach($role in 'host','client'){
    $result=Get-Content "$run/$role.log" | Where-Object {$_ -match 'NEURO_TEST|Exception|Error.*BepInEx'}
    $result | Select-Object -Last 13
    if(!($result -match 'NEURO_TEST .* SUCCESS both suits') -or !($result -match 'NEURO_TEST .* SUCCESS plush dropped') -or
        ($result -match 'NEURO_TEST .* FAIL|NotServerException|NullReferenceException|MissingReferenceException|Error.*BepInEx')){throw "Failed $role"}
}
