using System.Net;

/// <summary>
/// Server-authoritative theater state: current film, playback clock, queue, skip votes, permissions and settings.
/// Only lives on the host / dedicated server. Clients receive read-only snapshots over RPC.
/// </summary>
public sealed class CinemaTheater
{
	sealed class Viewer
	{
		public ulong SteamId;
		public string Name = "";
		public bool IsAdmin;
	}

	readonly string _lobbyName;
	readonly int _maxPlayers;
	readonly List<CinemaQueueItem> _queue = new();
	readonly Dictionary<ulong, Viewer> _viewers = new();
	readonly HashSet<ulong> _skipVotes = new();
	readonly HashSet<ulong> _mediaFailures = new();
	readonly HashSet<ulong> _mediaFinished = new();

	CinemaQueueItem _current;
	float _position;
	double _anchorTime;
	bool _isPlaying;
	bool _queueLocked;
	int _nextId = 1;
	int _seekSerial;
	long _sequence;
	int _noticeSerial;
	string _noticeKey = "";
	Dictionary<string, string> _noticeArgs = new();
	string _noticeTone = "info";
	double _nextSyncAt;

	public CinemaTheater( string lobbyName, int maxPlayers )
	{
		_lobbyName = string.IsNullOrWhiteSpace( lobbyName ) ? "S&box Cinema" : lobbyName.Trim();
		_maxPlayers = Math.Max( 1, maxPlayers );
	}

	public void Initialize()
	{
		Log.Info( $"[Cinema] Theater '{_lobbyName}' initialized (maxPlayers={_maxPlayers}, skipRatio={CinemaConfig.SafeSkipRatio:0.00}, queueLimit={CinemaConfig.SafeQueueLimit}, sync={CinemaConfig.SafeSyncInterval:0.00}s)." );
		BroadcastState();
	}

	// ---------------------------------------------------------------------
	// Clock
	// ---------------------------------------------------------------------

	float PositionNow
	{
		get
		{
			if ( _current is null )
				return 0f;

			if ( !_isPlaying )
				return _position;

			var p = _position + (float)( Time.Now - _anchorTime );
			if ( _current.Duration > 0f )
				p = MathF.Min( p, _current.Duration );

			return MathF.Max( 0f, p );
		}
	}

	public void Tick()
	{
		if ( _current is not null && _isPlaying &&
			PositionNow >= ( _current.Duration > 0f ? _current.Duration : CinemaConfig.SafeMaxDuration ) - 0.01f )
		{
			var finished = _current.Title;
			AdvanceToNext( auto: true );
			SetNotice( "cinema.notice.finished", "success", ("title", finished) );
			BroadcastState();
			Log.Info( $"[Cinema] Auto-advanced after finishing '{finished}'. Now playing: '{_current?.Title ?? "(nothing)"}'." );
		}

		if ( Time.Now >= _nextSyncAt )
			BroadcastState();
	}

	void StartCurrent( CinemaQueueItem item )
	{
		_current = item;
		_position = 0f;
		_anchorTime = Time.Now;
		_isPlaying = true;
		_seekSerial++;
		_skipVotes.Clear();
		_mediaFailures.Clear();
		_mediaFinished.Clear();
	}

	async Task LoadBilibiliAsync( CinemaQueueItem item )
	{
		try
		{
			var metadata = await CinemaBilibili.Parse( new Uri( item.Url ) ).LoadAsync();
			if ( CinemaBootstrap.Instance?.Theater != this || !Networking.IsHost || (_current != item && !_queue.Contains( item )) )
				return;
			item.Title = CinemaText.DeriveTitle( metadata.Title, item.Url );
			item.BilibiliCid = metadata.Cid;
			item.Cover = metadata.Cover;
			if ( item.Duration <= 0f )
				item.Duration = Math.Min( metadata.Duration, CinemaConfig.SafeMaxDuration );
			BroadcastState();
		}
		catch ( Exception e )
		{
			Log.Warning( $"[Cinema] Bilibili metadata unavailable; retaining embedded playback with server limit: {e.Message}" );
		}
	}

