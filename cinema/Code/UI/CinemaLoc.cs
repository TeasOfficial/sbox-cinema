/// <summary>
/// Thin localization facade over s&amp;box's Language.GetPhrase.
/// All player-visible text uses "cinema.*" keys loaded from Localization/&lt;lang&gt;/cinema.json.
/// Phrase text supports named placeholders: {name}, {title}, {votes}, ...
/// </summary>
public static class CinemaLoc
{
	/// <summary>
	/// Effective client language code, e.g. "en", "zh-cn", "zh-tw", "ja".
	/// Uses Language.Current.Abbreviation (which only changes after the phrase cache has reloaded) rather than
	/// Application.LanguageCode (which changes one tick earlier), so UI rebuilt on a language change always reads
	/// the new catalog instead of the outgoing language's cached phrases.
	/// </summary>
	public static string SelectedCode
	{
		get
		{
			var loaded = Language.Current?.Abbreviation;
			if ( !string.IsNullOrWhiteSpace( loaded ) )
				return loaded.Trim().ToLowerInvariant();

			return ( Language.SelectedCode ?? "en" ).Trim().ToLowerInvariant();
		}
	}

	public static string Get( string key )
	{
		if ( string.IsNullOrEmpty( key ) )
			return "";

		return Language.GetPhrase( key ) ?? key;
	}

	public static string Get( string key, params (string Name, object Value)[] args )
	{
		if ( string.IsNullOrEmpty( key ) )
			return "";

		if ( args is null || args.Length == 0 )
			return Get( key );

		var data = new Dictionary<string, object>();
		foreach ( var arg in args )
			data[arg.Name] = arg.Value ?? "";

		return Language.GetPhrase( key, data ) ?? key;
	}

	public static string Get( string key, Dictionary<string, string> args )
	{
		if ( string.IsNullOrEmpty( key ) )
			return "";

		if ( args is null || args.Count == 0 )
			return Get( key );

		var data = new Dictionary<string, object>();
		foreach ( var pair in args )
			data[pair.Key] = pair.Value ?? "";

		return Language.GetPhrase( key, data ) ?? key;
	}

	/// <summary>
	/// Resolves a server notice in the local player's language using NoticeKey + NoticeArgs.
	/// Plain Notice is kept only as a legacy fallback for snapshots without a localization key.
	/// </summary>
	public static string ResolveNotice( CinemaSnapshot snapshot )
	{
		if ( snapshot is null )
			return "";

		if ( !string.IsNullOrWhiteSpace( snapshot.NoticeKey ) )
			return Get( snapshot.NoticeKey, snapshot.NoticeArgs );

		return snapshot.Notice ?? "";
	}

	public static string ToneBadgeKey( CinemaTheme.NoticeTone tone ) => tone switch
	{
		CinemaTheme.NoticeTone.Error => "cinema.tone.error",
		CinemaTheme.NoticeTone.Success => "cinema.tone.success",
		CinemaTheme.NoticeTone.Warning => "cinema.tone.warning",
		_ => "cinema.tone.info"
	};
}
