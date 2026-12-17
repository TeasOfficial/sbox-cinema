/// <summary>
/// Redesigned Art Deco "Premiere Cinema" screen-space HUD.
/// Pure C# Sandbox.UI + embedded stylesheet (no Razor/SCSS build dependency).
/// - Bottom Premiere Dock stays visible during observer mode without blocking the 3D screen.
/// - Right-docked Concierge & Projection Booth panel toggles with TAB / Close Menu.
/// - Top-left Floating Toast displays authoritative server notices with semantic tone styling.
/// </summary>
public sealed class CinemaHud : PanelComponent
{
	const int QueueRowsShown = 50;
	const double FeedbackSeconds = 8.0;
	const double StatusSeconds = 4.0;

	sealed class QueueRowView
	{
		public Panel Root;
		public Label IndexLabel;
		public Label TitleLabel;
		public Label MetaLabel;
		public Label DurationLabel;
		public Button RemoveButton;
		public int ItemId;
	}

	bool _built;
	string _builtLanguage = "";

	// Floating notice toast (top-left)
	Panel _toastPanel;
	Label _toastBadge;
	Label _toastText;
	Panel _toastTimerFill;

	// Persistent bottom premiere dock
	Panel _stateMedallion;
	Panel _stateDot;
	Label _stateMedallionLabel;
	Label _dockTitle;
	Label _dockSubtitle;
	Label _dockTimecode;
	Label _dockViewersVal;
	Panel _dockSkipChip;
	Label _dockSkipVal;
	Panel _dockLockChip;
	Button _dockMenuBtn;
	Panel _dockProgressFill;
	Panel _dockObserverBar;
	Label _dockObserverRight;

	// Right concierge & projection booth menu
	Panel _menuPanel;
	Label _theaterHeading;
	Label _telViewers;
	Panel _telSkipCell;
	Label _telSkip;
	Panel _telLockCell;
	Label _telLock;
	Label _telWaiting;
	SliderControl _volumeSlider;
	Label _volumeValue;
	Button _muteButton;
	Label _volumeUnavailable;

	TextEntry _urlEntry;
	Button _queueButton;
	Panel _statusStrip;
	Label _statusText;

	Button _voteButton;
	Button _pauseButton;
	Button _backButton;
	Button _forwardButton;
	Button _nextButton;
	Button _lockButton;
	Button _clearButton;
	Button _closeButton;

	Label _queueCountTag;
	QueueRowView[] _queueRows;
	Panel _queueEmptyCard;
	Panel _queueMoreBanner;
	Label _queueMoreText;
	Label _queueMoreCount;

	// Notice & status timing state (only resets when server NoticeSerial changes)
	CinemaTheme.NoticeTone _activeNoticeTone = CinemaTheme.NoticeTone.Info;
	CinemaTheme.NoticeTone _activeStatusTone = CinemaTheme.NoticeTone.Info;
	int _lastNoticeSerial = int.MinValue;
	string _activeNotice = "";
	double _noticeStartedAt;
	double _noticeUntil;

	int _lastStatusSerial = int.MinValue;
	string _activeStatus = "";
	double _statusUntil;

	protected override void OnUpdate()
	{
		base.OnUpdate();

		if ( Panel is null )
			return;

		// The client language can change at runtime (Application.LanguageCode). Rebuild once so every static
		// label/button is re-localized; dynamic labels are refreshed every tick by UpdateUi.
		var language = CinemaLoc.SelectedCode;
		if ( !_built || _builtLanguage != language )
		{
			var draft = _urlEntry?.Text;
			if ( _built ) Panel.DeleteChildren();
			_builtLanguage = language;
			BuildUi();
			if ( !string.IsNullOrEmpty( draft ) ) _urlEntry.Text = draft;
		}

		UpdateUi();
	}

	protected override void OnDestroy()
	{
		base.OnDestroy();
		_built = false;
	}

	void BuildUi()
	{
		_built = true;

		Panel.AddClass( "cinema-hud-root" );
		Panel.StyleSheet.Parse( CinemaTheme.HudStylesheet );

		BuildNoticeToast();
		BuildConciergeMenu();
		BuildPremiereDock();
	}

