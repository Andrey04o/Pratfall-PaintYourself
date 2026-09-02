using System.Collections.Generic;
using Godot;

public sealed class PaintRemote
{
	public readonly Player Player;

	private readonly Dictionary<string, PaintLayer> _layers = new Dictionary<string, PaintLayer>();
	private readonly Dictionary<string, MeshInstance3D> _meshes = new Dictionary<string, MeshInstance3D>();
	private readonly HashSet<string> _missing = new HashSet<string>();

	private double _scanned = -1.0;

	public PaintRemote(Player player)
	{
		Player = player;
	}

	public int Count => _layers.Count;

	public bool Apply(PaintPatchEvent patch)
	{
		PaintLayer layer = Resolve(patch.Mesh, patch.Surface);

		if (layer == null)
		{
			return false;
		}

		return layer.Apply(new Rect2I(patch.X, patch.Y, patch.Width, patch.Height), patch.Data);
	}

	public void Clear()
	{
		foreach (PaintLayer layer in _layers.Values)
		{
			layer.Clear();
		}
	}

	public void Detach()
	{
		foreach (PaintLayer layer in _layers.Values)
		{
			layer.Detach();
		}

		_layers.Clear();
		_meshes.Clear();
	}

	public void Validate()
	{
		List<string> stale = null;

		foreach (KeyValuePair<string, PaintLayer> pair in _layers)
		{
			if (pair.Value.Stale)
			{
				(stale ??= new List<string>()).Add(pair.Key);
				continue;
			}

			if (pair.Value.Unbound)
			{
				pair.Value.Bind();
			}
		}

		if (stale == null)
		{
			return;
		}

		foreach (string key in stale)
		{
			_layers.Remove(key);
		}

		_meshes.Clear();
		_missing.Clear();
	}

	private PaintLayer Resolve(string mesh, int surface)
	{
		string key = mesh + "#" + surface;

		if (_layers.TryGetValue(key, out PaintLayer existing))
		{
			return existing;
		}

		MeshInstance3D instance = Find(mesh);

		if (!GodotObject.IsInstanceValid(instance) || instance.Mesh == null)
		{
			return null;
		}

		PaintUnwrap.Apply(instance);

		if (instance.Mesh == null || surface >= instance.Mesh.GetSurfaceCount())
		{
			return null;
		}

		PaintLayer layer = new PaintLayer(instance, surface);
		_layers[key] = layer;

		GD.Print($"[PaintYourself] mirroring paint onto {Player.Name}/{mesh}[{surface}]");
		return layer;
	}

	private MeshInstance3D Find(string mesh)
	{
		if (_meshes.TryGetValue(mesh, out MeshInstance3D cached) && GodotObject.IsInstanceValid(cached))
		{
			return cached;
		}

		double now = Time.GetTicksMsec() / 1000.0;

		if (now - _scanned < 1.0)
		{
			return null;
		}

		_scanned = now;
		_meshes.Clear();
		Gather(Player, 0);

		if (_meshes.TryGetValue(mesh, out MeshInstance3D found))
		{
			return found;
		}

		if (_missing.Add(mesh))
		{
			GD.Print($"[PaintYourself] {Player.Name} has no mesh named '{mesh}', paint for it is dropped");
		}

		return null;
	}

	private void Gather(Node node, int depth)
	{
		if (depth > 12 || !GodotObject.IsInstanceValid(node))
		{
			return;
		}

		if (node is MeshInstance3D instance && instance.Mesh != null)
		{
			string name = instance.Name;

			if (!_meshes.ContainsKey(name))
			{
				_meshes[name] = instance;
			}
		}

		foreach (Node child in node.GetChildren())
		{
			Gather(child, depth + 1);
		}
	}
}
