/// <summary>
/// A film waiting in the theater queue. Zero duration means unknown (server time limit applies).
/// </summary>
public sealed class CinemaQueueItem
{
	public int Id { get; set; }
	public string Title { get; set; } = "";
	public string Url { get; set; } = "";
	public string Provider { get; set; } = "direct";
	public string Requester { get; set; } = "";
	public ulong RequesterId { get; set; }
	public float Duration { get; set; }
}

/// <summary>
/// Full state of the theater, broadcast by the server. Clients treat this as read-only.
/// </summary>
public sealed class CinemaSnapshot
{
	public long Sequence { get; set; }
	public string TheaterName { get; set; } = "S&box Cinema";
	public bool HasMedia { get; set; }
	public int CurrentId { get; set; }
	public string Title { get; set; } = "";
	public string Url { get; set; } = "";
	public string Provider { get; set; } = "direct";
	public string Requester { get; set; } = "";
	public float Duration { get; set; }
	/// <summary>Playback position in seconds at the moment this snapshot was sent.</summary>
	public float Position { get; set; }
	public bool IsPlaying { get; set; }
	public bool QueueLocked { get; set; }
	public int ViewerCount { get; set; }
	public int SkipVotes { get; set; }
	public int SkipNeeded { get; set; }
	public List<ulong> AdminViewers { get; set; } = new();
	public List<ulong> SkipVoters { get; set; } = new();
	public List<CinemaQueueItem> Queue { get; set; } = new();
	public int SeekSerial { get; set; }

	/// <summary>
	/// Server notice as a localization key plus named arguments. Each client resolves it in its own language,
	/// so every viewer sees the same server-authoritative event in their selected locale.
	/// </summary>
	public string NoticeKey { get; set; } = "";
	public Dictionary<string, string> NoticeArgs { get; set; } = new();
	/// <summary>"info", "success", "warning" or "error".</summary>
	public string NoticeTone { get; set; } = "info";
	/// <summary>Legacy plain-text fallback, only used when NoticeKey is empty.</summary>
	public string Notice { get; set; } = "";
	public int NoticeSerial { get; set; }
}

/// <summary>
/// Tunable server settings. All can be overridden with +name value on the server command line.
/// </summary>
public static class CinemaConfig
{
	[ConVar( "cinema_skip_ratio", ConVarFlags.Server | ConVarFlags.GameSetting, Help = "Fraction of viewers required to vote-skip the current film (0.05 - 1)." )]
	public static float SkipRatio { get; set; } = 0.66f;

	[ConVar( "cinema_queue_limit", ConVarFlags.Server | ConVarFlags.GameSetting, Help = "Maximum number of films waiting in the queue." )]
	public static int QueueLimit { get; set; } = 50;

	[ConVar( "cinema_demo_playlist", ConVarFlags.Server | ConVarFlags.GameSetting, Help = "Start with the built-in three-clip demo playlist. Pass +cinema_demo_playlist 0 to disable it." )]
	public static bool DemoPlaylist { get; set; } = true;

	[ConVar( "cinema_sync_interval", ConVarFlags.Server, Help = "How often the server broadcasts theater state, in seconds." )]
	public static float SyncInterval { get; set; } = 1f;

	[ConVar( "cinema_max_duration", ConVarFlags.Server, Help = "Maximum accepted film duration in seconds." )]
	public static float MaxDuration { get; set; } = 10800f;

	[ConVar( "cinema_admin_steamids", ConVarFlags.Server, Help = "Comma-separated SteamID64s granted theater admin, in addition to users.json permissions." )]
	public static string AdminSteamIds { get; set; } = "";

	public static float SafeSkipRatio => Math.Clamp( SkipRatio, 0.05f, 1f );
	public static int SafeQueueLimit => Math.Clamp( QueueLimit, 1, 200 );
	public static float SafeSyncInterval => Math.Clamp( SyncInterval, 0.25f, 10f );
	public static float SafeMaxDuration => Math.Clamp( MaxDuration, 30f, 86400f );
}

/// <summary>
/// Built-in demo content. These are direct video files used by Facepunch's own video playback benchmark,
/// so they exercise the native VideoPlayer without any third-party URL extraction service.
/// </summary>
public static class CinemaDemo
{
	public sealed class Clip
	{
		public string Title { get; set; } = "";
		public string Url { get; set; } = "";
		public float Duration { get; set; }
	}

	public static readonly Clip[] Clips =
	{
		new() { Title = "Demo Clip 1 - Last Salamander", Url = "https://files.facepunch.com/lolleko/2026/April/18_18-58-LastSalamander.mp4", Duration = 30f },
		new() { Title = "Demo Clip 2 - Bedlingtonterrier", Url = "https://files.facepunch.com/lolleko/2026/April/17_20-18-AntiquewhiteBedlingtonterrier.mp4", Duration = 20f },
		new() { Title = "Demo Clip 3 - Zebradove", Url = "https://files.facepunch.com/lolleko/2026/April/17_18-19-AgreeableZebradove.webm", Duration = 20f }
	};
}

public static class CinemaText
{
	public static string ProviderName( string url )
	{
		if ( !Uri.TryCreate( url, UriKind.Absolute, out var uri ) )
			return "direct";

		var host = uri.Host.ToLowerInvariant();
		if ( host == "youtu.be" || host.EndsWith( ".youtube.com" ) || host == "youtube.com" ||
			host.EndsWith( ".youtube-nocookie.com" ) || host == "youtube-nocookie.com" )
			return "youtube";
		if ( host == "bilibili.com" || host.EndsWith( ".bilibili.com" ) || host == "b23.tv" )
			return "bilibili";
		return "direct";
	}

