/// <summary>
/// Local spectator / theater camera. There is no physics body in this base: each client gets a smooth
/// first-person camera inside the room. TAB toggles between mouse-look and the interactive theater menu.
/// </summary>
public sealed class CinemaObserver : Component
{
	Vector3 _pos;
	Angles _angles;
	bool _initialized;
	bool _lastMenuOpen;

	protected override void OnUpdate()
	{
		if ( !_initialized )
			InitializeView();

		if ( Input.Pressed( "CinemaMenu" ) )
		{
			CinemaUiState.MenuOpen = !CinemaUiState.MenuOpen;
			if ( !CinemaUiState.MenuOpen )
				InputFocus.Clear();
		}

		if ( _lastMenuOpen != CinemaUiState.MenuOpen )
		{
			_lastMenuOpen = CinemaUiState.MenuOpen;
			ApplyMenuMode();
		}

		var cam = Scene.Camera;
		if ( cam is null )
			return;

		if ( !CinemaUiState.MenuOpen )
		{
			var look = Input.AnalogLook;
			_angles.yaw += look.yaw;
			_angles.pitch = Math.Clamp( _angles.pitch + look.pitch, -55f, 55f );
			_angles.roll = 0f;

			var move = Input.AnalogMove;
			if ( move.LengthSquared > 0.0001f )
			{
				var wish = cam.WorldRotation * move;
				wish = new Vector3( wish.x, wish.y, 0f );

				if ( wish.LengthSquared > 0.0001f )
				{
					var speed = Input.Down( "Run" ) ? 420f : 220f;
					_pos += wish.Normal * MathF.Min( wish.Length, 1f ) * speed * Time.Delta;
				}
			}

			_pos.x = Math.Clamp( _pos.x, -450f, 450f );
			_pos.y = Math.Clamp( _pos.y, -370f, 438f );
			_pos.z = 112f;
		}

		cam.WorldPosition = _pos;
		cam.WorldRotation = _angles;
	}

	void InitializeView()
	{
		_pos = new Vector3( 0f, -350f, 112f );
		var lookRotation = Rotation.LookAt( new Vector3( 0f, 470f, 250f ) - _pos, Vector3.Up );
		_angles = lookRotation.Angles();
		_angles.roll = 0f;
		_initialized = true;
		_lastMenuOpen = CinemaUiState.MenuOpen;
		ApplyMenuMode();
	}

	void ApplyMenuMode()
	{
		Mouse.Visibility = CinemaUiState.MenuOpen ? MouseVisibility.Visible : MouseVisibility.Hidden;
	}
}
