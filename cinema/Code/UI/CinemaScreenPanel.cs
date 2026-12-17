/// <summary>
/// World-space Art Deco cinema screen. Plays the server's current URL with the native VideoPlayer
/// and keeps it in sync with the authoritative playback clock (play/pause, seek, drift correction).
/// Renders cohesive Standby, Loading, Playing (minimal marquee pill), and Paused overlays.
/// </summary>
public sealed class CinemaScreenPanel : PanelComponent
{
	VideoPlayer _player;
	WebPanel _webPanel;
	bool _probing;
	bool _streamRequested;
	VideoPlayer _candidate;
	double _candidateDeadline;
	bool _nativeBili;
	string _poster = "";

	// Video frame layer
	Panel _frame;

	// Standby / Intermission layer
	Panel _standbyLayer;
	Label _standbyEyebrow;
	Label _standbyTitle;
	Label _standbySubtitle;
	Label _standbyCta;
	Label _standbyMeta;

	// Loading overlay
	Panel _loadingLayer;
	Label _loadingEyebrow;
	Label _loadingTitle;
	Label _loadingSub;
	Panel _loadingShimmer;

	// Paused overlay
	Panel _pausedLayer;
	Label _pausedEyebrow;
	Label _pausedTitle;
	Label _pausedMeta;

	// Minimal top-center marquee pill
	Panel _topBar;
	Panel _badgePill;
	Label _badgeState;
	Label _badgeTitle;

	bool _built;
	readonly CinemaPlaybackWatch _watch = new();
	int _itemId = -1;
	int _generation;
	int _retries;
	int _lastSeekSerial = -1;
	int _lastResyncSerial;
	bool _loaded;
	bool _reported;
	bool _finished;
	bool _needsSync;
	bool _lastPlaying;
	bool _webPlaying;
	bool _webRetried;
	double _webDeadline;
	readonly CinemaBilibiliPlayer _bili = new();
	double _nextDriftCheck;
	double _badgeHighlightUntil;

	public static CinemaScreenPanel LocalScreen { get; private set; }
	public string PlaybackMode => _itemId <= 0 ? "idle" : _poster.Length > 0 ? "poster" :
		_webPlaying ? "web" : _reported ? "failed" : _nativeBili ? "bilibili-mp4" : _loaded ? "native" : "waiting";
	public float? PlaybackSeconds => _loaded && _player is not null && float.IsFinite( _player.PlaybackTime )
		? _player.PlaybackTime : null;
	public bool HasAudio => _loaded && _player.HasAudio;
	public bool Muted => BilibiliWeb ? _bili.AppliedVolume == 0 : _loaded && _player.Muted;
	public bool Paused => BilibiliWeb ? _bili.Paused : _loaded && _player.IsPaused;
	public bool BilibiliWeb => _webPlaying && CinemaClientState.Current.Provider == "bilibili";
	public float? WebSeconds => BilibiliWeb ? _bili.Estimate : null;
	public int WebNavigations => _bili.Navigations;
	public int WebCorrections => _bili.Corrections;
	public int WebVolume => _bili.AppliedVolume;

	[ConCmd( "cinema_playback", Help = "Compare this screen's decoder with the theater clock." )]
	public static void PrintPlayback()
	{
		if ( LocalScreen is null ) return;
		var clock = CinemaClientState.GetPosition();
		var time = LocalScreen.PlaybackSeconds;
		var reading = time.HasValue ? $"decoder={time.Value:0.00}s drift={time.Value - clock:+0.00;-0.00;0}s audio={LocalScreen.HasAudio} muted={LocalScreen.Muted}" : "decoder=unknown";
		if ( LocalScreen.BilibiliWeb )
		{
			var position = LocalScreen.WebSeconds;
			reading = position.HasValue ? $"web≈{position.Value:0.00}s drift≈{position.Value - clock:+0.00;-0.00;0}s" : "web=unknown";
			reading += $" corrections={LocalScreen.WebCorrections} loads={LocalScreen.WebNavigations} volume={LocalScreen.WebVolume}% paused={LocalScreen.Paused}";
		}
		Log.Info( $"[Cinema] {LocalScreen.PlaybackMode} clock={clock:0.00}s {reading}" );
	}

	public bool VolumeAvailable => !_webPlaying || BilibiliWeb;
	public bool VolumePending => BilibiliWeb && !_bili.Ready;
	public int VolumePercent => BilibiliWeb ? CinemaBilibiliPlayer.DesiredVolume : CinemaVolume.Local.Percent;

