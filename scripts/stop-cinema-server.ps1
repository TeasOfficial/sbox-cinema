# Stops the S&box Cinema test server started by start-cinema-server.bat / scripts\start-cinema-server.ps1.
$ErrorActionPreference = 'SilentlyContinue'

$Root = Split-Path -Parent $PSScriptRoot
$PidFile = Join-Path $Root 'test-server.pid'

if (-not (Test-Path $PidFile)) {
    Write-Host 'No test-server.pid found. The Cinema test server does not appear to be running.'
    exit 0
}

$pidText = (Get-Content $PidFile | Select-Object -First 1).Trim()
if ($pidText -notmatch '^\d+$') {
    Write-Host 'test-server.pid is invalid.'
    exit 0
}

$proc = Get-Process -Id ([int]$pidText) -ErrorAction SilentlyContinue
if ($proc) {
    & taskkill.exe /PID $pidText /T /F | Out-Null
    Write-Host "Stopped Cinema test server (PID $pidText)."
} else {
    Write-Host "PID $pidText is not running. The Cinema test server is already stopped."
}

Remove-Item $PidFile -Force -ErrorAction SilentlyContinue
