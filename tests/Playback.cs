global using System;
global using System.Collections.Generic;
global using System.Linq;
global using System.Threading.Tasks;
global using System.Text.Json;

// Minimal substitutes for the game loop and transport. Run outside the s&box project.
public enum ConVarFlags { Server = 1, GameSetting = 2 }
public class ConVarAttribute : Attribute
{
	public ConVarAttribute( string name, ConVarFlags flags ) { }
	public string Help { get; set; }
}
public class ConCmdAttribute : Attribute
{
	public ConCmdAttribute( string name ) { }
	public string Help { get; set; }
}
public enum NetFlags { HostOnly }
public static class Rpc
{
	public class HostAttribute : Attribute { }
	public class BroadcastAttribute : Attribute { public BroadcastAttribute( NetFlags flags ) { } }
	public static Connection Caller => Connection.Host;
}
public class Connection
{
	public static Connection Host = new();
	public string DisplayName = "Test";
	public ulong SteamId = 1;
	public int Ping = 200;
	public bool HasPermission( string name ) => false;
}
public static class Networking { public static bool IsHost = true; }
public static class Time { public static float Now; }
public static class Game
{
	public static CookieContainer Cookies { get; set; }
}
public sealed class CookieContainer
{
	readonly Dictionary<string, object> Values = new();
	public T Get<T>( string key, T fallback ) => Values.TryGetValue( key, out var v ) ? (T)v : fallback;
	public void Set<T>( string key, T value ) => Values[key] = value;
}
public class CinemaBootstrap
{
	public static CinemaBootstrap Instance = new();
	public CinemaTheater Theater = new( "Test", 2 );
}
public static class Log
{
	public static void Info( string text ) { }
	public static void Warning( string text ) => Console.WriteLine( text );
}
namespace Sandbox
{
	public static class Json
	{
		public static string Serialize( object value ) => JsonSerializer.Serialize( value );
		public static T Deserialize<T>( string text ) => JsonSerializer.Deserialize<T>( text, JsonSerializerOptions.Web );
	}
}
public static class Http
{
	public static Task<System.Net.Http.HttpResponseMessage> RequestAsync( string url, string method ) =>
		throw new Exception( "Unexpected network call" );
	public static string Fixture = """{"code":0,"data":{"title":"Film","pic":"http://i0.hdslb.com/bfs/archive/123.jpg?x=1","pages":[{"page":1,"duration":99},{"page":2,"part":"Second","cid":42,"duration":20}]}}""";
	public static Task<T> RequestJsonAsync<T>( string url ) => Task.FromResult( Sandbox.Json.Deserialize<T>( Fixture ) );
}

public static class Playback
{
	static void Check( bool ok, string name )
	{
		if ( !ok ) throw new Exception( name );
		Console.WriteLine( $"OK: {name}" );
	}

	static void CheckWebSync()
	{
		Check( CinemaBilibiliSync.Quantize( -9 ) == 0 && CinemaBilibiliSync.Quantize( 31 ) == 30 &&
			CinemaBilibiliSync.Quantize( 95 ) == 100 && CinemaBilibiliSync.Quantize( 108 ) == 100, "web volume detents" );
		var frame = new byte[1600 * 900 * 4];
		Check( CinemaBilibiliSync.ReadProgress( frame ) == 0 && CinemaBilibiliSync.ReadProgress( new byte[8] ) == 0,
			"missing web rail cannot become a time reading" );
		for ( int y = 749; y <= 750; y++ )
		for ( int x = 24; x < 124; x++ )
		{
			int i = (y * 1600 + x) * 4;
			frame[i] = 214;
			frame[i+1] = 161;
		}
		Check( CinemaBilibiliSync.ReadProgress( frame ) == 100 &&
			Math.Abs( CinemaBilibiliSync.Estimate( 100, 590 ).Value - 38.2 ) < 0.1, "rail clock uses film duration" );
		Check( CinemaBilibiliSync.Estimate( 100, 0 ) is null && CinemaBilibiliSync.Estimate( 0, 590 ) is null &&
			CinemaBilibiliSync.Estimate( 10, float.NaN ) is null, "unknown time suppresses correction" );
		var sync = new CinemaBilibiliSync();
		Check( sync.Observe( 100, 1552, 95, 0 ) == default && sync.Observe( 101, 1552, 96, 1 ) == default &&
			sync.Observe( 101, 1552, 96, 2 ) == default, "isolated or frozen samples do not seek" );
		Check( sync.Observe( 102, 1552, 97, 3 ).Steps == -1, "sustained lead seeks backward" );
		Check( sync.Observe( 103, 1552, 110, 4 ) == default, "correction cooldown" );
		sync.Observe( 106, 1552, 111, 6 );
		sync.Observe( 107, 1552, 112, 7 );
		Check( sync.Observe( 108, 1552, 113, 8 ).Steps == 1, "sustained lag seeks forward" );
		sync.Reset( 10 );
		sync.Observe( 201, 1552, 200, 11 );
		sync.Observe( 202, 1552, 201, 12 );
		Check( sync.Observe( 203, 1552, 202, 13 ).Hold == 1.5f, "small lead uses a bounded local hold" );
		sync.Reset( 14 );
		Check( sync.Observe( 204, 1552, 202, 15 ) == default && sync.Observe( 205, 1552, 1551, 16 ) == default,
			"reset and end of film discard previous evidence" );
		sync = new CinemaBilibiliSync();
		int adjustments = 0;
		for ( int batch = 0; batch < 4; batch++ )
		{
			var time = batch * 4;
			sync.Observe( 90, 1552, 100, time );
			sync.Observe( 91, 1552, 101, time + 0.5 );
			if ( sync.Observe( 92, 1552, 102, time + 1 ).Steps != 0 ) adjustments++;
		}
		Check( adjustments == 3, "limit repeated corrections for non-responsive players" );
		sync.Observe( 90, 1552, 100, 17 );
		sync.Observe( 91, 1552, 101, 18 );
		Check( sync.Observe( 92, 1552, 102, 19 ).Steps == 2, "retry after backoff with new evidence" );
	}