	public static void SetVolume( float value )
	{
		var screen = LocalScreen;
		if ( !float.IsFinite( value ) || screen?.VolumeAvailable == false ) return;
		var percent = (int)MathF.Round( Math.Clamp( value, 0, 100 ) );
		CinemaVolume.Local.Set( screen?.BilibiliWeb == true ? CinemaBilibiliSync.Quantize( percent ) : percent );
	}

	public static void ToggleVolume()
	{
		var percent = LocalScreen?.VolumePercent ?? CinemaVolume.Local.Percent;
		var minimum = LocalScreen?.BilibiliWeb == true ? CinemaBilibiliSync.VolumeStep : 1;
		SetVolume( percent == 0 ? Math.Max( minimum, CinemaVolume.Local.LastAudible ) : 0 );
	}

	[ConCmd( "cinema_web_sound", Help = "Toggle this Bilibili player's speaker." )]
	public static void ToggleWebSound()
	{
		if ( LocalScreen?.BilibiliWeb == true ) ToggleVolume();
	}

	[ConCmd( "cinema_web_hold", Help = "Pause this local Bilibili web player for up to four seconds if it is ahead." )]
	public static void HoldWeb( float seconds )
	{
		var screen = LocalScreen;
		if ( screen?.BilibiliWeb == true && CinemaClientState.Current.IsPlaying ) screen._bili.Hold( seconds );
	}

	protected override void OnUpdate()
	{
		// The screen is a scene component, so the dedicated server loads it as well.
		if ( Application.IsHeadless || Scene.IsEditor ) return;
		base.OnUpdate();
		if ( Panel is null ) return;
		LocalScreen = this;
		if ( !_built ) BuildScreen();

		var snap = CinemaClientState.Current;
		var id = snap.HasMedia && !string.IsNullOrWhiteSpace( snap.Url ) ? snap.CurrentId : 0;
		var resync = _lastResyncSerial != CinemaClientState.ResyncSerial;
		_lastResyncSerial = CinemaClientState.ResyncSerial;
		if ( id != _itemId )
		{
			StopNative();
			StopEmbed();
			CancelProbe();
			_itemId = id;
			_lastSeekSerial = -1;
			_retries = 0;
			_webRetried = false;
			_streamRequested = false;
			_badgeHighlightUntil = Time.Now + 3.5;
			if ( id != 0 && snap.Provider == "direct" )
				StartDirect( id, snap.Url );
		}

		_standbyLayer.Style.Display = id == 0 ? DisplayMode.Flex : DisplayMode.None;
		_topBar.Style.Display = id == 0 ? DisplayMode.None : DisplayMode.Flex;
		if ( id == 0 )
		{
			_frame.Style.Display = DisplayMode.None;
			_loadingLayer.Style.Display = DisplayMode.None;
			_pausedLayer.Style.Display = DisplayMode.None;
			UpdateStandbyVisuals( snap );
			return;
		}

		var seek = _lastSeekSerial != snap.SeekSerial;
		var changed = seek || _lastPlaying != snap.IsPlaying || resync;
		if ( changed )
		{
			_lastSeekSerial = snap.SeekSerial;
			_lastPlaying = snap.IsPlaying;
			_needsSync = true;
			_webRetried = false;
			_watch.Reset( Time.Now );
			if ( resync && snap.Provider == "direct" && (_reported || !_loaded || _finished) )
			{
				_retries = 0;
				StopNative();
				StartDirect( id, snap.Url );
			}
		}

		if ( snap.Provider == "bilibili" && !_nativeBili )
		{
			if ( !snap.IsPlaying )
			{
				if ( _candidate is not null || _probing )
				{
					CancelProbe();
					_streamRequested = false;
				}
			}
			else if ( snap.BilibiliCid > 0 )
			{
				if ( resync ) { CancelProbe(); _streamRequested = false; }
				TryNativeBilibili( snap );
			}
		}
		if ( snap.Provider == "youtube" || (snap.Provider == "bilibili" && !_nativeBili) )
		{
			UpdateWeb( snap, snap.Provider == "bilibili" ? seek || resync : changed );
			return;
		}
		UpdateNative( snap );
	}