	void BuildNoticeToast()
	{
		_toastPanel = CinemaUi.Box( Panel, "notice-toast tone-info" );
		_toastPanel.Style.Display = DisplayMode.None;

		var body = CinemaUi.Box( _toastPanel, "notice-toast-body" );
		_toastBadge = CinemaUi.Label( body, "", "notice-badge" );
		_toastText = CinemaUi.Label( body, "", "notice-toast-text" );

		var timerTrack = CinemaUi.Box( _toastPanel, "notice-timer-track" );
		_toastTimerFill = CinemaUi.Box( timerTrack, "notice-timer-fill" );
	}

	void BuildPremiereDock()
	{
		var anchor = CinemaUi.Box( Panel, "dock-anchor" );
		var dock = CinemaUi.Box( anchor, "premiere-dock" );

		CinemaUi.Box( dock, "dock-top-ornament" );

		var mainRow = CinemaUi.Box( dock, "dock-main-row" );

		// Left wing: State Medallion + Film Title & Requester
		var left = CinemaUi.Box( mainRow, "dock-left" );

		_stateMedallion = CinemaUi.Box( left, "state-medallion is-standby" );
		_stateDot = CinemaUi.Box( _stateMedallion, "state-dot" );
		_stateMedallionLabel = CinemaUi.Label( _stateMedallion, CinemaLoc.Get( "cinema.common.standby" ), "state-medallion-label" );

		var titleStack = CinemaUi.Box( left, "dock-title-stack" );
		_dockTitle = CinemaUi.Label( titleStack, CinemaLoc.Get( "cinema.hud.dock.standby_title" ), "dock-title" );
		_dockSubtitle = CinemaUi.Label( titleStack, CinemaLoc.Get( "cinema.hud.dock.standby_subtitle" ), "dock-subtitle" );

		// Right wing: Timecode, Telemetry Chips, Menu Toggle
		var right = CinemaUi.Box( mainRow, "dock-right" );

		_dockTimecode = CinemaUi.Label( right, "--:-- / --:--", "dock-timecode" );

		var viewersChip = CinemaUi.Box( right, "dock-chip" );
		CinemaUi.Label( viewersChip, CinemaLoc.Get( "cinema.common.guests" ), "dock-chip-key" );
		_dockViewersVal = CinemaUi.Label( viewersChip, "0", "dock-chip-val" );

		_dockSkipChip = CinemaUi.Box( right, "dock-chip" );
		CinemaUi.Label( _dockSkipChip, CinemaLoc.Get( "cinema.common.skip" ), "dock-chip-key" );
		_dockSkipVal = CinemaUi.Label( _dockSkipChip, "0/1", "dock-chip-val" );

		_dockLockChip = CinemaUi.Box( right, "dock-chip is-locked" );
		CinemaUi.Label( _dockLockChip, CinemaLoc.Get( "cinema.common.queue" ), "dock-chip-key" );
		CinemaUi.Label( _dockLockChip, CinemaLoc.Get( "cinema.common.locked" ), "dock-chip-val" );
		_dockLockChip.Style.Display = DisplayMode.None;

		_dockMenuBtn = CinemaUi.Button( right, CinemaLoc.Get( "cinema.hud.tab_hide" ), "dock-menu-btn", ToggleMenu );

		// Scrubber progress track
		var progressWrap = CinemaUi.Box( dock, "dock-progress-wrap" );
		_dockProgressFill = CinemaUi.Box( progressWrap, "dock-progress-fill" );

		// Observer micro-bar (only visible when menu is closed)
		_dockObserverBar = CinemaUi.Box( dock, "dock-observer-bar" );
		CinemaUi.Label( _dockObserverBar, CinemaLoc.Get( "cinema.hud.observer_hint" ), "dock-observer-hint" );
		_dockObserverRight = CinemaUi.Label( _dockObserverBar, CinemaLoc.Get( "cinema.brand.name" ).ToUpperInvariant(), "dock-observer-right" );
	}

	void BuildVolumeRow( Panel parent )
	{
		var row = CinemaUi.Box( parent, "volume-row" );
		CinemaUi.Label( row, CinemaLoc.Get( "cinema.hud.menu.volume" ), "volume-title" );
		_volumeSlider = new SliderControl
		{
			Min = 0, Max = 100, Step = 1, ShowTextEntry = false, ShowValueTooltip = false,
			OnValueChanged = CinemaScreenPanel.SetVolume
		};
		_volumeSlider.AddClass( "volume-slider" );
		row.AddChild( _volumeSlider );
		_volumeValue = CinemaUi.Label( row, "", "volume-value" );
		_muteButton = CinemaUi.Button( row, "", "btn-transport volume-mute", CinemaScreenPanel.ToggleVolume );
		_volumeUnavailable = CinemaUi.Label( row, "", "volume-unavailable" );
	}

