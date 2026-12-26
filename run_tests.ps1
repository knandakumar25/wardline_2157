<#
.SYNOPSIS
    Runs the C# unit tests for Wardline 2157 (dotnet test).
    Run the full set only when the owner asks; for a change, run the affected tests (see docs/agents/tech.md).

.PARAMETER Suite
    'all' or 'csharp'; both run the C# tests, which are the only tests in the suite.
#>
param(
    [ValidateSet("all", "csharp")]
    [string]$Suite = "all"
)

$ErrorActionPreference = "Stop"
$ProjectRoot = $PSScriptRoot

Write-Host "======================================================" -ForegroundColor Cyan
Write-Host "   Wardline 2157 Test Runner Suite                  " -ForegroundColor Cyan
Write-Host "======================================================" -ForegroundColor Cyan

$Results = @{}

# Only the .NET build of Godot can load the C# scripts.
$GodotExe = "C:\Users\karthiknk21\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"
if ($env:GODOT_BIN) { $GodotExe = $env:GODOT_BIN }

# C# tests
$env:GODOT_BIN = $GodotExe
dotnet test "$ProjectRoot\Wardline 2157.csproj" --settings "$ProjectRoot\.runsettings"
$Results["C#"] = if ($LASTEXITCODE -eq 0) { "PASSED" } else { "FAILED" }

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