	void UpdateWeb( CinemaSnapshot snap, bool changed )
	{
		_frame.Style.Display = DisplayMode.None;
		_loadingLayer.Style.Display = DisplayMode.None;
		var pos = CinemaClientState.GetPosition();
		UpdatePaused( snap, pos );
		var bili = snap.Provider == "bilibili";
		_webPanel.SetClass( "bili-desktop", bili && (snap.IsPlaying || _webPlaying) );
		if ( bili && _webPlaying )
		{
			changed = !_bili.Update( _webPanel.Surface, snap, changed );
			if ( !snap.IsPlaying )
			{
				_webDeadline = Time.Now + 20;
				UpdateTopBadge( snap, true );
				return;
			}
		}
		if ( !snap.IsPlaying )
		{
			if ( _webPlaying || _poster != snap.Cover ) StopEmbed();
			if ( _poster.Length == 0 && CinemaBilibili.CoverUrl( snap.Cover ) is { Length: > 0 } cover )
			{
				_poster = cover;
				_webPanel.Style.Display = DisplayMode.Flex;
				_webPanel.Url = cover + "@800w_450h_1c.jpg";
			}
		}
		else
		{
			// A page title is only evidence of navigation. Never infer that the film
			// finished or failed from a static picture, silence or a slow page.
			if ( _webPlaying && !changed && !_webRetried && Time.Now >= _webDeadline &&
				string.IsNullOrWhiteSpace( _webPanel.Surface?.PageTitle ) )
			{
				_webRetried = true;
				StopEmbed();
				return;
			}
			if ( changed || !_webPlaying )
			{
				_poster = "";
				_webPanel.Style.Display = DisplayMode.Flex;
				var url = CinemaText.ResolveEmbedUrl( snap.Url, pos, true );
				if ( bili ) _bili.Open( url );
				_webPanel.Url = url;
				_webPlaying = true;
				_webDeadline = Time.Now + 20;
			}
		}
		UpdateTopBadge( snap, true );
	}

	void StopEmbed()
	{
		if ( !_webPlaying && _poster.Length == 0 ) return;
		_bili.Close();
		_webPlaying = false;
		_poster = "";
		_webPanel.Url = "about:blank";
		if ( _webPanel.Surface is { InBackgroundMode: true } surface ) surface.InBackgroundMode = false;
		_webPanel.Style.Display = DisplayMode.None;
	}

	void StartDirect( int id, string url )
	{
		var player = _player = new VideoPlayer { Repeat = false, Muted = true };
		_watch.Reset( Time.Now );
		_needsSync = true;
		player.OnLoaded = () =>
		{
			if ( _player != player || _itemId != id ) return;
			_loaded = true;
			var duration = float.IsFinite( player.Duration ) ? Math.Max( player.Duration, 0f ) : 0f;
			CinemaRpc.ReportMediaLoadedRpc( id, duration );
		};
		try { player.Play( url ); }
		catch { RecoverNative( CinemaClientState.Current ); }
	}

	void UpdateNative( CinemaSnapshot snap )
	{
		_frame.Style.Display = DisplayMode.Flex;
		var pos = CinemaClientState.GetPosition();
		var playing = snap.IsPlaying;
		if ( _player is not null )
		{
			_player.Present();
			if ( !_finished && _watch.TimedOut( Time.Now, playing, _loaded, _player.PlaybackTime ) )
			{
				RecoverNative( snap );
				return;
			}
		}

		if ( _loaded )
		{
			var duration = _player.Duration;
			var target = duration > 0 ? Math.Min( pos, Math.Max( 0f, duration - 0.15f ) ) : pos;
			if ( _needsSync )
			{
				_finished = false;
				_needsSync = false;
				_nextDriftCheck = Time.Now + 1.5;
				_badgeHighlightUntil = Time.Now + 3.5;
				var player = _player;
				var serial = snap.SeekSerial;
				var id = snap.CurrentId;
				player.OnFinished = () =>
				{
					if ( player != _player || serial != _lastSeekSerial || !_lastPlaying ) return;
					_finished = true;
					if ( !_nativeBili ) CinemaRpc.ReportMediaFinishedRpc( id, serial );
				};
				// An unnecessary seek on pause can move a decoder to a distant keyframe.
				if ( duration > 0 && MathF.Abs( _player.PlaybackTime - target ) > 0.2f )
					_player.Seek( target );
			}
			else if ( playing && !_finished && Time.Now >= _nextDriftCheck && duration > 0 )
			{
				_nextDriftCheck = Time.Now + 0.75;
				if ( CinemaPlaybackWatch.NeedsCorrection( _player.PlaybackTime, pos, duration ) )
				{
					_player.Seek( target );
					_nextDriftCheck = Time.Now + 1.5;
				}
			}

			if ( playing && !_finished && _player.IsPaused ) _player.Resume();
			if ( !playing && !_player.IsPaused ) _player.Pause();
			var volume = CinemaVolume.Local;
			if ( _player.Audio.Volume != volume.Gain ) _player.Audio.Volume = volume.Gain;
			var muted = !playing || _finished || volume.Muted;
			if ( _player.Muted != muted ) _player.Muted = muted;
			_loadingLayer.Style.Display = DisplayMode.None;
			UpdatePaused( snap, pos );
		}
		else
		{
			_loadingLayer.Style.Display = DisplayMode.Flex;
			_pausedLayer.Style.Display = DisplayMode.None;
			_loadingEyebrow.Text = CinemaLoc.Get( _reported ? "cinema.screen.failed" : "cinema.screen.loading_eyebrow" );
			_loadingTitle.Text = string.IsNullOrWhiteSpace( snap.Title ) ? CinemaLoc.Get( "cinema.common.incoming_stream" ) : snap.Title;
			var requester = string.IsNullOrWhiteSpace( snap.Requester ) ? CinemaLoc.Get( "cinema.common.theater" ) : snap.Requester;
			_loadingSub.Text = _reported ? CinemaLoc.Get( "cinema.screen.retry" ) :
				CinemaLoc.Get( "cinema.screen.loading_sub", ("requester", requester.ToUpperInvariant()) );
			var phase = (float)( Time.Now * 0.65 % 1.0 );
			_loadingShimmer.Style.Left = Length.Percent( phase * 134f - 34f );
		}
		UpdateTopBadge( snap, _loaded );
		_frame.Style.SetBackgroundImage( _loaded ? _player.Texture : (Texture)null );
	}

