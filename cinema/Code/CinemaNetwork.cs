/// <summary>
/// Client-side projection of the theater snapshot, plus a smooth local playback clock.
/// </summary>
public static class CinemaClientState
{
	static readonly object Sync = new();
	static CinemaSnapshot _current = new();
	static float _anchorPosition;
	static double _anchorLocalTime;
	static bool _hasSnapshot;
	public static int ResyncSerial { get; private set; }

	[ConCmd( "cinema_resync", Help = "Realign this screen to the latest theater clock." )]
	public static void Resync() => ResyncSerial++;

	public static CinemaSnapshot Current
	{
		get
		{
			lock ( Sync )
				return _current;
		}
	}

	public static bool HasSnapshot
	{
		get
		{
			lock ( Sync )
				return _hasSnapshot;
		}
	}

	public static void Reset()
	{
		lock ( Sync )
		{
			_current = new CinemaSnapshot();
			_anchorPosition = 0f;
			_anchorLocalTime = 0;
			_hasSnapshot = false;
		}
	}

	public static void Apply( string json )
	{
		if ( string.IsNullOrWhiteSpace( json ) )
			return;

		try
		{
			var snap = Sandbox.Json.Deserialize<CinemaSnapshot>( json );
			if ( snap is null )
				return;

			snap.Queue ??= new List<CinemaQueueItem>();
			snap.SkipVoters ??= new List<ulong>();
			snap.AdminViewers ??= new List<ulong>();

			lock ( Sync )
			{
				if ( _hasSnapshot && snap.Sequence <= _current.Sequence )
					return;

				// Estimate transit time from the round trip, without comparing machine clocks.
				var latency = Networking.IsHost ? 0f : Math.Clamp( (Connection.Host?.Ping ?? 0) * 0.0005f, 0f, 1f );
				var position = snap.Position + (snap.IsPlaying ? latency : 0f);
				if ( _hasSnapshot && snap.CurrentId == _current.CurrentId && snap.IsPlaying && _current.IsPlaying &&
					snap.SeekSerial == _current.SeekSerial )
				{
					var predicted = _anchorPosition + (float)(Time.Now - _anchorLocalTime);
					var error = position - predicted;
					if ( MathF.Abs( error ) > 1.5f )
						ResyncSerial++;
					else
						position = predicted + error * 0.25f;
				}
				_current = snap;
				_anchorPosition = position;
				_anchorLocalTime = Time.Now;
				_hasSnapshot = true;
			}
		}
		catch ( Exception e )
		{
			Log.Warning( $"[Cinema] Failed to read theater snapshot: {e.Message}" );
		}
	}

	/// <summary>
	/// Interpolated playback position in seconds, based on the latest server snapshot.
	/// </summary>
	public static float GetPosition()
	{
		lock ( Sync )
		{
			if ( !_current.HasMedia )
				return 0f;

			if ( !_current.IsPlaying )
				return _current.Position;

			var p = _anchorPosition + (float)( Time.Now - _anchorLocalTime );
			if ( _current.Duration > 0f )
				p = MathF.Min( p, _current.Duration );

			return MathF.Max( 0f, p );
		}
	}
}

/// <summary>
/// Small piece of client UI state shared by the HUD and the camera controller.
/// </summary>
public static class CinemaUiState
{
	public static bool MenuOpen { get; set; } = true;
}

/// <summary>
/// Network boundary. Clients call the [Rpc.Host] methods; the server validates and answers with a snapshot broadcast.
/// </summary>
public static partial class CinemaRpc
{
	static CinemaTheater Theater => CinemaBootstrap.Instance?.Theater;

	[ConCmd( "cinema_duration", Help = "Admin: set current film length in seconds when metadata is unavailable." )]
	public static void SetDuration( int seconds ) => SetDurationRpc( CinemaClientState.Current.CurrentId, seconds );

	[Rpc.Host]
	public static void SetDurationRpc( int itemId, int seconds )
	{
		if ( Networking.IsHost )
			Theater?.SetDuration( Rpc.Caller, itemId, seconds );
	}

	[Rpc.Host]
	public static void RequestVideoRpc( string url, string title )
	{
		if ( !Networking.IsHost )
			return;

		Theater?.RequestVideo( Rpc.Caller, url, title );
	}

	[Rpc.Host]
	public static void VoteSkipRpc()
	{
		if ( !Networking.IsHost )
			return;

		Theater?.VoteSkip( Rpc.Caller );
	}

	[Rpc.Host]
	public static void ForceSkipRpc()
	{
		if ( !Networking.IsHost )
			return;

		Theater?.ForceSkip( Rpc.Caller );
	}

	[Rpc.Host]
	public static void SetPausedRpc( bool paused )
	{
		if ( !Networking.IsHost )
			return;

		Theater?.SetPaused( Rpc.Caller, paused );
	}

	[Rpc.Host]
	public static void SeekByRpc( float deltaSeconds )
	{
		if ( !Networking.IsHost )
			return;

		Theater?.SeekBy( Rpc.Caller, deltaSeconds );
	}

	[Rpc.Host]
	public static void RemoveQueueItemRpc( int id )
	{
		if ( !Networking.IsHost )
			return;

		Theater?.RemoveQueueItem( Rpc.Caller, id );
	}

	[Rpc.Host]
	public static void SetQueueLockedRpc( bool locked )
	{
		if ( !Networking.IsHost )
			return;

		Theater?.SetQueueLocked( Rpc.Caller, locked );
	}

	[Rpc.Host]
	public static void ClearQueueRpc()
	{
		if ( !Networking.IsHost )
			return;

		Theater?.ClearQueue( Rpc.Caller );
	}

	[Rpc.Host]
	public static void RequestSyncRpc()
	{
		if ( !Networking.IsHost )
			return;

		Theater?.BroadcastState();
	}

	[Rpc.Host]
	public static void ReportMediaLoadedRpc( int itemId, float duration )
	{
		if ( !Networking.IsHost ) return;
		Theater?.ReportMediaLoaded( Rpc.Caller, itemId, duration );
	}

	[Rpc.Host]
	public static void ReportMediaFinishedRpc( int itemId, int seekSerial )
	{
		if ( !Networking.IsHost ) return;
		Theater?.ReportMediaFinished( Rpc.Caller, itemId, seekSerial );
	}

	[Rpc.Host]
	public static void ReportMediaFailedRpc( int itemId )
	{
		if ( !Networking.IsHost ) return;
		Theater?.ReportMediaFailed( Rpc.Caller, itemId );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void SnapshotRpc( string json )
	{
		CinemaClientState.Apply( json );
	}
}
