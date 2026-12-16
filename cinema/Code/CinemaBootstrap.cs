using Sandbox.Network;

/// <summary>
/// Scene entry point. On the host/dedicated server it opens the public lobby and runs the authoritative theater.
/// On clients it builds the local room, HUD and camera once networking is active.
/// </summary>
public sealed class CinemaBootstrap : Component, Component.INetworkListener
{
	public static CinemaBootstrap Instance { get; private set; }
	public CinemaTheater Theater { get; private set; }
	public string LobbyName { get; private set; } = "S&box Cinema";

	bool _serverStarted;
	bool _clientSetupDone;
	double _nextSyncRequest;

	protected override void OnStart()
	{
		if ( Scene.IsEditor )
			return;

		Instance = this;

		if ( Networking.IsHost )
			StartServer();

		Log.Info( $"[Cinema] Bootstrap start: IsHost={Networking.IsHost} IsClient={Networking.IsClient} IsActive={Networking.IsActive} Headless={Application.IsHeadless}" );
	}

	void StartServer()
	{
		LobbyName = ResolveLobbyName();
		var maxPlayers = Networking.MaxPlayers > 0 ? Networking.MaxPlayers : 24;

		if ( !Networking.IsActive )
		{
			Networking.CreateLobby( new LobbyConfig
			{
				Privacy = LobbyPrivacy.Public,
				MaxPlayers = maxPlayers,
				Name = LobbyName,
				DestroyWhenHostLeaves = false
			} );

			Log.Info( $"[Cinema] Requested public lobby '{LobbyName}' (maxPlayers={maxPlayers})." );
		}

		Theater = new CinemaTheater( LobbyName, maxPlayers );
		Theater.Initialize();
		_serverStarted = true;

		// A listen host / editor play session also needs the local presentation.
		if ( !Application.IsHeadless )
			SetupClient();
	}

	static string ResolveLobbyName()
	{
		var name = "";
		try
		{
			name = Networking.ServerName;
		}
		catch
		{
			// ServerName is not ready until networking finishes booting on some hosts.
		}

		if ( string.IsNullOrWhiteSpace( name ) )
		{
			try
			{
				name = ConsoleSystem.GetValue( "hostname" );
			}
			catch
			{
				// +hostname is optional.
			}
		}

		if ( string.IsNullOrWhiteSpace( name ) )
			name = "S&box Cinema";

		return name.Trim();
	}

	protected override void OnUpdate()
	{
		if ( _serverStarted )
			Theater?.Tick();

		if ( !_clientSetupDone && !Networking.IsHost && Networking.IsActive )
		{
			SetupClient();
		}

		// A newly joined client asks for one immediate snapshot; periodic broadcasts keep it current after that.
		if ( _clientSetupDone && !Networking.IsHost && Networking.IsActive && Time.Now >= _nextSyncRequest )
		{
			_nextSyncRequest = Time.Now + 1.25;
			if ( !CinemaClientState.HasSnapshot )
				CinemaRpc.RequestSyncRpc();
		}
	}

	void SetupClient()
	{
		if ( _clientSetupDone )
			return;

		_clientSetupDone = true;
		CinemaClient.Setup();
	}

	// ---------------------------------------------------------------------
	// INetworkListener (host only)
	// ---------------------------------------------------------------------

	public void OnActive( Connection connection )
	{
		Log.Info( $"[Cinema] Connection active: {connection?.DisplayName} ({connection?.SteamId})." );
		Theater?.Join( connection );
	}

	public void OnDisconnected( Connection connection )
	{
		Log.Info( $"[Cinema] Connection disconnected: {connection?.DisplayName} ({connection?.SteamId})." );
		Theater?.Leave( connection );
	}

	protected override void OnDestroy()
	{
		if ( Instance == this )
			Instance = null;
	}

	[ConCmd( "cinema_state", ConVarFlags.Server, Help = "Print the current cinema theater state to the server log." )]
	public static void PrintState()
	{
		var theater = Instance?.Theater;
		Log.Info( theater is null ? "[Cinema] No theater is running on this instance." : $"[Cinema] STATE: {theater.DescribeState()}" );
	}
}
