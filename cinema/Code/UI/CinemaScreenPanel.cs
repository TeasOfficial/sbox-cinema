/// <summary>
/// World-space Art Deco cinema screen. Plays the server's current URL with the native VideoPlayer
/// and keeps it in sync with the authoritative playback clock (play/pause, seek, drift correction).
/// Renders cohesive Standby, Loading, Playing (minimal marquee pill), and Paused overlays.
/// </summary>
public sealed class CinemaScreenPanel : PanelComponent
{
	VideoPlayer _player;
	WebPanel _webPanel;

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
	string _loadedUrl = "";
	string _loadedEmbedUrl = "";
	int _lastEmbedItemId = -1;
	int _loadedDirectItemId = -1;
	int _loadingItemId;
	bool _mediaLoaded;
	bool _mediaFailureReported;
	double _mediaLoadDeadline;
	bool _needsSync;
	int _lastSeekSerial = int.MinValue;
	int _lastResyncSerial;
	bool _lastPlaying = true;
	double _nextDriftCheck;
	double _badgeHighlightUntil;

	protected override void OnUpdate()
	{
		base.OnUpdate();

		if ( Panel is null )
			return;

		if ( !_built )
			BuildScreen();

		var snap = CinemaClientState.Current;
		if ( _lastResyncSerial != CinemaClientState.ResyncSerial )
		{
			_lastResyncSerial = CinemaClientState.ResyncSerial;
			_needsSync = true;
			if ( _loadedEmbedUrl.Length != 0 )
			{
				StopEmbed();
				return;
			}
		}
		var hasMedia = snap is not null && snap.HasMedia && !string.IsNullOrWhiteSpace( snap.Url );

		if ( !hasMedia )
		{
			StopEmbed();
			if ( !string.IsNullOrEmpty( _loadedUrl ) )
			{
				_player.Stop();
				_loadedUrl = "";
				_loadedEmbedUrl = "";
				_loadedDirectItemId = -1;
				_needsSync = false;
				_lastSeekSerial = int.MinValue;
				_mediaLoaded = false;
			}

			_frame.Style.SetBackgroundImage( (Texture)null );
			_frame.Style.Display = DisplayMode.Flex;
			_webPanel.Style.Display = DisplayMode.None;
			_standbyLayer.Style.Display = DisplayMode.Flex;
			_loadingLayer.Style.Display = DisplayMode.None;
			_pausedLayer.Style.Display = DisplayMode.None;
			_topBar.Style.Display = DisplayMode.None;

			UpdateStandbyVisuals( snap );
			return;
		}

		_standbyLayer.Style.Display = DisplayMode.None;
		_topBar.Style.Display = DisplayMode.Flex;
		var provider = string.IsNullOrWhiteSpace( snap.Provider ) ? CinemaText.ProviderName( snap.Url ) : snap.Provider;
		if ( provider is "youtube" or "bilibili" )
		{
			if ( !string.IsNullOrEmpty( _loadedUrl ) )
			{
				_player.Stop();
				_loadedUrl = "";
				_mediaLoaded = false;
			}
			_frame.Style.Display = DisplayMode.None;
			_loadingLayer.Style.Display = DisplayMode.None;
			UpdatePaused( snap, CinemaClientState.GetPosition() );
			if ( !snap.IsPlaying )
			{
				// Hiding a web surface alone can leave its audio running.
				StopEmbed();
			}
			else if ( snap.CurrentId != _lastEmbedItemId || _lastSeekSerial != snap.SeekSerial || _loadedEmbedUrl.Length == 0 )
			{
				var embedUrl = CinemaText.ResolveEmbedUrl( snap.Url, CinemaClientState.GetPosition(), true );
				_webPanel.Style.Display = DisplayMode.Flex;
				_webPanel.Url = embedUrl;
				_loadedEmbedUrl = embedUrl;
				_lastEmbedItemId = snap.CurrentId;
				_lastSeekSerial = snap.SeekSerial;
				_lastPlaying = snap.IsPlaying;
			}
			UpdateTopBadge( snap, true );
			return;
		}

		_frame.Style.Display = DisplayMode.Flex;
		StopEmbed();

		if ( _loadedDirectItemId != snap.CurrentId || !string.Equals( _loadedUrl, snap.Url, StringComparison.Ordinal ) )
		{
			_loadedUrl = snap.Url;
			_loadedEmbedUrl = "";
			_loadedDirectItemId = snap.CurrentId;
			_loadingItemId = snap.CurrentId;
			var itemId = snap.CurrentId;
			_mediaLoaded = false;
			_mediaFailureReported = false;
			_mediaLoadDeadline = Time.Now + 30.0;
			_needsSync = true;
			_lastSeekSerial = int.MinValue;
			_lastPlaying = true;
			_nextDriftCheck = 0;
			_badgeHighlightUntil = Time.Now + 4.5;
			_player.OnLoaded = () => OnDirectMediaLoaded( itemId );
			_player.OnFinished = () => CinemaRpc.ReportMediaFinishedRpc( itemId );
			_player.Play( snap.Url );
			Log.Info( $"[Cinema] Screen loading video: {snap.Title}" );
		}

		var duration = _player.Duration;
		var loaded = duration > 0.05f && !float.IsNaN( duration ) && !float.IsInfinity( duration );
		loaded |= _mediaLoaded;
		if ( !loaded && !_mediaFailureReported && Time.Now >= _mediaLoadDeadline )
		{
			_mediaFailureReported = true;
			CinemaRpc.ReportMediaFailedRpc( _loadingItemId );
		}
		var pos = CinemaClientState.GetPosition();
		var target = loaded ? Math.Clamp( pos, 0f, MathF.Max( 0f, duration - 0.15f ) ) : 0f;

		if ( loaded )
		{
			var forceSync = _needsSync || _lastSeekSerial != snap.SeekSerial || _lastPlaying != snap.IsPlaying;

			if ( forceSync )
			{
				_player.Seek( target );
				_needsSync = false;
				_lastSeekSerial = snap.SeekSerial;
				_lastPlaying = snap.IsPlaying;
				_nextDriftCheck = Time.Now + 1.5;
				_badgeHighlightUntil = Time.Now + 3.5;
			}
			else if ( snap.IsPlaying && Time.Now >= _nextDriftCheck && pos < duration - 0.5f )
			{
				_nextDriftCheck = Time.Now + 0.75;
				if ( MathF.Abs( _player.PlaybackTime - pos ) > 1.4f )
				{
					_player.Seek( target );
					_nextDriftCheck = Time.Now + 1.5;
				}
			}

			if ( snap.IsPlaying )
			{
				if ( _player.IsPaused )
					_player.Resume();
			}
			else
			{
				if ( !_player.IsPaused )
					_player.Pause();
			}

			_loadingLayer.Style.Display = DisplayMode.None;
			UpdatePaused( snap, pos );
		}
		else
		{
			_loadingLayer.Style.Display = DisplayMode.Flex;
			_pausedLayer.Style.Display = DisplayMode.None;

			_loadingEyebrow.Text = CinemaLoc.Get( "cinema.screen.loading_eyebrow" );
			_loadingTitle.Text = string.IsNullOrWhiteSpace( snap.Title ) ? CinemaLoc.Get( "cinema.common.incoming_stream" ) : snap.Title;
			var req = string.IsNullOrWhiteSpace( snap.Requester ) ? CinemaLoc.Get( "cinema.common.theater" ) : snap.Requester;
			_loadingSub.Text = CinemaLoc.Get( "cinema.screen.loading_sub", ("requester", req.ToUpperInvariant()) );

			// Smooth sweeping shimmer bar driven by Time.Now
			var phase = (float)( ( Time.Now * 0.65 ) % 1.0 );
			var leftPct = -34f + phase * 134f;
			_loadingShimmer.Style.Left = Length.Percent( leftPct );
		}

		UpdateTopBadge( snap, loaded );

		_player.Present();
		_frame.Style.SetBackgroundImage( loaded ? _player.Texture : (Texture)null );
	}

