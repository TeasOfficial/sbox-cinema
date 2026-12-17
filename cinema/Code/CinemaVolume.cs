/// <summary>Local listening preferences. Never sent with the theater snapshot.</summary>
public sealed class CinemaVolume
{
	const string LevelKey = "cinema_volume";
	const string MuteKey = "cinema_muted";

	// s&box runs static constructors before the joining client has a cookie store.
	// Read preferences on demand, and reload them when the game session changes.
	static CinemaVolume _local;
	readonly CookieContainer _cookies;

	public static CinemaVolume Local
	{
		get
		{
			if ( _local is null || !ReferenceEquals( _local._cookies, Game.Cookies ) )
				_local = new CinemaVolume();
			return _local;
		}
	}

	public int LastAudible { get; private set; }
	public bool Muted { get; private set; }
	public bool HasPreference { get; private set; }
	public int Percent => Muted ? 0 : LastAudible;
	public float Gain => Percent / 100f;

	public CinemaVolume()
	{
		_cookies = Game.Cookies;
		var saved = _cookies?.Get( LevelKey, 0 ) ?? 0;
		LastAudible = saved is >= 1 and <= 100 ? saved : 100;
		Muted = _cookies?.Get( MuteKey, false ) ?? false;
		HasPreference = saved > 0 || Muted;
	}

	public void Set( int percent )
	{
		percent = Math.Clamp( percent, 0, 100 );
		if ( !HasPreference || (percent > 0 && percent != LastAudible) )
		{
			if ( percent > 0 ) LastAudible = percent;
			_cookies?.Set( LevelKey, LastAudible );
		}
		if ( Muted != (percent == 0) )
		{
			Muted = percent == 0;
			_cookies?.Set( MuteKey, Muted );
		}
		HasPreference = true;
	}
}