	void UpdateVolumeRow()
	{
		var screen = CinemaScreenPanel.LocalScreen;
		var available = screen?.VolumeAvailable != false;
		_volumeSlider.Style.Display = _volumeValue.Style.Display = _muteButton.Style.Display =
			available ? DisplayMode.Flex : DisplayMode.None;
		_volumeUnavailable.Style.Display = available ? DisplayMode.None : DisplayMode.Flex;
		if ( !available )
		{
			_volumeUnavailable.Text = CinemaLoc.Get( "cinema.hud.menu.volume_youtube" );
			return;
		}

		var percent = screen?.VolumePercent ?? CinemaVolume.Local.Percent;
		_volumeSlider.Step = screen?.BilibiliWeb == true ? CinemaBilibiliSync.VolumeStep : 1;
		_volumeSlider.Tooltip = screen?.VolumePending == true ? CinemaLoc.Get( "cinema.hud.menu.volume_wait" ) : null;
		if ( _volumeSlider.Value != percent ) _volumeSlider.Value = percent;
		_volumeValue.Text = screen?.VolumePending == true ? "…" : $"{percent}%";
		_muteButton.SetClass( "is-paused-active", percent == 0 );
		_muteButton.Text = CinemaLoc.Get( percent == 0 ? "cinema.hud.menu.unmute" : "cinema.hud.menu.mute" );
	}

