using System;
using Godot;

public static class ModEntry
{
	private static PaintProbe _probe;
	private static PaintSession _session;

	public static void ModInit()
	{
		try
		{
			GD.Print($"[PaintYourself] loading against game version {Game.Version.GetVersion()}");

			if (!GodotObject.IsInstanceValid(Game.RootNode))
			{
				GD.PrintErr("[PaintYourself] no root node, probe not attached");
				return;
			}

			_probe = new PaintProbe { Name = "PaintProbe" };
			Game.RootNode.AddChild(_probe);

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

			if (GodotObject.IsInstanceValid(_probe))
			{
				_probe.QueueFree();
			}
			_probe = null;

			GD.Print("[PaintYourself] unloaded");
		}
		catch (Exception e)
		{
			GD.PrintErr($"[PaintYourself] ModDestroy failed: {e}");
		}
	}
}
