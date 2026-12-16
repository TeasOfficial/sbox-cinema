# Starts the local play-test host: opens the project in the s&box editor and enters Play mode.
# The editor host advertises a dev-host lobby, so local sbox.exe clients can join via -joinlocal
# (unlike the headless sbox-server.exe, which requires a published package for retail clients).
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'sbox-common.ps1')

$Root = Split-Path -Parent $PSScriptRoot
$ProjectDir = Join-Path $Root 'cinema'
$Project = Join-Path $ProjectDir 'cinema.sbproj'
$EditorPidFile = Join-Path $Root 'host-editor.pid'
$ServerPidFile = Join-Path $Root 'test-server.pid'

$Engine = Get-SboxEngine
$Cli = Get-SboxCliPath $Engine
$EditorExe = Join-Path $Engine 'sbox-dev.exe'
if (-not (Test-Path $EditorExe)) { throw "sbox-dev.exe not found at $EditorExe" }
if (-not (Test-Path $Project)) { throw "Project not found: $Project" }

# The dedicated test server and the editor host both want the local join port 55333 and the game ports.
# Only stop the dedicated server if it was started by our own script (PID file present).
if (Test-Path $ServerPidFile) {
    Write-Host 'Stopping the headless Cinema test server so the local editor host can use the ports...'
    & (Join-Path $PSScriptRoot 'stop-cinema-server.ps1')
}

$status = Get-CinemaEditorStatus $Cli $ProjectDir

if ($null -eq $status) {
    Write-Host "Opening $Project in the s&box editor..."
    $proc = Start-Process -FilePath $EditorExe -ArgumentList ('-project "' + $Project + '"') -WorkingDirectory $Engine -PassThru
    Set-Content -Path $EditorPidFile -Value $proc.Id -Encoding ascii

    $deadline = (Get-Date).AddSeconds(180)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Seconds 3
        $status = Get-CinemaEditorStatus $Cli $ProjectDir
        if ($null -ne $status -and -not $status.IsCompiling) { break }
        Write-Host 'Waiting for the editor to finish loading/compiling...'
    }

    if ($null -eq $status) {
        Write-Host 'The editor did not answer sbox-cli. Check the editor window for a blocking dialog.'
        exit 1
    }
}

if (-not $status.LastCompileSucceeded) {
    Write-Host 'The project has compile errors in the editor. Fix them and run this script again.'
    exit 1
}

if ($status.IsPlaying) {
    Write-Host 'The Cinema editor host is already in Play mode.'
} else {
    Write-Host 'Entering Play mode (first launch can take a moment while assets compile)...'
    Push-Location $ProjectDir
    try {
        $playOut = & $Cli --call play_start '{}' 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) {
            Write-Host $playOut
            exit 1
        }
    } finally {
        Pop-Location
    }
}

Start-Sleep -Seconds 2
$status = Get-CinemaEditorStatus $Cli $ProjectDir
if ($null -eq $status -or -not $status.IsPlaying) {
    Write-Host 'The editor did not enter Play mode. Check the editor console for errors.'
    exit 1
}

Write-Host ''
Write-Host 'Cinema local test host is running (editor Play mode, public lobby "S&box Cinema").'
Write-Host 'Join from this PC with:  join-cinema-host.bat            (client instance 2)'
Write-Host 'Or from the editor: click the network icon in the header and choose "Join via new instance".'
Write-Host 'Stop the host with:      stop-cinema-host.bat'
