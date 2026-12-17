/// <summary>
/// Shared Art Deco "Premiere Cinema" design tokens, semantic notice classification,
/// and pure-C# embedded stylesheets for both the screen-space HUD and 3D WorldPanel screen.
/// </summary>
public static class CinemaTheme
{
	public enum NoticeTone
	{
		Info,
		Success,
		Warning,
		Error
	}

	// Core palette constants (used for dynamic C#-driven micro-animations)
	public static readonly Color ChampagneGold = new( 0.898f, 0.757f, 0.482f, 1f );
	public static readonly Color AntiqueBrass = new( 0.651f, 0.514f, 0.267f, 1f );
	public static readonly Color Ivory = new( 0.965f, 0.945f, 0.906f, 1f );
	public static readonly Color WarmMuted = new( 0.545f, 0.514f, 0.467f, 1f );
	public static readonly Color VelvetCrimson = new( 0.910f, 0.357f, 0.431f, 1f );
	public static readonly Color CinemaCyan = new( 0.400f, 0.831f, 0.910f, 1f );
	public static readonly Color AmberPause = new( 0.941f, 0.643f, 0.294f, 1f );
	public static readonly Color MintLive = new( 0.435f, 0.878f, 0.663f, 1f );

	/// <summary>
	/// Maps the server-provided notice tone ("info" / "success" / "warning" / "error") to presentation styling.
	/// Tones are language-independent, so translated notices keep the same semantic colouring in every locale.
	/// </summary>
	public static NoticeTone ParseTone( string tone ) => ( tone ?? "" ).Trim().ToLowerInvariant() switch
	{
		"success" => NoticeTone.Success,
		"warning" => NoticeTone.Warning,
		"error" => NoticeTone.Error,
		_ => NoticeTone.Info
	};

	public static string ToneClass( NoticeTone tone ) => tone switch
	{
		NoticeTone.Error => "tone-error",
		NoticeTone.Success => "tone-success",
		NoticeTone.Warning => "tone-warning",
		_ => "tone-info"
	};

	public static string Truncate( string value, int maxChars )
	{
		if ( string.IsNullOrEmpty( value ) )
			return "";

		return value.Length <= maxChars ? value : value[..( maxChars - 1 )] + "…";
	}

