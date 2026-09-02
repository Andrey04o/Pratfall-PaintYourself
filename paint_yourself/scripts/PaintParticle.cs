using Godot;

public partial class PaintParticle : MeshInstance3D
{
	private const float Gravity = -3.2f;
	private const float Reach = 3f;

	private StandardMaterial3D _paint;
	private Vector3 _velocity;
	private Vector3 _anchor;
	private Basis _turn = Basis.Identity;
	private Vector3 _axis = Vector3.Up;
	private float _spin;
	private float _life = 1f;
	private float _remaining;
	private float _size;

	public bool Idle => _remaining <= 0f;

	public override void _Ready()
	{
		TopLevel = true;
		PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
		Visible = false;
		SetProcess(false);

		_paint = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Disabled,
			CullMode = BaseMaterial3D.CullModeEnum.Back
		};

		Mesh = new BoxMesh { Size = Vector3.One, Material = _paint };
		CastShadow = ShadowCastingSetting.Off;
	}

	public void Launch(Vector3 position, Vector3 velocity, Vector3 spin, float size, float life, Color color)
	{
		_anchor = position;
		_velocity = velocity;
		_size = size;
		_life = Mathf.Max(life, 0.01f);
		_remaining = _life;
		_turn = Basis.Identity;

		_spin = spin.Length();
		_axis = _spin > 0.001f ? spin / _spin : Vector3.Up;

		_paint.AlbedoColor = color;
		Place(position);

		Visible = true;
		SetProcess(true);
	}

	public override void _Process(double delta)
	{
		float step = (float)delta;
		_remaining -= step;

		if (_remaining <= 0f)
		{
			Retire();
			return;
		}

		_velocity += new Vector3(0f, Gravity, 0f) * step;
		Vector3 next = GlobalPosition + _velocity * step;

		if (!Sane(next) || next.DistanceSquaredTo(_anchor) > Reach * Reach)
		{
			Retire();
			return;
		}

		_turn = _turn.Rotated(_axis, _spin * step);
		Place(next);
	}

	private void Place(Vector3 position)
	{
		float fade = Mathf.Min(_remaining / _life * 3f, 1f);
		GlobalTransform = new Transform3D(_turn.Scaled(Vector3.One * _size * fade), position);
	}

	private void Retire()
	{
		_remaining = 0f;
		Visible = false;
		SetProcess(false);
	}

	private static bool Sane(Vector3 value)
	{
		return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
	}
}