	public static void Run()
	{
		System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor( typeof( CinemaVolume ).TypeHandle );
		Check( !CinemaVolume.Local.HasPreference, "package loads before the game cookie store exists" );
		CinemaVolume.Local.Set( 0 );
		Game.Cookies = new CookieContainer();
		Game.Cookies.Set( "cinema_volume", 31 );
		Check( CinemaVolume.Local.Percent == 31, "joining client loads saved volume once cookies are ready" );
		Game.Cookies = new CookieContainer();

		CheckWebSync();
		var url = "https://www.bilibili.com/video/BV1xx411c7mD/?p=2&tracking=test";
		var embed = CinemaText.ResolveEmbedUrl( url, 12.8f, true );
		Check( embed.EndsWith( "bvid=BV1xx411c7mD&p=2&autoplay=1&t=12&danmaku=0&muted=1" ), "part, playback time and muted web startup" );
		Check( CinemaText.ResolveEmbedUrl( "https://www.bilibili.com/video/av2", 0, true ).Contains( "aid=2&p=1" ), "AV URL" );
		Check( CinemaText.ValidateUrlReasonKey( url.Replace( "p=2", "p=0" ) ) != null, "invalid part rejected" );
		var host = Connection.Host;
		var theater = CinemaBootstrap.Instance.Theater;
		theater.Initialize();
		var initial = CinemaClientState.Current;
		Check( CinemaClientState.HasSnapshot && !initial.HasMedia && !initial.IsPlaying && initial.Queue.Count == 0,
			"theater starts on standby with an empty queue" );
		theater.Join( host );
		theater.RequestVideo( host, url, "" );
		var first = theater.BuildSnapshot();
		Check( first.IsPlaying && first.Requester == host.DisplayName && first.Queue.Count == 0,
			"first viewer request plays immediately" );
		var volume = CinemaVolume.Local;
		Check( volume.Percent == 100 && !volume.Muted && !volume.HasPreference, "default native volume, no web opt-in" );
		volume.Set( 100 );
		Check( new CinemaVolume().HasPreference, "explicit default level is also saved" );
		volume.Set( 37 );
		Check( volume.Gain == 0.37f && new CinemaVolume().Percent == 37, "local volume persisted" );
		volume.Set( 0 );
		var restored = new CinemaVolume();
		Check( restored.Muted && restored.Gain == 0 && restored.LastAudible == 37, "mute preserves prior volume" );
		restored.Set( restored.LastAudible );
		Check( !restored.Muted && restored.Percent == 37, "unmute restores prior level" );
		volume.Set( -5 );
		Check( volume.Percent == 0, "negative volume clamped" );
		volume.Set( 120 );
		Check( volume.Gain == 1 && !volume.Muted, "volume capped at 100%" );
		var afterVolume = theater.BuildSnapshot();
		Check( afterVolume.CurrentId == first.CurrentId && afterVolume.SeekSerial == first.SeekSerial &&
			afterVolume.IsPlaying && afterVolume.Queue.Count == 0, "local volume leaves shared playback unchanged" );
		Check( first.Duration == 20 && first.Title.Contains( "Second" ), "per-part metadata" );
		Check( first.BilibiliCid == 42 && first.Cover == "https://i0.hdslb.com/bfs/archive/123.jpg", "part CID and sanitized HTTPS cover" );
		Check( CinemaBilibili.CoverUrl( "https://i.hdslb.com.invalid/bfs/f" ) == "" &&
			CinemaBilibili.CoverUrl( "https://i.hdslb.com:1000/bfs/x" ) == "", "invalid cover origins" );
		theater.RequestVideo( host, url.Split( '&' )[0], "" );
		Check( theater.BuildSnapshot().Queue.Count == 0, "canonical duplicate rejected" );
		theater.RequestVideo( host, "https://example.org/movie.mp4", "" );
		Time.Now = 4;
		theater.SetPaused( host, true );
		Time.Now = 50;
		theater.Tick();
		Check( CinemaClientState.GetPosition() == 4, "pause freezes countdown" );
		theater.SeekBy( host, 10 );
		Check( CinemaClientState.GetPosition() == 14, "paused seek" );
		theater.SetPaused( host, false );
		var current = theater.BuildSnapshot();
		CinemaClientState.Reset();
		Networking.IsHost = false;
		CinemaClientState.Apply( Sandbox.Json.Serialize( current ) );
		CinemaClientState.Apply( Sandbox.Json.Serialize( first ) );
		Check( Math.Abs( CinemaClientState.GetPosition() - 14.1f ) < 0.001f, "late join, RTT compensation and stale snapshot rejection" );
		Networking.IsHost = true;
		Time.Now = 56;
		theater.Tick();
		Check( CinemaClientState.Current.Provider == "direct" && CinemaClientState.Current.HasMedia, "immediate automatic advance" );
		Time.Now += CinemaConfig.SafeMaxDuration;
		theater.Tick();
		Check( !CinemaClientState.Current.HasMedia, "unknown duration limit" );
		Http.Fixture = """{"code":-1}""";
		theater.RequestVideo( host, url, "" );
		var viewer = new Connection { SteamId = 2 };
		theater.Join( viewer );
		theater.SetDuration( viewer, CinemaClientState.Current.CurrentId, 30 );
		Check( CinemaClientState.Current.Duration == 0 && CinemaClientState.Current.HasMedia, "API failure fallback and permission check" );
		CinemaRpc.SetDuration( 30 );
		Check( CinemaClientState.Current.Duration == 30, "admin duration fallback" );
		theater.ReportMediaFailed( host, CinemaClientState.Current.CurrentId );
		theater.ReportMediaFailed( viewer, CinemaClientState.Current.CurrentId );
		Check( CinemaClientState.Current.Provider == "bilibili", "MP4 probe failure cannot skip the embed" );
		theater.ForceSkip( host );

		var movie = "https://example.org/movie.mp4";
		theater.RequestVideo( host, movie, "" );
		var direct = theater.BuildSnapshot();
		theater.ReportMediaFailed( viewer, direct.CurrentId );
		theater.ReportMediaFailed( viewer, direct.CurrentId );
		Check( CinemaClientState.Current.HasMedia, "partial and duplicate failures retain the film" );
		theater.ReportMediaLoaded( viewer, direct.CurrentId, 20 );
		theater.ReportMediaFailed( host, direct.CurrentId );
		Check( CinemaClientState.Current.Duration == 20, "recovered viewer clears failure" );
		theater.Leave( viewer );
		Check( !CinemaClientState.Current.HasMedia, "last successful viewer leaves" );

		theater.Join( viewer );
		theater.RequestVideo( host, movie, "" );
		theater.RequestVideo( host, movie + "?next", "" );
		var unknown = theater.BuildSnapshot();
		theater.ReportMediaFinished( viewer, unknown.CurrentId, unknown.SeekSerial );
		Check( CinemaClientState.Current.CurrentId == unknown.CurrentId, "one completion cannot skip unknown film" );
		theater.SeekBy( host, 1 );
		theater.ReportMediaFinished( host, unknown.CurrentId, unknown.SeekSerial );
		theater.ReportMediaFailed( viewer, unknown.CurrentId );
		Check( CinemaClientState.Current.CurrentId == unknown.CurrentId, "old seek completion ignored" );
		theater.ReportMediaFinished( host, unknown.CurrentId, CinemaClientState.Current.SeekSerial );
		Check( CinemaClientState.Current.CurrentId == unknown.Queue[0].Id, "all remaining players finished unknown film" );
		theater.ReportMediaFailed( viewer, unknown.CurrentId );
		theater.ReportMediaFinished( host, unknown.CurrentId, unknown.SeekSerial );
		Check( CinemaClientState.Current.CurrentId == unknown.Queue[0].Id, "late reports do not double advance" );
		var last = theater.BuildSnapshot();
		theater.ReportMediaLoaded( viewer, last.CurrentId, float.NaN );
		Check( theater.BuildSnapshot().Duration == 0, "invalid duration ignored" );
		theater.ReportMediaLoaded( viewer, last.CurrentId, 60 );
		theater.ReportMediaFinished( viewer, last.CurrentId, last.SeekSerial );
		Check( CinemaClientState.Current.HasMedia, "known duration rejects early end" );
		theater.ReportMediaFailed( host, last.CurrentId );
		theater.ReportMediaFailed( viewer, last.CurrentId );
		Check( !CinemaClientState.Current.HasMedia, "all viewers failed, back to standby" );

		var watch = new CinemaPlaybackWatch();
		watch.Reset( 0 );
		Check( !watch.TimedOut( 14, true, false, 0 ) && watch.TimedOut( 15, true, false, 0 ), "load timeout" );
		watch.Reset( 0 );
		Check( !watch.TimedOut( 1, true, true, 1 ) && !watch.TimedOut( 10, true, true, 2 ) &&
			watch.TimedOut( 22, true, true, 2 ), "decoder stall after successful load" );
		Check( !watch.TimedOut( 100, false, true, 2 ) && !watch.TimedOut( 101, true, true, 2 ), "pause suppresses timeout" );
		Check( CinemaPlaybackWatch.NeedsCorrection( 3, 4, 30 ) && !CinemaPlaybackWatch.NeedsCorrection( 4.4f, 4, 30 ) &&
			!CinemaPlaybackWatch.NeedsCorrection( 29, 29.9f, 30 ), "drift threshold and end protection" );

		var video = CinemaBilibili.Parse( new Uri( url ) );
		var probes = new List<string>();
		CinemaBilibili.EditorProbe = u => { probes.Add( u ); return Task.FromResult( u.EndsWith( "ok.mp4" ) ); };
		string Resolve() => video.ResolveStreamAsync( 42 ).GetAwaiter().GetResult();
		Http.Fixture = """{"code":0,"data":{"format":"mp4","durl":[{"url":"https://v.bilivideo.com/bad.mp4","backup_url":["https://v.bilivideo.com.invalid/test.mp4","https://v.bilivideo.com/ok.mp4"]}]}}""";
		Check( Resolve().EndsWith( "ok.mp4" ) && probes.Count == 2, "unavailable MP4 falls back to valid CDN backup" );
		CinemaBilibili.EditorProbe = _ => throw new Exception( "HTTP 403" );
		Check( Resolve() == "", "403 preserves web player" );
		Http.Fixture = """{"code":0,"data":{"format":"mp4","durl":[{},{}]}}""";
		Check( Resolve() == "", "multi-segment response rejected" );
		Check( !CinemaBilibili.IsStreamUrl( "http://v.bilivideo.com/f" ) &&
			!CinemaBilibili.IsStreamUrl( "https://name@v.bilivideo.com/f" ) &&
			!CinemaBilibili.IsStreamUrl( "https://v.bilivideo.com:1000/f" ), "invalid media origins" );

		var sequence = new CinemaSnapshot { CurrentId = 8, Sequence = 1, HasMedia = true, IsPlaying = true, Position = 1 };
		CinemaClientState.Reset();
		Networking.IsHost = false;
		CinemaClientState.Apply( Sandbox.Json.Serialize( sequence ) );
		int before = CinemaClientState.ResyncSerial;
		for ( int i = 1; i <= 3600; i++ )
		{
			Time.Now++;
			sequence.Position = 1 + i + (i % 2 == 0 ? 0.05f : -0.05f);
			sequence.Sequence++;
			host.Ping = 10 + i % 290;
			CinemaClientState.Apply( Sandbox.Json.Serialize( sequence ) );
		}
		Check( CinemaClientState.ResyncSerial == before && Math.Abs( CinemaClientState.GetPosition() - 3601 ) < 0.25,
			"one hour of simulated jitter and varying RTT" );
		sequence.Position += 4;
		sequence.Sequence++;
		CinemaClientState.Apply( Sandbox.Json.Serialize( sequence ) );
		Check( CinemaClientState.ResyncSerial == before + 1, "large clock discrepancy forces realignment" );
	}
}
