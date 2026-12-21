<#
.SYNOPSIS
    Runs the unit test suites for Wardline 2157: NUnit (the EOS island only) and GdUnit4 (Godot 4, GDScript rules and scene tests).
    Run the full set only when the owner asks; for a change, run the affected tests (see docs/agents/tech.md).

.PARAMETER Suite
    Which test suite to execute: 'all', 'nunit', or 'gdunit'. Default is 'all'.
#>
param(
    [ValidateSet("all", "nunit", "gdunit")]
    [string]$Suite = "all"
)

$ErrorActionPreference = "Stop"
$ProjectRoot = $PSScriptRoot

Write-Host "======================================================" -ForegroundColor Cyan
Write-Host "   Wardline 2157 Test Runner Suite                  " -ForegroundColor Cyan
Write-Host "======================================================" -ForegroundColor Cyan

$Results = @{}

# 1. NUnit: only the Epic Online Services island has NUnit tests (tests/AxiomForce.EosTests).
if ($Suite -eq "all" -or $Suite -eq "nunit") {
    Write-Host "`n[1/2] Running NUnit tests for the EOS island..." -ForegroundColor Yellow
    # The test project targets .NET 10; allow a newer installed runtime.
    $env:DOTNET_ROLL_FORWARD = "Major"
    & dotnet test (Join-Path $ProjectRoot "tests\AxiomForce.EosTests\AxiomForce.EosTests.csproj") --verbosity normal
    $Results["NUnit"] = if ($LASTEXITCODE -eq 0) { "PASSED" } else { "FAILED" }
}

# 2. GdUnit4 Unit Tests
if ($Suite -eq "all" -or $Suite -eq "gdunit") {
    $CandidateGodotPaths = @(
        "C:\Users\karthiknk21\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe",
        "C:\Users\karthiknk21\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64.exe"
    )
    $GodotExe = $CandidateGodotPaths | Where-Object { Test-Path $_ } | Select-Object -First 1

    if ($GodotExe -and (Test-Path $GodotExe)) {
        # Invoke the console directly so the child engine's diagnostics and exit status reach this runner.
        & $GodotExe --headless --path $ProjectRoot -s addons/gdUnit4/bin/GdUnitCmdTool.gd --add res://tests/ --ignoreHeadlessMode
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
