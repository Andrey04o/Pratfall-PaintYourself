using Godot;

public partial class PaintTab : Node
{
	private const string TabTitle = "Paint";

	public System.Action Cleared;

	private CharacterEditorUIController _editor;
	private PaintPanel _panel;
	private int _index = -1;

	public bool IsActive
	{
		get
		{
			if (!GodotObject.IsInstanceValid(_editor) || !GodotObject.IsInstanceValid(_panel))
			{
				return false;
			}

			return _editor.IsVisible()
				&& _index >= 0
				&& GodotObject.IsInstanceValid(_editor.CharacterEditorTabBar)
				&& _editor.CharacterEditorTabBar.CurrentTab == _index;
		}
	}

	public override void _Ready()
	{
		ProcessPriority = 590;
	}

	public override void _Process(double delta)
	{
		CharacterEditorUIController editor = CharacterEditorUIController.Instance;

		if (!GodotObject.IsInstanceValid(editor))
		{
			_editor = null;
			_panel = null;
			_index = -1;
			return;
		}

		if (editor == _editor && GodotObject.IsInstanceValid(_panel))
		{
			return;
		}

		Install(editor);
	}

	private void Install(CharacterEditorUIController editor)
	{
		_editor = editor;
		_panel = null;
		_index = -1;

		TabBar bar = editor.CharacterEditorTabBar;
		Control[] items = editor.CharacterEditorTabBarItems;
		Control[] focus = editor.TabDefaultFocusContainer;

		if (!GodotObject.IsInstanceValid(bar) || items == null || items.Length == 0)
		{
			return;
		}

		Control sibling = items[0];
		if (!GodotObject.IsInstanceValid(sibling) || !GodotObject.IsInstanceValid(sibling.GetParent()))
		{
			return;
		}

		_panel = new PaintPanel { Name = "PaintTabPage", Visible = false };
		_panel.UseSectionStyle(FindSection(sibling, 0));
		_panel.UseDeleteIcon(DeleteIcon(editor));
		_panel.Cleared += () => Cleared?.Invoke();
		sibling.GetParent().AddChild(_panel);

		_panel.AnchorLeft = sibling.AnchorLeft;
		_panel.AnchorTop = sibling.AnchorTop;
		_panel.AnchorRight = sibling.AnchorRight;
		_panel.AnchorBottom = sibling.AnchorBottom;
		_panel.OffsetLeft = sibling.OffsetLeft;
		_panel.OffsetTop = sibling.OffsetTop;
		_panel.OffsetRight = sibling.OffsetRight;
		_panel.OffsetBottom = sibling.OffsetBottom;
		_panel.SizeFlagsHorizontal = sibling.SizeFlagsHorizontal;
		_panel.SizeFlagsVertical = sibling.SizeFlagsVertical;

		Control[] grownItems = new Control[items.Length + 1];
		items.CopyTo(grownItems, 0);
		grownItems[items.Length] = _panel;
		editor.CharacterEditorTabBarItems = grownItems;

		if (focus != null)
		{
			Control[] grownFocus = new Control[focus.Length + 1];
			focus.CopyTo(grownFocus, 0);
			grownFocus[focus.Length] = _panel;
			editor.TabDefaultFocusContainer = grownFocus;
		}

		bar.AddTab(TabTitle);
		_index = bar.TabCount - 1;

		for (int i = 0; i < _index; i++)
		{
			Texture2D existing = bar.GetTabIcon(i);
			if (existing != null)
			{
				GD.Print($"[PaintYourself] game tab icon {i} is {existing.GetWidth()}x{existing.GetHeight()}px "
					+ $"(max {bar.GetTabIconMaxWidth(i)})");
				break;
			}
		}

		Texture2D brush = PaintAssets.LoadTexture("Brush.png");
		if (brush != null)
		{
			bar.SetTabIcon(_index, brush);
			bar.SetTabTitle(_index, string.Empty);
		}

		GD.Print($"[PaintYourself] paint tab installed at index {_index} "
			+ $"(items {grownItems.Length}, tabs {bar.TabCount})");
	}

	private static Texture2D DeleteIcon(CharacterEditorUIController editor)
	{
		if (editor.PresetControlScene == null)
		{
			return null;
		}

		CharacterEditorPresetControl sample = editor.PresetControlScene
			.Instantiate<CharacterEditorPresetControl>(PackedScene.GenEditState.Disabled);

		Texture2D icon = GodotObject.IsInstanceValid(sample.DeleteButton) ? sample.DeleteButton.Icon : null;
		sample.QueueFree();

		GD.Print($"[PaintYourself] delete icon {(icon != null ? "borrowed from the preset control" : "not found")}");
		return icon;
	}

	private static StyleBox FindSection(Node node, int depth)
	{
		if (depth > 6)
		{
			return null;
		}

		if (node is PanelContainer panel)
		{
			StyleBox style = panel.GetThemeStylebox("panel");
			if (style != null)
			{
				GD.Print($"[PaintYourself] borrowed section style from '{panel.Name}'");
				return style;
			}
		}

		foreach (Node child in node.GetChildren())
		{
			StyleBox found = FindSection(child, depth + 1);
			if (found != null)
			{
				return found;
			}
		}

		return null;
	}

	public void Sync()
	{
		if (GodotObject.IsInstanceValid(_panel))
		{
			_panel.Sync();
		}
	}

	public bool Blocks(Vector2 mouse)
	{
		return IsActive
			&& GodotObject.IsInstanceValid(_panel)
			&& _panel.GetGlobalRect().HasPoint(mouse);
	}
}
