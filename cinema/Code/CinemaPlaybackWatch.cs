/// <summary>Per-attempt native decoder watchdog. Pausing and seeking are not buffering.</summary>
public sealed class CinemaPlaybackWatch
{
	double _deadline;
	float _lastTime;
	bool _started;

	public void Reset( double now )
	{
		_started = false;
		_lastTime = 0f;
		_deadline = now + 15;
	}

	public bool TimedOut( double now, bool playing, bool loaded, float seconds )
	{
		if ( !playing )
		{
			_deadline = now + (_started ? 12 : 15);
			return false;
		}

		if ( loaded && float.IsFinite( seconds ) && (!_started || MathF.Abs( seconds - _lastTime ) >= 0.05f) )
		{
			_started = true;
			_lastTime = seconds;
			_deadline = now + 12;
		}
		return now >= _deadline;
	}

	public static bool NeedsCorrection( float actual, float target, float duration ) =>
		float.IsFinite( actual ) && (duration <= 0 || target < duration - 0.5f) && MathF.Abs( actual - target ) > 0.65f;
}