	void StopEmbed()
	{
		if ( _loadedEmbedUrl.Length == 0 ) return;
		_webPanel.Url = "about:blank";
		_webPanel.Style.Display = DisplayMode.None;
		_loadedEmbedUrl = "";
		_lastEmbedItemId = -1;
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
		if ( _player is null )
			return;

		try
		{
			_player.OnAudioReady = null;
			_player.OnLoaded = null;
			_player.OnFinished = null;
			_player.Stop();
			_player.Dispose();
		}
		catch
		{
			// The engine may already have torn the video decoder down during shutdown.
		}

		_player = null;
		_loadedUrl = "";
		_loadedDirectItemId = -1;
		_webPanel?.Delete();
		_webPanel = null;
		_loadedEmbedUrl = "";
	}

	void OnDirectMediaLoaded( int itemId )
	{
		if ( _loadedDirectItemId != itemId )
			return;

		_mediaLoaded = true;
		var duration = _player?.Duration ?? 0f;
		if ( duration > 0f && float.IsFinite( duration ) )
			CinemaRpc.ReportMediaLoadedRpc( itemId, duration );
	}

	void BuildScreen()
	{
		_built = true;

		// The panel's layout space is 800x450 logical pixels; the WorldPanel component maps that onto the
		// 800x450 world-unit screen (GameObject uniform scale 20, ScreenToWorldScale 0.05).
		Panel.AddClass( "screen-root" );
		Panel.StyleSheet.Parse( CinemaTheme.ScreenStylesheet );
		Panel.StyleSheet.Parse( ".screen-web-player { position: absolute; left: 0px; top: 0px; width: 100%; height: 100%; }" );

		_player = new VideoPlayer
		{
			Repeat = false,
			Muted = false
		};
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
