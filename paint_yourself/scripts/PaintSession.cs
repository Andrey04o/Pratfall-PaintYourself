using System.Collections.Generic;
using Godot;

public partial class PaintSession : Node
{
	private readonly List<PaintTarget> _targets = new List<PaintTarget>();
	private readonly Dictionary<ulong, PaintClaim> _claimed = new Dictionary<ulong, PaintClaim>();

	private Player _player;
	private Node3D _hatSlot;
	private Node3D _pickaxeSlot;
	private PaintTab _tab;
	private PaintControls _controls;
	private PaintCursor _cursor;
	private readonly PaintVrPointer _pointer = new PaintVrPointer();
	private PaintVfx _vfx;
	private NetworkPaint _network;
	private PaintPresets _presets;
	private const int RevalidateInterval = 20;

	private bool _clearHeld;
	private bool _painting;
	private int _frame;

	public override void _Ready()
	{
		ProcessPriority = 600;

		_tab = new PaintTab { Name = "PaintTab" };
		_tab.Cleared += ClearAll;
		AddChild(_tab);

		_controls = new PaintControls { Name = "PaintControls" };
		_controls.OverPanel = mouse => _tab.Blocks(mouse);
		AddChild(_controls);

		_network = new NetworkPaint { Name = "NetworkPaint" };
		AddChild(_network);
		_network.Setup(this);

		_presets = new PaintPresets { Name = "PaintPresets" };
		AddChild(_presets);
		_presets.Setup(this);
	}

	public List<PaintTarget> Targets => _targets;

	public int Generation { get; private set; }

	public override void _ExitTree()
	{
		if (GodotObject.IsInstanceValid(_presets))
		{
			_presets.Flush();
		}

		Release();
	}

	public override void _Process(double delta)
	{
		Player local = Player.LocalPlayer;

		if (local != _player)
		{
			Release();
			_player = GodotObject.IsInstanceValid(local) ? local : null;
			Collect();
		}

		if (_targets.Count == 0)
		{
			return;
		}

		if (_frame++ % RevalidateInterval == 0)
		{
			Revalidate();
		}

		bool clear = Input.IsPhysicalKeyPressed(Key.F7);
		if (clear && !_clearHeld)
		{
			ClearAll();
		}
		_clearHeld = clear;

		_controls.SetActive(_tab.IsActive, _player);

		if (!_tab.IsActive)
		{
			_pointer.Rest();

			if (GodotObject.IsInstanceValid(_cursor))
			{
				_cursor.Hide();
			}

			return;
		}

		_tab.Sync();

		Aim();
	}

	private void Aim()
	{
		if (!GodotObject.IsInstanceValid(_cursor))
		{
			return;
		}

		_pointer.Poll();

		Vector3 origin;
		Vector3 direction;
		bool pressed;

		if (_pointer.Active)
		{
			if (_pointer.OverUi && _tab.Blocks(_pointer.Pixel))
			{
				_cursor.Hide();
				Quiet();
				_pointer.Rest();
				return;
			}

			origin = _pointer.Origin;
			direction = _pointer.Direction;
			pressed = _pointer.Pressed;
		}
		else
		{
			Viewport viewport = GetViewport();
			Camera3D camera = viewport?.GetCamera3D();

			if (!GodotObject.IsInstanceValid(camera))
			{
				return;
			}

			Vector2 mouse = viewport.GetMousePosition();

			if (_tab.Blocks(mouse))
			{
				_cursor.Hide();
				Quiet();
				return;
			}

			origin = camera.ProjectRayOrigin(mouse);
			direction = camera.ProjectRayNormal(mouse);

			pressed = Input.IsMouseButtonPressed(MouseButton.Left)
				&& !_controls.Orbiting
				&& !Input.IsKeyPressed(Key.Space)
				&& !Input.IsMouseButtonPressed(MouseButton.Middle);
		}

		bool shift = Input.IsKeyPressed(Key.Shift);
		bool erasing = PaintSettings.Erasing;
		PaintSettings.Erasing = erasing || shift;

		PaintHit best = default;
		bool found = false;

		foreach (PaintTarget target in _targets)
		{
			if (!target.Raycast(origin, direction, out PaintHit hit))
			{
				continue;
			}

			if (!found || hit.Distance < best.Distance)
			{
				best = hit;
				found = true;
			}
		}

		if (found)
		{
			_cursor.Place(best.WorldPosition, best.WorldNormal);
			_pointer.Aim(best.WorldPosition);

			if (pressed && GodotObject.IsInstanceValid(_vfx))
			{
				_vfx.Play(best.WorldPosition, best.WorldNormal, PaintSettings.BrushRadius,
					PaintSettings.Erasing ? new Color(0.9f, 0.9f, 0.9f) : PaintSettings.BrushColor);
			}
			else
			{
				Quiet();
			}

			if (pressed)
			{
				int painted = best.Target.Dab(best, out Vector2 centroid);

				if (!_painting)
				{
					GD.Print($"[PaintYourself] dab on {best.Target.Instance.Name}[{best.Target.Surface}] "
						+ $"hit uv {best.Uv} rest {best.RestPosition} world {best.WorldPosition} "
						+ $"| painted {painted} texels, uv centroid {centroid}, "
						+ $"uv error {best.Uv.DistanceTo(centroid):F4}");
				}
			}
		}
		else
		{
			_cursor.Hide();
			Quiet();
			_pointer.Rest();
		}

		_painting = pressed;

		PaintSettings.Erasing = erasing;
	}

