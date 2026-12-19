# Publishes a GitHub release for the installer built by build-installer.ps1.
#   .\installer\publish-release.ps1 -Version 0.9 -NotesFile notes.md
# Creates tag v<Version> on main (or reuses an existing release with that tag) and uploads
# build\installer\SCPCB-Unlimited-Setup-<Version>.exe; with -Replace, an existing asset of that name is replaced.
# The GitHub token comes from git's credential manager (the login git pushes with); it is never printed.
param([Parameter(Mandatory)][string]$Version,
      [Parameter(Mandatory)][string]$NotesFile,
      [switch]$Replace)
$ErrorActionPreference = 'Stop'
$repo = 'chanman0619/scpcb-unlimited'
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $root "build\installer\SCPCB-Unlimited-Setup-$Version.exe"
if (-not (Test-Path $exe)) { throw "no installer at ${exe}: run build-installer.ps1 first" }
$body = [System.IO.File]::ReadAllText((Resolve-Path $NotesFile).Path)   # plain text: Get-Content -Raw adds properties that ConvertTo-Json sends too
$cred = "protocol=https`nhost=github.com`n`n" | git credential fill
$token = ($cred | Where-Object { $_ -like 'password=*' }) -replace '^password=', ''
if (-not $token) { throw 'no GitHub credential from git credential fill' }
$h = @{ Authorization = "token $token"; 'User-Agent' = 'scpcb-release'; Accept = 'application/vnd.github+json' }

$rel = $null
try { $rel = Invoke-RestMethod -Uri "https://api.github.com/repos/$repo/releases/tags/v$Version" -Headers $h } catch {}
if ($rel) {
    $req = @{ body = $body } | ConvertTo-Json
    $rel = Invoke-RestMethod -Method Patch -Uri "https://api.github.com/repos/$repo/releases/$($rel.id)" -Headers $h -Body $req -ContentType 'application/json'
    "updated release notes: $($rel.html_url)"
} else {
    $req = @{ tag_name = "v$Version"; target_commitish = 'main'; name = "SCP - Containment Breach Unlimited v$Version"; body = $body; draft = $false; prerelease = $false } | ConvertTo-Json
    $rel = Invoke-RestMethod -Method Post -Uri "https://api.github.com/repos/$repo/releases" -Headers $h -Body $req -ContentType 'application/json'
    "created release: $($rel.html_url)"
}
$name = Split-Path $exe -Leaf
$old = $rel.assets | Where-Object { $_.name -eq $name }
if ($old) {
    if (-not $Replace) { "asset $name already uploaded (pass -Replace to upload the new build)"; return }
    Invoke-RestMethod -Method Delete -Uri "https://api.github.com/repos/$repo/releases/assets/$($old.id)" -Headers $h | Out-Null
    "removed old $name"
}
$up = ($rel.upload_url -replace '\{.*\}$', '') + "?name=$name"
$a = Invoke-RestMethod -Method Post -Uri $up -Headers $h -InFile $exe -ContentType 'application/octet-stream' -TimeoutSec 7200
"uploaded: $($a.name) $([int]($a.size/1MB)) MB, state $($a.state)"
