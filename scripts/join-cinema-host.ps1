# Launches another sbox.exe as a local client joining the editor host on 127.0.0.1:55333 (-joinlocal).
# Usage: join-cinema-host.bat [instanceId]   (default instanceId = 2; use 3, 4... for extra local players)
param([int]$InstanceId = 2)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'sbox-common.ps1')

$Engine = Get-SboxEngine
$ClientExe = Join-Path $Engine 'sbox.exe'
if (-not (Test-Path $ClientExe)) { throw "sbox.exe not found at $ClientExe" }

$listener = Get-NetTCPConnection -State Listen -LocalPort 55333 -ErrorAction SilentlyContinue | Select-Object -First 1
if ($null -eq $listener) {
    Write-Host 'No local Cinema host is listening on 127.0.0.1:55333.'
    Write-Host 'Start the host first with start-cinema-host.bat, wait for Play mode, then run this script again.'
    exit 1
}

if ($InstanceId -lt 1 -or $InstanceId -gt 32) {
    Write-Host 'InstanceId must be between 1 and 32.'
    exit 1
}

# -joinlocal connects to whichever process owns 127.0.0.1:55333 (the Cinema editor host started above).
$proc = Start-Process -FilePath $ClientExe -ArgumentList "-joinlocal +instanceid $InstanceId -sw -720" -WorkingDirectory $Engine -PassThru

# Remember the clients this script launched so stop-cinema-host.ps1 can close them too.
$clientsFile = Join-Path (Split-Path -Parent $PSScriptRoot) 'host-clients.pid'
Add-Content -Path $clientsFile -Value $proc.Id -Encoding ascii

Write-Host "Launched local client instance $InstanceId (PID $($proc.Id)). It will join as a temporary guest player (not your admin account)."
Write-Host 'Use another instance id (for example: join-cinema-host.bat 3) to add more local players.'