	public void SetDuration( Connection caller, int itemId, int seconds )
	{
		if ( !Networking.IsHost || _current?.Id != itemId || ViewerOf( caller )?.IsAdmin != true ||
			seconds < 1 || seconds > CinemaConfig.SafeMaxDuration )
			return;
		_current.Duration = seconds;
		_position = Math.Min( PositionNow, seconds );
		_anchorTime = Time.Now;
		BroadcastState();
	}

	void AdvanceToNext( bool auto )
	{
		_skipVotes.Clear();

		if ( _queue.Count > 0 )
		{
			var next = _queue[0];
			_queue.RemoveAt( 0 );
			StartCurrent( next );
			return;
		}

		_current = null;
		_position = 0f;
		_isPlaying = false;
		_seekSerial++;
		_mediaFailures.Clear();
		_mediaFinished.Clear();
	}

	// ---------------------------------------------------------------------
	// Viewers and permissions
	// ---------------------------------------------------------------------

	public void Join( Connection connection )
	{
		if ( connection is null )
			return;

		var steamId = SteamIdOf( connection );
		var isAdmin = HasAdminAccess( connection );
		_viewers[steamId] = new Viewer
		{
			SteamId = steamId,
			Name = CleanName( connection.DisplayName ),
			IsAdmin = isAdmin
		};

		SetNotice( "cinema.notice.joined", "info", ("name", CleanName( connection.DisplayName )) );
		Log.Info( $"[Cinema] Viewer joined: {CleanName( connection.DisplayName )} ({steamId}) admin={isAdmin}; total viewers={_viewers.Count}." );
		BroadcastState();
	}

	public void Leave( Connection connection )
	{
		if ( connection is null )
			return;

		var steamId = SteamIdOf( connection );
		_viewers.Remove( steamId );
		_skipVotes.Remove( steamId );
		_mediaFailures.Remove( steamId );
		_mediaFinished.Remove( steamId );
		SetNotice( "cinema.notice.left", "info", ("name", CleanName( connection.DisplayName )) );
		Log.Info( $"[Cinema] Viewer left: {CleanName( connection.DisplayName )} ({steamId}); total viewers={_viewers.Count}." );
		CheckSkipVoteThreshold();
		CheckReports();
		BroadcastState();
	}

	static ulong SteamIdOf( Connection connection ) => (ulong)connection.SteamId;

	static string CleanName( string name )
	{
		var clean = CinemaText.CleanSingleLine( name, 40 );
		return string.IsNullOrWhiteSpace( clean ) ? "Viewer" : clean;
	}