	void RecoverNative( CinemaSnapshot snap )
	{
		var bili = _nativeBili;
		StopNative();
		if ( bili )
		{
			Log.Info( "[Cinema] Bilibili stalled. Restoring embedded playback." );
			UpdateWeb( snap, true );
		}
		else if ( _retries++ == 0 )
		{
			Log.Info( "[Cinema] Retrying direct playback." );
			StartDirect( snap.CurrentId, snap.Url );
		}
		else
		{
			_reported = true;
			CinemaRpc.ReportMediaFailedRpc( snap.CurrentId );
		}
	}

	void StopNative()
	{
		_loaded = _reported = _finished = _nativeBili = false;
		var player = _player;
		_player = null;
		if ( player is null ) return;
		player.OnLoaded = null;
		player.OnFinished = null;
		_frame?.Style.SetBackgroundImage( (Texture)null );
		player.Muted = true;
		player.Stop();
		player.Dispose();
	}

	// The embedded player stays visible until a muted probe produces video and an audio track.
	void TryNativeBilibili( CinemaSnapshot snap )
	{
		if ( !_streamRequested )
		{
			_streamRequested = _probing = true;
			_ = PrepareStreamAsync( snap, _generation );
		}
		if ( _candidate is null ) return;
		_candidate.Present();
		if ( _candidate.Width > 0 && _candidate.Height > 0 && _candidate.Duration > 0 &&
			_candidate.PlaybackTime > 0 && _candidate.HasAudio && _candidate.Texture is not null )
		{
			StopEmbed();
			_player = _candidate;
			_candidate = null;
			_nativeBili = _loaded = _needsSync = true;
			_watch.Reset( Time.Now );
			Log.Info( "[Cinema] Bilibili native playback ready." );
		}
		else if ( Time.Now >= _candidateDeadline )
		{
			CancelProbe();
			Log.Info( "[Cinema] Bilibili decoder unavailable, keeping embedded playback." );
		}
	}

	async Task PrepareStreamAsync( CinemaSnapshot snap, int generation )
	{
		try
		{
			var video = CinemaBilibili.Parse( new Uri( snap.Url ) );
			var url = await video.ResolveStreamAsync( snap.BilibiliCid );
			if ( generation != _generation || _itemId != snap.CurrentId ) return;
			if ( string.IsNullOrEmpty( url ) )
			{
				Log.Info( "[Cinema] No usable Bilibili MP4, keeping embedded playback." );
				return;
			}
			_candidate = new VideoPlayer { Muted = true, Repeat = false };
			_candidateDeadline = Time.Now + 8;
			_candidate.Play( url );
		}
		catch
		{
			if ( generation != _generation ) return;
			CancelProbe();
			Log.Info( "[Cinema] Bilibili stream lookup unavailable, keeping embedded playback." );
		}
		finally
		{
			if ( generation == _generation ) _probing = false;
		}
	}