	void BuildConciergeMenu()
	{
		_menuPanel = CinemaUi.Box( Panel, "concierge-panel" );
		CinemaUi.Box( _menuPanel, "concierge-crown" );

		var inner = CinemaUi.Box( _menuPanel, "concierge-inner" );

		// Header
		var header = CinemaUi.Box( inner, "concierge-header" );
		var brand = CinemaUi.Box( header, "header-brand" );
		CinemaUi.Label( brand, CinemaLoc.Get( "cinema.hud.menu.brand" ), "eyebrow-gold" );
		_theaterHeading = CinemaUi.Label( brand, CinemaLoc.Get( "cinema.brand.name" ), "theater-heading" );
		CinemaUi.Button( header, "✕", "header-close-btn", CloseMenu );

		// 4-cell room telemetry strip
		var telStrip = CinemaUi.Box( inner, "telemetry-strip" );

		var cViewers = CinemaUi.Box( telStrip, "telemetry-cell" );
		CinemaUi.Label( cViewers, CinemaLoc.Get( "cinema.common.guests" ), "telemetry-label" );
		_telViewers = CinemaUi.Label( cViewers, "0", "telemetry-value" );

		_telSkipCell = CinemaUi.Box( telStrip, "telemetry-cell" );
		CinemaUi.Label( _telSkipCell, CinemaLoc.Get( "cinema.hud.menu.skip_votes" ), "telemetry-label" );
		_telSkip = CinemaUi.Label( _telSkipCell, "0 / 1", "telemetry-value" );

		_telLockCell = CinemaUi.Box( telStrip, "telemetry-cell" );
		CinemaUi.Label( _telLockCell, CinemaLoc.Get( "cinema.hud.menu.queue_status" ), "telemetry-label" );
		_telLock = CinemaUi.Label( _telLockCell, CinemaLoc.Get( "cinema.common.open" ), "telemetry-value" );

		var cWaiting = CinemaUi.Box( telStrip, "telemetry-cell" );
		CinemaUi.Label( cWaiting, CinemaLoc.Get( "cinema.hud.menu.playbill" ), "telemetry-label" );
		_telWaiting = CinemaUi.Label( cWaiting, "0", "telemetry-value" );

		BuildVolumeRow( inner );
		CinemaUi.Box( inner, "deco-rule" );

		// Section 1: Box Office Request
		var reqSection = CinemaUi.Box( inner, "section-block" );
		var reqHead = CinemaUi.Box( reqSection, "section-header-row" );
		CinemaUi.Label( reqHead, CinemaLoc.Get( "cinema.hud.menu.section_request" ), "eyebrow-gold" );
		CinemaUi.Label( reqHead, CinemaLoc.Get( "cinema.hud.menu.section_request_tag" ), "section-tag" );

		var reqRow = CinemaUi.Box( reqSection, "request-row" );
		_urlEntry = new TextEntry
		{
			Placeholder = CinemaLoc.Get( "cinema.hud.menu.url_placeholder" ),
			Multiline = false
		};
		_urlEntry.AddClass( "url-input" );
		_urlEntry.AddEventListener( "onsubmit", OnQueueClicked );
		reqRow.AddChild( _urlEntry );

		_queueButton = CinemaUi.Button( reqRow, CinemaLoc.Get( "cinema.hud.menu.queue_button" ), "btn-primary-gold", OnQueueClicked );

		_statusStrip = CinemaUi.Box( reqSection, "status-strip is-idle" );
		CinemaUi.Box( _statusStrip, "status-dot" );
		_statusText = CinemaUi.Label( _statusStrip, CinemaLoc.Get( "cinema.hud.menu.status_idle_http" ), "status-text" );

		CinemaUi.Box( inner, "deco-rule" );

		// Section 2: Audience & Projection Booth Controls
		var ctrlSection = CinemaUi.Box( inner, "section-block" );
		var ctrlHead = CinemaUi.Box( ctrlSection, "section-header-row" );
		CinemaUi.Label( ctrlHead, CinemaLoc.Get( "cinema.hud.menu.section_booth" ), "eyebrow-gold" );
		CinemaUi.Label( ctrlHead, CinemaLoc.Get( "cinema.hud.menu.section_booth_tag" ), "section-tag is-admin" );

		_voteButton = CinemaUi.Button( ctrlSection, CinemaLoc.Get( "cinema.hud.menu.vote_skip", ("votes", "0"), ("needed", "1") ), "btn-vote-velvet", () => CinemaRpc.VoteSkipRpc() );

		var rowTransport = CinemaUi.Box( ctrlSection, "control-row-4" );
		_backButton = CinemaUi.Button( rowTransport, CinemaLoc.Get( "cinema.hud.menu.seek_back" ), "btn-transport", () => CinemaRpc.SeekByRpc( -10f ) );
		_pauseButton = CinemaUi.Button( rowTransport, CinemaLoc.Get( "cinema.hud.menu.pause" ), "btn-transport", OnPauseClicked );
		_forwardButton = CinemaUi.Button( rowTransport, CinemaLoc.Get( "cinema.hud.menu.seek_forward" ), "btn-transport", () => CinemaRpc.SeekByRpc( 10f ) );
		_nextButton = CinemaUi.Button( rowTransport, CinemaLoc.Get( "cinema.hud.menu.next_film" ), "btn-transport", () => CinemaRpc.ForceSkipRpc() );

		var rowQueueAdmin = CinemaUi.Box( ctrlSection, "control-row-3" );
		_lockButton = CinemaUi.Button( rowQueueAdmin, CinemaLoc.Get( "cinema.hud.menu.lock_queue" ), "btn-transport", OnLockClicked );
		_clearButton = CinemaUi.Button( rowQueueAdmin, CinemaLoc.Get( "cinema.hud.menu.clear_queue" ), "btn-danger", () => CinemaRpc.ClearQueueRpc() );
		_closeButton = CinemaUi.Button( rowQueueAdmin, CinemaLoc.Get( "cinema.hud.menu.close_menu" ), "btn-ghost", CloseMenu );

		CinemaUi.Label( ctrlSection, CinemaLoc.Get( "cinema.hud.menu.admin_caption" ), "admin-caption" );

		CinemaUi.Box( inner, "deco-rule" );

		// Section 3: Playbill / Up Next Queue
		var queueSection = CinemaUi.Box( inner, "queue-section" );
		var queueHead = CinemaUi.Box( queueSection, "section-header-row" );
		CinemaUi.Label( queueHead, CinemaLoc.Get( "cinema.hud.menu.section_playbill" ), "eyebrow-gold" );
		_queueCountTag = CinemaUi.Label( queueHead, CinemaLoc.Get( "cinema.hud.menu.queue_count_empty" ), "section-tag" );

		var queueList = CinemaUi.Box( queueSection, "queue-list" );

		_queueRows = new QueueRowView[QueueRowsShown];
		for ( var i = 0; i < QueueRowsShown; i++ )
		{
			var rowIndex = i;
			var row = new QueueRowView();
			row.Root = CinemaUi.Box( queueList, "queue-row" );
			row.IndexLabel = CinemaUi.Label( row.Root, $"{i + 1:00}", "queue-index" );

			var info = CinemaUi.Box( row.Root, "queue-info" );
			row.TitleLabel = CinemaUi.Label( info, "", "queue-title" );
			row.MetaLabel = CinemaUi.Label( info, "", "queue-meta" );

			row.DurationLabel = CinemaUi.Label( row.Root, "--:--", "queue-duration" );
			row.RemoveButton = CinemaUi.Button( row.Root, "×", "queue-remove-btn", () => OnRemoveQueueRowClicked( rowIndex ) );
			row.Root.Style.Display = DisplayMode.None;

			_queueRows[i] = row;
		}

		_queueEmptyCard = CinemaUi.Box( queueList, "queue-empty-card" );
		CinemaUi.Label( _queueEmptyCard, CinemaLoc.Get( "cinema.hud.menu.queue_empty_crest" ), "queue-empty-crest" );
		CinemaUi.Label( _queueEmptyCard, CinemaLoc.Get( "cinema.hud.menu.queue_empty_title" ), "queue-empty-title" );
		CinemaUi.Label( _queueEmptyCard, CinemaLoc.Get( "cinema.hud.menu.queue_empty_sub" ), "queue-empty-sub" );

		_queueMoreBanner = CinemaUi.Box( queueSection, "queue-more-banner" );
		_queueMoreText = CinemaUi.Label( _queueMoreBanner, "", "queue-more-text" );
		_queueMoreCount = CinemaUi.Label( _queueMoreBanner, CinemaLoc.Get( "cinema.hud.menu.queue_total", ("count", "0") ), "queue-more-count" );
		_queueMoreBanner.Style.Display = DisplayMode.None;

		// Footer
		var footer = CinemaUi.Box( inner, "concierge-footer" );
		CinemaUi.Label( footer, CinemaLoc.Get( "cinema.hud.menu.footer" ), "footer-text" );
		CinemaUi.Label( footer, CinemaLoc.Get( "cinema.hud.menu.footer_brand" ), "footer-brand" );

		_ = _queueButton;
		_ = _closeButton;
	}