	/// <summary>
	/// Screen-space HUD stylesheet (parsed directly onto CinemaHud's root panel).
	/// Built for ScreenPanel ConsistentHeight (1080 logical height) and responsive across 1135x613, 1280x720, 1920x1080.
	/// </summary>
	public const string HudStylesheet = """
.cinema-hud-root {
	position: absolute;
	left: 0px;
	top: 0px;
	width: 100%;
	height: 100%;
	pointer-events: none;
	font-family: Inter;
	color: #F6F1E7;
}

/* ============================================================================
   TOP-LEFT FLOATING NOTICE TOAST
   ============================================================================ */
.notice-toast {
	position: absolute;
	left: 26px;
	top: 24px;
	max-width: 520px;
	min-width: 280px;
	flex-direction: column;
	background: linear-gradient(135deg, rgba(14, 17, 29, 0.95) 0%, rgba(10, 12, 21, 0.92) 100%);
	border: 1px solid rgba(229, 193, 123, 0.32);
	border-left: 4px solid #66D4E8;
	border-radius: 6px;
	box-shadow: 0px 14px 36px rgba(0, 0, 0, 0.58), 0px 0px 1px rgba(246, 223, 168, 0.35);
	backdrop-filter: blur(16px);
	overflow: hidden;
	pointer-events: none;
	transition: opacity 0.18s ease-out;
}

.notice-toast.tone-error {
	border-color: rgba(232, 91, 110, 0.48);
	border-left-color: #E85B6E;
	background: linear-gradient(135deg, rgba(44, 14, 24, 0.95) 0%, rgba(17, 11, 18, 0.94) 100%);
}

.notice-toast.tone-success {
	border-color: rgba(111, 224, 169, 0.42);
	border-left-color: #6FE0A9;
	background: linear-gradient(135deg, rgba(13, 30, 27, 0.95) 0%, rgba(10, 14, 22, 0.94) 100%);
}

.notice-toast.tone-warning {
	border-color: rgba(229, 193, 123, 0.50);
	border-left-color: #E5C17B;
	background: linear-gradient(135deg, rgba(31, 23, 16, 0.95) 0%, rgba(13, 14, 22, 0.94) 100%);
}

.notice-toast.tone-info {
	border-color: rgba(102, 212, 232, 0.38);
	border-left-color: #66D4E8;
}

.notice-toast-body {
	flex-direction: row;
	align-items: center;
	padding: 12px 16px 11px 14px;
	gap: 12px;
}

.notice-badge {
	font-family: Poppins;
	font-size: 11px;
	font-weight: 700;
	letter-spacing: 1.8px;
	padding: 3px 8px;
	border-radius: 3px;
	background-color: rgba(102, 212, 232, 0.16);
	color: #66D4E8;
	flex-shrink: 0;
}

.notice-toast.tone-error .notice-badge {
	background-color: rgba(232, 91, 110, 0.22);
	color: #FF8B9A;
}

.notice-toast.tone-success .notice-badge {
	background-color: rgba(111, 224, 169, 0.18);
	color: #88F0BC;
}

.notice-toast.tone-warning .notice-badge {
	background-color: rgba(229, 193, 123, 0.18);
	color: #F6DFA8;
}

.notice-toast-text {
	font-size: 14px;
	font-weight: 500;
	line-height: 20px;
	color: #F6F1E7;
	flex-grow: 1;
	flex-shrink: 1;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
}

.notice-timer-track {
	width: 100%;
	height: 2px;
	background-color: rgba(255, 255, 255, 0.08);
}

.notice-timer-fill {
	height: 100%;
	width: 100%;
	background-color: #E5C17B;
}

.notice-toast.tone-error .notice-timer-fill { background-color: #E85B6E; }
.notice-toast.tone-success .notice-timer-fill { background-color: #6FE0A9; }
.notice-toast.tone-info .notice-timer-fill { background-color: #66D4E8; }

/* ============================================================================
   BOTTOM PREMIERE NOW-PLAYING DOCK (ALWAYS VISIBLE, UNOBSTRUCTIVE)
   ============================================================================ */
.dock-anchor {
	position: absolute;
	left: 0px;
	right: 0px;
	bottom: 20px;
	justify-content: center;
	align-items: flex-end;
	pointer-events: none;
}

.premiere-dock {
	width: 1080px;
	max-width: 94%;
	flex-direction: column;
	background: linear-gradient(180deg, rgba(16, 19, 32, 0.93) 0%, rgba(9, 11, 19, 0.96) 100%);
	border: 1px solid rgba(229, 193, 123, 0.36);
	border-radius: 8px;
	box-shadow: 0px 18px 46px rgba(0, 0, 0, 0.68), 0px 0px 24px rgba(92, 22, 40, 0.18);
	backdrop-filter: blur(18px);
	pointer-events: all;
	overflow: hidden;
}

.dock-top-ornament {
	width: 100%;
	height: 2px;
	background: linear-gradient(90deg, rgba(229, 193, 123, 0.08) 0%, rgba(229, 193, 123, 0.85) 50%, rgba(229, 193, 123, 0.08) 100%);
}

.dock-main-row {
	flex-direction: row;
	align-items: center;
	justify-content: space-between;
	padding: 12px 18px 11px 18px;
	gap: 18px;
}

.dock-left {
	flex-direction: row;
	align-items: center;
	gap: 14px;
	flex-grow: 1;
	flex-shrink: 1;
	min-width: 0px;
	overflow: hidden;
}

.state-medallion {
	flex-direction: row;
	align-items: center;
	gap: 7px;
	padding: 6px 11px;
	border-radius: 4px;
	background-color: rgba(229, 193, 123, 0.12);
	border: 1px solid rgba(229, 193, 123, 0.38);
	flex-shrink: 0;
}

.state-medallion.is-paused {
	background-color: rgba(240, 164, 75, 0.15);
	border-color: rgba(240, 164, 75, 0.48);
}

.state-medallion.is-standby {
	background-color: rgba(92, 22, 40, 0.34);
	border-color: rgba(229, 193, 123, 0.24);
}

.state-dot {
	width: 7px;
	height: 7px;
	border-radius: 4px;
	background-color: #6FE0A9;
	flex-shrink: 0;
}

.state-medallion.is-paused .state-dot {
	background-color: #F0A44B;
}

.state-medallion.is-standby .state-dot {
	background-color: #A68344;
}

.state-medallion-label {
	font-family: Poppins;
	font-size: 11px;
	font-weight: 700;
	letter-spacing: 2px;
	color: #F6DFA8;
	white-space: nowrap;
}

.state-medallion.is-paused .state-medallion-label {
	color: #FFD096;
}

.state-medallion.is-standby .state-medallion-label {
	color: #C9C1B2;
}

.dock-title-stack {
	flex-direction: column;
	flex-grow: 1;
	flex-shrink: 1;
	min-width: 0px;
	overflow: hidden;
	gap: 2px;
}

.dock-title {
	font-family: Poppins;
	font-size: 19px;
	font-weight: 600;
	color: #F6F1E7;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
	text-shadow: 0px 1px 6px rgba(0, 0, 0, 0.55);
}

.dock-subtitle {
	font-size: 12px;
	font-weight: 500;
	color: #B6AEA0;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
}

.dock-right {
	flex-direction: row;
	align-items: center;
	gap: 10px;
	flex-shrink: 0;
}

.dock-timecode {
	font-family: "Roboto Mono";
	font-size: 13px;
	font-weight: 600;
	color: #F6DFA8;
	background-color: rgba(8, 10, 17, 0.72);
	border: 1px solid rgba(229, 193, 123, 0.22);
	border-radius: 4px;
	padding: 5px 10px;
	white-space: nowrap;
}

.dock-chip {
	flex-direction: row;
	align-items: center;
	gap: 5px;
	padding: 5px 9px;
	border-radius: 4px;
	background-color: rgba(255, 255, 255, 0.045);
	border: 1px solid rgba(255, 255, 255, 0.09);
	flex-shrink: 0;
}

.dock-chip-key {
	font-family: Poppins;
	font-size: 10px;
	font-weight: 700;
	letter-spacing: 1.4px;
	color: #9A9285;
}

.dock-chip-val {
	font-family: "Roboto Mono";
	font-size: 12px;
	font-weight: 700;
	color: #EDE6D9;
}

.dock-chip.is-highlight {
	background-color: rgba(92, 22, 40, 0.45);
	border-color: rgba(232, 91, 110, 0.45);
}

.dock-chip.is-highlight .dock-chip-val {
	color: #FFD0D6;
}

.dock-chip.is-locked {
	background-color: rgba(240, 164, 75, 0.16);
	border-color: rgba(240, 164, 75, 0.48);
}

.dock-chip.is-locked .dock-chip-key,
.dock-chip.is-locked .dock-chip-val {
	color: #FFD29D;
}

.dock-menu-btn {
	flex-direction: row;
	align-items: center;
	justify-content: center;
	padding: 6px 12px;
	border-radius: 4px;
	background: linear-gradient(180deg, rgba(229, 193, 123, 0.22) 0%, rgba(166, 131, 68, 0.18) 100%);
	border: 1px solid rgba(229, 193, 123, 0.55);
	color: #F6DFA8;
	font-family: Poppins;
	font-size: 12px;
	font-weight: 700;
	letter-spacing: 1.4px;
	cursor: pointer;
	pointer-events: all;
	transition: all 0.12s ease-out;
}

.dock-menu-btn:hover {
	background: linear-gradient(180deg, rgba(229, 193, 123, 0.36) 0%, rgba(166, 131, 68, 0.28) 100%);
	border-color: #F6DFA8;
	color: #FFFFFF;
}

.dock-menu-btn:active {
	background-color: rgba(229, 193, 123, 0.14);
}

/* Progress scrubber along dock bottom */
.dock-progress-wrap {
	width: 100%;
	height: 5px;
	background-color: rgba(255, 255, 255, 0.08);
	position: relative;
	overflow: hidden;
}

.dock-progress-fill {
	height: 100%;
	width: 0%;
	background: linear-gradient(90deg, #9C7836 0%, #E5C17B 78%, #FFF0C4 100%);
	box-shadow: 0px 0px 10px rgba(229, 193, 123, 0.7);
}

.dock-progress-fill.is-paused {
	background: linear-gradient(90deg, #9E6322 0%, #F0A44B 100%);
	box-shadow: 0px 0px 8px rgba(240, 164, 75, 0.55);
}

.dock-observer-bar {
	flex-direction: row;
	align-items: center;
	justify-content: space-between;
	padding: 5px 18px 6px 18px;
	background-color: rgba(6, 8, 14, 0.65);
	border-top: 1px solid rgba(255, 255, 255, 0.05);
}

.dock-observer-hint {
	font-size: 11px;
	font-weight: 500;
	letter-spacing: 0.4px;
	color: #8E877B;
}

.dock-observer-right {
	font-family: Poppins;
	font-size: 11px;
	font-weight: 700;
	letter-spacing: 1.6px;
	color: #A68344;
}

/* ============================================================================
   RIGHT-DOCKED ART DECO CONCIERGE & PROJECTION BOOTH MENU
   ============================================================================ */
.concierge-panel {
	position: absolute;
	right: 24px;
	top: 18px;
	bottom: 116px;
	width: 548px;
	max-width: 46%;
	flex-direction: column;
	background: linear-gradient(168deg, rgba(16, 20, 34, 0.94) 0%, rgba(10, 12, 21, 0.96) 55%, rgba(18, 10, 17, 0.96) 100%);
	border: 1px solid rgba(229, 193, 123, 0.42);
	border-radius: 10px;
	box-shadow: 0px 24px 64px rgba(0, 0, 0, 0.74), 0px 0px 28px rgba(92, 22, 40, 0.22);
	backdrop-filter: blur(22px);
	pointer-events: all;
	overflow: hidden;
}

.concierge-crown {
	width: 100%;
	height: 3px;
	background: linear-gradient(90deg, #5C1628 0%, #E5C17B 35%, #FFF0C4 50%, #E5C17B 65%, #5C1628 100%);
	flex-shrink: 0;
}

.concierge-inner {
	flex-direction: column;
	flex-grow: 1;
	padding: 13px 18px 11px 18px;
	gap: 10px;
	overflow: hidden;
}

/* Header */
.concierge-header {
	flex-direction: row;
	align-items: flex-start;
	justify-content: space-between;
	gap: 12px;
	flex-shrink: 0;
}

.header-brand {
	flex-direction: column;
	gap: 1px;
	flex-grow: 1;
	min-width: 0px;
}

.eyebrow-gold {
	font-family: Poppins;
	font-size: 11px;
	font-weight: 700;
	letter-spacing: 2.4px;
	color: #C9A762;
	text-transform: uppercase;
}

.theater-heading {
	font-family: Poppins;
	font-size: 22px;
	font-weight: 700;
	color: #F6F1E7;
	letter-spacing: 0.4px;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
}

.header-close-btn {
	width: 34px;
	height: 34px;
	border-radius: 6px;
	align-items: center;
	justify-content: center;
	background-color: rgba(255, 255, 255, 0.05);
	border: 1px solid rgba(229, 193, 123, 0.28);
	color: #D8CFC0;
	font-family: Inter;
	font-size: 16px;
	font-weight: 700;
	cursor: pointer;
	flex-shrink: 0;
	transition: all 0.12s ease-out;
}

.header-close-btn:hover {
	background-color: rgba(92, 22, 40, 0.65);
	border-color: #E5C17B;
	color: #FFFFFF;
}

.header-close-btn:active {
	background-color: rgba(92, 22, 40, 0.9);
}

/* Telemetry bar (4 uniform cells) */
.telemetry-strip {
	flex-direction: row;
	gap: 8px;
	flex-shrink: 0;
}

.telemetry-cell {
	flex-grow: 1;
	flex-basis: 0px;
	flex-direction: column;
	padding: 8px 10px;
	border-radius: 6px;
	background-color: rgba(8, 10, 18, 0.66);
	border: 1px solid rgba(229, 193, 123, 0.16);
	gap: 2px;
}

.telemetry-cell.is-accent {
	background-color: rgba(92, 22, 40, 0.34);
	border-color: rgba(232, 91, 110, 0.42);
}

.telemetry-cell.is-locked {
	background-color: rgba(240, 164, 75, 0.14);
	border-color: rgba(240, 164, 75, 0.46);
}

.telemetry-label {
	font-family: Poppins;
	font-size: 10px;
	font-weight: 700;
	letter-spacing: 1.5px;
	color: #8E877B;
}

.telemetry-value {
	font-family: "Roboto Mono";
	font-size: 14px;
	font-weight: 700;
	color: #F6F1E7;
}

.telemetry-cell.is-accent .telemetry-value { color: #FFB6C0; }
.telemetry-cell.is-locked .telemetry-value { color: #FFD096; }

/* Ornamental hairline divider */
.deco-rule {
	width: 100%;
	height: 1px;
	background: linear-gradient(90deg, rgba(229, 193, 123, 0.05) 0%, rgba(229, 193, 123, 0.42) 50%, rgba(229, 193, 123, 0.05) 100%);
	flex-shrink: 0;
}

/* Local audio is available to every viewer, independent of booth privileges. */
.volume-row {
	align-items: center;
	flex-shrink: 0;
	gap: 12px;
	height: 48px;
	padding: 0px 10px 0px 14px;
	border: 1px solid rgba(229, 193, 123, 0.28);
	border-radius: 6px;
	background: linear-gradient(90deg, rgba(229, 193, 123, 0.10), rgba(229, 193, 123, 0.03));
}

.volume-title, .volume-value {
	color: #F6DFA8;
	font-size: 15px;
	font-weight: 700;
	flex-shrink: 0;
}

.volume-value {
	width: 48px;
	text-align: right;
}

.volume-row .volume-slider.slidercontrol {
	flex-grow: 1;
	flex-basis: 0px;
	min-width: 0px;
	height: 36px;
	cursor: pointer;
	pointer-events: all;
}

.volume-row .volume-slider.slidercontrol > .inner > .track {
	height: 6px;
	border-radius: 3px;
	background-color: #454454;
}

.volume-row .volume-slider.slidercontrol > .inner > .track > .track-active {
	background-color: #E5C17B;
	border-radius: 3px;
}

.volume-row .volume-slider.slidercontrol > .inner > .track > .thumb {
	width: 16px;
	height: 16px;
	border-radius: 8px;
	background-color: #FFF0C4;
	box-shadow: 0px 0px 8px rgba(229, 193, 123, 0.45);
}

.volume-row .btn-transport.volume-mute {
	flex-grow: 0;
	flex-basis: 84px;
	height: 31px;
	font-size: 13px;
}

.volume-unavailable {
	flex-grow: 1;
	text-align: right;
	font-size: 13px;
	color: #CFBFAC;
}

/* Section blocks */
.section-block {
	flex-direction: column;
	gap: 7px;
	flex-shrink: 0;
}

.section-header-row {
	flex-direction: row;
	align-items: center;
	justify-content: space-between;
	gap: 8px;
}

.section-tag {
	font-family: Poppins;
	font-size: 10px;
	font-weight: 700;
	letter-spacing: 1.4px;
	color: #8E877B;
	padding: 2px 7px;
	border-radius: 3px;
	background-color: rgba(255, 255, 255, 0.04);
	border: 1px solid rgba(255, 255, 255, 0.08);
}

.section-tag.is-admin {
	color: #E5C17B;
	background-color: rgba(229, 193, 123, 0.11);
	border-color: rgba(229, 193, 123, 0.28);
}

/* Request URL row */
.request-row {
	flex-direction: row;
	gap: 8px;
	align-items: stretch;
	height: 42px;
}

.url-input {
	flex-grow: 1;
	flex-shrink: 1;
	min-width: 0px;
	height: 42px;
	padding: 0px 13px;
	background-color: rgba(7, 9, 16, 0.92);
	border: 1px solid rgba(229, 193, 123, 0.28);
	border-radius: 6px;
	color: #F6F1E7;
	font-family: Inter;
	font-size: 13px;
	align-items: center;
	overflow: hidden;
	transition: border-color 0.14s ease-out, box-shadow 0.14s ease-out;
}

.url-input:hover {
	border-color: rgba(229, 193, 123, 0.55);
}

.url-input:focus {
	border-color: #F6DFA8;
	box-shadow: 0px 0px 0px 2px rgba(229, 193, 123, 0.22);
	background-color: rgba(11, 14, 24, 0.98);
}

.url-input .placeholder {
	color: #D8CFC0;
	opacity: 0.62;
}

/* Buttons — clear semantic hierarchy */
.btn-primary-gold {
	height: 42px;
	padding: 0px 18px;
	border-radius: 6px;
	background: linear-gradient(180deg, #EED08F 0%, #CFA556 100%);
	border: 1px solid #FFF0C4;
	color: #130F09;
	font-family: Poppins;
	font-size: 13px;
	font-weight: 700;
	letter-spacing: 0.4px;
	align-items: center;
	justify-content: center;
	flex-shrink: 0;
	cursor: pointer;
	box-shadow: 0px 4px 14px rgba(229, 193, 123, 0.25);
	transition: all 0.12s ease-out;
}

.btn-primary-gold:hover {
	background: linear-gradient(180deg, #FAE3AC 0%, #E0B96A 100%);
	box-shadow: 0px 6px 18px rgba(229, 193, 123, 0.42);
}

.btn-primary-gold:active {
	background: linear-gradient(180deg, #CFA556 0%, #B38A3F 100%);
}

/* Inline 4-second status pill */
.status-strip {
	min-height: 26px;
	padding: 5px 11px;
	border-radius: 5px;
	flex-direction: row;
	align-items: center;
	gap: 8px;
	background-color: rgba(255, 255, 255, 0.03);
	border: 1px solid rgba(255, 255, 255, 0.06);
}

.status-strip.is-idle {
	opacity: 0.55;
}

.status-strip.tone-error {
	background-color: rgba(232, 91, 110, 0.16);
	border-color: rgba(232, 91, 110, 0.44);
}

.status-strip.tone-success {
	background-color: rgba(111, 224, 169, 0.14);
	border-color: rgba(111, 224, 169, 0.38);
}

.status-strip.tone-warning {
	background-color: rgba(229, 193, 123, 0.14);
	border-color: rgba(229, 193, 123, 0.38);
}

.status-strip.tone-info {
	background-color: rgba(102, 212, 232, 0.12);
	border-color: rgba(102, 212, 232, 0.32);
}

.status-dot {
	width: 6px;
	height: 6px;
	border-radius: 3px;
	background-color: #8E877B;
	flex-shrink: 0;
}

.status-strip.tone-error .status-dot { background-color: #FF788B; }
.status-strip.tone-success .status-dot { background-color: #6FE0A9; }
.status-strip.tone-warning .status-dot { background-color: #E5C17B; }
.status-strip.tone-info .status-dot { background-color: #66D4E8; }

.status-text {
	font-size: 12px;
	font-weight: 500;
	color: #C9C1B2;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
	flex-grow: 1;
}

.status-strip.tone-error .status-text { color: #FFC2CA; }
.status-strip.tone-success .status-text { color: #B9F7D9; }
.status-strip.tone-warning .status-text { color: #F9E5B7; }
.status-strip.tone-info .status-text { color: #BFEFF8; }

/* Vote skip accent button (Velvet Burgundy) */
.btn-vote-velvet {
	width: 100%;
	height: 40px;
	padding: 0px 16px;
	border-radius: 6px;
	background: linear-gradient(90deg, rgba(108, 26, 48, 0.92) 0%, rgba(138, 34, 62, 0.92) 50%, rgba(108, 26, 48, 0.92) 100%);
	border: 1px solid rgba(229, 193, 123, 0.45);
	color: #FAF3E6;
	font-family: Poppins;
	font-size: 13px;
	font-weight: 600;
	letter-spacing: 0.6px;
	align-items: center;
	justify-content: center;
	cursor: pointer;
	box-shadow: 0px 4px 14px rgba(92, 22, 40, 0.36);
	transition: all 0.12s ease-out;
}

.btn-vote-velvet:hover {
	background: linear-gradient(90deg, rgba(134, 32, 60, 0.96) 0%, rgba(168, 42, 76, 0.96) 50%, rgba(134, 32, 60, 0.96) 100%);
	border-color: #F6DFA8;
	color: #FFFFFF;
}

.btn-vote-velvet:active {
	background-color: rgba(84, 18, 36, 0.98);
}

.btn-vote-velvet.is-voted {
	background: linear-gradient(90deg, rgba(154, 42, 66, 0.95) 0%, rgba(186, 62, 78, 0.95) 100%);
	border-color: #F6DFA8;
}

.btn-vote-velvet.is-dimmed {
	opacity: 0.56;
}

/* Control grids */
.control-row-4 {
	flex-direction: row;
	gap: 8px;
}

.control-row-3 {
	flex-direction: row;
	gap: 8px;
}

.btn-transport {
	flex-grow: 1;
	flex-basis: 0px;
	height: 36px;
	border-radius: 5px;
	background: linear-gradient(180deg, rgba(30, 36, 56, 0.92) 0%, rgba(20, 24, 39, 0.94) 100%);
	border: 1px solid rgba(229, 193, 123, 0.24);
	color: #EFE8DB;
	font-family: Inter;
	font-size: 12px;
	font-weight: 600;
	align-items: center;
	justify-content: center;
	cursor: pointer;
	transition: all 0.12s ease-out;
}

.btn-transport:hover {
	background: linear-gradient(180deg, rgba(44, 52, 78, 0.96) 0%, rgba(28, 34, 54, 0.96) 100%);
	border-color: rgba(229, 193, 123, 0.62);
	color: #FFFFFF;
}

.btn-transport:active {
	background-color: rgba(16, 20, 34, 0.98);
}

.btn-transport.is-paused-active {
	background: linear-gradient(180deg, rgba(240, 164, 75, 0.30) 0%, rgba(168, 102, 32, 0.26) 100%);
	border-color: #F0A44B;
	color: #FFE0B5;
}

.btn-transport.is-locked-active {
	background: linear-gradient(180deg, rgba(240, 164, 75, 0.28) 0%, rgba(154, 92, 26, 0.24) 100%);
	border-color: #F0A44B;
	color: #FFE0B5;
}

.btn-transport.is-dimmed {
	opacity: 0.54;
}

.btn-danger {
	flex-grow: 1;
	flex-basis: 0px;
	height: 36px;
	border-radius: 5px;
	background: linear-gradient(180deg, rgba(66, 20, 32, 0.88) 0%, rgba(44, 13, 22, 0.92) 100%);
	border: 1px solid rgba(232, 91, 110, 0.36);
	color: #F8BCC5;
	font-family: Inter;
	font-size: 12px;
	font-weight: 600;
	align-items: center;
	justify-content: center;
	cursor: pointer;
	transition: all 0.12s ease-out;
}

.btn-danger:hover {
	background: linear-gradient(180deg, rgba(108, 28, 46, 0.95) 0%, rgba(76, 18, 32, 0.96) 100%);
	border-color: #FF788B;
	color: #FFFFFF;
}

.btn-danger:active {
	background-color: rgba(54, 12, 22, 0.98);
}

.btn-danger.is-dimmed {
	opacity: 0.54;
}

.btn-ghost {
	flex-grow: 1;
	flex-basis: 0px;
	height: 36px;
	border-radius: 5px;
	background-color: rgba(255, 255, 255, 0.04);
	border: 1px solid rgba(255, 255, 255, 0.14);
	color: #D0C7B8;
	font-family: Inter;
	font-size: 12px;
	font-weight: 600;
	align-items: center;
	justify-content: center;
	cursor: pointer;
	transition: all 0.12s ease-out;
}

.btn-ghost:hover {
	background-color: rgba(229, 193, 123, 0.12);
	border-color: rgba(229, 193, 123, 0.45);
	color: #F6DFA8;
}

.btn-ghost:active {
	background-color: rgba(255, 255, 255, 0.02);
}

.admin-caption {
	font-size: 11px;
	color: #847D72;
	line-height: 15px;
}

/* ============================================================================
   PLAYBILL / UP NEXT QUEUE SECTION
   ============================================================================ */
.queue-section {
	flex-direction: column;
	flex-grow: 1;
	gap: 8px;
	min-height: 0px;
	overflow: hidden;
}

.queue-list {
	flex-direction: column;
	gap: 5px;
	flex-grow: 1;
	min-height: 0px;
	overflow: scroll;
}

.queue-row {
	flex-direction: row;
	align-items: center;
	gap: 10px;
	padding: 6px 10px;
	border-radius: 6px;
	background: linear-gradient(90deg, rgba(22, 26, 42, 0.84) 0%, rgba(15, 18, 30, 0.78) 100%);
	border: 1px solid rgba(229, 193, 123, 0.14);
	flex-shrink: 0;
	transition: border-color 0.12s ease-out, background-color 0.12s ease-out;
}

.queue-row:hover {
	border-color: rgba(229, 193, 123, 0.36);
	background-color: rgba(28, 33, 52, 0.92);
}

.queue-index {
	width: 26px;
	height: 26px;
	border-radius: 4px;
	background-color: rgba(229, 193, 123, 0.12);
	border: 1px solid rgba(229, 193, 123, 0.30);
	align-items: center;
	justify-content: center;
	text-align: center;
	line-height: 24px;
	font-family: "Roboto Mono";
	font-size: 11px;
	font-weight: 700;
	color: #E5C17B;
	flex-shrink: 0;
}

.queue-info {
	flex-direction: column;
	flex-grow: 1;
	flex-shrink: 1;
	min-width: 0px;
	overflow: hidden;
	gap: 1px;
}

.queue-title {
	font-family: Inter;
	font-size: 13px;
	font-weight: 600;
	color: #F4EFE6;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
}

.queue-meta {
	font-size: 11px;
	color: #938C80;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
}

.queue-duration {
	font-family: "Roboto Mono";
	font-size: 11px;
	font-weight: 600;
	color: #C9A762;
	padding: 3px 7px;
	border-radius: 3px;
	background-color: rgba(8, 10, 17, 0.65);
	border: 1px solid rgba(229, 193, 123, 0.16);
	flex-shrink: 0;
}

.queue-remove-btn {
	width: 26px;
	height: 26px;
	border-radius: 4px;
	align-items: center;
	justify-content: center;
	background-color: rgba(255, 255, 255, 0.04);
	border: 1px solid rgba(255, 255, 255, 0.10);
	color: #A0988B;
	font-family: Inter;
	font-size: 13px;
	font-weight: 700;
	cursor: pointer;
	flex-shrink: 0;
	transition: all 0.12s ease-out;
}

.queue-remove-btn:hover {
	background-color: rgba(154, 34, 54, 0.82);
	border-color: #FF8B9A;
	color: #FFFFFF;
}

.queue-empty-card {
	flex-direction: column;
	align-items: center;
	justify-content: center;
	padding: 26px 20px;
	border-radius: 8px;
	background: linear-gradient(180deg, rgba(16, 19, 32, 0.62) 0%, rgba(11, 13, 22, 0.56) 100%);
	border: 1px solid rgba(229, 193, 123, 0.18);
	gap: 6px;
}

.queue-empty-crest {
	font-family: Poppins;
	font-size: 12px;
	font-weight: 700;
	letter-spacing: 3px;
	color: #A68344;
}

.queue-empty-title {
	font-family: Poppins;
	font-size: 16px;
	font-weight: 600;
	color: #E7DFD1;
}

.queue-empty-sub {
	font-size: 12px;
	color: #8E877B;
	text-align: center;
}

.queue-more-banner {
	flex-direction: row;
	align-items: center;
	justify-content: space-between;
	padding: 6px 12px;
	border-radius: 5px;
	background-color: rgba(229, 193, 123, 0.10);
	border: 1px solid rgba(229, 193, 123, 0.28);
	flex-shrink: 0;
}

.queue-more-text {
	font-family: Poppins;
	font-size: 12px;
	font-weight: 700;
	letter-spacing: 1.2px;
	color: #F6DFA8;
}

.queue-more-count {
	font-family: "Roboto Mono";
	font-size: 11px;
	font-weight: 700;
	color: #C9A762;
}

/* Footer */
.concierge-footer {
	flex-direction: row;
	align-items: center;
	justify-content: space-between;
	padding-top: 7px;
	border-top: 1px solid rgba(229, 193, 123, 0.14);
	flex-shrink: 0;
	gap: 8px;
}

.footer-text {
	font-size: 11px;
	color: #7D766B;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
}

.footer-brand {
	font-family: Poppins;
	font-size: 10px;
	font-weight: 700;
	letter-spacing: 1.8px;
	color: #A68344;
	flex-shrink: 0;
}
""";

