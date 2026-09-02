using Godot;

public partial class PaintControls : Node
{
	private static readonly StringName RotationY = "_cameraRotationY";
	private static readonly StringName RotationX = "_cameraRotationX";
	private static readonly StringName Sensitivity = "MouseSensitivity";
	private static readonly StringName MinPitch = "CameraRotationXMin";
	private static readonly StringName MaxPitch = "CameraRotationXMax";
	private static readonly StringName CameraField = "_characterEditorCamera";

	private Node _camera;
	private Node _ping;
	private bool _active;
	private bool _pingWasEnabled;

	public bool Orbiting { get; private set; }

	public override void _Ready()
	{
		ProcessPriority = 580;
	}

	public override void _ExitTree()
	{
		SetActive(false, null);
	}

	public void SetActive(bool active, Player player)
	{
		if (active)
		{
			_camera = Camera();
			_ping ??= FindPing(player);
		}

		if (active == _active)
		{
			return;
		}

		_active = active;
		Orbiting = false;

		if (GodotObject.IsInstanceValid(_ping) && _ping is Node node)
		{
			if (active)
			{
				_pingWasEnabled = node.ProcessMode != ProcessModeEnum.Disabled;
				node.ProcessMode = ProcessModeEnum.Disabled;
			}
			else if (_pingWasEnabled)
			{
				node.ProcessMode = ProcessModeEnum.Inherit;
			}
		}

		GD.Print($"[PaintYourself] paint controls {(active ? "on" : "off")}, "
			+ $"camera {(GodotObject.IsInstanceValid(_camera) ? "found" : "missing")}, "
			+ $"pings {(GodotObject.IsInstanceValid(_ping) ? (active ? "suppressed" : "restored") : "not found")}");
	}

	private static Node Camera()
	{
		CharacterEditorUIController editor = CharacterEditorUIController.Instance;
		if (!GodotObject.IsInstanceValid(editor))
		{
			return null;
		}

		return editor.Get(CameraField).As<Node>();
	}

	private static Node FindPing(Player player)
	{
		return GodotObject.IsInstanceValid(player) ? Search(player, 0) : null;
	}

	private static Node Search(Node node, int depth)
	{
		if (depth > 6)
		{
			return null;
		}

		if (node is PlayerPingingComponent)
		{
			return node;
		}

		foreach (Node child in node.GetChildren())
		{
			Node found = Search(child, depth + 1);
			if (found != null)
			{
				return found;
			}
		}

		return null;
	}

	public System.Func<Vector2, bool> OverPanel;

	public override void _Input(InputEvent @event)
	{
		if (!_active)
		{
			return;
		}

		if (OverPanel != null && OverPanel(GetViewport().GetMousePosition()))
		{
			Orbiting = false;
			return;
		}

		if (@event is InputEventMouseButton button && button.ButtonIndex == MouseButton.Middle)
		{
			GetViewport().SetInputAsHandled();
			return;
		}

		if (@event is not InputEventMouseMotion motion)
		{
			return;
		}

		bool middle = Input.IsMouseButtonPressed(MouseButton.Middle);
		bool left = Input.IsMouseButtonPressed(MouseButton.Left);
		bool space = Input.IsKeyPressed(Key.Space);

		Orbiting = middle || (space && left);

		if (Orbiting)
		{
			Orbit(motion.Relative);
			GetViewport().SetInputAsHandled();
			return;
		}

		if (left)
		{
			GetViewport().SetInputAsHandled();
		}
	}

	private void Orbit(Vector2 relative)
	{
		if (!GodotObject.IsInstanceValid(_camera))
		{
			return;
		}

		Vector2 step = relative * _camera.Get(Sensitivity).AsSingle()
			* SettingsManager.Current.Input.MouseSensitivity;

		if (SettingsManager.Current.Input.InvertXAxis)
		{
			step.X *= -1f;
		}

		if (SettingsManager.Current.Input.InvertYAxis)
		{
			step.Y *= -1f;
		}

		float yaw = _camera.Get(RotationY).AsSingle() - step.X;
		float pitch = _camera.Get(RotationX).AsSingle() - step.Y * Mathf.RadToDeg(1f);

		pitch = Mathf.Clamp(pitch, _camera.Get(MinPitch).AsSingle(), _camera.Get(MaxPitch).AsSingle());

		_camera.Set(RotationY, yaw);
		_camera.Set(RotationX, pitch);
	}
}
