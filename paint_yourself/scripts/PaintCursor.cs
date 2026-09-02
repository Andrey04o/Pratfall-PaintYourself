using Godot;

public partial class PaintCursor : Node3D
{
	private MeshInstance3D _ball;
	private MeshInstance3D _dot;
	private SphereMesh _ballMesh;

	public override void _Ready()
	{
		TopLevel = true;
		PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
		Visible = false;

		_ballMesh = new SphereMesh { RadialSegments = 24, Rings = 12 };

		_ball = new MeshInstance3D
		{
			Name = "BrushVolume",
			Mesh = _ballMesh,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			MaterialOverride = new StandardMaterial3D
			{
				AlbedoColor = new Color(0.2f, 0.9f, 1f, 0.28f),
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
				CullMode = BaseMaterial3D.CullModeEnum.Disabled
			}
		};
		AddChild(_ball);

		_dot = new MeshInstance3D
		{
			Name = "BrushCentre",
			Mesh = new SphereMesh { RadialSegments = 12, Rings = 6, Radius = 0.006f, Height = 0.012f },
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			MaterialOverride = new StandardMaterial3D
			{
				AlbedoColor = new Color(1f, 0.35f, 0.1f),
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				NoDepthTest = true,
				RenderPriority = 20
			}
		};
		AddChild(_dot);
	}

	public void Place(Vector3 position, Vector3 normal)
	{
		float radius = PaintSettings.BrushRadius;
		_ballMesh.Radius = radius;
		_ballMesh.Height = radius * 2f;

		GlobalPosition = position;
		Visible = true;

		Color tint = PaintSettings.Erasing
			? new Color(1f, 1f, 1f, 0.3f)
			: new Color(PaintSettings.BrushColor, 0.35f);

		((StandardMaterial3D)_ball.MaterialOverride).AlbedoColor = tint;
	}
}
