/// <summary>Local listening preferences. Never sent with the theater snapshot.</summary>
public sealed class CinemaVolume
{
	const string LevelKey = "cinema_volume";
	const string MuteKey = "cinema_muted";

	public static CinemaVolume Local { get; } = new();

	public int LastAudible { get; private set; }
	public bool Muted { get; private set; }
	public bool HasPreference { get; private set; }
	public int Percent => Muted ? 0 : LastAudible;
	public float Gain => Percent / 100f;

	public CinemaVolume()
	{
		var saved = Game.Cookies.Get( LevelKey, 0 );
		LastAudible = saved is >= 1 and <= 100 ? saved : 100;
		Muted = Game.Cookies.Get( MuteKey, false );
		HasPreference = saved > 0 || Muted;
	}

	public void Set( int percent )
	{
		percent = Math.Clamp( percent, 0, 100 );
		if ( !HasPreference || (percent > 0 && percent != LastAudible) )
		{
			if ( percent > 0 ) LastAudible = percent;
			Game.Cookies.Set( LevelKey, LastAudible );
		}
		if ( Muted != (percent == 0) )
		{
			Muted = percent == 0;
			Game.Cookies.Set( MuteKey, Muted );
		}
		HasPreference = true;
	}
}