	void UpdateUi()
	{
		var snap = CinemaClientState.Current;
		var menuOpen = CinemaUiState.MenuOpen;

		_menuPanel.Style.Display = menuOpen ? DisplayMode.Flex : DisplayMode.None;
		_dockObserverBar.Style.Display = menuOpen ? DisplayMode.None : DisplayMode.Flex;
		_dockMenuBtn.Text = CinemaLoc.Get( menuOpen ? "cinema.hud.tab_hide" : "cinema.hud.tab_menu" );

		if ( snap is null )
			return;

		// Notice toast & inline status timers: only reset when NoticeSerial changes so periodic snapshots never extend them.
		if ( snap.NoticeSerial != _lastNoticeSerial )
		{
			_lastNoticeSerial = snap.NoticeSerial;
			_activeNoticeTone = CinemaTheme.ParseTone( snap.NoticeTone );
			_activeNotice = CinemaLoc.ResolveNotice( snap );
			_noticeStartedAt = Time.Now;
			_noticeUntil = string.IsNullOrWhiteSpace( _activeNotice ) ? 0 : Time.Now + FeedbackSeconds;
		}

		if ( snap.NoticeSerial != _lastStatusSerial )
		{
			_lastStatusSerial = snap.NoticeSerial;
			_activeStatusTone = CinemaTheme.ParseTone( snap.NoticeTone );
			_activeStatus = CinemaLoc.ResolveNotice( snap );
			_statusUntil = string.IsNullOrWhiteSpace( _activeStatus ) ? 0 : Time.Now + StatusSeconds;
		}

		var theaterName = string.IsNullOrWhiteSpace( snap.TheaterName ) ? CinemaLoc.Get( "cinema.brand.name" ) : snap.TheaterName;
		_theaterHeading.Text = theaterName;
		_dockObserverRight.Text = theaterName.ToUpperInvariant();

		UpdateToast();
		UpdateInlineStatus( snap );
		UpdateDock( snap, theaterName );
		UpdateControlsAndTelemetry( snap );
		UpdateQueueList( snap );
	}

