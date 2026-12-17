/// <summary>
/// The auditorium and screen live in the scene. Each client adds its own HUD and observer.
/// Called once on every non-headless client, including an editor/listen host.
/// </summary>
public static class CinemaClient
{
	public static void Setup()
	{
		CinemaClientState.Reset();
		CinemaUiState.MenuOpen = true;

		var hudGo = new GameObject( true, "Cinema HUD" );
		hudGo.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		hudGo.AddComponent<ScreenPanel>();
		hudGo.AddComponent<CinemaHud>();

		var observerGo = new GameObject( true, "Cinema Observer" );
		observerGo.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		observerGo.AddComponent<CinemaObserver>();

		Mouse.Visibility = MouseVisibility.Visible;
		InputFocus.Clear();

		Log.Info( "[Cinema] Local HUD and observer created." );
	}
}
