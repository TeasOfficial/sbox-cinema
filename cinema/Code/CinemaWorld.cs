/// <summary>
/// Builds the local movie theater room. Every client builds its own copy; nothing here is networked.
/// </summary>
public static class CinemaWorld
{
	public static GameObject Root { get; private set; }
	public static GameObject ScreenObject { get; private set; }

	const float RoomHalfWidth = 500f;
	const float RoomFrontY = -400f;
	const float RoomBackY = 500f;
	const float RoomHeight = 560f;

	public static void Build()
	{
		Root = new GameObject( true, "Cinema Theater (Local)" );
		Root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;

		// Keep the template's directional light as soft fill, but let it pass through the roof.
		var activeScene = Game.ActiveScene;
		if ( activeScene is not null )
		{
			foreach ( var sun in activeScene.GetAllComponents<DirectionalLight>() )
			{
				sun.Shadows = false;
				sun.LightColor = new Color( 0.55f, 0.62f, 0.78f, 1f );
			}
		}

		AddAmbient( new Color( 0.22f, 0.24f, 0.34f, 1f ) );
		AddPointLight( new Vector3( 0f, 40f, 520f ), new Color( 1f, 0.78f, 0.55f, 1f ), 1900f );
		AddPointLight( new Vector3( 0f, 430f, 330f ), new Color( 0.45f, 0.58f, 1f, 1f ), 1100f );

		// Shell
		AddBox( "Floor", new Vector3( 0f, 50f, -10f ), new Vector3( 1000f, 900f, 20f ), new Color( 0.055f, 0.05f, 0.07f, 1f ) );
		AddBox( "Ceiling", new Vector3( 0f, 50f, 550f ), new Vector3( 1000f, 900f, 20f ), new Color( 0.025f, 0.028f, 0.04f, 1f ) );
		AddBox( "Wall Left", new Vector3( -500f, 50f, 270f ), new Vector3( 20f, 900f, 540f ), new Color( 0.06f, 0.07f, 0.12f, 1f ) );
		AddBox( "Wall Right", new Vector3( 500f, 50f, 270f ), new Vector3( 20f, 900f, 540f ), new Color( 0.06f, 0.07f, 0.12f, 1f ) );
		AddBox( "Wall Front", new Vector3( 0f, -400f, 270f ), new Vector3( 1000f, 20f, 540f ), new Color( 0.045f, 0.05f, 0.085f, 1f ) );
		AddBox( "Wall Screen", new Vector3( 0f, 500f, 270f ), new Vector3( 1000f, 20f, 540f ), new Color( 0.028f, 0.03f, 0.05f, 1f ) );

		// Carpet aisle and stage
		AddBox( "Carpet", new Vector3( 0f, 20f, 1f ), new Vector3( 190f, 760f, 2f ), new Color( 0.22f, 0.05f, 0.075f, 1f ) );
		AddBox( "Stage", new Vector3( 0f, 390f, 12f ), new Vector3( 860f, 130f, 24f ), new Color( 0.11f, 0.08f, 0.07f, 1f ) );
		AddBox( "Stage Front", new Vector3( 0f, 325f, 7f ), new Vector3( 860f, 8f, 14f ), new Color( 0.75f, 0.54f, 0.2f, 1f ) );

		// Screen frame and glowing trim
		AddBox( "Screen Frame", new Vector3( 0f, 484f, 265f ), new Vector3( 848f, 10f, 498f ), new Color( 0.012f, 0.012f, 0.016f, 1f ) );
		AddBox( "Screen Trim Top", new Vector3( 0f, 474f, 502f ), new Vector3( 828f, 8f, 9f ), new Color( 0.95f, 0.7f, 0.25f, 1f ) );
		AddBox( "Screen Trim Bottom", new Vector3( 0f, 474f, 28f ), new Vector3( 828f, 8f, 9f ), new Color( 0.95f, 0.7f, 0.25f, 1f ) );
		AddBox( "Screen Trim Left", new Vector3( -418f, 474f, 265f ), new Vector3( 9f, 8f, 480f ), new Color( 0.95f, 0.7f, 0.25f, 1f ) );
		AddBox( "Screen Trim Right", new Vector3( 418f, 474f, 265f ), new Vector3( 9f, 8f, 480f ), new Color( 0.95f, 0.7f, 0.25f, 1f ) );

		// Warm sconces along the side walls
		for ( var i = 0; i < 4; i++ )
		{
			var y = -230f + i * 170f;
			AddBox( $"Sconce L{i}", new Vector3( -484f, y, 300f ), new Vector3( 8f, 46f, 12f ), new Color( 1f, 0.72f, 0.38f, 1f ) );
			AddBox( $"Sconce R{i}", new Vector3( 484f, y, 300f ), new Vector3( 8f, 46f, 12f ), new Color( 1f, 0.72f, 0.38f, 1f ) );
		}

		// Exit signs at the back
		AddBox( "Exit Sign L", new Vector3( -270f, -386f, 420f ), new Vector3( 120f, 6f, 34f ), new Color( 0.16f, 0.85f, 0.42f, 1f ) );
		AddBox( "Exit Sign R", new Vector3( 270f, -386f, 420f ), new Vector3( 120f, 6f, 34f ), new Color( 0.16f, 0.85f, 0.42f, 1f ) );

		// Cinema seats: 6 rows, two blocks separated by a center aisle
		var seatTint = new Color( 0.34f, 0.055f, 0.075f, 1f );
		for ( var row = 0; row < 6; row++ )
		{
			var y = -140f + row * 68f;
			for ( var col = 0; col < 12; col++ )
			{
				if ( col is 5 or 6 )
					continue;

				var x = ( col - 5.5f ) * 64f;
				AddBox( $"Seat {row}-{col} Base", new Vector3( x, y, 23f ), new Vector3( 52f, 50f, 38f ), seatTint );
				AddBox( $"Seat {row}-{col} Back", new Vector3( x, y + 24f, 68f ), new Vector3( 52f, 10f, 54f ), seatTint );
			}
		}

		// World-space video screen. WorldPanel faces along its forward vector, so aim it at the audience (-Y).
		ScreenObject = new GameObject( true, "Cinema Screen" );
		ScreenObject.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		ScreenObject.Parent = Root;
		ScreenObject.WorldPosition = new Vector3( 0f, 470f, 265f );
		ScreenObject.WorldRotation = Rotation.LookAt( new Vector3( 0f, -1f, 0f ), Vector3.Up );

		// WorldPanel maps panel pixels to world units with a 0.05 factor and scales uniformly with the
		// GameObject, so 800x450 logical pixels at uniform scale 20 becomes an 800x450 unit screen.
		ScreenObject.LocalScale = new Vector3( 20f, 20f, 20f );

		var worldPanel = ScreenObject.AddComponent<Sandbox.WorldPanel>();
		worldPanel.PanelSize = new Vector2( 800f, 450f );
		worldPanel.RenderScale = 1f;
		worldPanel.Lighting = false;

		ScreenObject.AddComponent<CinemaScreenPanel>();

		Log.Info( "[Cinema] Local theater world built." );
	}

	static GameObject AddBox( string name, Vector3 position, Vector3 size, Color tint )
	{
		var go = new GameObject( true, name );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		go.Parent = Root;
		go.WorldPosition = position;
		go.LocalScale = size / 50f;

		var renderer = go.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load( "models/dev/box.vmdl" );
		renderer.Tint = tint;

		return go;
	}

	static void AddAmbient( Color color )
	{
		try
		{
			var go = new GameObject( true, "Ambient Fill" );
			go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			go.Parent = Root;
			var ambient = go.AddComponent<AmbientLight>();
			ambient.Color = color;
		}
		catch ( Exception e )
		{
			Log.Warning( $"[Cinema] Could not add ambient light: {e.Message}" );
		}
	}

	static void AddPointLight( Vector3 position, Color color, float radius )
	{
		try
		{
			var go = new GameObject( true, "House Light" );
			go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			go.Parent = Root;
			go.WorldPosition = position;

			var light = go.AddComponent<PointLight>();
			light.LightColor = color;
			light.Radius = radius;
		}
		catch ( Exception e )
		{
			Log.Warning( $"[Cinema] Could not add point light: {e.Message}" );
		}
	}
}
