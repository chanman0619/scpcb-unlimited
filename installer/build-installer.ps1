# Builds the installer: exports the game with Godot, stages the install layout, compiles the Inno Setup script.
# Needs: Godot 4.7.2 .NET with its export templates, the .NET 8 SDK, Inno Setup 6, and the original
# "SCP - Containment Breach v1.3.11" folder in the repository root.
param([string]$Godot = "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe",
      [string]$Iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$build = Join-Path $root 'build'
# the in-game updater compares project.godot's version with the release tag: all three must agree
$v = @{
    iss = [regex]::Match((Get-Content -Raw (Join-Path $PSScriptRoot 'scpcb-unlimited.iss')), '#define AppVersion "([^"]+)"').Groups[1].Value
    godot = [regex]::Match((Get-Content -Raw (Join-Path $root 'game\project.godot')), 'config/version="([^"]+)"').Groups[1].Value
    preset = [regex]::Match((Get-Content -Raw (Join-Path $root 'game\export_presets.cfg')), 'application/product_version="([^"]+?)(\.0)*"').Groups[1].Value
}
if ($v.iss -eq '' -or $v.iss -ne $v.godot -or $v.iss -ne $v.preset) { throw "version mismatch: installer '$($v.iss)', project.godot '$($v.godot)', export preset '$($v.preset)'" }
Remove-Item -Recurse -Force (Join-Path $build 'game'), (Join-Path $build 'stage') -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force (Join-Path $build 'game') | Out-Null
Push-Location (Join-Path $root 'game')
dotnet build | Out-Null
# the annex's models ready made (src/Annex/ModelStore.cs): fresh from this very code, or the release builds them all at every load
Remove-Item (Join-Path $root 'game\assets\annexmodels.bin') -ErrorAction SilentlyContinue
& $Godot --headless --path . --quit-after 30 -- --no-spikelog --allannex --seed=qwerty --bake-models | Out-Null
if (-not (Test-Path (Join-Path $root 'game\assets\annexmodels.bin'))) { throw 'the models were not baked (assets/annexmodels.bin)' }
# which surfaces to lift off each other (World/Unfight.cs): without it a load works it out itself, seconds slower. Several maps, for every kind of room
Remove-Item (Join-Path $root 'game\assets\annex\unfight.bin') -ErrorAction SilentlyContinue
foreach ($seed in 'qwerty', 'ggggg', 'sWa3ueneDes3', 'abc123') { & $Godot --headless --path . -- --no-spikelog --seed=$seed --bake-unfight | Out-Null }
if (-not (Test-Path (Join-Path $root 'game\assets\annex\unfight.bin'))) { throw 'the lifted surfaces were not baked (assets/annex/unfight.bin)' }
& $Godot --headless --path . --export-release "Windows Desktop" (Join-Path $build 'game\SCPCBUnlimited.exe') | Out-Null
Pop-Location
$stage = Join-Path $build 'stage'
Copy-Item -Recurse (Join-Path $build 'game') $stage
robocopy (Join-Path $root 'game\assets') (Join-Path $stage 'assets') /E /XF *.import /NFL /NDL /NJH /NJS | Out-Null
robocopy (Join-Path $root 'SCP - Containment Breach v1.3.11') (Join-Path $stage 'SCP - Containment Breach v1.3.11') /E /XF *.exe *.dll /XD Saves updates "Map Creator" /NFL /NDL /NJH /NJS | Out-Null
& $Iscc (Join-Path $PSScriptRoot 'scpcb-unlimited.iss')
