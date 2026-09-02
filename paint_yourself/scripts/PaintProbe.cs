using System.Collections.Generic;
using System.Text;
using Godot;

public partial class PaintProbe : Node
{
	private const string LogPath = "user://paintyourself_probe.log";
	private const int Grid = 256;
	private const int MaxTriangles = 40000;

	private readonly Dictionary<ulong, string> _seenMeshes = new Dictionary<ulong, string>();
	private StringBuilder _out;
	private bool _held;

	public override void _Ready()
	{
		GD.Print("[PaintYourself] probe ready, press F8 next to your character to dump mesh data");
	}

	public override void _Process(double delta)
	{
		bool pressed = Input.IsPhysicalKeyPressed(Key.F8);
		if (pressed && !_held)
		{
			Run();
		}
		_held = pressed;
	}

	private void Run()
	{
		_out = new StringBuilder();
		_seenMeshes.Clear();

		Line($"--- PaintYourself probe {Time.GetDatetimeStringFromSystem()} ---");
		Line($"game {Game.Version.GetVersion()}");

		Player player = Player.LocalPlayer;
		if (!GodotObject.IsInstanceValid(player))
		{
			Line("no local player");
			Flush();
			return;
		}

		PlayerCosmeticsComponent cosmetics = player.PlayerCosmeticsComponent;
		if (!GodotObject.IsInstanceValid(cosmetics))
		{
			Line("no cosmetics component");
			Flush();
			return;
		}

		Group("SkinColoredMeshes", cosmetics.SkinColoredMeshes);
		Group("SkinColoredMeshesEmission", cosmetics.SkinColoredMeshesEmission);
		Group("NoseColoredMeshes", cosmetics.NoseColoredMeshes);
		Group("PantsColoredMeshes", cosmetics.PantsColoredMeshes);
		Group("ShoeColoredMeshes", cosmetics.ShoeColoredMeshes);

		Group("SlotMeshes", new[]
		{
			cosmetics.MeshSlotEars,
			cosmetics.MeshSlotEyebrows,
			cosmetics.MeshSlotEyes,
			cosmetics.MeshSlotEyelids,
			cosmetics.MeshSlotTeeth,
			cosmetics.MeshSlotNose,
			cosmetics.MeshSlotShirt
		});

		Line(string.Empty);
		Line("== every mesh under the player ==");
		Sweep(player, 0);

		Bones(cosmetics);
		UnwrapTest(cosmetics.SkinColoredMeshes);

		Flush();
	}

	private void Group(string label, MeshInstance3D[] meshes)
	{
		Line(string.Empty);
		Line($"== {label} ==");

		if (meshes == null || meshes.Length == 0)
		{
			Line("  (empty)");
			return;
		}

		Line($"  count {meshes.Length}");

		foreach (MeshInstance3D instance in meshes)
		{
			Describe(instance);
		}
	}

	private void Describe(MeshInstance3D instance)
	{
		if (!GodotObject.IsInstanceValid(instance))
		{
			Line("  <invalid>");
			return;
		}

		Mesh mesh = instance.Mesh;
		if (mesh == null)
		{
			Line($"  {instance.Name}: no mesh");
			return;
		}

		ulong id = mesh.GetInstanceId();
		string shared = _seenMeshes.TryGetValue(id, out string owner) ? $"  SHARED with {owner}" : string.Empty;
		if (shared.Length == 0)
		{
			_seenMeshes[id] = instance.Name;
		}

		Material material = instance.GetActiveMaterial(0);
		string albedo = material is StandardMaterial3D standard
			? (standard.AlbedoTexture != null ? "has AlbedoTexture" : "no AlbedoTexture")
			: "n/a";

		Line($"  {instance.Name}: mesh {mesh.GetClass()} surfaces {mesh.GetSurfaceCount()} "
			+ $"material {material?.GetClass() ?? "null"} {albedo}{shared}");

		if (shared.Length > 0)
		{
			return;
		}

		for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
		{
			DescribeSurface(mesh, surface);
		}
	}

