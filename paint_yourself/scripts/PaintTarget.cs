using Godot;

public sealed class PaintTarget
{
	public readonly MeshInstance3D Instance;
	public readonly int Surface;

	private readonly Vector3[] _rest;
	private readonly Vector3[] _restNormals;
	private readonly Vector2[] _uv;
	private readonly int[] _indices;
	private readonly PaintSkin _skin;
	private readonly PaintBake _bake;
	private readonly Skeleton3D _skeleton;

	public PaintLayer Layer;

	private Vector3[] _posed;
	private ulong _posedFrame;

	private PaintTarget(MeshInstance3D instance, int surface, Vector3[] rest, Vector3[] normals,
		Vector2[] uv, int[] indices, PaintSkin skin, PaintBake bake, Skeleton3D skeleton)
	{
		Instance = instance;
		Surface = surface;
		_rest = rest;
		_restNormals = normals;
		_uv = uv;
		_indices = indices;
		_skin = skin;
		_bake = bake;
		_skeleton = skeleton;
	}

	public static PaintTarget Create(MeshInstance3D instance, int surface, Skeleton3D skeleton)
	{
		Mesh mesh = instance.Mesh;
		if (mesh == null || surface >= mesh.GetSurfaceCount())
		{
			return null;
		}

		Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
		if (arrays == null || arrays.Count == 0)
		{
			return null;
		}

		Vector3[] rest = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
		Vector3[] normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
		Vector2[] uv = arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();

		if (uv.Length == 0)
		{
			uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
		}
		int[] indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
		int[] bones = arrays[(int)Mesh.ArrayType.Bones].AsInt32Array();
		float[] weights = arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array();

		if (rest.Length == 0 || uv.Length != rest.Length)
		{
			return null;
		}

		PaintSkin skin = new PaintSkin(rest, bones, weights, skeleton, instance.Skin);
		PaintBake bake = PaintBake.Build(rest, normals, uv, indices, PaintSettings.Resolution);

		PaintTarget target = new PaintTarget(instance, surface, rest, normals, uv, indices, skin, bake, skeleton);
		target.Attach();

		string drift = GodotObject.IsInstanceValid(skeleton)
			? $"{instance.GlobalTransform.Origin.DistanceTo(skeleton.GlobalTransform.Origin):F4}m"
			: "no skeleton (static mesh)";

		GD.Print($"[PaintYourself] {instance.Name}[{surface}] skin: {skin.Describe()}, "
			+ $"instance-vs-skeleton origin gap {drift}");

		return target;
	}

	private void Attach()
	{
		Layer = new PaintLayer(Instance, Surface);
	}

	public void Detach()
	{
		Layer.Detach();
	}

	public bool Stale => Layer.Stale;

	public bool Unbound => Layer.Unbound;

	public void Rebind()
	{
		Layer.Bind();
	}

	public bool Raycast(Vector3 origin, Vector3 direction, out PaintHit hit)
	{
		hit = default;

		if (!GodotObject.IsInstanceValid(Instance) || !Instance.IsVisibleInTree())
		{
			return false;
		}

		Vector3[] posed = Posed();

		Transform3D inverse = Instance.GlobalTransform.AffineInverse();
		Vector3 localOrigin = inverse * origin;
		Vector3 localDirection = (inverse.Basis * direction).Normalized();

		int triangles = _indices.Length > 0 ? _indices.Length / 3 : posed.Length / 3;
		float best = PaintSettings.RayLength;
		bool found = false;

		for (int t = 0; t < triangles; t++)
		{
			int i0 = _indices.Length > 0 ? _indices[t * 3] : t * 3;
			int i1 = _indices.Length > 0 ? _indices[t * 3 + 1] : t * 3 + 1;
			int i2 = _indices.Length > 0 ? _indices[t * 3 + 2] : t * 3 + 2;

			if (i0 >= posed.Length || i1 >= posed.Length || i2 >= posed.Length)
			{
				continue;
			}

			if (!Intersect(localOrigin, localDirection, posed[i0], posed[i1], posed[i2],
				out float distance, out float u, out float v))
			{
				continue;
			}

			if (distance >= best)
			{
				continue;
			}

			best = distance;
			found = true;

			float w = 1f - u - v;
			Vector3 localPoint = localOrigin + localDirection * distance;
			Vector3 faceNormal = (posed[i1] - posed[i0]).Cross(posed[i2] - posed[i0]).Normalized();
			Vector3 facing = faceNormal.Dot(localDirection) > 0f ? -faceNormal : faceNormal;

			hit = new PaintHit
			{
				Target = this,
				Distance = distance,
				RestPosition = _rest[i0] * w + _rest[i1] * u + _rest[i2] * v,
				RestNormal = (Pick(i0) * w + Pick(i1) * u + Pick(i2) * v).Normalized(),
				Uv = _uv[i0] * w + _uv[i1] * u + _uv[i2] * v,
				LocalPosition = localPoint,
				LocalNormal = faceNormal,
				WorldPosition = Instance.GlobalTransform * localPoint,
				WorldNormal = (Instance.GlobalBasis * facing).Normalized()
			};
		}

		return found;
	}