	/// <summary>
	/// 3D WorldPanel cinema screen stylesheet.
	/// IMPORTANT: WorldPanel doubles child pixel offsets, explicit pixel heights, paddings, and font sizes
	/// relative to the 800x450 logical canvas (while percentage widths/heights span normally).
	/// Therefore all px dimensions and font-size values here are intentionally calibrated at 0.5x!
	/// </summary>
	public const string ScreenStylesheet = """
.screen-root {
	position: absolute;
	left: 0px;
	top: 0px;
	width: 100%;
	height: 100%;
	background-color: #06070D;
	font-family: Inter;
	overflow: hidden;
}

.screen-video-frame {
	position: absolute;
	left: 0px;
	top: 0px;
	width: 100%;
	height: 100%;
	background-color: #05060B;
}

/* ============================================================================
   STANDBY / INTERMISSION ART DECO CURTAIN
   ============================================================================ */
.screen-standby {
	position: absolute;
	left: 0px;
	top: 0px;
	width: 100%;
	height: 100%;
	background: linear-gradient(155deg, #161020 0%, #0A0C15 52%, #190B13 100%);
	align-items: center;
	justify-content: center;
	padding: 12px;
}

.standby-outer-frame {
	width: 100%;
	height: 100%;
	border: 1px solid rgba(229, 193, 123, 0.44);
	padding: 5px;
	flex-direction: column;
}

.standby-inner-frame {
	width: 100%;
	height: 100%;
	border: 1px solid rgba(229, 193, 123, 0.18);
	background: linear-gradient(180deg, rgba(92, 22, 40, 0.18) 0%, rgba(10, 12, 20, 0.10) 45%, rgba(92, 22, 40, 0.22) 100%);
	flex-direction: column;
	align-items: center;
	justify-content: space-between;
	padding: 12px 18px;
}

.standby-top-ribbon {
	flex-direction: row;
	align-items: center;
	justify-content: center;
	gap: 8px;
}

.standby-ribbon-line {
	width: 34px;
	height: 1px;
	background: linear-gradient(90deg, rgba(229, 193, 123, 0.05) 0%, rgba(229, 193, 123, 0.8) 100%);
}

.standby-ribbon-line.is-right {
	background: linear-gradient(90deg, rgba(229, 193, 123, 0.8) 0%, rgba(229, 193, 123, 0.05) 100%);
}

.standby-eyebrow {
	font-family: Poppins;
	font-size: 7px;
	font-weight: 700;
	letter-spacing: 2.2px;
	color: #D8B46C;
	text-transform: uppercase;
}

.standby-center {
	flex-direction: column;
	align-items: center;
	justify-content: center;
	gap: 6px;
}

.standby-title {
	font-family: Poppins;
	font-size: 24px;
	font-weight: 700;
	letter-spacing: 2.4px;
	color: #F8F2E4;
	text-align: center;
	text-shadow: 0px 2px 14px rgba(229, 193, 123, 0.35);
}

.standby-ornament-row {
	flex-direction: row;
	align-items: center;
	justify-content: center;
	gap: 7px;
}

.standby-bar {
	width: 58px;
	height: 1px;
	background-color: rgba(229, 193, 123, 0.65);
}

.standby-diamond {
	width: 5px;
	height: 5px;
	background-color: #E5C17B;
	transform: rotate(45deg);
}

.standby-subtitle {
	font-family: Poppins;
	font-size: 8.5px;
	font-weight: 700;
	letter-spacing: 2px;
	color: #D6CEBE;
	text-align: center;
}

.standby-cta-pill {
	margin-top: 5px;
	padding: 4px 11px;
	border-radius: 3px;
	background-color: rgba(92, 22, 40, 0.52);
	border: 1px solid rgba(229, 193, 123, 0.52);
}

.standby-cta-text {
	font-family: Inter;
	font-size: 7px;
	font-weight: 600;
	letter-spacing: 0.8px;
	color: #F6DFA8;
	text-align: center;
}

.standby-footer {
	flex-direction: row;
	align-items: center;
	justify-content: center;
	gap: 10px;
}

.standby-meta {
	font-family: "Roboto Mono";
	font-size: 6.5px;
	font-weight: 600;
	letter-spacing: 0.8px;
	color: #A9A192;
}

/* ============================================================================
   LOADING STREAM OVERLAY
   ============================================================================ */
.screen-loading {
	position: absolute;
	left: 0px;
	top: 0px;
	width: 100%;
	height: 100%;
	background: linear-gradient(160deg, rgba(16, 18, 30, 0.96) 0%, rgba(7, 9, 16, 0.98) 55%, rgba(24, 10, 18, 0.96) 100%);
	align-items: center;
	justify-content: center;
}

.loading-card {
	flex-direction: column;
	align-items: center;
	justify-content: center;
	width: 64%;
	padding: 14px 18px;
	border-radius: 5px;
	background-color: rgba(11, 14, 24, 0.88);
	border: 1px solid rgba(229, 193, 123, 0.40);
	gap: 6px;
}

.loading-eyebrow {
	font-family: Poppins;
	font-size: 7px;
	font-weight: 700;
	letter-spacing: 2.2px;
	color: #66D4E8;
}

.loading-title {
	font-family: Poppins;
	font-size: 13px;
	font-weight: 600;
	color: #F6F1E7;
	max-width: 100%;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
	text-align: center;
}

.loading-track {
	width: 68%;
	height: 3px;
	border-radius: 2px;
	background-color: rgba(255, 255, 255, 0.10);
	overflow: hidden;
	position: relative;
}

.loading-shimmer {
	position: absolute;
	top: 0px;
	height: 100%;
	width: 34%;
	border-radius: 2px;
	background: linear-gradient(90deg, rgba(229, 193, 123, 0.15) 0%, #F6DFA8 50%, rgba(229, 193, 123, 0.15) 100%);
}

.loading-sub {
	font-size: 6.5px;
	font-weight: 500;
	color: #A9A192;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
}

/* ============================================================================
   PAUSED OVERLAY (TRANSLUCENT, KEEPS VIDEO VISIBLE)
   ============================================================================ */
.screen-paused {
	position: absolute;
	left: 0px;
	top: 0px;
	width: 100%;
	height: 100%;
	background-color: rgba(6, 8, 15, 0.44);
	align-items: center;
	justify-content: center;
}

.paused-card {
	flex-direction: column;
	align-items: center;
	justify-content: center;
	max-width: 54%;
	padding: 11px 16px;
	border-radius: 6px;
	background-color: rgba(10, 12, 22, 0.90);
	border: 1px solid rgba(240, 164, 75, 0.56);
	box-shadow: 0px 8px 24px rgba(0, 0, 0, 0.65);
	gap: 5px;
}

.paused-emblem {
	width: 24px;
	height: 24px;
	border-radius: 12px;
	background-color: rgba(240, 164, 75, 0.16);
	border: 1px solid rgba(240, 164, 75, 0.65);
	flex-direction: row;
	align-items: center;
	justify-content: center;
	gap: 4px;
}

.paused-bar {
	width: 3px;
	height: 10px;
	border-radius: 1px;
	background-color: #FFD096;
}

.paused-eyebrow {
	font-family: Poppins;
	font-size: 7px;
	font-weight: 700;
	letter-spacing: 2.2px;
	color: #F0A44B;
}

.paused-title {
	font-family: Poppins;
	font-size: 13px;
	font-weight: 600;
	color: #F6F1E7;
	max-width: 100%;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
	text-align: center;
}

.paused-meta {
	font-family: "Roboto Mono";
	font-size: 7px;
	font-weight: 600;
	color: #C9C1B2;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
}

/* ============================================================================
   TOP-CENTER COMPACT MARQUEE BADGE (MAXIMIZES VIDEO AREA)
   ============================================================================ */
.screen-top-bar {
	position: absolute;
	left: 0px;
	top: 6px;
	width: 100%;
	justify-content: center;
	align-items: center;
	pointer-events: none;
}

.screen-badge-pill {
	flex-direction: row;
	align-items: center;
	gap: 5px;
	max-width: 54%;
	padding: 2px 8px;
	border-radius: 4px;
	background-color: rgba(8, 10, 18, 0.78);
	border: 1px solid rgba(229, 193, 123, 0.34);
	transition: opacity 0.25s ease-out;
}

.screen-badge-pill.is-paused {
	border-color: rgba(240, 164, 75, 0.56);
}

.screen-badge-dot {
	width: 3.5px;
	height: 3.5px;
	border-radius: 2px;
	background-color: #6FE0A9;
	flex-shrink: 0;
}

.screen-badge-pill.is-paused .screen-badge-dot {
	background-color: #F0A44B;
}

.screen-badge-pill.is-loading .screen-badge-dot {
	background-color: #66D4E8;
}

.screen-badge-state {
	font-family: Poppins;
	font-size: 5.5px;
	font-weight: 700;
	letter-spacing: 1.4px;
	color: #E5C17B;
	flex-shrink: 0;
	white-space: nowrap;
}

.screen-badge-pill.is-paused .screen-badge-state {
	color: #FFD096;
}

.screen-badge-sep {
	width: 1px;
	height: 6px;
	background-color: rgba(229, 193, 123, 0.35);
	flex-shrink: 0;
}

.screen-badge-title {
	font-family: Inter;
	font-size: 6px;
	font-weight: 600;
	color: #F6F1E7;
	white-space: nowrap;
	overflow: hidden;
	text-overflow: ellipsis;
	flex-shrink: 1;
	min-width: 0px;
}
""";
}
