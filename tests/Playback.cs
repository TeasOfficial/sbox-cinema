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
	public static string Fixture = """{"code":0,"data":{"title":"Film","pages":[{"page":1,"duration":99},{"page":2,"part":"Second","duration":20}]}}""";
	public static Task<T> RequestJsonAsync<T>( string url ) => Task.FromResult( Sandbox.Json.Deserialize<T>( Fixture ) );
}

public static class Playback
{
	static void Check( bool ok, string name )
	{
		if ( !ok ) throw new Exception( name );
		Console.WriteLine( $"OK: {name}" );
	}

	public static void Run()
	{
		var url = "https://www.bilibili.com/video/BV1xx411c7mD/?p=2&tracking=test";
		var embed = CinemaText.ResolveEmbedUrl( url, 12.8f, true );
		Check( embed.EndsWith( "bvid=BV1xx411c7mD&p=2&autoplay=1&t=12&danmaku=0" ), "part and playback time" );
		Check( CinemaText.ResolveEmbedUrl( "https://www.bilibili.com/video/av2", 0, true ).Contains( "aid=2&p=1" ), "AV URL" );
		Check( CinemaText.ValidateUrlReasonKey( url.Replace( "p=2", "p=0" ) ) != null, "invalid part rejected" );
		var host = Connection.Host;
		var theater = CinemaBootstrap.Instance.Theater;
		theater.Join( host );
		theater.RequestVideo( host, url, "" );
		var first = theater.BuildSnapshot();
		Check( first.Duration == 20 && first.Title.Contains( "Second" ), "per-part metadata" );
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
	}
}
