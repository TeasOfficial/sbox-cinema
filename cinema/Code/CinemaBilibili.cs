/// <summary>Only forward a validated video ID and part, never share tracking parameters.</summary>
public sealed class CinemaBilibili
{
	public string Id { get; private set; }
	public int Part { get; private set; }
	public string Query => Id.StartsWith( "BV" ) ? $"bvid={Id}" : $"aid={Id[2..]}";
	public string CanonicalUrl => $"https://www.bilibili.com/video/{Id}?p={Part}";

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
		public List<VideoPart> Pages { get; set; }
	}
	public sealed class VideoPart
	{
		public int Page { get; set; }
		public string Part { get; set; }
		public int Duration { get; set; }
	}

	public async Task<(string Title, int Duration)> LoadAsync()
	{
		var response = await Http.RequestJsonAsync<Response>( $"https://api.bilibili.com/x/web-interface/view?{Query}" );
		var data = response?.Data;
		var page = data?.Pages?.FirstOrDefault( x => x.Page == Part );
		if ( response?.Code != 0 || page is null || page.Duration <= 0 )
			throw new InvalidOperationException( "Missing Bilibili video or part" );

		var title = data.Pages.Count > 1 ? $"{data.Title} · P{Part} {page.Part}" : data.Title;
		return (title, page.Duration);
	}
}