	public static string ResolveEmbedUrl( string url, float position, bool autoplay )
	{
		if ( !Uri.TryCreate( url, UriKind.Absolute, out var uri ) )
			return "";

		var provider = ProviderName( url );
		var seconds = Math.Max( 0, (int)position );
		if ( provider == "youtube" )
		{
			var id = uri.Host.Equals( "youtu.be", StringComparison.OrdinalIgnoreCase )
				? uri.AbsolutePath.Trim( '/' ).Split( '/' )[0]
				: uri.Query.TrimStart( '?' ).Split( '&' )
					.Select( x => x.Split( '=', 2 ) )
					.FirstOrDefault( x => x.Length == 2 && x[0] == "v" )?[1];

			if ( string.IsNullOrWhiteSpace( id ) )
			{
				var path = uri.AbsolutePath.Split( '/', StringSplitOptions.RemoveEmptyEntries );
				if ( path.Length >= 2 && path[0] is "embed" or "shorts" or "live" or "v" )
					id = path[1];
			}
			if ( string.IsNullOrWhiteSpace( id ) || !id.All( c => char.IsLetterOrDigit( c ) || c == '_' || c == '-' ) )
				return "";

			return $"https://www.youtube-nocookie.com/embed/{Uri.EscapeDataString( id )}?autoplay={( autoplay ? 1 : 0 )}&controls=1&start={seconds}&playsinline=1";
		}

		if ( provider == "bilibili" )
		{
			var video = CinemaBilibili.Parse( uri );
			return video is null ? "" :
				$"https://player.bilibili.com/player.html?{video.Query}&p={video.Part}&autoplay={( autoplay ? 1 : 0 )}&t={seconds}&danmaku=0";
		}

		return "";
	}

	/// <summary>
	/// Returns the localization key of the reason the URL is not usable, or null when it is a valid http(s) URL.
	/// The returned phrase includes a {name} placeholder for the requesting viewer.
	/// </summary>
	public static string ValidateUrlReasonKey( string url )
	{
		if ( string.IsNullOrWhiteSpace( url ) )
			return "cinema.notice.enter_url";

		url = url.Trim();
		if ( url.Length < 8 || url.Length > 1024 )
			return "cinema.notice.url_length";

		if ( !Uri.TryCreate( url, UriKind.Absolute, out var uri ) )
			return "cinema.notice.invalid_url";

		if ( uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps )
			return "cinema.notice.only_http";
		if ( string.IsNullOrWhiteSpace( uri.Host ) || uri.UserInfo.Length > 0 )
			return "cinema.notice.invalid_url";
		if ( uri.Host.Equals( "localhost", StringComparison.OrdinalIgnoreCase ) ||
			uri.Host.EndsWith( ".localhost", StringComparison.OrdinalIgnoreCase ) ||
			uri.Host.EndsWith( ".local", StringComparison.OrdinalIgnoreCase ) )
			return "cinema.notice.invalid_url";
		if ( IsPrivateAddressLiteral( uri.Host ) )
			return "cinema.notice.invalid_url";
		if ( ProviderName( url ) != "direct" && string.IsNullOrWhiteSpace( ResolveEmbedUrl( url, 0f, false ) ) )
			return "cinema.notice.invalid_url";

		return null;
	}

	static bool IsPrivateAddressLiteral( string host )
	{
		host = host.Trim( '[', ']' );
		if ( host.Equals( "::1", StringComparison.OrdinalIgnoreCase ) ||
			host.StartsWith( "fc", StringComparison.OrdinalIgnoreCase ) ||
			host.StartsWith( "fd", StringComparison.OrdinalIgnoreCase ) ||
			host.StartsWith( "fe80:", StringComparison.OrdinalIgnoreCase ) )
			return true;

		var parts = host.Split( '.' );
		if ( parts.Length != 4 || !parts.All( x => byte.TryParse( x, out _ ) ) )
			return false;

		var first = byte.Parse( parts[0] );
		var second = byte.Parse( parts[1] );
		return first is 0 or 10 or 127 || (first == 169 && second == 254) ||
			(first == 172 && second is >= 16 and <= 31) || (first == 192 && second == 168);
	}

	public static string CleanSingleLine( string value, int maxLength = 100 )
	{
		if ( string.IsNullOrWhiteSpace( value ) )
			return "";

		var chars = value.Where( c => !char.IsControl( c ) ).ToArray();
		var cleaned = new string( chars ).Trim();
		if ( cleaned.Length > maxLength )
			cleaned = cleaned[..maxLength];
		return cleaned;
	}

	public static string DeriveTitle( string title, string url )
	{
		var clean = CleanSingleLine( title );
		if ( !string.IsNullOrWhiteSpace( clean ) )
			return clean;

		if ( Uri.TryCreate( url, UriKind.Absolute, out var uri ) )
		{
			var name = Uri.UnescapeDataString( uri.Segments.LastOrDefault() ?? "" ).Trim( '/' );
			name = CleanSingleLine( name, 80 );
			if ( !string.IsNullOrWhiteSpace( name ) )
				return name;

			if ( !string.IsNullOrWhiteSpace( uri.Host ) )
				return CleanSingleLine( uri.Host, 80 );
		}

		return "Untitled Video";
	}

	public static string FormatTime( float seconds )
	{
		if ( seconds < 0 || float.IsNaN( seconds ) || float.IsInfinity( seconds ) )
			seconds = 0;

		var total = (int)seconds;
		var h = total / 3600;
		var m = (total % 3600) / 60;
		var s = total % 60;
		return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m:00}:{s:00}";
	}
}