	private void Quiet()
	{
		if (GodotObject.IsInstanceValid(_vfx))
		{
			_vfx.Stop();
		}
	}

	private void ClearAll()
	{
		foreach (PaintTarget target in _targets)
		{
			target.Clear();
		}

		if (GodotObject.IsInstanceValid(_network))
		{
			_network.SendClear();
		}

		GD.Print("[PaintYourself] paint cleared");
	}

	private void Collect()
	{
		if (_player == null)
		{
			return;
		}

		PlayerCosmeticsComponent cosmetics = _player.PlayerCosmeticsComponent;
		if (!GodotObject.IsInstanceValid(cosmetics) || !GodotObject.IsInstanceValid(cosmetics.Skeleton))
		{
			_player = null;
			return;
		}

		Add(cosmetics.SkinColoredMeshes, cosmetics.Skeleton);
		Add(cosmetics.PantsColoredMeshes, cosmetics.Skeleton);
		Add(cosmetics.ShoeColoredMeshes, cosmetics.Skeleton);
		Add(new[]
		{
			cosmetics.MeshSlotShirt,
			cosmetics.MeshSlotNose,
			cosmetics.MeshSlotTeeth,
			cosmetics.MeshSlotEyes,
			cosmetics.MeshSlotEars,
			cosmetics.MeshSlotEyebrows,
			cosmetics.MeshSlotEyelids
		}, cosmetics.Skeleton);

		List<MeshInstance3D> extras = new List<MeshInstance3D>();
		Gather(cosmetics.Skeleton, extras, 0);
		Add(extras.FindAll(m =>
		{
			string name = m.Name.ToString().ToLowerInvariant();
			return name.Contains("toun") || name.Contains("tong");
		}).ToArray(), cosmetics.Skeleton);

		_hatSlot = cosmetics.HatSlot;
		if (GodotObject.IsInstanceValid(_hatSlot))
		{
			_hatSlot.ChildEnteredTree += OnHatChanged;
		}

		_pickaxeSlot = cosmetics.PickaxeSlot;
		if (GodotObject.IsInstanceValid(_pickaxeSlot))
		{
			_pickaxeSlot.ChildEnteredTree += OnHatChanged;
		}

		CollectHat();

		if (_targets.Count > 0 && GodotObject.IsInstanceValid(cosmetics.Skeleton.GetParent()))
		{
			Node host = cosmetics.Skeleton.GetParent();

			_cursor = new PaintCursor { Name = "PaintCursor" };
			host.AddChild(_cursor);

			_vfx = new PaintVfx { Name = "PaintVfx" };
			host.AddChild(_vfx);
		}

		Generation++;
		GD.Print($"[PaintYourself] {_targets.Count} paint targets ready at {PaintSettings.Resolution}px");
	}

	private void Add(MeshInstance3D[] meshes, Skeleton3D skeleton)
	{
		if (meshes == null)
		{
			return;
		}

		foreach (MeshInstance3D instance in meshes)
		{
			if (!GodotObject.IsInstanceValid(instance) || instance.Mesh == null)
			{
				continue;
			}

			ulong id = instance.GetInstanceId();

			if (_claimed.ContainsKey(id))
			{
				continue;
			}

			_claimed[id] = new PaintClaim
			{
				Id = id,
				Instance = instance,
				Fallback = skeleton
			};

			Skeleton3D owner = Resolve(instance) ?? skeleton;

			int layers = PaintUnwrap.Apply(instance);
			if (layers > 1)
			{
				GD.Print($"[PaintYourself] {instance.Name} had overlapping UVs, split into {layers} layers");
			}

			for (int surface = 0; surface < instance.Mesh.GetSurfaceCount(); surface++)
			{
				PaintTarget target = PaintTarget.Create(instance, surface, owner);
				if (target != null)
				{
					_targets.Add(target);
				}
			}
		}
	}

