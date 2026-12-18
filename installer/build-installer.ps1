# Builds the installer: exports the game with Godot, stages the install layout, compiles the Inno Setup script.
# Needs: Godot 4.7.2 .NET with its export templates, the .NET 8 SDK, Inno Setup 6, and the original
# "SCP - Containment Breach v1.3.11" folder in the repository root.
param([string]$Godot = "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine.GodotEngine.Mono_Microsoft.Winget.Source_8wekyb3d8bbwe\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe",
      [string]$Iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$build = Join-Path $root 'build'
Remove-Item -Recurse -Force (Join-Path $build 'game'), (Join-Path $build 'stage') -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force (Join-Path $build 'game') | Out-Null
Push-Location (Join-Path $root 'game')
dotnet build | Out-Null
& $Godot --headless --path . --export-release "Windows Desktop" (Join-Path $build 'game\SCPCBUnlimited.exe') | Out-Null
Pop-Location
$stage = Join-Path $build 'stage'
Copy-Item -Recurse (Join-Path $build 'game') $stage
robocopy (Join-Path $root 'game\assets') (Join-Path $stage 'assets') /E /XF *.import /NFL /NDL /NJH /NJS | Out-Null
robocopy (Join-Path $root 'SCP - Containment Breach v1.3.11') (Join-Path $stage 'SCP - Containment Breach v1.3.11') /E /XF *.exe *.dll /XD Saves updates "Map Creator" /NFL /NDL /NJH /NJS | Out-Null
& $Iscc (Join-Path $PSScriptRoot 'scpcb-unlimited.iss')