	private Vector3 Pick(int index)
	{
		return index < _restNormals.Length ? _restNormals[index] : Vector3.Up;
	}

	private bool PosedPoint(Vector3[] posed, int texel, out Vector3 point, out Vector3 normal)
	{
		point = Vector3.Zero;
		normal = Vector3.Up;

		int t = _bake.Triangle[texel];
		if (t < 0)
		{
			return false;
		}

		int i0 = _indices.Length > 0 ? _indices[t * 3] : t * 3;
		int i1 = _indices.Length > 0 ? _indices[t * 3 + 1] : t * 3 + 1;
		int i2 = _indices.Length > 0 ? _indices[t * 3 + 2] : t * 3 + 2;

		if (i0 >= posed.Length || i1 >= posed.Length || i2 >= posed.Length)
		{
			return false;
		}

		Vector3 bary = _bake.Bary[texel];
		point = posed[i0] * bary.X + posed[i1] * bary.Y + posed[i2] * bary.Z;
		normal = (posed[i1] - posed[i0]).Cross(posed[i2] - posed[i0]).Normalized();
		return true;
	}

	private Vector3[] Posed()
	{
		ulong frame = Engine.GetProcessFrames();
		if (_posed != null && _posedFrame == frame)
		{
			return _posed;
		}

		_posedFrame = frame;
		_posed = _skin.Usable ? _skin.Pose() : _rest;
		return _posed;
	}

	private static bool Intersect(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c,
		out float distance, out float u, out float v)
	{
		distance = 0f;
		u = 0f;
		v = 0f;

		Vector3 edge1 = b - a;
		Vector3 edge2 = c - a;
		Vector3 h = direction.Cross(edge2);
		float det = edge1.Dot(h);

		if (Mathf.Abs(det) < 1e-8f)
		{
			return false;
		}

		float inverse = 1f / det;
		Vector3 s = origin - a;
		u = inverse * s.Dot(h);

		if (u < 0f || u > 1f)
		{
			return false;
		}

		Vector3 q = s.Cross(edge1);
		v = inverse * direction.Dot(q);

		if (v < 0f || u + v > 1f)
		{
			return false;
		}

		distance = inverse * edge2.Dot(q);
		return distance > 0.0001f;
	}

	public int Dab(PaintHit hit, out Vector2 centroid)
	{
		centroid = Vector2.Zero;
		int painted = 0;
		Vector2 sum = Vector2.Zero;

		int size = PaintSettings.Resolution;
		float radius = PaintSettings.BrushRadius;
		float coarse = radius * PaintSettings.RestSearchScale;
		float inner = radius * PaintSettings.BrushHardness;
		Color color = PaintSettings.BrushColor;
		bool erasing = PaintSettings.Erasing;
		bool touched = false;

		Vector3[] posed = Posed();
		Vector3 target = hit.LocalPosition;
		Image pixels = Layer.Pixels;

		int minX = int.MaxValue;
		int minY = int.MaxValue;
		int maxX = -1;
		int maxY = -1;

		for (int index = 0; index < _bake.Covered.Length; index++)
		{
			if (!_bake.Covered[index])
			{
				continue;
			}

			if (_bake.Position[index].DistanceTo(hit.RestPosition) > coarse)
			{
				continue;
			}

			if (!PosedPoint(posed, index, out Vector3 point, out Vector3 normal))
			{
				continue;
			}

			float distance = point.DistanceTo(target);
			if (distance > radius)
			{
				continue;
			}

			if (normal.Dot(hit.LocalNormal) < PaintSettings.NormalCutoff)
			{
				continue;
			}

			float falloff = radius <= inner
				? 1f
				: 1f - Mathf.SmoothStep(inner, radius, distance);

			float strength = falloff * PaintSettings.BrushFlow;
			if (strength <= 0.001f)
			{
				continue;
			}

			int x = index % size;
			int y = index / size;
			Color current = pixels.GetPixel(x, y);

			Color blended = erasing
				? new Color(current.R, current.G, current.B, Mathf.Max(current.A - strength, 0f))
				: new Color(
					Mathf.Lerp(current.R, color.R, strength),
					Mathf.Lerp(current.G, color.G, strength),
					Mathf.Lerp(current.B, color.B, strength),
					Mathf.Min(current.A + strength, 1f));

			pixels.SetPixel(x, y, blended);
			touched = true;
			painted++;
			sum += new Vector2((x + 0.5f) / size, (y + 0.5f) / size);

			minX = Mathf.Min(minX, x);
			minY = Mathf.Min(minY, y);
			maxX = Mathf.Max(maxX, x);
			maxY = Mathf.Max(maxY, y);
		}

		if (touched)
		{
			Layer.Commit();
			Layer.MarkDirty(minX, minY, maxX, maxY);
			centroid = _bake.Unmap(sum / painted);
		}

		return painted;
	}

	public void Clear()
	{
		Layer.Clear();
	}
}

public struct PaintHit
{
	public PaintTarget Target;
	public float Distance;
	public Vector3 RestPosition;
	public Vector3 RestNormal;
	public Vector2 Uv;
	public Vector3 LocalPosition;
	public Vector3 LocalNormal;
	public Vector3 WorldPosition;
	public Vector3 WorldNormal;
}