	void CancelProbe()
	{
		_generation++;
		_probing = false;
		_candidate?.Stop();
		_candidate?.Dispose();
		_candidate = null;
	}

	void UpdatePaused( CinemaSnapshot snap, float pos )
	{
		_pausedLayer.Style.Display = snap.IsPlaying ? DisplayMode.None : DisplayMode.Flex;
		if ( snap.IsPlaying ) return;
		_pausedEyebrow.Text = CinemaLoc.Get( "cinema.screen.paused_eyebrow" );
		_pausedTitle.Text = string.IsNullOrWhiteSpace( snap.Title ) ? CinemaLoc.Get( "cinema.common.untitled_feature" ) : snap.Title;
		var durText = snap.Duration > 0f ? CinemaText.FormatTime( snap.Duration ) : CinemaLoc.Get( "cinema.common.live" );
		var req = string.IsNullOrWhiteSpace( snap.Requester ) ? CinemaLoc.Get( "cinema.common.theater" ) : snap.Requester;
		_pausedMeta.Text = CinemaLoc.Get( "cinema.screen.paused_meta", ("position", CinemaText.FormatTime( pos )),
			("duration", durText), ("requester", req.ToUpperInvariant()) );
	}

	void UpdateStandbyVisuals( CinemaSnapshot snap )
	{
		var theaterName = string.IsNullOrWhiteSpace( snap?.TheaterName )
			? CinemaLoc.Get( "cinema.brand.name" )
			: snap.TheaterName;
		_standbyEyebrow.Text = CinemaLoc.Get( "cinema.screen.eyebrow" );
		_standbyTitle.Text = theaterName.ToUpperInvariant();

		var locked = snap?.QueueLocked ?? false;
		_standbySubtitle.Text = CinemaLoc.Get( locked
			? "cinema.screen.standby_subtitle_locked"
			: "cinema.screen.standby_subtitle_open" );

		_standbyCta.Text = CinemaLoc.Get( locked
			? "cinema.screen.standby_cta_locked"
			: "cinema.screen.standby_cta_open" );

		var viewers = snap?.ViewerCount ?? 0;
		var viewersText = CinemaLoc.Get(
			viewers == 1 ? "cinema.screen.viewers_one" : "cinema.screen.viewers_other",
			("count", viewers.ToString()) );
		var lockState = CinemaLoc.Get( locked ? "cinema.common.queue_locked" : "cinema.common.queue_open" );
		_standbyMeta.Text = CinemaLoc.Get( "cinema.screen.standby_meta", ("viewers", viewersText), ("lock", lockState) );

		// Subtle warm breathing glow on the marquee title
		var pulse = 0.88f + 0.12f * MathF.Sin( (float)Time.Now * 1.5f );
		_standbyTitle.Style.Opacity = pulse;
	}

	void UpdateTopBadge( CinemaSnapshot snap, bool loaded )
	{
		var isPaused = loaded && !snap.IsPlaying;
		var isLoading = !loaded;

		_badgePill.SetClass( "is-paused", isPaused );
		_badgePill.SetClass( "is-loading", isLoading );

		_badgeState.Text = CinemaLoc.Get( isLoading ? "cinema.common.loading" : isPaused ? "cinema.common.paused" : "cinema.common.now_showing" );
		_badgeTitle.Text = string.IsNullOrWhiteSpace( snap.Title ) ? CinemaLoc.Get( "cinema.common.untitled_feature" ) : snap.Title;

		// Keep video maximally clear during steady playback; brighten briefly on title change, seek, pause, or loading
		var emphasized = isLoading || isPaused || Time.Now < _badgeHighlightUntil;
		_badgePill.Style.Opacity = emphasized ? 0.92f : 0.48f;
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		DisposePlayer();
	}

	protected override void OnDestroy()
	{
		base.OnDestroy();
		DisposePlayer();
	}

	void DisposePlayer()
	{
		if ( LocalScreen == this ) LocalScreen = null;
		_itemId = -1;
		_built = false;
		CancelProbe();
		StopNative();
		StopEmbed();
		Panel?.DeleteChildren( true );
		_webPanel = null;
	}