	private void DescribeSurface(Mesh mesh, int surface)
	{
		Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
		if (arrays == null || arrays.Count == 0)
		{
			Line($"    surface {surface}: no arrays");
			return;
		}

		Vector3[] vertices = Read(arrays, Mesh.ArrayType.Vertex).AsVector3Array();
		Vector2[] uv1 = Read(arrays, Mesh.ArrayType.TexUV).AsVector2Array();
		Vector2[] uv2 = Read(arrays, Mesh.ArrayType.TexUV2).AsVector2Array();
		int[] indices = Read(arrays, Mesh.ArrayType.Index).AsInt32Array();
		int[] bones = Read(arrays, Mesh.ArrayType.Bones).AsInt32Array();
		float[] weights = Read(arrays, Mesh.ArrayType.Weights).AsFloat32Array();

		int triangles = indices.Length > 0 ? indices.Length / 3 : vertices.Length / 3;

		Line($"    surface {surface}: verts {vertices.Length} tris {triangles} "
			+ $"uv1 {uv1.Length} uv2 {uv2.Length} bones {bones.Length} weights {weights.Length} "
			+ $"skinned {(bones.Length > 0 ? "YES" : "NO")}");

		if (uv1.Length == 0)
		{
			Line("      uv1 MISSING - cannot paint this surface via UV1");
			return;
		}

		Bounds(uv1);
		Overlap(uv1, indices, triangles);
		Duplicates(uv1, indices, triangles);
	}

	private static Variant Read(Godot.Collections.Array arrays, Mesh.ArrayType type)
	{
		int index = (int)type;
		return index < arrays.Count ? arrays[index] : default;
	}

	private void Bounds(Vector2[] uv)
	{
		Vector2 min = uv[0];
		Vector2 max = uv[0];
		int outside = 0;

		foreach (Vector2 point in uv)
		{
			min = new Vector2(Mathf.Min(min.X, point.X), Mathf.Min(min.Y, point.Y));
			max = new Vector2(Mathf.Max(max.X, point.X), Mathf.Max(max.Y, point.Y));

			if (point.X < -0.001f || point.X > 1.001f || point.Y < -0.001f || point.Y > 1.001f)
			{
				outside++;
			}
		}

		Line($"      uv1 bounds min({min.X:F3}, {min.Y:F3}) max({max.X:F3}, {max.Y:F3}) "
			+ $"outside 0..1: {outside} ({100f * outside / uv.Length:F1}%)");
	}

	private void Overlap(Vector2[] uv, int[] indices, int triangles)
	{
		if (triangles > MaxTriangles)
		{
			Line($"      uv1 overlap skipped ({triangles} tris over cap)");
			return;
		}

		byte[] cover = new byte[Grid * Grid];

		for (int t = 0; t < triangles; t++)
		{
			int i0 = indices.Length > 0 ? indices[t * 3] : t * 3;
			int i1 = indices.Length > 0 ? indices[t * 3 + 1] : t * 3 + 1;
			int i2 = indices.Length > 0 ? indices[t * 3 + 2] : t * 3 + 2;

			if (i0 >= uv.Length || i1 >= uv.Length || i2 >= uv.Length)
			{
				continue;
			}

			Stamp(cover, uv[i0], uv[i1], uv[i2]);
		}

		int covered = 0;
		int multiple = 0;

		foreach (byte value in cover)
		{
			if (value > 0)
			{
				covered++;
			}
			if (value > 1)
			{
				multiple++;
			}
		}

		float used = 100f * covered / cover.Length;
		float doubled = covered > 0 ? 100f * multiple / covered : 0f;

		Line($"      uv1 atlas usage {used:F1}% of the square, "
			+ $"{doubled:F1}% of used texels covered by more than one triangle");
	}

