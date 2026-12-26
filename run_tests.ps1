<#
.SYNOPSIS
    Runs the unit test suites for Wardline 2157: the C# tests (dotnet test) and the remaining GdUnit4 GDScript suites.
    Run the full set only when the owner asks; for a change, run the affected tests (see docs/agents/tech.md).

.PARAMETER Suite
    Which tests to run: 'all', 'csharp' or 'gdunit'. Default is 'all'.
#>
param(
    [ValidateSet("all", "csharp", "gdunit")]
    [string]$Suite = "all"
)

$ErrorActionPreference = "Stop"
$ProjectRoot = $PSScriptRoot

Write-Host "======================================================" -ForegroundColor Cyan
Write-Host "   Wardline 2157 Test Runner Suite                  " -ForegroundColor Cyan
Write-Host "======================================================" -ForegroundColor Cyan

$Results = @{}

# Only the .NET build of Godot can load the C# scripts, so both suites use it.
$GodotExe = "C:\Users\karthiknk21\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"
if ($env:GODOT_BIN) { $GodotExe = $env:GODOT_BIN }

# C# tests
if ($Suite -eq "all" -or $Suite -eq "csharp") {
    $env:GODOT_BIN = $GodotExe
    dotnet test "$ProjectRoot\Wardline 2157.csproj" --settings "$ProjectRoot\.runsettings"
    $Results["C#"] = if ($LASTEXITCODE -eq 0) { "PASSED" } else { "FAILED" }
}

# GdUnit4 GDScript suites (they test the C# scripts, so build first)
if ($Suite -eq "all" -or $Suite -eq "gdunit") {
    dotnet build "$ProjectRoot\Wardline 2157.sln" -nologo -v q
    if ($GodotExe -and (Test-Path $GodotExe)) {
        # Invoke the console directly so the child engine's diagnostics and exit status reach this runner.
        & $GodotExe --headless --language en --path $ProjectRoot -s addons/gdUnit4/bin/GdUnitCmdTool.gd --add res://tests/ --ignoreHeadlessMode
        if ($LASTEXITCODE -eq 0) {
            $Results["GdUnit4"] = "PASSED"
        } else {
            $Results["GdUnit4"] = "FAILED"
        }
    } else {
        Write-Warning "Godot binary not found at $GodotExe. Skipping GdUnit4 tests."
        $Results["GdUnit4"] = "SKIPPED"
    }
}

Write-Host "`n======================================================" -ForegroundColor Cyan
Write-Host "                 Test Suite Summary                   " -ForegroundColor Cyan
Write-Host "======================================================" -ForegroundColor Cyan
foreach ($key in $Results.Keys) {
    $status = $Results[$key]
    $color = if ($status -eq "PASSED") { "Green" } elseif ($status -eq "SKIPPED") { "Yellow" } else { "Red" }
    Write-Host ("{0,-15} : {1}" -f $key, $status) -ForegroundColor $color
}
Write-Host "======================================================`n" -ForegroundColor Cyan

# A readable summary must also fail automation when any required suite failed or was skipped.
if (@($Results.Values | Where-Object { $_ -ne "PASSED" }).Count -gt 0) { exit 1 }
exit 0
