using Godot;

public sealed class PaintLayer
{
	private const string ShaderCode = @"
shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, diffuse_burley;

uniform sampler2D paint_tex : source_color, filter_linear, repeat_disable;

void fragment() {
	vec4 paint = texture(paint_tex, clamp(UV2, vec2(0.0), vec2(1.0)));
	ALBEDO = paint.rgb;
	ALPHA = paint.a;
}
";

	private const int BandRows = 64;

	public readonly MeshInstance3D Instance;
	public readonly int Surface;
	public readonly Image Pixels;

	public int Revision;

	public ulong MeshId => _meshId;

	private readonly ImageTexture _texture;
	private readonly ShaderMaterial _material;

	private readonly bool[] _bands = new bool[PaintSettings.Resolution / BandRows];

	private Material _host;
	private ulong _hostId;
	private ulong _meshId;
	private int _minX;
	private int _maxX;

	public PaintLayer(MeshInstance3D instance, int surface)
	{
		Instance = instance;
		Surface = surface;

		int size = PaintSettings.Resolution;
		Pixels = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
		Pixels.Fill(new Color(0f, 0f, 0f, 0f));

		_texture = ImageTexture.CreateFromImage(Pixels);
		_material = new ShaderMaterial { Shader = new Shader { Code = ShaderCode } };
		_material.SetShaderParameter("paint_tex", _texture);

		Reset();
		Bind();
	}

	public bool Dirty
	{
		get
		{
			foreach (bool band in _bands)
			{
				if (band)
				{
					return true;
				}
			}

			return false;
		}
	}

	public bool Blank => Pixels.IsInvisible();

	public bool Stale => !GodotObject.IsInstanceValid(Instance)
		|| (Instance.Mesh?.GetInstanceId() ?? 0) != _meshId;

	public bool Unbound => GodotObject.IsInstanceValid(Instance)
		&& (Instance.GetActiveMaterial(Surface)?.GetInstanceId() ?? 0) != _hostId;

	public void Bind()
	{
		_meshId = Instance.Mesh?.GetInstanceId() ?? 0;

		if (Instance.GetSurfaceOverrideMaterial(Surface) == null)
		{
			Material shared = Instance.GetActiveMaterial(Surface);
			Material owned = shared != null ? (Material)shared.Duplicate() : new StandardMaterial3D();
			Instance.SetSurfaceOverrideMaterial(Surface, owned);
		}

		_host = Instance.GetActiveMaterial(Surface);
		_hostId = _host?.GetInstanceId() ?? 0;

		if (_host == null)
		{
			return;
		}

		if (_host.NextPass == null)
		{
			_host.NextPass = _material;
			return;
		}

		Material tail = _host.NextPass;
		while (tail.NextPass != null && tail.NextPass != _material)
		{
			tail = tail.NextPass;
		}

		if (tail != _material)
		{
			tail.NextPass = _material;
		}
	}

	public void Detach()
	{
		if (_host != null && _host.NextPass == _material)
		{
			_host.NextPass = null;
		}
	}

	public void Commit()
	{
		Revision++;
		_texture.Update(Pixels);
	}

	public void Clear()
	{
		Revision++;
		Pixels.Fill(new Color(0f, 0f, 0f, 0f));
		_texture.Update(Pixels);
		Reset();
	}

	public void MarkDirty(int minX, int minY, int maxX, int maxY)
	{
		_minX = Mathf.Min(_minX, minX);
		_maxX = Mathf.Max(_maxX, maxX);

		int first = Mathf.Clamp(minY / BandRows, 0, _bands.Length - 1);
		int last = Mathf.Clamp(maxY / BandRows, 0, _bands.Length - 1);

		for (int i = first; i <= last; i++)
		{
			_bands[i] = true;
		}
	}

	public void MarkAll()
	{
		MarkDirty(0, 0, PaintSettings.Resolution - 1, PaintSettings.Resolution - 1);
	}

	public Rect2I TakeBand()
	{
		for (int i = 0; i < _bands.Length; i++)
		{
			if (!_bands[i])
			{
				continue;
			}

			_bands[i] = false;
			Rect2I band = new Rect2I(_minX, i * BandRows, _maxX - _minX + 1, BandRows);

			if (!Dirty)
			{
				Reset();
			}

			return band;
		}

		return default;
	}

	public byte[] Encode(Rect2I region)
	{
		if (region.Size.X <= 0 || region.Size.Y <= 0)
		{
			return null;
		}

		return Pixels.GetRegion(region).SavePngToBuffer();
	}

	public bool Apply(Rect2I region, byte[] data)
	{
		if (data == null || data.Length == 0)
		{
			return false;
		}

		Image patch = Decode(data);

		if (patch == null)
		{
			return false;
		}

		if (patch.GetFormat() != Image.Format.Rgba8)
		{
			patch.Convert(Image.Format.Rgba8);
		}

		Vector2I size = patch.GetSize();

		if (size != region.Size || region.Position.X < 0 || region.Position.Y < 0
			|| region.End.X > Pixels.GetWidth() || region.End.Y > Pixels.GetHeight())
		{
			return false;
		}

		Revision++;
		Pixels.BlitRect(patch, new Rect2I(Vector2I.Zero, size), region.Position);
		_texture.Update(Pixels);
		return true;
	}

	private static Image Decode(byte[] data)
	{
		Image patch = new Image();

		if (patch.LoadPngFromBuffer(data) == Error.Ok)
		{
			return patch;
		}

		patch = new Image();
		return patch.LoadWebpFromBuffer(data) == Error.Ok ? patch : null;
	}

	private void Reset()
	{
		_minX = int.MaxValue;
		_maxX = -1;

		for (int i = 0; i < _bands.Length; i++)
		{
			_bands[i] = false;
		}
	}
}