	private void Duplicates(Vector2[] uv, int[] indices, int triangles)
	{
		Dictionary<long, int> seen = new Dictionary<long, int>();
		int repeated = 0;

		for (int t = 0; t < triangles; t++)
		{
			int i0 = indices.Length > 0 ? indices[t * 3] : t * 3;
			int i1 = indices.Length > 0 ? indices[t * 3 + 1] : t * 3 + 1;
			int i2 = indices.Length > 0 ? indices[t * 3 + 2] : t * 3 + 2;

			if (i0 >= uv.Length || i1 >= uv.Length || i2 >= uv.Length)
			{
				continue;
			}

			Vector2 centre = (uv[i0] + uv[i1] + uv[i2]) / 3f;
			long key = ((long)Mathf.RoundToInt(centre.X * 4096f) << 20) ^ Mathf.RoundToInt(centre.Y * 4096f);

			if (seen.TryGetValue(key, out int count))
			{
				seen[key] = count + 1;
				repeated++;
			}
			else
			{
				seen[key] = 1;
			}
		}

		Line($"      uv1 triangles sharing a centre with another: {repeated} of {triangles} "
			+ $"({100f * repeated / Mathf.Max(triangles, 1):F1}%)");
	}

	private static void Stamp(byte[] cover, Vector2 a, Vector2 b, Vector2 c)
	{
		float minX = Mathf.Min(a.X, Mathf.Min(b.X, c.X));
		float maxX = Mathf.Max(a.X, Mathf.Max(b.X, c.X));
		float minY = Mathf.Min(a.Y, Mathf.Min(b.Y, c.Y));
		float maxY = Mathf.Max(a.Y, Mathf.Max(b.Y, c.Y));

		int x0 = Mathf.Clamp((int)(minX * Grid), 0, Grid - 1);
		int x1 = Mathf.Clamp((int)(maxX * Grid) + 1, 0, Grid - 1);
		int y0 = Mathf.Clamp((int)(minY * Grid), 0, Grid - 1);
		int y1 = Mathf.Clamp((int)(maxY * Grid) + 1, 0, Grid - 1);

		for (int y = y0; y <= y1; y++)
		{
			for (int x = x0; x <= x1; x++)
			{
				Vector2 point = new Vector2((x + 0.5f) / Grid, (y + 0.5f) / Grid);
				if (!Inside(point, a, b, c))
				{
					continue;
				}

				int index = y * Grid + x;
				if (cover[index] < 255)
				{
					cover[index]++;
				}
			}
		}
	}

	private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
	{
		float d1 = Sign(p, a, b);
		float d2 = Sign(p, b, c);
		float d3 = Sign(p, c, a);

		return (d1 > 0f && d2 > 0f && d3 > 0f) || (d1 < 0f && d2 < 0f && d3 < 0f);
	}

	private static float Sign(Vector2 p, Vector2 a, Vector2 b)
	{
		return (p.X - b.X) * (a.Y - b.Y) - (a.X - b.X) * (p.Y - b.Y);
	}