	private void OnHatChanged(Node child)
	{
		Callable.From(CollectHat).CallDeferred();
	}

	private void CollectHat()
	{
		Revalidate();

		List<MeshInstance3D> found = new List<MeshInstance3D>();
		Gather(_hatSlot, found, 0);
		Gather(_pickaxeSlot, found, 0);

		if (found.Count == 0)
		{
			return;
		}

		Add(found.ToArray(), null);
		GD.Print($"[PaintYourself] worn items changed, {found.Count} mesh(es) now paintable");
	}

	private static void Gather(Node node, List<MeshInstance3D> into, int depth)
	{
		if (depth > 8 || !GodotObject.IsInstanceValid(node))
		{
			return;
		}

		if (node is MeshInstance3D instance && instance.Mesh != null)
		{
			into.Add(instance);
		}

		foreach (Node child in node.GetChildren())
		{
			Gather(child, into, depth + 1);
		}
	}

	private void Revalidate()
	{
		for (int i = _targets.Count - 1; i >= 0; i--)
		{
			PaintTarget target = _targets[i];

			if (target.Stale)
			{
				target.Detach();
				_targets.RemoveAt(i);

				if (!GodotObject.IsInstanceValid(target.Instance))
				{
					continue;
				}

				if (target.Instance.Mesh == null)
				{
					GD.Print($"[PaintYourself] {target.Instance.Name} lost its mesh, "
						+ "waiting for a replacement");
					continue;
				}

				PaintUnwrap.Apply(target.Instance);

				Skeleton3D owner = Resolve(target.Instance);
				PaintTarget rebuilt = PaintTarget.Create(target.Instance, target.Surface, owner);

				if (rebuilt != null)
				{
					_targets.Add(rebuilt);
				}

				GD.Print($"[PaintYourself] {target.Instance.Name}[{target.Surface}] mesh changed, "
					+ "paint layer rebuilt and cleared");
				continue;
			}

			if (target.Unbound)
			{
				target.Rebind();
			}
		}

		Recover();
	}

	private void Recover()
	{
		List<ulong> gone = null;

		foreach (PaintClaim claim in _claimed.Values)
		{
			MeshInstance3D instance = claim.Instance;

			if (!GodotObject.IsInstanceValid(instance))
			{
				(gone ??= new List<ulong>()).Add(claim.Id);
				continue;
			}

			if (instance.Mesh == null || Tracked(instance))
			{
				continue;
			}

			ulong mesh = instance.Mesh.GetInstanceId();

			if (claim.Refused == mesh)
			{
				continue;
			}

			PaintUnwrap.Apply(instance);
			Skeleton3D owner = Resolve(instance) ?? claim.Fallback;
			int made = 0;

			for (int surface = 0; surface < instance.Mesh.GetSurfaceCount(); surface++)
			{
				PaintTarget target = PaintTarget.Create(instance, surface, owner);

				if (target != null)
				{
					_targets.Add(target);
					made++;
				}
			}

			claim.Refused = made > 0 ? 0ul : mesh;

			GD.Print($"[PaintYourself] {instance.Name} has a mesh again, "
				+ $"{made} paint layer(s) rebuilt");
		}

		if (gone == null)
		{
			return;
		}

		foreach (ulong id in gone)
		{
			_claimed.Remove(id);
		}
	}

	private bool Tracked(MeshInstance3D instance)
	{
		foreach (PaintTarget target in _targets)
		{
			if (target.Instance == instance)
			{
				return true;
			}
		}

		return false;
	}

	private static Skeleton3D Resolve(MeshInstance3D instance)
	{
		NodePath path = instance.Skeleton;
		return path != null && !path.IsEmpty ? instance.GetNodeOrNull<Skeleton3D>(path) : null;
	}

	private void Release()
	{
		if (GodotObject.IsInstanceValid(_hatSlot))
		{
			_hatSlot.ChildEnteredTree -= OnHatChanged;
		}
		_hatSlot = null;

		if (GodotObject.IsInstanceValid(_pickaxeSlot))
		{
			_pickaxeSlot.ChildEnteredTree -= OnHatChanged;
		}
		_pickaxeSlot = null;

		foreach (PaintTarget target in _targets)
		{
			target.Detach();
		}

		_targets.Clear();
		_claimed.Clear();

		if (GodotObject.IsInstanceValid(_cursor))
		{
			_cursor.QueueFree();
		}
		_cursor = null;

		if (GodotObject.IsInstanceValid(_vfx))
		{
			_vfx.QueueFree();
		}
		_vfx = null;
		_player = null;
	}
}

public sealed class PaintClaim
{
	public ulong Id;
	public MeshInstance3D Instance;
	public Skeleton3D Fallback;
	public ulong Refused;
}