	void BuildScreen()
	{
		_built = true;

		// The panel's layout space is 800x450 logical pixels; the WorldPanel component maps that onto the
		// 800x450 world-unit screen (GameObject uniform scale 20, ScreenToWorldScale 0.05).
		Panel.AddClass( "screen-root" );
		Panel.StyleSheet.Parse( CinemaTheme.ScreenStylesheet );
		Panel.StyleSheet.Parse( ".screen-web-player { position: absolute; left: 0px; top: 0px; width: 100%; height: 100%; }" );

		// At 800x450 the compact player hides both the time and sound controls.
		Panel.StyleSheet.Parse( ".screen-web-player.bili-desktop { width: 800px; height: 450px; transform: scale(0.5); transform-origin: 0% 0%; }" );
		_webPanel = new WebPanel();
		_webPanel.AddClass( "screen-web-player" );
		_webPanel.Style.Display = DisplayMode.None;
		Panel.AddChild( _webPanel );

		// 1. Video texture surface (100% x 100%)
		_frame = CinemaUi.Box( Panel, "screen-video-frame" );

		// 2. Art Deco Standby / Intermission Curtain
		_standbyLayer = CinemaUi.Box( Panel, "screen-standby" );
		var outer = CinemaUi.Box( _standbyLayer, "standby-outer-frame" );
		var inner = CinemaUi.Box( outer, "standby-inner-frame" );

		var topRibbon = CinemaUi.Box( inner, "standby-top-ribbon" );
		CinemaUi.Box( topRibbon, "standby-ribbon-line" );
		_standbyEyebrow = CinemaUi.Label( topRibbon, "", "standby-eyebrow" );
		CinemaUi.Box( topRibbon, "standby-ribbon-line is-right" );

		var center = CinemaUi.Box( inner, "standby-center" );
		_standbyTitle = CinemaUi.Label( center, CinemaLoc.Get( "cinema.brand.name" ).ToUpperInvariant(), "standby-title" );

		var ornament = CinemaUi.Box( center, "standby-ornament-row" );
		CinemaUi.Box( ornament, "standby-bar" );
		CinemaUi.Box( ornament, "standby-diamond" );
		CinemaUi.Box( ornament, "standby-bar" );

		_standbySubtitle = CinemaUi.Label( center, "", "standby-subtitle" );

		var ctaPill = CinemaUi.Box( center, "standby-cta-pill" );
		_standbyCta = CinemaUi.Label( ctaPill, "", "standby-cta-text" );

		var footer = CinemaUi.Box( inner, "standby-footer" );
		_standbyMeta = CinemaUi.Label( footer, "", "standby-meta" );

		// 3. Loading Stream Overlay
		_loadingLayer = CinemaUi.Box( Panel, "screen-loading" );
		_loadingLayer.Style.Display = DisplayMode.None;

		var loadingCard = CinemaUi.Box( _loadingLayer, "loading-card" );
		_loadingEyebrow = CinemaUi.Label( loadingCard, "", "loading-eyebrow" );
		_loadingTitle = CinemaUi.Label( loadingCard, "", "loading-title" );
		var track = CinemaUi.Box( loadingCard, "loading-track" );
		_loadingShimmer = CinemaUi.Box( track, "loading-shimmer" );
		_loadingSub = CinemaUi.Label( loadingCard, "", "loading-sub" );

		// 4. Paused Overlay (translucent veil keeping paused frame visible)
		_pausedLayer = CinemaUi.Box( Panel, "screen-paused" );
		_pausedLayer.Style.Display = DisplayMode.None;

		var pausedCard = CinemaUi.Box( _pausedLayer, "paused-card" );
		var emblem = CinemaUi.Box( pausedCard, "paused-emblem" );
		CinemaUi.Box( emblem, "paused-bar" );
		CinemaUi.Box( emblem, "paused-bar" );
		_pausedEyebrow = CinemaUi.Label( pausedCard, "", "paused-eyebrow" );
		_pausedTitle = CinemaUi.Label( pausedCard, "", "paused-title" );
		_pausedMeta = CinemaUi.Label( pausedCard, "", "paused-meta" );

		// 5. Top-Center Compact Marquee Pill
		_topBar = CinemaUi.Box( Panel, "screen-top-bar" );
		_topBar.Style.Display = DisplayMode.None;

		_badgePill = CinemaUi.Box( _topBar, "screen-badge-pill" );
		CinemaUi.Box( _badgePill, "screen-badge-dot" );
		_badgeState = CinemaUi.Label( _badgePill, CinemaLoc.Get( "cinema.common.now_showing" ), "screen-badge-state" );
		CinemaUi.Box( _badgePill, "screen-badge-sep" );
		_badgeTitle = CinemaUi.Label( _badgePill, "", "screen-badge-title" );
	}
}