	static bool HasAdminAccess( Connection connection )
	{
		if ( connection is null )
			return false;

		// Host of a listen server / editor play session.
		if ( connection == Connection.Host )
			return true;

		// Permissions configured in the dedicated server's config/users.json.
		foreach ( var claim in new[] { "cinema_admin", "ban", "kick", "restart" } )
		{
			if ( connection.HasPermission( claim ) )
				return true;
		}

		// Explicit fallback list on the command line: +cinema_admin_steamids "7656119...,..."
		var raw = CinemaConfig.AdminSteamIds ?? "";
		foreach ( var part in raw.Split( new[] { ',', ';', ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries ) )
		{
			if ( ulong.TryParse( part.Trim(), out var id ) && id == SteamIdOf( connection ) )
				return true;
		}

		return false;
	}

	Viewer ViewerOf( Connection connection )
	{
		if ( connection is null )
			return null;

		_viewers.TryGetValue( SteamIdOf( connection ), out var viewer );
		return viewer;
	}

	// ---------------------------------------------------------------------
	// Server-side actions (called from RPC handlers)
	// ---------------------------------------------------------------------

	public void RequestVideo( Connection caller, string url, string title )
	{
		if ( !Networking.IsHost )
			return;

		var viewer = ViewerOf( caller );
		if ( viewer is null )
			return;

		var reasonKey = CinemaText.ValidateUrlReasonKey( url );
		if ( reasonKey is not null )
		{
			NotifyError( viewer, reasonKey, ("name", viewer.Name) );
			return;
		}

		url = url.Trim();
		var provider = CinemaText.ProviderName( url );
		if ( provider == "bilibili" )
			url = CinemaBilibili.Parse( new Uri( url ) ).CanonicalUrl;
		var comparison = provider == "bilibili" ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
		title = CinemaText.DeriveTitle( title, url );

		if ( _queueLocked && !viewer.IsAdmin )
		{
			NotifyError( viewer, "cinema.notice.queue_locked", ("name", viewer.Name) );
			return;
		}

		if ( _queue.Count >= CinemaConfig.SafeQueueLimit )
		{
			NotifyError( viewer, "cinema.notice.queue_full", ("name", viewer.Name) );
			return;
		}

		if ( string.Equals( _current?.Url, url, comparison ) )
		{
			NotifyError( viewer, "cinema.notice.already_playing", ("name", viewer.Name) );
			return;
		}

		if ( _queue.Any( x => string.Equals( x.Url, url, comparison ) ) )
		{
			NotifyError( viewer, "cinema.notice.already_queued", ("name", viewer.Name) );
			return;
		}

		// Playback length comes from the host lookup or the native decoder, not the request.
		var item = new CinemaQueueItem
		{
			Id = _nextId++,
			Title = title,
			Url = url,
			Provider = provider,
			Requester = viewer.Name,
			RequesterId = viewer.SteamId,
			Duration = 0f
		};

		if ( _current is null )
		{
			StartCurrent( item );
			SetNotice( "cinema.notice.started", "success", ("name", viewer.Name), ("title", item.Title) );
			Log.Info( $"[Cinema] {viewer.Name} started '{item.Title}' ({url}) duration={( item.Duration > 0 ? item.Duration.ToString( "0" ) + "s" : "unknown" )}." );
		}
		else
		{
			_queue.Add( item );
			SetNotice( "cinema.notice.queued", "success", ("name", viewer.Name), ("position", _queue.Count.ToString()), ("title", item.Title) );
			Log.Info( $"[Cinema] {viewer.Name} queued '{item.Title}' ({url}) at position {_queue.Count}." );
		}

		if ( provider == "bilibili" )
			_ = LoadBilibiliAsync( item );

		BroadcastState();
	}

	public void ReportMediaLoaded( Connection caller, int itemId, float duration )
	{
		if ( !Networking.IsHost || ViewerOf( caller ) is null || _current is null || _current.Id != itemId )
			return;
		if ( _current.Provider != "direct" || !float.IsFinite( duration ) || duration < 0f )
			return;

		_mediaFailures.Remove( SteamIdOf( caller ) );
		_mediaFinished.Remove( SteamIdOf( caller ) );
		if ( _current.Duration > 0f || duration < 1f )
			return;

		_current.Duration = Math.Min( duration, CinemaConfig.SafeMaxDuration );
		Log.Info( $"[Cinema] Media duration reported by {CleanName( caller.DisplayName )} for '{_current.Title}': {duration:0.0}s." );
		BroadcastState();
	}

	public void ReportMediaFailed( Connection caller, int itemId )
	{
		if ( !Networking.IsHost || ViewerOf( caller ) is null || _current is null || _current.Id != itemId )
			return;
		if ( _current.Provider != "direct" ) return;
		var viewer = ViewerOf( caller );
		if ( viewer is null || !_mediaFailures.Add( viewer.SteamId ) )
			return;

		_mediaFinished.Remove( viewer.SteamId );
		SetNotice( "cinema.notice.media_failed", "warning", ("name", viewer.Name), ("title", _current.Title) );
		Log.Warning( $"[Cinema] {viewer.Name} reported playback failure for '{_current.Title}' ({_mediaFailures.Count}/{_viewers.Count} viewers)." );
		CheckReports();
		BroadcastState();
	}

	void CheckReports()
	{
		if ( _viewers.Count == 0 || _current?.Provider != "direct" ) return;
		if ( _mediaFailures.Count == _viewers.Count )
		{
			var skipped = _current.Title;
			AdvanceToNext( auto: false );
			SetNotice( "cinema.notice.media_failed_all", "error", ("title", skipped) );
			Log.Warning( $"[Cinema] All viewers failed to load '{skipped}', advanced to the next item." );
		}
		else if ( _isPlaying && _current.Duration <= 0f && _mediaFinished.Count + _mediaFailures.Count == _viewers.Count )
		{
			FinishCurrent();
		}
	}

	public void ReportMediaFinished( Connection caller, int itemId, int seekSerial )
	{
		if ( !Networking.IsHost || ViewerOf( caller ) is null || _current is null || _current.Id != itemId )
			return;
		if ( !_isPlaying || _current.Provider != "direct" || seekSerial != _seekSerial )
			return;

		if ( _current.Duration > 0f )
		{
			if ( PositionNow < _current.Duration - 2f ) return;
			FinishCurrent();
		}
		else
		{
			var id = SteamIdOf( caller );
			if ( !_mediaFinished.Add( id ) ) return;
			_mediaFailures.Remove( id );
			CheckReports();
		}
		BroadcastState();
	}

	void FinishCurrent()
	{
		var finished = _current.Title;
		AdvanceToNext( auto: false );
		SetNotice( "cinema.notice.finished", "success", ("title", finished) );
		Log.Info( $"[Cinema] Media client reported completion for '{finished}'. Now playing: '{_current?.Title ?? "(nothing)"}'." );
	}

	public void VoteSkip( Connection caller )
	{
		if ( !Networking.IsHost )
			return;

		var viewer = ViewerOf( caller );
		if ( viewer is null )
			return;

		if ( _current is null )
		{
			NotifyError( viewer, "cinema.notice.nothing_playing", ("name", viewer.Name) );
			return;
		}

		if ( viewer.IsAdmin )
		{
			ForceSkip( caller );
			return;
		}

		if ( !_skipVotes.Add( viewer.SteamId ) )
		{
			_skipVotes.Remove( viewer.SteamId );
			SetNotice( "cinema.notice.vote_removed", "info" );
			BroadcastState();
			return;
		}

		var needed = SkipNeeded();
		var votes = _skipVotes.Count;
		if ( votes >= needed )
		{
			var skipped = _current.Title;
			AdvanceToNext( auto: false );
			SetNotice( "cinema.notice.vote_passed", "success", ("votes", votes.ToString()), ("needed", needed.ToString()), ("title", skipped) );
			Log.Info( $"[Cinema] Vote skip passed for '{skipped}' ({votes}/{needed}). Now playing: '{_current?.Title ?? "(nothing)"}'." );
		}
		else
		{
			SetNotice( "cinema.notice.skip_vote", "warning", ("name", viewer.Name), ("votes", votes.ToString()), ("needed", needed.ToString()) );
		}

		BroadcastState();
	}

	void CheckSkipVoteThreshold()
	{
		if ( _current is null || _skipVotes.Count < SkipNeeded() )
			return;
		var skipped = _current.Title;
		var votes = _skipVotes.Count;
		var needed = SkipNeeded();
		AdvanceToNext( auto: false );
		SetNotice( "cinema.notice.vote_passed", "success", ("votes", votes.ToString()), ("needed", needed.ToString()), ("title", skipped) );
		Log.Info( $"[Cinema] Vote skip passed after viewer count changed for '{skipped}' ({votes}/{needed})." );
	}

	public void ForceSkip( Connection caller )
	{
		if ( !Networking.IsHost )
			return;

		var viewer = ViewerOf( caller );
		if ( viewer is null )
			return;

		if ( !viewer.IsAdmin )
		{
			NotifyError( viewer, "cinema.notice.admin_only_skip", ("name", viewer.Name) );
			return;
		}

		if ( _current is null )
		{
			NotifyError( viewer, "cinema.notice.nothing_playing", ("name", viewer.Name) );
			return;
		}

		var skipped = _current.Title;
		AdvanceToNext( auto: false );
		SetNotice( "cinema.notice.skipped", "warning", ("name", viewer.Name), ("title", skipped) );
		Log.Info( $"[Cinema] {viewer.Name} force-skipped '{skipped}'. Now playing: '{_current?.Title ?? "(nothing)"}'." );
		BroadcastState();
	}

	public void SetPaused( Connection caller, bool paused )
	{
		if ( !Networking.IsHost )
			return;

		var viewer = ViewerOf( caller );
		if ( !RequireAdmin( caller, "cinema.notice.admin_only_pause" ) )
			return;

		if ( _current is null )
		{
			NotifyError( viewer, "cinema.notice.nothing_playing", ("name", viewer.Name) );
			return;
		}

		if ( paused == !_isPlaying )
			return;

		if ( paused )
		{
			_position = PositionNow;
			_isPlaying = false;
		}
		else
		{
			_anchorTime = Time.Now;
			_isPlaying = true;
		}

		SetNotice( paused ? "cinema.notice.paused" : "cinema.notice.resumed", paused ? "warning" : "success", ("name", viewer.Name), ("title", _current.Title) );
		Log.Info( $"[Cinema] {viewer.Name} {( paused ? "paused" : "resumed" )} '{_current.Title}'." );
		if ( !paused ) CheckReports();
		BroadcastState();
	}

	public void SeekBy( Connection caller, float deltaSeconds )
	{
		if ( !Networking.IsHost )
			return;

		var viewer = ViewerOf( caller );
		if ( !RequireAdmin( caller, "cinema.notice.admin_only_seek" ) )
			return;

		if ( _current is null )
		{
			NotifyError( viewer, "cinema.notice.nothing_playing", ("name", viewer.Name) );
			return;
		}

		if ( !float.IsFinite( deltaSeconds ) ) return;
		deltaSeconds = Math.Clamp( deltaSeconds, -600f, 600f );
		var nowPos = PositionNow;
		var maxPos = _current.Duration > 0f ? _current.Duration : CinemaConfig.SafeMaxDuration;
		var target = Math.Clamp( nowPos + deltaSeconds, 0f, maxPos );

		_mediaFinished.Clear();
		_position = target;
		_anchorTime = Time.Now;
		_seekSerial++;

		SetNotice( "cinema.notice.seeked", "warning", ("name", viewer.Name), ("title", _current.Title), ("time", CinemaText.FormatTime( target )) );
		Log.Info( $"[Cinema] {viewer.Name} seeked '{_current.Title}' to {CinemaText.FormatTime( target )}." );
		BroadcastState();
	}

	public void RemoveQueueItem( Connection caller, int id )
	{
		if ( !Networking.IsHost )
			return;

		var viewer = ViewerOf( caller );
		if ( viewer is null )
			return;

		var item = _queue.FirstOrDefault( x => x.Id == id );
		if ( item is null )
		{
			NotifyError( viewer, "cinema.notice.not_in_queue", ("name", viewer.Name) );
			return;
		}

		if ( !viewer.IsAdmin && item.RequesterId != viewer.SteamId )
		{
			NotifyError( viewer, "cinema.notice.only_own", ("name", viewer.Name) );
			return;
		}

		_queue.Remove( item );
		SetNotice( "cinema.notice.removed", "warning", ("name", viewer.Name), ("title", item.Title) );
		Log.Info( $"[Cinema] {viewer.Name} removed '{item.Title}' from the queue." );
		BroadcastState();
	}

	public void SetQueueLocked( Connection caller, bool locked )
	{
		if ( !Networking.IsHost )
			return;

		var viewer = ViewerOf( caller );
		if ( !RequireAdmin( caller, "cinema.notice.admin_only_lock" ) )
			return;

		if ( _queueLocked == locked )
			return;

		_queueLocked = locked;
		SetNotice( _queueLocked ? "cinema.notice.queue_locked_by" : "cinema.notice.queue_unlocked_by", _queueLocked ? "warning" : "success", ("name", viewer.Name) );
		Log.Info( $"[Cinema] {viewer.Name} {(_queueLocked ? "locked" : "unlocked")} the queue." );
		BroadcastState();
	}

	public void ClearQueue( Connection caller )
	{
		if ( !Networking.IsHost )
			return;

		var viewer = ViewerOf( caller );
		if ( !RequireAdmin( caller, "cinema.notice.admin_only_clear" ) )
			return;

		if ( _queue.Count == 0 )
		{
			NotifyError( viewer, "cinema.notice.already_empty", ("name", viewer.Name) );
			return;
		}

		var count = _queue.Count;
		_queue.Clear();
		SetNotice( "cinema.notice.cleared", "warning", ("name", viewer.Name), ("count", count.ToString()) );
		Log.Info( $"[Cinema] {viewer.Name} cleared {count} queued film(s)." );
		BroadcastState();
	}

	bool RequireAdmin( Connection caller, string deniedNoticeKey )
	{
		var viewer = ViewerOf( caller );
		if ( viewer is null )
			return false;

		if ( viewer.IsAdmin )
			return true;

		NotifyError( viewer, deniedNoticeKey, ("name", viewer.Name) );
		return false;
	}

	/// <summary>
	/// Sets a language-neutral notice: localization key + named arguments + semantic tone. Every client resolves the
	/// phrase in its own selected language, so server-side gameplay never depends on the server operator's locale.
	/// </summary>
	void SetNotice( string key, string tone, params (string Key, string Value)[] args )
	{
		_noticeKey = key;
		_noticeTone = tone;
		_noticeArgs = new Dictionary<string, string>();

		if ( args is not null )
		{
			foreach ( var arg in args )
				_noticeArgs[arg.Key] = arg.Value ?? "";
		}

		_noticeSerial++;
	}

	void NotifyError( Viewer viewer, string key, params (string Key, string Value)[] args )
	{
		SetNotice( key, "error", args );
		BroadcastState();
	}

	int SkipNeeded()
	{
		var viewers = Math.Max( 1, _viewers.Count );
		return Math.Max( 1, (int)Math.Ceiling( viewers * CinemaConfig.SafeSkipRatio ) );
	}

	// ---------------------------------------------------------------------
	// Snapshot
	// ---------------------------------------------------------------------

	public CinemaSnapshot BuildSnapshot()
	{
		var snap = new CinemaSnapshot
		{
			Sequence = ++_sequence,
			TheaterName = _lobbyName,
			HasMedia = _current is not null,
			CurrentId = _current?.Id ?? 0,
			Title = _current?.Title ?? "",
			Url = _current?.Url ?? "",
			Provider = _current?.Provider ?? "direct",
			BilibiliCid = _current?.BilibiliCid ?? 0,
			Cover = _current?.Cover ?? "",
			Requester = _current?.Requester ?? "",
			Duration = _current?.Duration ?? 0f,
			Position = PositionNow,
			IsPlaying = _current is not null && _isPlaying,
			QueueLocked = _queueLocked,
			ViewerCount = _viewers.Count,
			SkipVotes = _skipVotes.Count,
			SkipNeeded = SkipNeeded(),
			AdminViewers = _viewers.Values.Where( x => x.IsAdmin ).Select( x => x.SteamId ).ToList(),
			SkipVoters = _skipVotes.ToList(),
			Queue = _queue.Select( x => new CinemaQueueItem
			{
				Id = x.Id,
				Title = x.Title,
				Url = x.Url,
				Provider = x.Provider,
				BilibiliCid = x.BilibiliCid,
				Cover = x.Cover,
				Requester = x.Requester,
				RequesterId = x.RequesterId,
				Duration = x.Duration
			} ).ToList(),
			SeekSerial = _seekSerial,
			NoticeKey = _noticeKey,
			NoticeArgs = new Dictionary<string, string>( _noticeArgs ),
			NoticeTone = _noticeTone,
			NoticeSerial = _noticeSerial
		};

		return snap;
	}

	public void BroadcastState()
	{
		_nextSyncAt = Time.Now + CinemaConfig.SafeSyncInterval;

		if ( !Networking.IsHost )
			return;

		try
		{
			var json = Sandbox.Json.Serialize( BuildSnapshot() );
			CinemaRpc.SnapshotRpc( json );
		}
		catch ( Exception e )
		{
			Log.Warning( $"[Cinema] Failed to broadcast theater state: {e.Message}" );
		}
	}

	/// <summary>
	/// Debug helper used by the cinema_state server command.
	/// </summary>
	public string DescribeState()
	{
		var now = _current is null ? "(nothing)" : $"'{_current.Title}' at {CinemaText.FormatTime( PositionNow )}/{(_current.Duration > 0 ? CinemaText.FormatTime( _current.Duration ) : "unknown")} {(_isPlaying ? "playing" : "paused")}";
		return $"now={now}; queue={_queue.Count}; viewers={_viewers.Count}; skipVotes={_skipVotes.Count}/{SkipNeeded()}; locked={_queueLocked}; noticeSerial={_noticeSerial}";
	}
}
