/// <summary>Browser measurements are approximate. Only adjust the local viewer.</summary>
public sealed class CinemaBilibiliSync
{
	public const int RailWidth = 1552;
	public const int SeekSeconds = 5;
	public const int VolumeStep = 10;

	public static int Quantize( int percent ) =>
		(Math.Clamp( percent, 0, 100 ) + VolumeStep / 2) / VolumeStep * VolumeStep;

	// Desktop player, 1600x900 BGRA frame. Require the cyan prefix on both
	// center rows of the progress rail. A missing rail is never position zero.
	public static int ReadProgress( ReadOnlySpan<byte> frame )
	{
		if ( frame.Length != 1600 * 900 * 4 ) return 0;
		static bool Cyan( ReadOnlySpan<byte> data, int i ) =>
			data[i] > 175 && data[i + 1] is >= 135 and <= 195 && data[i + 2] < 35;
		var start = (749 * 1600 + 24) * 4;
		int width = 0;
		while ( width < RailWidth )
		{
			var i = start + width * 4;
			if ( !Cyan( frame, i ) || !Cyan( frame, i + 1600 * 4 ) ) break;
			width++;
		}
		return width is >= 2 and < RailWidth ? width : 0;
	}

	public static float? Estimate( int width, float duration ) =>
		width is >= 2 and < RailWidth && duration > 0 && float.IsFinite( duration )
			? (width + 0.5f) * duration / RailWidth : null;

	int _previous;
	int _direction;
	double _settleUntil;
	double _windowEnd;
	int _adjustments;

	public void Reset( double now, double settle = 0 )
	{
		_previous = _direction = 0;
		_settleUntil = now + settle;
	}

	// Require consecutive moving samples on the same side of the clock.
	// After a seek, measure the residual again before deciding on a short hold.
	public (int Steps, float Hold) Observe( int width, float duration, float target, double now )
	{
		if ( now < _settleUntil ) return default;
		var position = Estimate( width, duration );
		if ( !position.HasValue || !float.IsFinite( target ) || target < 0 ||
			target >= duration - 3 || position.Value >= duration - 2 )
		{
			Reset( now );
			return default;
		}
		if ( width == _previous ) return default;
		if ( _previous == 0 || width < _previous )
		{
			_previous = width;
			_direction = 0;
			return default;
		}
		_previous = width;
		var drift = position.Value - target;
		var tolerance = Math.Max( 0.75f, 1.3f * duration / RailWidth );
		var direction = drift > tolerance ? 1 : drift < -Math.Max( 1.25f, tolerance ) ? -1 : 0;
		if ( direction == 0 || direction != _direction )
		{
			_direction = direction;
			return default;
		}

		// Back off on incorrect metadata or a player that ignores shortcuts.
		if ( now >= _windowEnd )
		{
			_windowEnd = now + 15;
			_adjustments = 0;
		}
		if ( _adjustments >= 3 )
		{
			Reset( now, _windowEnd - now );
			return default;
		}
		_adjustments++;
		if ( drift > 0 && drift <= 4f )
		{
			Reset( now, drift + 1 );
			return (0, drift);
		}
		// Bound recovery, even if duration metadata is inaccurate or a page stalls.
		var count = Math.Clamp( (int)MathF.Round( MathF.Abs( drift ) / SeekSeconds ), 1, 2 );
		Reset( now, 2.5 );
		return (-direction * count, 0);
	}
}
