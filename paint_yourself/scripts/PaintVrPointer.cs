using Godot;

public sealed class PaintVrPointer
{
	private const string BridgeName = "VrPaintBridge";
	private const ulong SearchInterval = 90;

	public bool Active;
	public bool OverUi;
	public bool Pressed;
	public Vector2 Pixel;
	public Vector3 Origin;
	public Vector3 Direction;

	private Node _bridge;
	private ulong _searched;
	private bool _announced;
	private bool _probed;
	private bool _missing;

	public void Poll()
	{
		Active = false;

		Node bridge = Find();

		if (bridge == null)
		{
			return;
		}

		if (!_probed)
		{
			_probed = true;
			GD.Print($"[PaintYourself] bridge '{bridge.GetPath()}' "
				+ $"has VrReady: {bridge.HasMethod("VrReady")}, "
				+ $"VrReady returns {bridge.Call("VrReady")}");
		}

		if (!bridge.Call("VrReady").AsBool())
		{
			return;
		}

		Active = true;
		OverUi = bridge.Call("VrOverUi").AsBool();
		Pixel = bridge.HasMethod("VrPixel") ? bridge.Call("VrPixel").AsVector2() : -Vector2.One;
		Pressed = bridge.Call("VrPressed").AsBool();
		Origin = bridge.Call("VrOrigin").AsVector3();
		Direction = bridge.Call("VrDirection").AsVector3();

		if (!_announced)
		{
			_announced = true;
			GD.Print("[PaintYourself] PratfallVR detected, painting with the right controller");
		}
	}

	public void Aim(Vector3 target)
	{
		if (GodotObject.IsInstanceValid(_bridge))
		{
			_bridge.Call("VrSetTarget", target);
		}
	}

	public void Rest()
	{
		if (GodotObject.IsInstanceValid(_bridge))
		{
			_bridge.Call("VrClearTarget");
		}
	}

	private static string Names(Node node)
	{
		string names = string.Empty;

		foreach (Node child in node.GetChildren())
		{
			names += child.Name + " ";
		}

		return names;
	}

	private Node Find()
	{
		if (GodotObject.IsInstanceValid(_bridge))
		{
			return _bridge;
		}

		ulong frame = Engine.GetProcessFrames();

		if (frame - _searched < SearchInterval)
		{
			return null;
		}

		_searched = frame;

		if (!GodotObject.IsInstanceValid(Game.RootNode))
		{
			return null;
		}

		_bridge = Game.RootNode.GetNodeOrNull(BridgeName);

		if (_bridge == null && !_missing)
		{
			_missing = true;
			GD.Print($"[PaintYourself] no VrPaintBridge under '{Game.RootNode.GetPath()}', "
				+ $"children: {Names(Game.RootNode)}");
		}

		return _bridge;
	}
}
