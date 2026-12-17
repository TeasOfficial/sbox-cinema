/// <summary>Per-screen control of Bilibili's desktop embed. No OS input or server-side player.</summary>
public sealed class CinemaBilibiliPlayer
{
	const uint Left = 37, Up = 38, Right = 39, Down = 40;
	CinemaBilibiliSync _sync = new();
	WebSurface _surface;
	string _url;
	int _frame, _seen, _width;
	double _lastFrameAt, _nextSample, _holdUntil;
	bool _seekPending;
	int _seekSteps;
	double _nextKey;
	int _downToZero;
	int _level;
	double _unfreezeAt;
	bool _calibrated;
	bool _recognized;
	bool _paused;

	public int Navigations { get; private set; }
	public int Corrections { get; private set; }
	public float? Estimate { get; private set; }
	public bool Holding => _holdUntil > Time.Now;
	public bool Paused => _paused;
	public bool Ready => _recognized && MatchesPage;
	public int AppliedVolume => _level;
	public static int DesiredVolume => CinemaVolume.Local.HasPreference
		? CinemaBilibiliSync.Quantize( CinemaVolume.Local.Percent ) : 0;

	bool MatchesPage => _surface is { } web && web.Url == _url &&
		web.Size.x == 1600 && web.Size.y == 900 && web.ScaleFactor == 2 &&
		!string.IsNullOrWhiteSpace( web.PageTitle );

	public void Open( string url )
	{
		Close();
		if ( !url.StartsWith( "https://player.bilibili.com/player.html?", StringComparison.Ordinal ) ) return;
		_url = url;
		_sync = new CinemaBilibiliSync();
		Navigations++;
	}

	public void Close()
	{
		if ( _surface is not null ) _surface.OnTexture -= ReadFrame;
		_surface = null;
		_url = null;
		_paused = _seekPending = _calibrated = _recognized = false;
		_frame = _seen = _width = _seekSteps = _downToZero = _level = 0;
		_nextSample = _holdUntil = _nextKey = _unfreezeAt = 0;
		Estimate = null;
	}

	// Read only the rail from the frame already supplied to the WebPanel.
	// Avoid a GPU readback or a full copy of the video texture.
	void ReadFrame( ReadOnlySpan<byte> bytes, Vector2 size )
	{
		_width = size.x == 1600 && size.y == 900 ? CinemaBilibiliSync.ReadProgress( bytes ) : 0;
		_frame++;
	}

	void Key( uint key )
	{
		_surface.TellKey( key, KeyboardModifiers.None, true );
		_surface.TellKey( key, KeyboardModifiers.None, false );
	}

	public void Hold( float seconds )
	{
		if ( !MatchesPage || _paused || Holding || !float.IsFinite( seconds ) || seconds is < 0.1f or > 4f ) return;
		_holdUntil = Time.Now + seconds;
		_surface.InBackgroundMode = true;
		_sync.Reset( Time.Now, seconds + 1 );
	}

	void UpdateVolume( double now )
	{
		var requested = DesiredVolume;
		if ( !_calibrated && _downToZero == 0 )
		{
			if ( requested == 0 ) return; // The embed always opens muted.
			// Its saved gain is unknown even when muted. Pause before lowering
			// it, otherwise the first Down can briefly expose a high volume.
			_downToZero = 11;
			_surface.InBackgroundMode = true;
			_nextKey = now + 0.14;
		}
		if ( now < _nextKey ) return;
		if ( _downToZero > 0 )
		{
			Key( Down );
			_calibrated = --_downToZero == 0;
			_unfreezeAt = now + 0.14;
		}
		else if ( _level != requested )
		{
			var up = _level < requested;
			Key( up ? Up : Down );
			_level += up ? CinemaBilibiliSync.VolumeStep : -CinemaBilibiliSync.VolumeStep;
		}
		else return;
		_nextKey = now + 0.045;
	}

	// False asks the caller to re-open at t= for a large or unmeasurable explicit seek.
	public bool Update( WebSurface surface, CinemaSnapshot snap, bool seek )
	{
		var now = Time.Now;
		var paused = !snap.IsPlaying;
		if ( seek || _paused != paused )
		{
			_paused = paused;
			_seekPending |= seek || _seekSteps != 0;
			_holdUntil = 0;
			_seekSteps = 0;
			_sync.Reset( now, 1 );
		}
		if ( surface is null || _url is null ) return true;
		if ( _surface != surface )
		{
			if ( _surface is not null ) return false;
			_surface = surface;
			surface.OnTexture += ReadFrame;
		}

		if ( _frame != _seen )
		{
			_seen = _frame;
			_lastFrameAt = now;
		}
		// A hidden rail invalidates time readings. Once identified, the same
		// page can still be muted without requiring a visible progress bar.
		var matches = MatchesPage;
		if ( matches && _width > 0 ) _recognized = true;
		if ( matches && _recognized ) UpdateVolume( now );
		var fresh = matches && _width > 0 && (surface.InBackgroundMode || now - _lastFrameAt < 2);
		if ( !fresh )
		{
			Estimate = null;
			_sync.Reset( now );
		}
		else
		{
			Estimate = CinemaBilibiliSync.Estimate( _width, snap.Duration );
		}

		// One owner for all pause reasons. Expiring a local hold must never
		// resume a film paused by the host, including during volume calibration.
		bool background = _paused || Holding || now < _unfreezeAt || (_downToZero > 0 && matches);
		if ( surface.InBackgroundMode != background ) surface.InBackgroundMode = background;
		if ( background ) return true;

		var clock = CinemaClientState.GetPosition();
		if ( _seekPending )
		{
			_seekPending = false;
			if ( !Estimate.HasValue || MathF.Abs( clock - Estimate.Value ) > 15 ) return false;
			_seekSteps = (int)MathF.Round( (clock - Estimate.Value) / CinemaBilibiliSync.SeekSeconds );
		}
		if ( !fresh )
		{
			_seekSteps = 0;
			return true;
		}
		if ( _seekSteps == 0 && now >= _nextSample )
		{
			_nextSample = now + 0.35;
			var correction = _sync.Observe( _width, snap.Duration, clock, now );
			_seekSteps = correction.Steps;
			if ( _seekSteps != 0 || correction.Hold > 0 ) Corrections++;
			if ( correction.Hold > 0 ) Hold( correction.Hold );
		}
		if ( _seekSteps != 0 && now >= _nextKey )
		{
			Key( _seekSteps > 0 ? Right : Left );
			_seekSteps -= Math.Sign( _seekSteps );
			_nextKey = now + 0.12;
			_sync.Reset( now, 2.5 );
		}
		return true;
	}
}
