using Godot;

public partial class PaintPanel : MarginContainer
{
	private static readonly Color[] Palette =
	{
		new Color(0.05f, 0.05f, 0.06f), new Color(0.35f, 0.35f, 0.38f), new Color(0.72f, 0.72f, 0.75f), Colors.White,
		new Color(0.85f, 0.10f, 0.15f), new Color(0.95f, 0.35f, 0.10f), new Color(0.98f, 0.68f, 0.10f), new Color(0.99f, 0.90f, 0.25f),
		new Color(0.35f, 0.75f, 0.20f), new Color(0.10f, 0.55f, 0.30f), new Color(0.15f, 0.70f, 0.70f), new Color(0.15f, 0.45f, 0.85f),
		new Color(0.30f, 0.25f, 0.70f), new Color(0.60f, 0.25f, 0.75f), new Color(0.90f, 0.40f, 0.70f), new Color(0.99f, 0.78f, 0.65f),
		new Color(0.45f, 0.28f, 0.15f), new Color(0.68f, 0.50f, 0.30f), new Color(0.20f, 0.20f, 0.28f), new Color(0.55f, 0.65f, 0.72f)
	};

	public System.Action Cleared;

	private StyleBox _section;
	private Texture2D _deleteIcon;
	private Button _eraser;
	private PaintColorPicker _picker;

	public void UseSectionStyle(StyleBox style)
	{
		_section = style;
	}

	public void UseDeleteIcon(Texture2D icon)
	{
		_deleteIcon = icon;
	}

	public override void _Ready()
	{
		SizeFlagsHorizontal = SizeFlags.ExpandFill;
		SizeFlagsVertical = SizeFlags.ExpandFill;

		AddThemeConstantOverride("margin_left", 0);
		AddThemeConstantOverride("margin_right", 0);
		AddThemeConstantOverride("margin_top", 0);
		AddThemeConstantOverride("margin_bottom", 0);

		PanelContainer card = new PanelContainer
		{
			FocusMode = FocusModeEnum.All,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ExpandFill
		};
		card.AddThemeStyleboxOverride("panel", _section ?? Fallback());
		AddChild(card);

		MarginContainer inset = new MarginContainer();
		inset.AddThemeConstantOverride("margin_left", 32);
		inset.AddThemeConstantOverride("margin_right", 32);
		inset.AddThemeConstantOverride("margin_top", 24);
		inset.AddThemeConstantOverride("margin_bottom", 24);
		card.AddChild(inset);

		VBoxContainer column = new VBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		column.AddThemeConstantOverride("separation", 20);
		inset.AddChild(column);

		column.AddChild(Swatches());

		_picker = new PaintColorPicker
		{
			Color = PaintSettings.BrushColor,
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		_picker.ColorChanged += value => PaintSettings.BrushColor = value;
		column.AddChild(_picker);

		column.AddChild(Slider("Brush size", PaintSettings.BrushRadius, 0.008f, 0.12f, 0.002f,
			value => PaintSettings.BrushRadius = value));

		column.AddChild(Slider("Flow", PaintSettings.BrushFlow, 0.05f, 1f, 0.05f,
			value => PaintSettings.BrushFlow = value));

		column.AddChild(Slider("Hardness", PaintSettings.BrushHardness, 0f, 1f, 0.05f,
			value => PaintSettings.BrushHardness = value));


		HBoxContainer actions = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		actions.AddThemeConstantOverride("separation", 20);
		column.AddChild(actions);

		_eraser = new Button
		{
			ToggleMode = true,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			IconAlignment = HorizontalAlignment.Center,
			ExpandIcon = true,
			Icon = PaintAssets.LoadTexture("Eraser.png")
		};
		_eraser.CustomMinimumSize = new Vector2(0f, 120f);
		_eraser.Toggled += value =>
		{
			PaintSettings.Erasing = value;
			Shade();
		};
		actions.AddChild(_eraser);

		Button clear = new Button
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			IconAlignment = HorizontalAlignment.Center,
			ExpandIcon = _deleteIcon != null,
			Icon = _deleteIcon,
			Text = _deleteIcon != null ? string.Empty : "Clear"
		};
		clear.AddThemeFontSizeOverride("font_size", 46);
		clear.CustomMinimumSize = new Vector2(0f, 120f);
		clear.Pressed += () => Cleared?.Invoke();
		actions.AddChild(clear);

		Shade();
	}

