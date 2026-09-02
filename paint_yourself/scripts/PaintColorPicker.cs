using Godot;

public partial class PaintColorPicker : VBoxContainer
{
	private const string Convert = @"
vec3 hsv(vec3 c) {
	vec4 k = vec4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
	vec3 p = abs(fract(c.xxx + k.xyz) * 6.0 - k.www);
	return c.z * mix(k.xxx, clamp(p - k.xxx, 0.0, 1.0), c.y);
}
";

	private const string SquareCode = "shader_type canvas_item;\nuniform float hue;\n" + Convert + @"
void fragment() {
	COLOR = vec4(hsv(vec3(hue, UV.x, 1.0 - UV.y)), 1.0);
}
";

	private const string StripCode = "shader_type canvas_item;\n" + Convert + @"
void fragment() {
	COLOR = vec4(hsv(vec3(UV.y, 1.0, 1.0)), 1.0);
}
";

	public System.Action<Color> ColorChanged;

	private ColorRect _square;
	private ColorRect _strip;
	private Panel _squareMark;
	private Panel _stripMark;
	private LineEdit _hex;
	private Control _held;
	private Color _color = Colors.White;
	private float _hue;
	private float _saturation;
	private float _value = 1f;
	private bool _quiet;

	public Color Color
	{
		get => _color;
		set => Adopt(value, true);
	}

	public override void _Ready()
	{
		AddThemeConstantOverride("separation", 14);

		HBoxContainer top = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		top.AddThemeConstantOverride("separation", 14);
		AddChild(top);

		_square = new ColorRect
		{
			CustomMinimumSize = new Vector2(0f, 380f),
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			Material = new ShaderMaterial { Shader = new Shader { Code = SquareCode } }
		};
		_square.GuiInput += @event => Drag(@event, _square, true);
		top.AddChild(_square);
		_squareMark = Marker(_square);

		_strip = new ColorRect
		{
			CustomMinimumSize = new Vector2(72f, 0f),
			SizeFlagsVertical = SizeFlags.ExpandFill,
			Material = new ShaderMaterial { Shader = new Shader { Code = StripCode } }
		};
		_strip.GuiInput += @event => Drag(@event, _strip, false);
		top.AddChild(_strip);
		_stripMark = Marker(_strip);

		HBoxContainer row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("separation", 16);
		AddChild(row);

		Label caption = new Label { Text = "Hex #", VerticalAlignment = VerticalAlignment.Center };
		caption.AddThemeFontSizeOverride("font_size", 56);
		caption.CustomMinimumSize = new Vector2(190f, 0f);
		row.AddChild(caption);

		_hex = new LineEdit
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MaxLength = 6
		};
		_hex.AddThemeFontSizeOverride("font_size", 56);
		_hex.CustomMinimumSize = new Vector2(0f, 116f);
		_hex.TextSubmitted += text => Parse(text);
		_hex.FocusExited += () => Parse(_hex.Text);
		row.AddChild(_hex);

		Adopt(_color, true);
	}

	private static Panel Marker(Control parent)
	{
		StyleBoxFlat style = new StyleBoxFlat
		{
			BgColor = new Color(0f, 0f, 0f, 0f),
			BorderColor = Colors.White
		};
		style.SetBorderWidthAll(4);
		style.SetCornerRadiusAll(20);

		Panel mark = new Panel
		{
			Size = new Vector2(28f, 28f),
			MouseFilter = MouseFilterEnum.Ignore
		};
		mark.AddThemeStyleboxOverride("panel", style);
		parent.AddChild(mark);
		return mark;
	}

	public override void _Input(InputEvent @event)
	{
		if (_held == null)
		{
			return;
		}

		if (@event is InputEventMouseButton release
			&& release.ButtonIndex == MouseButton.Left && !release.Pressed)
		{
			_held = null;
			return;
		}

		if (@event is InputEventMouseMotion)
		{
			Sample(_held, _held == _square);
			GetViewport().SetInputAsHandled();
		}
	}

	private void Drag(InputEvent @event, Control area, bool square)
	{
		if (@event is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left)
		{
			if (!button.Pressed)
			{
				_held = null;
				return;
			}

			_held = area;
			Sample(area, square);
			AcceptEvent();
		}
	}

	private void Sample(Control area, bool square)
	{
		if (!GodotObject.IsInstanceValid(area))
		{
			return;
		}

		Vector2 local = area.GetLocalMousePosition();
		Vector2 size = area.Size;

		if (size.X <= 0f || size.Y <= 0f)
		{
			return;
		}

		if (square)
		{
			_saturation = Mathf.Clamp(local.X / size.X, 0f, 1f);
			_value = Mathf.Clamp(1f - local.Y / size.Y, 0f, 1f);
		}
		else
		{
			_hue = Mathf.Clamp(local.Y / size.Y, 0f, 1f);
		}

		Adopt(Color.FromHsv(_hue, _saturation, _value), false);
	}

	private void Parse(string text)
	{
		string cleaned = text.Trim().TrimStart('#');

		if (cleaned.Length != 6 || !Color.HtmlIsValid(cleaned))
		{
			Adopt(_color, true);
			return;
		}

		Adopt(new Color(cleaned), true);
	}

	private void Adopt(Color color, bool resample)
	{
		_color = color;

		if (resample)
		{
			_hue = color.H;
			_saturation = color.S;
			_value = color.V;
		}

		if (!IsInsideTree())
		{
			return;
		}

		if (_square?.Material is ShaderMaterial material)
		{
			material.SetShaderParameter("hue", _hue);
		}

		Place();

		if (!_quiet && _hex != null && !_hex.HasFocus())
		{
			_quiet = true;
			_hex.Text = _color.ToHtml(false);
			_quiet = false;
		}

		ColorChanged?.Invoke(_color);
	}

	private void Place()
	{
		if (GodotObject.IsInstanceValid(_squareMark) && _square.Size.X > 0f)
		{
			_squareMark.Position = new Vector2(
				_saturation * _square.Size.X - _squareMark.Size.X * 0.5f,
				(1f - _value) * _square.Size.Y - _squareMark.Size.Y * 0.5f);
		}

		if (GodotObject.IsInstanceValid(_stripMark) && _strip.Size.Y > 0f)
		{
			_stripMark.Position = new Vector2(
				_strip.Size.X * 0.5f - _stripMark.Size.X * 0.5f,
				_hue * _strip.Size.Y - _stripMark.Size.Y * 0.5f);
		}
	}

	public override void _Notification(int what)
	{
		if (what == NotificationResized)
		{
			Place();
		}
	}
}
