using System;
using System.Net.Http;
using System.Threading.Tasks;

/// <summary>Editor-only transport for public video metadata on machines with a system proxy.</summary>
public static class CinemaBilibiliEditor
{
	static readonly HttpClient Client = new( new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false } )
	{
		Timeout = TimeSpan.FromSeconds( 8 ),
		MaxResponseContentBufferSize = 2 * 1024 * 1024
	};

	[EditorEvent.Frame]
	public static void Register()
	{
		CinemaBilibili.EditorLookup ??= ReadVideo;
		CinemaBilibili.EditorProbe ??= CheckStream;
	}

	static async Task<bool> CheckStream( string url )
	{
		if ( !CinemaBilibili.IsStreamUrl( url ) ) return false;
		using var request = new HttpRequestMessage( HttpMethod.Get, url );
		request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue( 0, 31 );
		using var response = await Client.SendAsync( request, HttpCompletionOption.ResponseHeadersRead );
		var headers = response.Content.Headers;
		return response.IsSuccessStatusCode && (headers.ContentRange?.Length ?? headers.ContentLength) > 1024;
	}

	static Task<string> ReadVideo( CinemaBilibili video, long cid )
	{
		return Client.GetStringAsync( cid > 0 ? video.PlayerUrl( cid ) : video.ViewUrl );
	}
}
