# Stops Play mode and closes the editor process for this project (only one launched for this project).
$ErrorActionPreference = 'SilentlyContinue'
. (Join-Path $PSScriptRoot 'sbox-common.ps1')

$Root = Split-Path -Parent $PSScriptRoot
$ProjectDir = Join-Path $Root 'cinema'
$EditorPidFile = Join-Path $Root 'host-editor.pid'

$Engine = Get-SboxEngine
$Cli = Get-SboxCliPath $Engine

$status = Get-CinemaEditorStatus $Cli $ProjectDir
if ($null -ne $status -and $status.IsPlaying) {
    Push-Location $ProjectDir
    try { & $Cli --call play_stop '{}' 2>$null | Out-Null } finally { Pop-Location }
    Write-Host 'Stopped Play mode.'
}

$closed = 0
$processes = Get-CimInstance Win32_Process -Filter "Name='sbox-dev.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.ToLowerInvariant().Contains($ProjectDir.ToLowerInvariant()) }
foreach ($p in $processes) {
    & taskkill.exe /PID $p.ProcessId /T /F 2>$null | Out-Null
    $closed++
}

if ($closed -gt 0) {
    Write-Host "Closed the Cinema editor host process ($closed editor)."
} else {
    Write-Host 'No running Cinema editor host was found.'
}

# Close local client instances that were launched by join-cinema-host.bat.
$clientsFile = Join-Path $Root 'host-clients.pid'
$closedClients = 0
if (Test-Path $clientsFile) {
    foreach ($line in (Get-Content $clientsFile)) {
        $clientPid = $line.Trim()
        if ($clientPid -notmatch '^\d+$') { continue }
        $client = Get-CimInstance Win32_Process -Filter "ProcessId=$clientPid" -ErrorAction SilentlyContinue
        if ($null -ne $client -and $client.Name -ieq 'sbox.exe' -and $client.CommandLine -and $client.CommandLine.Contains('-joinlocal')) {
            & taskkill.exe /PID $clientPid /T /F 2>$null | Out-Null
            $closedClients++
        }
    }
}

if ($closedClients -gt 0) { Write-Host "Closed $closedClients local guest client(s)." }

Remove-Item $EditorPidFile -Force -ErrorAction SilentlyContinue
Remove-Item $clientsFile -Force -ErrorAction SilentlyContinue
