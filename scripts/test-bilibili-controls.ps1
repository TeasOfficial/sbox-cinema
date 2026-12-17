# PowerShell 7, local s&box editor only. No queue requests or server-side helpers.
param([ValidateSet('Ahead','Behind','Volume')][string]$Mode = 'Ahead')
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/sbox-common.ps1"
$cli = Get-SboxCliPath (Get-SboxEngine)
$project = Join-Path (Split-Path -Parent $PSScriptRoot) 'cinema'
$status = Get-CinemaEditorStatus $cli $project
if (!$status.IsPlaying -or $status.IsPaused -or !$status.LastCompileSucceeded) {
    throw 'Run the Cinema editor in Play mode with a successful compile first.'
}

$code = @'
// One fixture only. The 590 s duration, track geometry and BGRA colors are
// measurements for this player layout, not a general-purpose playback clock.
const string mode = "TEST_MODE";
const string clip = "https://www.bilibili.com/video/BV1B7411m7LV";
const double secondsPerPixel = 590.0 / 1552;
using var a = Game.CreateWebSurface();
using var b = mode == "Volume" ? null : Game.CreateWebSurface();
var px = new int[2];
var urls = new string[2];
var clock = System.Diagnostics.Stopwatch.StartNew();
var samples = new List<object>();
var toast = new byte[220 * 110 * 4];
Task Wait( int ms ) => Task.Delay( ms, cancellationToken );
void Open( WebSurface page, int index, int position )
{
    urls[index] = CinemaText.ResolveEmbedUrl( clip, position, true );
    if ( !urls[index].StartsWith( "https://player.bilibili.com/player.html?" ) ||
        !urls[index].EndsWith( "&muted=1" ) ) throw new Exception( "Expected a muted Bilibili embed" );
    page.Size = new Vector2( 1600, 900 );
    page.ScaleFactor = 2;
    page.OnTexture = (data, size) =>
    {
        px[index] = 0;
        if ( size.x != 1600 || size.y != 900 || data.Length != 1600 * 900 * 4 ) return;
        int width = 0;
        for ( int x = 24; x < 1576; x++ )
        {
            int p = (749 * 1600 + x) * 4;
            if ( data[p] < 175 || data[p + 1] < 135 || data[p + 1] > 195 || data[p + 2] > 35 ) break;
            width++;
        }
        px[index] = width;
        if ( mode != "Volume" ) return;
        for ( int y = 0; y < 110; y++ )
            data.Slice( ((395 + y) * 1600 + 690) * 4, 880 ).CopyTo( toast.AsSpan( y * 880, 880 ) );
    };
    page.Url = urls[index];
}
bool Valid( WebSurface page, int index ) => page.Url == urls[index] &&
    page.ScaleFactor == 2 && px[index] is >= 55 and <= 205;
async Task Key( WebSurface page, int index, uint code )
{
    if ( !Valid( page, index ) ) throw new Exception( "Test page or progress indicator changed" );
    page.TellKey( code, KeyboardModifiers.None, true );
    try { await Wait( 55 ); }
    finally { page.TellKey( code, KeyboardModifiers.None, false ); }
}
Open( a, 0, 30 );
if ( b != null ) Open( b, 1, mode == "Ahead" ? 36 : 26 );
// Require two moving rails before interacting. An unrecognized page is inconclusive.
bool ready = false;
for ( int n = 0; n < 15 && !ready; n++ )
{
    int p = px[0], q = px[1];
    await Wait( 850 );
    ready = Valid( a, 0 ) && p >= 55 && px[0] > p &&
        (b == null || (Valid( b, 1 ) && q >= 55 && px[1] > q));
}
if ( !ready ) return new { result = "inconclusive: no moving player clock", px };
if ( mode == "Volume" )
{
    // All keys go to a paused, disposable web surface. Only retain the volume toast.
    a.InBackgroundMode = true;
    await Wait( 1000 );
    int stopped = px[0];
    await Wait( 1000 );
    if ( !a.InBackgroundMode || px[0] != stopped ) return "inconclusive: did not pause";
    var image = new Bitmap( 220, 550 );
    for ( int row = 0; row < 5; row++ )
    {
        if ( row == 0 )
            for ( int i = 0; i < 11; i++ ) await Key( a, 0, 40 ); // Down to the lower limit
        else await Key( a, 0, row == 4 ? 77u : 38u ); // M or Up
        await Wait( 460 );
        if ( !a.InBackgroundMode || px[0] != stopped ) return "inconclusive: page no longer paused";
        for ( int i = 0; i < toast.Length; i += 4 )
            image.SetPixel( i / 4 % 220, row * 110 + i / 880, new Color32( toast[i+2], toast[i+1], toast[i], 255 ) );
    }
    return image;
}
double Sample( string stage )
{
    if ( !Valid( a, 0 ) || !Valid( b, 1 ) ) throw new Exception( "Progress bar unavailable" );
    double diff = (px[1] - px[0]) * secondsPerPixel;
    samples.Add( new { stage, ms = clock.ElapsedMilliseconds, aPx = px[0], bPx = px[1], delta = Math.Round( diff, 2 ) } );
    return diff;
}
await Wait( 1100 );
var before = Sample( "before" );
if ( Math.Abs( before ) < 2.5 || Math.Abs( before ) > 8.5 || (before > 0) != (mode == "Ahead") )
    return new { result = "inconclusive: unexpected starting gap", samples };
await Key( b, 1, before > 0 ? 37u : 39u );
await Wait( 1550 );
var residual = Sample( "afterKey" );
// A is the reference. Never pause or seek it to correct B's error.
if ( residual is > 0.35 and <= 3.5 )
{
    b.InBackgroundMode = true;
    await Wait( (int)Math.Round( residual * 1000 ) );
    b.InBackgroundMode = false;
}
await Wait( 1200 );
var aligned = Sample( "afterHold" );
a.InBackgroundMode = b.InBackgroundMode = true;
await Wait( 950 );
Sample( "pause" );
int left = px[0], right = px[1];
await Wait( 2000 );
Sample( "still" );
bool stoppedBoth = left == px[0] && right == px[1];
a.InBackgroundMode = b.InBackgroundMode = false;
await Wait( 2600 );
var final = Sample( "resumed" );
bool resumedBoth = px[0] > left + 3 && px[1] > right + 3;
bool passed = stoppedBoth && resumedBoth && Math.Abs( aligned ) <= 1 && Math.Abs( final ) <= 1;
return new { mode, passed, stoppedBoth, resumedBoth, samples };
'@

$arguments = @{code=$code.Replace('TEST_MODE', $Mode)} | ConvertTo-Json -Compress
Push-Location -LiteralPath $project
try {
    $result = & $cli --call run_csharp $arguments | Out-String
    if ($LASTEXITCODE -ne 0) { throw $result }
    $result.Trim()
    if ($Mode -eq 'Volume') {
        if (!(Test-Path -LiteralPath $result.Trim() -PathType Leaf)) { throw 'No volume image returned.' }
    } elseif (!(($result | ConvertFrom-Json).passed)) {
        throw 'The two-player check failed or was inconclusive. See the samples above.'
    }
} finally { Pop-Location }