	private Control Swatches()
	{
		GridContainer grid = new GridContainer
		{
			Columns = 15,
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		grid.AddThemeConstantOverride("h_separation", 6);
		grid.AddThemeConstantOverride("v_separation", 6);

		if (!Native(grid))
		{
			Simple(grid);
		}

		return grid;
	}

	private bool Native(GridContainer grid)
	{
		CharacterEditorUIController editor = CharacterEditorUIController.Instance;
		CosmeticColorSlotGrid source = GodotObject.IsInstanceValid(editor) ? editor.ShirtColorGrid : null;

		if (!GodotObject.IsInstanceValid(source)
			|| source.CosmeticItemEntryScene == null
			|| source.Colors?.Colors == null
			|| source.Colors.Colors.Length == 0)
		{
			return false;
		}

		foreach (Color entryColor in source.Colors.Colors)
		{
			Color chosen = entryColor;
			CosmeticColorItemEntry entry = source.CosmeticItemEntryScene
				.Instantiate<CosmeticColorItemEntry>(PackedScene.GenEditState.Disabled);

			if (GodotObject.IsInstanceValid(entry.Background))
			{
				entry.Background.SelfModulate = chosen;
			}

			entry.ToggleMode = false;
			entry.Pressed += () => Choose(chosen);
			grid.AddChild(entry);
		}

		GD.Print($"[PaintYourself] palette built from the game's colour grid ({source.Colors.Colors.Length} colours)");
		return true;
	}

	private void Simple(GridContainer grid)
	{
		foreach (Color swatch in Palette)
		{
			Color chosen = swatch;

			StyleBoxFlat style = new StyleBoxFlat { BgColor = chosen };
			style.SetCornerRadiusAll(8);

			Button button = new Button
			{
				CustomMinimumSize = new Vector2(0f, 56f),
				SizeFlagsHorizontal = SizeFlags.ExpandFill
			};
			button.AddThemeStyleboxOverride("normal", style);
			button.AddThemeStyleboxOverride("hover", style);
			button.AddThemeStyleboxOverride("pressed", style);
			button.Pressed += () => Choose(chosen);

			grid.AddChild(button);
		}
	}

	private void Choose(Color color)
	{
		PaintSettings.BrushColor = color;

		if (GodotObject.IsInstanceValid(_picker))
		{
			_picker.Color = color;
		}
	}





	private static StyleBoxFlat Fallback()
	{
		StyleBoxFlat style = new StyleBoxFlat { BgColor = new Color(0.24f, 0.45f, 0.53f, 1f) };
		style.SetCornerRadiusAll(24);
		style.SetContentMarginAll(0f);
		return style;
	}

	private static Control Slider(string text, float value, float minimum, float maximum, float step,
		System.Action<float> apply)
	{
		HBoxContainer row = new HBoxContainer
		{
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		row.AddThemeConstantOverride("separation", 18);

		Texture2D icon = PaintAssets.LoadTexture(text + ".png");

		if (icon != null)
		{
			row.AddChild(new TextureRect
			{
				Texture = icon,
				CustomMinimumSize = new Vector2(96f, 96f),
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
				TooltipText = text
			});
		}
		else
		{
			Label caption = new Label
			{
				Text = text,
				CustomMinimumSize = new Vector2(230f, 0f),
				VerticalAlignment = VerticalAlignment.Center
			};
			caption.AddThemeFontSizeOverride("font_size", 42);
			row.AddChild(caption);
		}

		HSlider slider = new HSlider
		{
			MinValue = minimum,
			MaxValue = maximum,
			Step = step,
			Value = value,
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			SizeFlagsVertical = SizeFlags.ShrinkCenter
		};
		slider.CustomMinimumSize = new Vector2(0f, 56f);
		row.AddChild(slider);

		SpinBox field = new SpinBox
		{
			MinValue = minimum,
			MaxValue = maximum,
			Step = step,
			Value = value,
			CustomMinimumSize = new Vector2(230f, 84f)
		};
		field.AddThemeFontSizeOverride("font_size", 44);
		field.CustomMinimumSize = new Vector2(230f, 84f);
		row.AddChild(field);

		bool syncing = false;

		slider.ValueChanged += changed =>
		{
			apply((float)changed);

			if (syncing)
			{
				return;
			}

			syncing = true;
			field.Value = changed;
			syncing = false;
		};

		field.ValueChanged += changed =>
		{
			apply((float)changed);

			if (syncing)
			{
				return;
			}

			syncing = true;
			slider.Value = changed;
			syncing = false;
		};

		return row;
	}

	public void Sync()
	{
		if (GodotObject.IsInstanceValid(_eraser) && _eraser.ButtonPressed != PaintSettings.Erasing)
		{
			_eraser.ButtonPressed = PaintSettings.Erasing;
			Shade();
		}
	}

	private void Shade()
	{
		if (GodotObject.IsInstanceValid(_eraser))
		{
			_eraser.Modulate = PaintSettings.Erasing
				? new Color(1f, 0.72f, 0.25f)
				: new Color(1f, 1f, 1f, 0.55f);
		}
	}
}
