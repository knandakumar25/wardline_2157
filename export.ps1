<#
.SYNOPSIS
    Exports Wardline 2157 with the installed Godot .NET editor. Opt-in: run it only when the owner has named the target.

.DESCRIPTION
    The script imports the project, runs the target's preset from export_presets.cfg into build/<target>/, then copies
    THIRD_PARTY_NOTICES.txt beside it. It never runs in GitHub Actions and does not sign with a developer identity or
    upload anything. Do not run it while an import or an edit batch is in progress.

    Windows, Linux and macOS can be exported from Windows. A macOS build for release still has to be signed and
    notarized on a Mac. iOS can only be exported on a Mac, with Xcode, and needs a bundle identifier and signing set
    in the preset first. Android is not handled here.

    Set GODOT_BIN to the Godot .NET console executable if it is not at the path below (it must be set on a Mac).

.PARAMETER Target
    The export target: windows, linux, macos or ios.
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("windows", "linux", "macos", "ios")]
    [string]$Target
)

$ErrorActionPreference = "Stop"
if ($env:GITHUB_ACTIONS -eq "true") { throw "Exports run only on the owner's computer, never in GitHub Actions." }
if ($Target -eq "ios" -and -not $IsMacOS) { throw "iOS can only be exported on a Mac." }

$GodotExe = if ($env:GODOT_BIN) { $env:GODOT_BIN } else { "C:\Users\karthiknk21\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" }
if (-not (Test-Path $GodotExe)) { throw "Godot .NET console executable not found at $GodotExe; set GODOT_BIN." }

# The preset name in export_presets.cfg and the file it writes.
$Preset, $File = switch ($Target) {
    "windows" { "Windows Desktop", "Wardline2157.exe" }
    "linux" { "Linux", "Wardline2157.x86_64" }
    "macos" { "macOS", "Wardline2157.zip" }
    "ios" { "iOS", "Wardline2157.ipa" }
}

$Root = $PSScriptRoot
$Output = Join-Path $Root "build" $Target
New-Item -ItemType Directory -Force $Output | Out-Null

& $GodotExe --headless --path $Root --import
& $GodotExe --headless --path $Root --export-release $Preset (Join-Path $Output $File)
if ($LASTEXITCODE -ne 0) { throw "Godot export failed." }
# The licence notices must travel with the game.
Copy-Item (Join-Path $Root "THIRD_PARTY_NOTICES.txt") $Output -Force
Write-Host "Exported to $(Join-Path $Output $File)"