	private void Sweep(Node node, int depth)
	{
		if (depth > 10 || !GodotObject.IsInstanceValid(node))
		{
			return;
		}

		if (node is MeshInstance3D instance && instance.Mesh != null)
		{
			Mesh mesh = instance.Mesh;
			int verts = 0;

			for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
			{
				verts += mesh.SurfaceGetArrays(surface)[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
			}

			Line($"  {instance.Name}: surfaces {mesh.GetSurfaceCount()} verts {verts} "
				+ $"visible {instance.IsVisibleInTree()} parent '{instance.GetParent()?.Name}'");
		}

		foreach (Node child in node.GetChildren())
		{
			Sweep(child, depth + 1);
		}
	}

	private void Bones(PlayerCosmeticsComponent cosmetics)
	{
		Line(string.Empty);
		Line("== skeleton ==");

		Skeleton3D skeleton = cosmetics.Skeleton;
		if (!GodotObject.IsInstanceValid(skeleton))
		{
			Line("  no skeleton");
			return;
		}

		Line($"  cosmetics.Skeleton path {skeleton.GetPath()} bones {skeleton.GetBoneCount()}");

		System.Collections.Generic.List<Skeleton3D> all = new System.Collections.Generic.List<Skeleton3D>();
		FindSkeletons(cosmetics.Entity is Node node ? node : skeleton, all, 0);
		Line($"  skeletons under the player: {all.Count}");
		foreach (Skeleton3D found in all)
		{
			Line($"    {found.GetPath()} bones {found.GetBoneCount()} "
				+ $"{(found == skeleton ? "<- cosmetics.Skeleton" : string.Empty)}");
		}

		skeleton.ForceUpdateAllBoneTransforms();

		float maxPose = 0f;
		float maxOverride = 0f;
		int moved = 0;

		for (int bone = 0; bone < skeleton.GetBoneCount(); bone++)
		{
			Transform3D pose = skeleton.GetBoneGlobalPose(bone);
			Transform3D rest = skeleton.GetBoneGlobalRest(bone);
			Transform3D noOverride = skeleton.GetBoneGlobalPoseNoOverride(bone);

			float delta = pose.Origin.DistanceTo(rest.Origin);
			maxPose = Mathf.Max(maxPose, delta);
			maxOverride = Mathf.Max(maxOverride, pose.Origin.DistanceTo(noOverride.Origin));

			if (delta > 0.001f)
			{
				moved++;
			}
		}

		Line($"  bones whose global pose differs from global rest: {moved} of {skeleton.GetBoneCount()}");
		Line($"  max |globalPose.origin - globalRest.origin| = {maxPose:F4} m");
		Line($"  max |globalPose.origin - noOverride.origin|  = {maxOverride:F4} m");

		for (int bone = 0; bone < Mathf.Min(6, skeleton.GetBoneCount()); bone++)
		{
			Line($"    bone {bone} '{skeleton.GetBoneName(bone)}' "
				+ $"pose {skeleton.GetBoneGlobalPose(bone).Origin} rest {skeleton.GetBoneGlobalRest(bone).Origin}");
		}

		MeshInstance3D sample = System.Array.Find(cosmetics.SkinColoredMeshes,
			m => GodotObject.IsInstanceValid(m) && m.Name.ToString().Contains("hand"));

		if (GodotObject.IsInstanceValid(sample))
		{
			Line($"  sample '{sample.Name}' skin {(sample.Skin != null ? "set" : "null")}, "
				+ $"skeleton path property '{sample.Skeleton}'");
		}
	}

	private static void FindSkeletons(Node node, System.Collections.Generic.List<Skeleton3D> into, int depth)
	{
		if (depth > 8 || !GodotObject.IsInstanceValid(node))
		{
			return;
		}

		if (node is Skeleton3D skeleton)
		{
			into.Add(skeleton);
		}

		foreach (Node child in node.GetChildren())
		{
			FindSkeletons(child, into, depth + 1);
		}
	}

	private void UnwrapTest(MeshInstance3D[] meshes)
	{
		Line(string.Empty);
		Line("== runtime LightmapUnwrap ==");

		if (meshes == null)
		{
			Line("  no meshes to test");
			return;
		}

		foreach (MeshInstance3D instance in meshes)
		{
			if (!GodotObject.IsInstanceValid(instance) || instance.Mesh is not ArrayMesh source)
			{
				continue;
			}

			ArrayMesh copy = (ArrayMesh)source.Duplicate(true);
			Error result = copy.LightmapUnwrap(Transform3D.Identity, 0.07f);

			Vector2[] uv2 = result == Error.Ok && copy.GetSurfaceCount() > 0
				? Read(copy.SurfaceGetArrays(0), Mesh.ArrayType.TexUV2).AsVector2Array()
				: System.Array.Empty<Vector2>();

			Line($"  {instance.Name}: {result}, uv2 produced {uv2.Length}");
			return;
		}

		Line("  no ArrayMesh found to test");
	}

	private void Line(string text)
	{
		_out.AppendLine(text);
		GD.Print($"[PaintYourself] {text}");
	}

	private void Flush()
	{
		using FileAccess file = FileAccess.Open(LogPath, FileAccess.ModeFlags.Write);
		if (file != null)
		{
			file.StoreString(_out.ToString());
		}

		GD.Print($"[PaintYourself] probe written to {ProjectSettings.GlobalizePath(LogPath)}");
	}
}
