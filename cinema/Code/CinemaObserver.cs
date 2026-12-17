/// <summary>
/// Local spectator / theater camera. There is no physics body in this base: each client gets a smooth
/// first-person camera inside the room. TAB toggles between mouse-look and the interactive theater menu.
/// </summary>
public sealed class CinemaObserver : Component
{
	Vector3 _pos;
	Angles _angles;
	float _eyeHeight;
	float _targetZ;
	bool _initialized;
	bool _lastMenuOpen;

	protected override void OnUpdate()
	{
		var cam = Scene.Camera;
		if ( cam is null )
			return;

		if ( !_initialized )
			InitializeView( cam );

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
					Move( wish.Normal * MathF.Min( wish.Length, 1f ) * speed * Time.Delta );
				}
			}
		}

		_pos.z += (_targetZ - _pos.z) * (1f - MathF.Exp( -18f * Time.Delta ));
		cam.WorldPosition = _pos;
		cam.WorldRotation = _angles;
	}

	SceneTraceResult FloorBelow( Vector3 point ) =>
		Scene.Trace.Ray( point, point + Vector3.Down * 256f ).Run();

	void Move( Vector3 offset )
	{
		// The scene supplies the walls and step heights. Seats remain passable in spectator mode.
		var wall = Scene.Trace.Sphere( 32f, _pos, _pos + offset ).WithoutTags( "cinema_floor" ).Run();
		if ( wall.Hit )
			offset -= wall.Normal * Vector3.Dot( offset, wall.Normal );

		var next = _pos + offset;
		var floor = FloorBelow( next );
		if ( !floor.Hit || !floor.GameObject.Tags.Has( "cinema_floor" ) )
			return;

		_pos = next;
		_targetZ = floor.EndPosition.z + _eyeHeight;
	}

	void InitializeView( CameraComponent cam )
	{
		_pos = cam.WorldPosition;
		_angles = cam.WorldRotation.Angles();
		_targetZ = _pos.z;
		var floor = FloorBelow( _pos );
		_eyeHeight = floor.Hit ? _pos.z - floor.EndPosition.z : 65f;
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
