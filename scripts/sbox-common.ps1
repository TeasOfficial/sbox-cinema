# Shared helpers for the local S&box scripts. ASCII only so Windows PowerShell 5.1 parses it cleanly.

function Get-SboxEngine {
    $candidates = @()
    if ($env:FACEPUNCH_ENGINE) { $candidates += $env:FACEPUNCH_ENGINE }
    $userEngine = [Environment]::GetEnvironmentVariable('FACEPUNCH_ENGINE', 'User')
    if ($userEngine) { $candidates += $userEngine }
    $candidates += @(
        'E:\SteamLibrary\steamapps\common\sbox',
        'D:\SteamLibrary\steamapps\common\sbox',
        'C:\Program Files (x86)\Steam\steamapps\common\sbox'
    )

    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path (Join-Path $candidate 'sbox.exe'))) {
            return $candidate.TrimEnd('\')
        }
    }

    throw 's&box installation not found. Install s&box from Steam, or set FACEPUNCH_ENGINE to the sbox folder.'
}

function Get-SboxCliPath([string]$Engine) {
    $cli = Join-Path $Engine 'bin\managed\sbox-cli.exe'
    if (Test-Path $cli) { return $cli }
    $cliNoExt = Join-Path $Engine 'bin\managed\sbox-cli'
    if (Test-Path $cliNoExt) { return $cliNoExt }
    throw "sbox-cli was not found under $Engine\bin\managed"
}

function Get-CinemaEditorStatus([string]$Cli, [string]$ProjectDir) {
    $oldPreference = $ErrorActionPreference
    Push-Location $ProjectDir
    try {
        # Windows PowerShell 5.1 turns native stderr into a terminating error when ErrorActionPreference is Stop.
        $ErrorActionPreference = 'SilentlyContinue'
        $out = & $Cli --call editor_status 2>$null | Out-String
        $code = $LASTEXITCODE
    } finally {
        Pop-Location
        $ErrorActionPreference = $oldPreference
    }

    if ($code -ne 0 -or [string]::IsNullOrWhiteSpace($out)) { return $null }
    try { return ($out | ConvertFrom-Json) } catch { return $null }
}