	void UpdateToast()
	{
		var showNotice = !string.IsNullOrWhiteSpace( _activeNotice ) && Time.Now < _noticeUntil;
		if ( !showNotice )
		{
			_toastPanel.Style.Display = DisplayMode.None;
			return;
		}

		ApplyToneClasses( _toastPanel, _activeNoticeTone );
		_toastBadge.Text = CinemaLoc.Get( CinemaLoc.ToneBadgeKey( _activeNoticeTone ) );
		_toastText.Text = _activeNotice;
		_toastPanel.Style.Display = DisplayMode.Flex;

		var remaining = Math.Clamp( ( _noticeUntil - Time.Now ) / FeedbackSeconds, 0.0, 1.0 );
		_toastTimerFill.Style.Width = Length.Percent( (float)( remaining * 100.0 ) );

		// Subtle fade-in / fade-out without CSS keyframe dependencies
		var elapsed = Time.Now - _noticeStartedAt;
		var fadeIn = Math.Clamp( elapsed / 0.16, 0.0, 1.0 );
		var fadeOut = Math.Clamp( ( _noticeUntil - Time.Now ) / 0.45, 0.0, 1.0 );
		_toastPanel.Style.Opacity = (float)Math.Min( fadeIn, fadeOut );
	}

	void UpdateInlineStatus( CinemaSnapshot snap )
	{
		var showStatus = !string.IsNullOrWhiteSpace( _activeStatus ) && Time.Now < _statusUntil;
		if ( showStatus )
		{
			_statusStrip.SetClass( "is-idle", false );
			ApplyToneClasses( _statusStrip, _activeStatusTone );
			_statusText.Text = _activeStatus;
		}
		else
		{
			_statusStrip.SetClass( "is-idle", true );
			ClearToneClasses( _statusStrip );
			_statusText.Text = CinemaLoc.Get( snap.QueueLocked
				? "cinema.hud.menu.status_locked"
				: "cinema.hud.menu.status_idle_http" );
		}
	}

	void UpdateDock( CinemaSnapshot snap, string theaterName )
	{
		var actual = CinemaScreenPanel.LocalScreen?.PlaybackSeconds;
		var pos = snap.IsPlaying && actual.HasValue ? actual.Value : CinemaClientState.GetPosition();

		if ( snap.HasMedia )
		{
			var isPaused = !snap.IsPlaying;
			_stateMedallion.SetClass( "is-paused", isPaused );
			_stateMedallion.SetClass( "is-standby", false );
			_stateMedallionLabel.Text = CinemaLoc.Get( isPaused ? "cinema.common.paused" : "cinema.common.now_showing" );

			// Subtle live pulse when actively playing
			_stateDot.Style.Opacity = isPaused
				? 1f
				: 0.52f + 0.48f * MathF.Sin( (float)Time.Now * 3.4f );

			_dockTitle.Text = string.IsNullOrWhiteSpace( snap.Title ) ? CinemaLoc.Get( "cinema.common.untitled_feature" ) : snap.Title;
			var requester = string.IsNullOrWhiteSpace( snap.Requester ) ? CinemaLoc.Get( "cinema.common.theater" ) : snap.Requester;
			_dockSubtitle.Text = CinemaLoc.Get( "cinema.hud.dock.presented_by", ("requester", requester), ("theater", theaterName) );

			var durationText = snap.Duration > 0f ? CinemaText.FormatTime( snap.Duration ) : CinemaLoc.Get( "cinema.common.live" );
			var estimate = snap.IsPlaying && !actual.HasValue ? "≈" : "";
			_dockTimecode.Text = $"{estimate}{CinemaText.FormatTime( pos )} / {durationText}";

			var fraction = snap.Duration > 0f ? Math.Clamp( pos / snap.Duration, 0f, 1f ) : 0f;
			_dockProgressFill.Style.Width = Length.Percent( fraction * 100f );
			_dockProgressFill.SetClass( "is-paused", isPaused );
		}
		else
		{
			_stateMedallion.SetClass( "is-paused", false );
			_stateMedallion.SetClass( "is-standby", true );
			_stateMedallionLabel.Text = CinemaLoc.Get( "cinema.common.standby" );
			_stateDot.Style.Opacity = 0.72f;

			_dockTitle.Text = CinemaLoc.Get( "cinema.hud.dock.no_film" );
			_dockSubtitle.Text = CinemaLoc.Get( snap.QueueLocked
				? "cinema.hud.dock.standby_subtitle_locked"
				: "cinema.hud.dock.standby_subtitle_unlocked" );
			_dockTimecode.Text = "--:-- / --:--";
			_dockProgressFill.Style.Width = Length.Percent( 0f );
			_dockProgressFill.SetClass( "is-paused", false );
		}

		_dockViewersVal.Text = snap.ViewerCount.ToString();
		_dockSkipVal.Text = $"{snap.SkipVotes}/{snap.SkipNeeded}";
		_dockSkipChip.SetClass( "is-highlight", snap.SkipVotes > 0 );
		_dockLockChip.Style.Display = snap.QueueLocked ? DisplayMode.Flex : DisplayMode.None;
	}

