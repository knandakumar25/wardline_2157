<#
.SYNOPSIS
Runs a development game server on this PC under Amazon GameLift Servers Anywhere.
.DESCRIPTION
Needs the stack in infra/online/template.yaml, the SDK library in third_party/gamelift and a signed-in AWS
CLI. Each game window also needs the access key, kept outside the project. Registers this PC with the fleet, fetches a short-lived token for each game without printing it,
and runs one game at a time until you press Ctrl+C. See infra/online/README.md.
#>
param(
    [string]$Godot = "$env:USERPROFILE\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe",
    [string]$Stack = "wardline-online-dev",
    [string]$Region = "us-east-1",
    [string]$Compute = "wardline-dev-pc"
)
$ErrorActionPreference = "Stop"

# Runs one AWS CLI command and returns its text.
function Invoke-Aws {
    $output = aws @args --region $Region --output text
    if ($LASTEXITCODE -ne 0) { throw "AWS command failed: $($args[0]) $($args[1])" }
    return $output
}

$outputs = "Stacks[0].Outputs[?OutputKey=='{0}'].OutputValue"
$fleet = Invoke-Aws cloudformation describe-stacks --stack-name $Stack --query ($outputs -f "FleetId")
$url = Invoke-Aws cloudformation describe-stacks --stack-name $Stack --query ($outputs -f "JoinUrl")

$registered = Invoke-Aws gamelift list-compute --fleet-id $fleet --query "ComputeList[?ComputeName=='$Compute'].GameLiftServiceSdkEndpoint"
if (-not $registered) {
    $registered = Invoke-Aws gamelift register-compute --fleet-id $fleet --compute-name $Compute `
        --ip-address 127.0.0.1 --location custom-wardline-dev --query "Compute.GameLiftServiceSdkEndpoint"
}

Write-Host "Join code service (set WARDLINE_ONLINE_URL to this in each game window): $url"
Write-Host 'Access key (run in each game window): $env:WARDLINE_ONLINE_KEY = Get-Content "$env:APPDATA\Wardline\online_key.txt"'
$project = Split-Path $PSScriptRoot
try {
    while ($true) {
        $env:GAMELIFT_SDK_WEBSOCKET_URL = $registered
        $env:GAMELIFT_SDK_HOST_ID = $Compute
        $env:GAMELIFT_SDK_FLEET_ID = $fleet
        $env:GAMELIFT_SDK_PROCESS_ID = "game-$([guid]::NewGuid().ToString('N'))"
        $env:GAMELIFT_SDK_AUTH_TOKEN = Invoke-Aws gamelift get-compute-auth-token --fleet-id $fleet --compute-name $Compute --query AuthToken
        $started = Get-Date
        & $Godot --headless --path $project res://scenes/prototype3d/mission1.tscn -- --server --gamelift
        # A server that stops at once is broken; do not start it over and over.
        if (((Get-Date) - $started).TotalSeconds -lt 20) { throw "The server stopped as soon as it started." }
    }
}
finally {
    Remove-Item Env:GAMELIFT_SDK_AUTH_TOKEN -ErrorAction SilentlyContinue
}
