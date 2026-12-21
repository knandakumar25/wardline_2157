<#
.SYNOPSIS
    Exports Wardline 2157 for Windows with the installed Godot editor. Opt-in: run it only when the owner has named the target.

.DESCRIPTION
    Windows is the only export target (the Linux, Android, macOS, iOS and web targets were dropped on 2026-12-18). The script
    builds the C# solution, imports the project, then runs the "Windows Desktop" preset from export_presets.cfg and writes
    build/windows/AxiomForce.exe. It never runs in GitHub Actions and does not sign or upload anything. Do not run it while an
    import or an edit batch is in progress.

.PARAMETER Target
    The export target. Only 'windows' is accepted.
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("windows")]
    [string]$Target
)

$ErrorActionPreference = "Stop"
if ($env:GITHUB_ACTIONS -eq "true") { throw "Exports run only on the owner's computer, never in GitHub Actions." }

$Candidates = @(
    "C:\Users\karthiknk21\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"
)
$GodotExe = $Candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $GodotExe) { throw "Godot console executable not found; edit the candidate list in export.ps1." }

$Root = $PSScriptRoot
New-Item -ItemType Directory -Force (Join-Path $Root "build\windows") | Out-Null

# Build the C# solution first so the exported game contains current scripts, then import and export.
& dotnet build (Join-Path $Root "AxiomForce.sln")
if ($LASTEXITCODE -ne 0) { throw "dotnet build failed." }
& $GodotExe --headless --path $Root --import
& $GodotExe --headless --path $Root --export-release "Windows Desktop" (Join-Path $Root "build\windows\AxiomForce.exe")
if ($LASTEXITCODE -ne 0) { throw "Godot export failed." }
# Epic's native library (downloaded SDK, git-ignored) must sit beside the game or the EOS adapter stays offline.
$EosDll = Join-Path $Root "scripts\eos\sdk\bin\EOSSDK-Win64-Shipping.dll"
if (Test-Path $EosDll) { Copy-Item $EosDll (Join-Path $Root "build\windows") -Force; Write-Host "Copied EOSSDK-Win64-Shipping.dll" }
else { Write-Warning "EOSSDK-Win64-Shipping.dll not found in scripts\eos\sdk\bin; the export will run without Epic Online Services." }
Write-Host "Exported to build\windows\AxiomForce.exe"
