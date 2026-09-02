using System;
using Godot;

public static class ModEntry
{
	private static PaintSession _session;

	public static void ModInit()
	{
		try
		{
			GD.Print($"[PaintYourself] loading against game version {Game.Version.GetVersion()}");

			if (!GodotObject.IsInstanceValid(Game.RootNode))
			{
				GD.PrintErr("[PaintYourself] no root node, paint session not attached");
				return;
			}

			_session = new PaintSession { Name = "PaintSession" };
			Game.RootNode.AddChild(_session);
		}
		catch (Exception e)
		{
			GD.PrintErr($"[PaintYourself] ModInit failed: {e}");
		}
	}

	public static void ModDestroy()
	{
		try
		{
			if (GodotObject.IsInstanceValid(_session))
			{
				_session.QueueFree();
			}
			_session = null;

			GD.Print("[PaintYourself] unloaded");
		}
		catch (Exception e)
		{
			GD.PrintErr($"[PaintYourself] ModDestroy failed: {e}");
		}
	}
}
