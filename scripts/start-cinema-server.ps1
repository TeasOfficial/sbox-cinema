# Starts the S&box Cinema test server in the background and records its PID and logs.
# Set CINEMA_ADMIN_STEAMIDS locally to grant additional administrators.
$ErrorActionPreference = 'Stop'

$Root = Split-Path -Parent $PSScriptRoot
$ServerExe = Join-Path $Root 'sbox dedicated server\sbox-server.exe'
$Project = Join-Path $Root 'cinema\cinema.sbproj'
$PidFile = Join-Path $Root 'test-server.pid'
$OutLog = Join-Path $Root 'test-server-console.log'
$ErrLog = Join-Path $Root 'test-server-error.log'

$AdminSteamIds = $env:CINEMA_ADMIN_STEAMIDS
if ($AdminSteamIds -and $AdminSteamIds -notmatch '^\d{17}(,\d{17})*$') {
    throw 'CINEMA_ADMIN_STEAMIDS must contain comma-separated SteamID64s.'
}

if (Test-Path $PidFile) {
    $oldPid = (Get-Content $PidFile -ErrorAction SilentlyContinue | Select-Object -First 1).Trim()
    if ($oldPid -match '^\d+$' -and (Get-Process -Id ([int]$oldPid) -ErrorAction SilentlyContinue)) {
        Write-Host "Cinema test server is already running (PID $oldPid). Run stop-cinema-server.bat first to restart it."
        exit 0
    }
}

if (-not (Test-Path $ServerExe)) { throw "sbox-server.exe not found at: $ServerExe" }
if (-not (Test-Path $Project)) { throw "Project not found at: $Project" }

# Free the local game/join ports if the editor-host play-test session is running.
& (Join-Path $PSScriptRoot 'stop-cinema-host.ps1') | Out-Null

# +net_allow_local 1 opens a loopback-only testing socket so a client on this PC can use: connect local
# +cinema_demo_playlist 1 queues three built-in direct-video clips so there is something to watch immediately.
# Remove +cinema_demo_playlist 1 (or set it to 0) if you want an empty theater at boot.
$argLine = '+game "' + $Project + '" +hostname "Cinema Test Server" +net_allow_local 1 +cinema_demo_playlist 1 +cinema_skip_ratio 0.66'
if ($AdminSteamIds) { $argLine += ' +cinema_admin_steamids ' + $AdminSteamIds }

$proc = Start-Process -FilePath $ServerExe `
    -ArgumentList $argLine `
    -WorkingDirectory (Split-Path -Parent $ServerExe) `
    -RedirectStandardOutput $OutLog `
    -RedirectStandardError $ErrLog `
    -WindowStyle Hidden `
    -PassThru

Set-Content -Path $PidFile -Value $proc.Id -Encoding ascii
Write-Host "Started Cinema test server (PID $($proc.Id))."
Write-Host "Console log: $OutLog"
Write-Host "Waiting for the first startup lines..."

for ($i = 0; $i -lt 20; $i++) {
    Start-Sleep -Seconds 1
    if ($proc.HasExited) {
        Write-Host "Server exited early with code $($proc.ExitCode). Last log lines:"
        if (Test-Path $OutLog) { Get-Content $OutLog -Tail 25 }
        exit 1
    }
    if ((Test-Path $OutLog) -and (Select-String -Path $OutLog -Pattern 'Server started!|Compile of .* Failed|Failed to load startup scene' -Quiet)) {
        break
    }
}

if (Test-Path $OutLog) { Get-Content $OutLog -Tail 14 }

Write-Host ''
Write-Host 'Headless dedicated test server is running.'
Write-Host 'Note: on s&box 26.12.15b retail clients cannot join an UNPUBLISHED local.* package via sbox-server.exe.'
Write-Host '      This mode is for server-side logic/log checks and for a published build. For local multiplayer play-testing, use start-cinema-host.bat instead.'
