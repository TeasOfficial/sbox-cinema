# PowerShell 7. Compare two local Bilibili web screens using low-resolution luminance samples.
param(
    [Parameter(Mandatory)][int]$EditorPid,
    [Parameter(Mandatory)][int]$ClientPid,
    [ValidateRange(8,20)][int]$Seconds=12,
    [switch]$Align
)
$ErrorActionPreference='Stop'
. "$PSScriptRoot/sbox-common.ps1"
$cli=Get-SboxCliPath (Get-SboxEngine)
if ($EditorPid -eq $ClientPid) { throw "Select two different processes." }
$code=@'
var snap=CinemaClientState.Current;
if (!snap.IsPlaying || snap.Provider!="bilibili") return "Expected playing Bilibili film";
var panel=Game.ActiveScene.GetAllComponents<CinemaScreenPanel>().Single().Panel;
var web=panel.Children.OfType<Sandbox.UI.WebPanel>().Single();
var samples=new List<object>();
var start=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
while (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()-start < SECONDS*1000) {
    cancellationToken.ThrowIfCancellationRequested();
    var current=CinemaClientState.Current;
    if(current.CurrentId!=snap.CurrentId || current.SeekSerial!=snap.SeekSerial || !current.IsPlaying ||
        web.Style.Display==Sandbox.UI.DisplayMode.None || !web.Surface.Url.StartsWith("https://player.bilibili.com/"))
        return "Film changed, paused, sought, or native playback took over";
    var texture=web.Style.BackgroundImage;
    if(texture!=null && (texture.Width==800 || texture.Width==1600) && texture.Height*16==texture.Width*9) {
        int scale=texture.Width/800;
        long ms=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var pixels=texture.GetPixels();
        var blocks=new int[24];
        for(int i=0;i<24;i++){
            int total=0;
            for(int y=0;y<8;y++) for(int x=0;x<12;x++){
                var c=pixels[((82+i/6*80+y*10)*texture.Width+44+i%6*120+x*10)*scale];
                total+=c.r+2*c.g+c.b;
            }
            blocks[i]=total/(4*96);
        }
        samples.Add(new{ms,clock=CinemaClientState.GetPosition(),avg=blocks});
    }
    await Task.Delay(85,cancellationToken);
}
return new { snap.CurrentId, snap.SeekSerial, snap.BilibiliCid, samples };
'@
$body=@{code=$code.Replace('SECONDS',"$Seconds")}|ConvertTo-Json -Compress
# One independent request per engine instance. No screenshots, URLs or audio are stored.
$processes=foreach ($id in $EditorPid,$ClientPid) {
    $p=[System.Diagnostics.Process]::new()
    $p.StartInfo.FileName=$cli
    $p.StartInfo.WorkingDirectory=Join-Path $PSScriptRoot '../cinema'
    $p.StartInfo.UseShellExecute=$false
    $p.StartInfo.CreateNoWindow=$true
    $p.StartInfo.RedirectStandardOutput=$true
    foreach($arg in '--connect',"$id",'--call','run_csharp',$body) { $p.StartInfo.ArgumentList.Add($arg) }
    $null=$p.Start()
    @{process=$p;output=$p.StandardOutput.ReadToEndAsync()}
}
$results=foreach ($entry in $processes) {
    $entry.process.WaitForExit()
    $raw=$entry.output.GetAwaiter().GetResult()
    if ($entry.process.ExitCode -ne 0 -or !$raw.TrimStart().StartsWith('{')) {throw "No sample data. $raw"}
    $raw|ConvertFrom-Json
}
$a,$b=$results
if ($a.CurrentId -ne $b.CurrentId -or $a.SeekSerial -ne $b.SeekSerial -or $a.BilibiliCid -ne $b.BilibiliCid) {throw "Different film or seek."}
if ($a.samples.Count -lt 40 -or $b.samples.Count -lt 40) {throw "Too few rendered frames."}
# Positive offsets mean matching frames arrived later on the guest.
$scores=foreach ($offset in -40..40) {
    $j=0; $distance=0.0; $matches=0
    foreach ($s in $a.samples) {
        $t=$s.ms+$offset*100
        while ($j+1 -lt $b.samples.Count -and $b.samples[$j+1].ms -le $t) { $j++ }
        $k=$j
        if ($j+1 -lt $b.samples.Count -and ($b.samples[$j+1].ms-$t) -lt ($t-$b.samples[$j].ms)) { $k++ }
        $other=$b.samples[$k]
        if ([Math]::Abs($other.ms-$t) -gt 80) {continue}
        $matches++
        for($x=0;$x -lt 24;$x++) { $distance+=[Math]::Abs($s.avg[$x]-$other.avg[$x]) }
    }
    if($matches -ge 0.45*$a.samples.Count) {
        [pscustomobject]@{offset=$offset;error=$distance/($matches*24);pairs=$matches}
    }
}
$best=$scores|Sort-Object error|Select-Object -First 1
$zero=$scores|Where-Object offset -eq 0
$other=$scores|Where-Object { [Math]::Abs($_.offset-$best.offset) -ge 5 }|Sort-Object error|Select-Object -First 1
if (!$best -or !$zero -or !$other) {throw "Insufficient overlap."}
$distinct=[Math]::Abs($best.offset) -lt 40 -and $other.error -gt [Math]::Max(1.0,1.3*$best.error)
[pscustomobject]@{
    Film=$a.CurrentId; HostClock=[Math]::Round($a.samples[0].clock,2)
    Pairs=$best.pairs; GuestLagSeconds=if($distinct){$best.offset/10}else{'inconclusive'}
    ErrorAtZero=[Math]::Round($zero.error,3); BestError=[Math]::Round($best.error,3)
    OtherError=[Math]::Round($other.error,3)
}
if ($Align -and $distinct -and [Math]::Abs($best.offset) -ge 3) {
    # Pause only the faster local web surface. Never modify the shared timeline.
    $target=if ($best.offset -gt 0) { $EditorPid } else { $ClientPid }
    $delay=[Math]::Abs($best.offset)*100
    $filmId=[int]$a.CurrentId
    $seek=[int]$a.SeekSerial
    $cid=[long]$a.BilibiliCid
    $hold=@"
var s=CinemaClientState.Current;
if(!s.IsPlaying || s.Provider!="bilibili" || s.CurrentId!=${filmId} ||
    s.SeekSerial!=${seek} || s.BilibiliCid!=${cid}L || CinemaScreenPanel.LocalScreen?.PlaybackMode!="web")
    return "Skipped: the film or playback mode changed.";
var web=CinemaScreenPanel.LocalScreen.Panel.Children.OfType<Sandbox.UI.WebPanel>().Single();
var surface=web.Surface;
if(surface.InBackgroundMode || !surface.Url.StartsWith("https://player.bilibili.com/"))
    return "Skipped: screen unavailable.";
CinemaScreenPanel.HoldWeb( $delay / 1000f );
if(!surface.InBackgroundMode) return "Skipped: screen did not enter background mode.";
await Task.Delay($delay+250,cancellationToken);
return "Held the leading screen for $delay ms. Re-measure with moving video.";
"@
    & $cli --connect $target --call run_csharp (@{code=$hold}|ConvertTo-Json -Compress)
    if ($LASTEXITCODE -ne 0) { throw 'Unable to hold the leading screen.' }
}