	void UpdateControlsAndTelemetry( CinemaSnapshot snap )
	{
		_telViewers.Text = snap.ViewerCount.ToString();
		_telSkip.Text = $"{snap.SkipVotes} / {snap.SkipNeeded}";
		_telSkipCell.SetClass( "is-accent", snap.SkipVotes > 0 );

		_telLock.Text = CinemaLoc.Get( snap.QueueLocked ? "cinema.common.locked" : "cinema.common.open" );
		_telLockCell.SetClass( "is-locked", snap.QueueLocked );

		_telWaiting.Text = snap.Queue.Count.ToString();

		// Local vote status (strictly cosmetic read from authoritative snapshot.SkipVoters)
		var localVoted = false;
		var localConn = Connection.Local;
		if ( localConn is not null && snap.SkipVoters is not null )
			localVoted = snap.SkipVoters.Contains( (ulong)localConn.SteamId );

		var localSteamId = Connection.Local is null ? 0UL : (ulong)Connection.Local.SteamId;
		var isAdmin = snap.AdminViewers?.Contains( localSteamId ) == true;
		_voteButton.Text = CinemaLoc.Get(
			localVoted ? "cinema.hud.menu.voted_skip" : "cinema.hud.menu.vote_skip",
			("votes", snap.SkipVotes.ToString()),
			("needed", snap.SkipNeeded.ToString()) );
		_voteButton.SetClass( "is-voted", localVoted );
		_voteButton.SetClass( "is-dimmed", !snap.HasMedia );

		_pauseButton.Text = CinemaLoc.Get( snap.HasMedia && !snap.IsPlaying ? "cinema.hud.menu.resume" : "cinema.hud.menu.pause" );
		_pauseButton.SetClass( "is-paused-active", snap.HasMedia && !snap.IsPlaying );
		_pauseButton.SetClass( "is-dimmed", !snap.HasMedia || !isAdmin );
		_pauseButton.Style.Display = isAdmin ? DisplayMode.Flex : DisplayMode.None;

		_backButton.SetClass( "is-dimmed", !snap.HasMedia );
		_forwardButton.SetClass( "is-dimmed", !snap.HasMedia );
		_nextButton.SetClass( "is-dimmed", !snap.HasMedia );
		_backButton.Style.Display = isAdmin ? DisplayMode.Flex : DisplayMode.None;
		_forwardButton.Style.Display = isAdmin ? DisplayMode.Flex : DisplayMode.None;
		_nextButton.Style.Display = isAdmin ? DisplayMode.Flex : DisplayMode.None;

		_lockButton.Text = CinemaLoc.Get( snap.QueueLocked ? "cinema.hud.menu.unlock_queue" : "cinema.hud.menu.lock_queue" );
		_lockButton.SetClass( "is-locked-active", snap.QueueLocked );
		_lockButton.Style.Display = isAdmin ? DisplayMode.Flex : DisplayMode.None;

		_clearButton.SetClass( "is-dimmed", snap.Queue.Count == 0 );
		_clearButton.Style.Display = isAdmin ? DisplayMode.Flex : DisplayMode.None;
		UpdateVolumeRow();
	}

