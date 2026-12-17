param([switch]$Live)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$files = 'CinemaPlaybackWatch', 'CinemaVolume', 'CinemaBilibiliSync', 'CinemaModels', 'CinemaBilibili', 'CinemaNetwork', 'CinemaTheater' | ForEach-Object { "$root/cinema/Code/$_.cs" }
Add-Type -Path ($files + "$root/tests/Playback.cs")
[Playback]::Run()
if ($Live) {
    $video = [CinemaBilibili]::Parse([uri]'https://www.bilibili.com/video/BV1xx411c7mD')
    [Http]::Fixture = (Invoke-WebRequest "https://api.bilibili.com/x/web-interface/view?$($video.Query)").Content
    $item = $video.LoadAsync().GetAwaiter().GetResult()
    if (!$item.Item1 -or $item.Item2 -le 0) { throw 'Missing live metadata' }
    Write-Host "OK: external Bilibili metadata ($($item.Item2)s); not an in-engine playback test."
}
