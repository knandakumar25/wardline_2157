<#
.SYNOPSIS
One-shot Unity player export for Wardline 2157, run locally with the installed Unity Editor.
.DESCRIPTION
Run only after the owner names a target:  ./export.ps1 <linux|windows|android|macos|ios>
Inert by default: with no target (or "help") it prints usage and exits 0. It refuses
GitHub Actions and more than one target. It builds through AxiomForce.Editor.BuildScript.PerformBuild
using the Editor named by the UNITY_EDITOR environment variable (full path to Unity.exe), which
must have the build module for the chosen target installed. macOS output is unsigned and iOS output
is an Xcode project; both are finished on a Mac. Output goes to ../Builds/<target>/.
.PARAMETER Target
One of linux, windows, android, macos, ios.
#>
param([string]$Target = 'help')
$ErrorActionPreference = 'Stop'

switch ($Target) {
    { $_ -in 'help', '-h', '--help' } {
        Write-Output 'After owner authorization: ./export.ps1 <linux|windows|android|macos|ios>'
        exit 0
    }
    'linux'   { $buildTarget = 'Linux64';       $output = 'AxiomForce.x86_64' }
    'windows' { $buildTarget = 'Win64';         $output = 'AxiomForce.exe' }
    'android' { $buildTarget = 'Android';       $output = 'AxiomForce.aab' }
    'macos'   { $buildTarget = 'OSXUniversal';  $output = 'AxiomForce.app' }   # unsigned; signing happens on a Mac
    'ios'     { $buildTarget = 'iOS';           $output = 'xcode-project' }    # Xcode project handoff, not an IPA
    default   { Write-Error 'Select one supported target: linux, windows, android, macos, ios.'; exit 2 }
}
if ($env:GITHUB_ACTIONS -eq 'true') { Write-Error 'Use a local invocation.'; exit 2 }

$project = Join-Path (Split-Path $PSScriptRoot) 'AxiomForce'
if (-not (Test-Path (Join-Path $project 'ProjectSettings\ProjectVersion.txt'))) { Write-Error "Unity project not found at $project."; exit 2 }
if (-not $env:UNITY_EDITOR -or -not (Test-Path $env:UNITY_EDITOR)) { Write-Error 'Set UNITY_EDITOR to the full path of Unity.exe.'; exit 2 }

$destination = Join-Path (Split-Path $PSScriptRoot) "Builds\$Target\$output"
New-Item -ItemType Directory -Force (Split-Path $destination) | Out-Null
& $env:UNITY_EDITOR -quit -batchmode -nographics -projectPath $project -buildTarget $buildTarget `
    -executeMethod AxiomForce.Editor.BuildScript.PerformBuild -buildOutput $destination -logFile -
exit $LASTEXITCODE