	void UpdateQueueList( CinemaSnapshot snap )
	{
		var queue = snap.Queue;
		var count = queue.Count;

		_queueCountTag.Text = count == 0
			? CinemaLoc.Get( "cinema.hud.menu.queue_count_empty" )
			: count == 1
				? CinemaLoc.Get( "cinema.hud.menu.queue_count_one" )
				: CinemaLoc.Get( "cinema.hud.menu.queue_count_other", ("count", count.ToString()) );
		_queueEmptyCard.Style.Display = count == 0 ? DisplayMode.Flex : DisplayMode.None;

		for ( var i = 0; i < _queueRows.Length; i++ )
		{
			var row = _queueRows[i];
			if ( i < count )
			{
				var item = queue[i];
				row.ItemId = item.Id;
				row.IndexLabel.Text = $"{i + 1:00}";
				row.TitleLabel.Text = string.IsNullOrWhiteSpace( item.Title ) ? CinemaLoc.Get( "cinema.common.untitled_video" ) : item.Title;
				var requester = string.IsNullOrWhiteSpace( item.Requester ) ? CinemaLoc.Get( "cinema.common.viewer" ) : item.Requester;
				row.MetaLabel.Text = CinemaLoc.Get( "cinema.hud.menu.queue_row_meta", ("requester", requester) );
				row.DurationLabel.Text = item.Duration > 0f ? CinemaText.FormatTime( item.Duration ) : CinemaLoc.Get( "cinema.common.stream" );
				var localId = Connection.Local is null ? 0UL : (ulong)Connection.Local.SteamId;
				var canRemove = item.RequesterId == localId || snap.AdminViewers?.Contains( localId ) == true;
				row.RemoveButton.Style.Display = canRemove ? DisplayMode.Flex : DisplayMode.None;
				row.Root.Style.Display = DisplayMode.Flex;
			}
			else
			{
				row.ItemId = 0;
				row.Root.Style.Display = DisplayMode.None;
				row.RemoveButton.Style.Display = DisplayMode.None;
			}
		}

		if ( count > QueueRowsShown )
		{
			var extra = count - QueueRowsShown;
			_queueMoreText.Text = extra == 1
				? CinemaLoc.Get( "cinema.hud.menu.queue_more_one" )
				: CinemaLoc.Get( "cinema.hud.menu.queue_more_other", ("count", extra.ToString()) );
			_queueMoreCount.Text = CinemaLoc.Get( "cinema.hud.menu.queue_total", ("count", count.ToString()) );
			_queueMoreBanner.Style.Display = DisplayMode.Flex;
		}
		else
		{
			_queueMoreBanner.Style.Display = DisplayMode.None;
		}
	}

	static void ApplyToneClasses( Panel panel, CinemaTheme.NoticeTone tone )
	{
		panel.SetClass( "tone-info", tone == CinemaTheme.NoticeTone.Info );
		panel.SetClass( "tone-success", tone == CinemaTheme.NoticeTone.Success );
		panel.SetClass( "tone-warning", tone == CinemaTheme.NoticeTone.Warning );
		panel.SetClass( "tone-error", tone == CinemaTheme.NoticeTone.Error );
	}

	static void ClearToneClasses( Panel panel )
	{
		panel.SetClass( "tone-info", false );
		panel.SetClass( "tone-success", false );
		panel.SetClass( "tone-warning", false );
		panel.SetClass( "tone-error", false );
	}

	void OnQueueClicked()
	{
		var url = ( _urlEntry.Text ?? "" ).Trim();
		CinemaRpc.RequestVideoRpc( url, "" );
		if ( !string.IsNullOrEmpty( url ) )
			_urlEntry.Text = "";
	}

	void OnPauseClicked()
	{
		var snap = CinemaClientState.Current;
		if ( snap is not null && snap.HasMedia )
			CinemaRpc.SetPausedRpc( snap.IsPlaying );
	}

	void OnLockClicked()
	{
		var snap = CinemaClientState.Current;
		if ( snap is not null )
			CinemaRpc.SetQueueLockedRpc( !snap.QueueLocked );
	}

	void OnRemoveQueueRowClicked( int rowIndex )
	{
		if ( rowIndex < 0 || rowIndex >= _queueRows.Length )
			return;

		var id = _queueRows[rowIndex].ItemId;
		if ( id > 0 )
			CinemaRpc.RemoveQueueItemRpc( id );
	}

	void ToggleMenu()
	{
		CinemaUiState.MenuOpen = !CinemaUiState.MenuOpen;
		if ( !CinemaUiState.MenuOpen )
			InputFocus.Clear();
	}

	void CloseMenu()
	{
		CinemaUiState.MenuOpen = false;
		InputFocus.Clear();
	}
}
