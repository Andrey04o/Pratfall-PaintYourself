using Godot;

public partial class PaintVfx : Node3D
{
	private const int Capacity = 48;
	private const float FadeIn = 8f;
	private const float FadeOut = 2.5f;
	private const float FloorDb = -34f;
	private const float Life = 0.9f;

	private readonly PaintParticle[] _pool = new PaintParticle[Capacity];

	private AudioStreamPlayer3D _audio;
	private Vector3 _origin;
	private Vector3 _normal = Vector3.Up;
	private Color _tint = Colors.White;
	private float _radius = 0.03f;
	private float _level;
	private float _pending;
	private bool _spawning;

	public override void _Ready()
	{
		TopLevel = true;
		PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
		ProcessPriority = 610;

		for (int i = 0; i < Capacity; i++)
		{
			_pool[i] = new PaintParticle { Name = $"Chunk{i}" };
			AddChild(_pool[i]);
		}

		_audio = new AudioStreamPlayer3D
		{
			Name = "PaintLoop",
			Stream = PaintAssets.LoadSound("loop_rain.ogg"),
			UnitSize = 3f,
			MaxDb = 0f,
			VolumeDb = FloorDb,
			Autoplay = false
		};
		AddChild(_audio);
	}

	public void Play(Vector3 position, Vector3 normal, float radius, Color color)
	{
		_origin = position;
		_normal = normal.LengthSquared() > 0.0001f ? normal.Normalized() : Vector3.Up;
		_radius = Mathf.Max(radius, 0.004f);
		_tint = color;
		_spawning = true;

		_level = Mathf.Min(_level + FadeIn * (float)GetProcessDeltaTime(), 1f);
		Volume();
	}

	public void Stop()
	{
		_spawning = false;
		_level = Mathf.Max(_level - FadeOut * (float)GetProcessDeltaTime(), 0f);
		Volume();
	}

	public override void _Process(double delta)
	{
		if (!_spawning)
		{
			_pending = 0f;
			return;
		}

		_pending += Mathf.Clamp(_radius * 700f, 18f, 70f) * (float)delta;

		foreach (PaintParticle particle in _pool)
		{
			if (_pending < 1f)
			{
				break;
			}

			if (!particle.Idle)
			{
				continue;
			}

			_pending -= 1f;
			Launch(particle);
		}

		_spawning = false;
	}

	private void Launch(PaintParticle particle)
	{
		Vector3 scatter = new Vector3(Spread(), Spread(), Spread()).Normalized();
		Vector3 heading = (_normal * 0.6f + Vector3.Up * 0.45f + scatter * 0.45f).Normalized();

		particle.Launch(
			_origin + scatter * _radius * 0.85f,
			heading * _radius * (float)GD.RandRange(4.0, 9.0),
			new Vector3(Spread(), Spread(), Spread()) * 8f,
			Mathf.Clamp(_radius * 0.9f, 0.012f, 0.11f) * (float)GD.RandRange(0.5, 1.4),
			Life,
			_tint);
	}

	private static float Spread()
	{
		return (float)GD.RandRange(-1.0, 1.0);
	}

	private void Volume()
	{
		if (!GodotObject.IsInstanceValid(_audio) || _audio.Stream == null)
		{
			return;
		}

		if (_level <= 0.001f)
		{
			if (_audio.Playing)
			{
				_audio.Stop();
			}
			return;
		}

		if (!_audio.Playing)
		{
			_audio.Play();
		}

		_audio.VolumeDb = Mathf.Lerp(FloorDb, 0f, _level);
	}
}
