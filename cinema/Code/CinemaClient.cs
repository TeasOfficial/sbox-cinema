/// <summary>
/// Creates the local-only presentation layer: theater room, world screen, HUD, and camera observer.
/// Called once on every non-headless client, including an editor/listen host.
/// </summary>
public static class CinemaClient
{
	public static void Setup()
	{
		CinemaClientState.Reset();
		CinemaUiState.MenuOpen = true;

		CinemaWorld.Build();

		var hudGo = new GameObject( true, "Cinema HUD" );
		hudGo.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		hudGo.AddComponent<ScreenPanel>();
		hudGo.AddComponent<CinemaHud>();

		var observerGo = new GameObject( true, "Cinema Observer" );
		observerGo.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		observerGo.AddComponent<CinemaObserver>();

		Mouse.Visibility = MouseVisibility.Visible;
		InputFocus.Clear();

		Log.Info( "[Cinema] Local client presentation created (room, screen, HUD, observer)." );
	}
}
