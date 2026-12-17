/// <summary>Only forward a validated video ID and part, never share tracking parameters.</summary>
public sealed class CinemaBilibili
{
	public string Id { get; private set; }
	public int Part { get; private set; }
	public string Query => Id.StartsWith( "BV" ) ? $"bvid={Id}" : $"aid={Id[2..]}";
	public string CanonicalUrl => $"https://www.bilibili.com/video/{Id}?p={Part}";
	public string ViewUrl => $"https://api.bilibili.com/x/web-interface/view?{Query}";
	public string PlayerUrl( long cid ) =>
		$"https://api.bilibili.com/x/player/playurl?{(Id.StartsWith( "BV" ) ? Query : $"avid={Id[2..]}")}&cid={cid}&qn=32&fnval=1&fnver=0&platform=html5";

	// The editor may use the system HTTP client for these two public endpoints.
	public static Func<CinemaBilibili, long, Task<string>> EditorLookup { get; set; }

	public static Func<string, Task<bool>> EditorProbe { get; set; }

	public static CinemaBilibili Parse( Uri uri )
	{
		if ( uri.Host == "b23.tv" ) return null;
		string Arg( string key ) => uri.Query.TrimStart( '?' ).Split( '&' )
			.Select( x => x.Split( '=', 2 ) ).FirstOrDefault( x => x.Length == 2 && x[0] == key )?[1];
		var path = uri.AbsolutePath.Split( '/', StringSplitOptions.RemoveEmptyEntries );
		var id = path.Length == 2 && path[0] == "video" ? path[1] : Arg( "bvid" ) ?? $"av{Arg( "aid" )}";
		if ( id.StartsWith( "av", StringComparison.OrdinalIgnoreCase ) )
		{
			if ( !id[2..].All( char.IsAsciiDigit ) || !long.TryParse( id[2..], out var aid ) || aid <= 0 )
				return null;
			id = $"av{aid}";
		}
		else if ( id.Length != 12 || !id.StartsWith( "BV", StringComparison.OrdinalIgnoreCase ) ||
			!id.All( char.IsAsciiLetterOrDigit ) )
			return null;
		else
			id = "BV" + id[2..];

		if ( !int.TryParse( Arg( "p" ) ?? Arg( "page" ) ?? "1", out var part ) || part is < 1 or > 1000 )
			return null;
		return new CinemaBilibili { Id = id, Part = part };
	}

	public sealed class Response
	{
		public int Code { get; set; }
		public Video Data { get; set; }
	}
	public sealed class Video
	{
		public string Title { get; set; }
		public string Pic { get; set; }
		public List<VideoPart> Pages { get; set; }
	}
	public sealed class VideoPart
	{
		public int Page { get; set; }
		public long Cid { get; set; }
		public string Part { get; set; }
		public int Duration { get; set; }
	}

	public async Task<(string Title, int Duration, long Cid, string Cover)> LoadAsync()
	{
		var response = await RequestAsync<Response>( ViewUrl, 0 );
		var data = response?.Data;
		var page = data?.Pages?.FirstOrDefault( x => x.Page == Part );
		if ( response?.Code != 0 || page is null || page.Duration <= 0 )
			throw new InvalidOperationException( "Missing Bilibili video or part" );

		var title = data.Pages.Count > 1 ? $"{data.Title} · P{Part} {page.Part}" : data.Title;
		return (title, page.Duration, Math.Max( 0, page.Cid ), CoverUrl( data.Pic ));
	}

	public static string CoverUrl( string pic )
	{
		if ( !Uri.TryCreate( pic, UriKind.Absolute, out var uri ) || uri.Scheme is not ("http" or "https") ||
			!uri.IsDefaultPort || uri.UserInfo.Length != 0 || !uri.Host.EndsWith( ".hdslb.com", StringComparison.Ordinal ) ||
			!uri.AbsolutePath.StartsWith( "/bfs/", StringComparison.Ordinal ) || uri.AbsolutePath.Length > 256 )
			return "";
		return $"https://{uri.Host}{uri.AbsolutePath}";
	}

	public sealed class PlayResponse
	{
		public int Code { get; set; }
		public StreamInfo Data { get; set; }
	}
	public sealed class StreamInfo
	{
		public string Format { get; set; }
		public List<Segment> Durl { get; set; }
	}
	public sealed class Segment
	{
		public string Url { get; set; }
		[System.Text.Json.Serialization.JsonPropertyName( "backup_url" )]
		public List<string> Backups { get; set; }
	}

	// Signed URLs are short-lived and client-specific. Never put one in a snapshot or a log.
	public async Task<string> ResolveStreamAsync( long cid )
	{
		if ( cid <= 0 ) return "";
		var result = await RequestAsync<PlayResponse>( PlayerUrl( cid ), cid );
		if ( result?.Code != 0 || result.Data?.Format != "mp4" || result.Data.Durl?.Count != 1 )
			return "";
		var segment = result.Data.Durl[0];
		if ( segment is null ) return "";

		// Probe only URLs supplied for this single segment. Some CDNs return a tiny
		// 403 document with a video MIME type. Never hand that to the decoder.
		var sources = new[] { segment.Url }.Concat( segment.Backups ?? new List<string>() );
		foreach ( var url in sources.Where( IsStreamUrl ).Distinct().Take( 3 ) )
		{
			try
			{
				if ( EditorProbe is not null ? await EditorProbe( url ) : await CanOpenAsync( url ) )
					return url;
			}
			catch
			{
				// Do not log exception text. It can contain the signed URL.
			}
		}
		return "";
	}

	public static bool IsStreamUrl( string url ) =>
		Uri.TryCreate( url, UriKind.Absolute, out var uri ) && uri.Scheme == "https" &&
		uri.IsDefaultPort && uri.UserInfo.Length == 0 && uri.Host.EndsWith( ".bilivideo.com", StringComparison.Ordinal );

	static async Task<bool> CanOpenAsync( string url )
	{
		using var response = await Http.RequestAsync( url, "HEAD" );
		return response.IsSuccessStatusCode && response.Content.Headers.ContentLength > 1024;
	}

	async Task<T> RequestAsync<T>( string url, long cid )
	{
		return EditorLookup is null
			? await Http.RequestJsonAsync<T>( url )
			: Sandbox.Json.Deserialize<T>( await EditorLookup( this, cid ) );
	}
}
