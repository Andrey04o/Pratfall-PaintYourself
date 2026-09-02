using System.Collections.Generic;
using Godot;

public static class PaintUnwrap
{
	private const int Probe = 512;
	private const int MaxLayers = 9;
	private const float Gutter = 0.06f;

	private sealed class Entry
	{
		public Mesh Source;
		public ArrayMesh Built;
		public int Layers;
	}

	private const int CacheLimit = 128;

	private static readonly Dictionary<ulong, Entry> Cache = new Dictionary<ulong, Entry>();

	public static int Apply(MeshInstance3D instance)
	{
		Mesh source = instance.Mesh;
		if (source == null || source.GetSurfaceCount() == 0)
		{
			return 0;
		}

		if (Unwrapped(source))
		{
			return 0;
		}

		if (Cache.TryGetValue(source.GetInstanceId(), out Entry cached))
		{
			instance.Mesh = cached.Built;
			return cached.Layers;
		}

		ArrayMesh built = new ArrayMesh();
		int layers = 1;

		for (int surface = 0; surface < source.GetSurfaceCount(); surface++)
		{
			Godot.Collections.Array arrays = source.SurfaceGetArrays(surface);

			if (arrays == null || arrays.Count == 0)
			{
				return 0;
			}

			Vector3[] vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
			Vector2[] uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
			int[] indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();

			if (vertices.Length == 0 || uv.Length != vertices.Length)
			{
				return 0;
			}

			Fit(uv, out Vector2 origin, out Vector2 scale);
			int[] layerOf = Assign(uv, indices, origin, scale, out int used);
			layers = Mathf.Max(layers, used);

			int[] vertexLayer = null;

			if (used > 1)
			{
				arrays = Unweld(arrays, vertices.Length, indices, layerOf, out vertexLayer);
				uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
			}

			arrays[(int)Mesh.ArrayType.TexUV2] = Pack(uv, origin, scale, vertexLayer, used);
			built.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

			if (source is ArrayMesh original)
			{
				built.SurfaceSetName(surface, original.SurfaceGetName(surface));
			}

			Material material = source.SurfaceGetMaterial(surface);
			if (material != null)
			{
				built.SurfaceSetMaterial(surface, material);
			}
		}

		instance.Mesh = built;

		if (Cache.Count >= CacheLimit)
		{
			Cache.Clear();
		}

		Cache[source.GetInstanceId()] = new Entry { Source = source, Built = built, Layers = layers };
		return layers;
	}

	private static bool Unwrapped(Mesh source)
	{
		Godot.Collections.Array arrays = source.SurfaceGetArrays(0);

		return arrays != null
			&& arrays.Count > (int)Mesh.ArrayType.TexUV2
			&& arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array().Length > 0;
	}

	private static void Fit(Vector2[] uv, out Vector2 origin, out Vector2 scale)
	{
		Vector2 min = uv[0];
		Vector2 max = uv[0];

		foreach (Vector2 point in uv)
		{
			min = new Vector2(Mathf.Min(min.X, point.X), Mathf.Min(min.Y, point.Y));
			max = new Vector2(Mathf.Max(max.X, point.X), Mathf.Max(max.Y, point.Y));
		}

		Vector2 extent = max - min;
		Vector2 pad = new Vector2(Mathf.Max(extent.X, 0.001f), Mathf.Max(extent.Y, 0.001f)) * 0.04f;

		origin = min - pad;
		extent += pad * 2f;

		scale = new Vector2(
			1f / Mathf.Max(extent.X, 0.0001f),
			1f / Mathf.Max(extent.Y, 0.0001f));
	}

	private static int[] Assign(Vector2[] uv, int[] indices, Vector2 origin, Vector2 scale, out int used)
	{
		int triangles = indices.Length > 0 ? indices.Length / 3 : uv.Length / 3;
		int[] layerOf = new int[triangles];
		List<bool[]> occupancy = new List<bool[]> { new bool[Probe * Probe] };
		List<int> cells = new List<int>();

		used = 1;

		for (int t = 0; t < triangles; t++)
		{
			int i0 = indices.Length > 0 ? indices[t * 3] : t * 3;
			int i1 = indices.Length > 0 ? indices[t * 3 + 1] : t * 3 + 1;
			int i2 = indices.Length > 0 ? indices[t * 3 + 2] : t * 3 + 2;

			if (i0 >= uv.Length || i1 >= uv.Length || i2 >= uv.Length)
			{
				continue;
			}

			Footprint(cells,
				(uv[i0] - origin) * scale,
				(uv[i1] - origin) * scale,
				(uv[i2] - origin) * scale);

			int layer = 0;

			while (layer < MaxLayers)
			{
				if (layer >= occupancy.Count)
				{
					occupancy.Add(new bool[Probe * Probe]);
				}

				if (Free(occupancy[layer], cells))
				{
					break;
				}

				layer++;
			}

			layer = Mathf.Min(layer, MaxLayers - 1);

			if (layer >= occupancy.Count)
			{
				occupancy.Add(new bool[Probe * Probe]);
			}

			foreach (int cell in cells)
			{
				occupancy[layer][cell] = true;
			}

			layerOf[t] = layer;
			used = Mathf.Max(used, layer + 1);
		}

		return layerOf;
	}

	private static bool Free(bool[] occupancy, List<int> cells)
	{
		foreach (int cell in cells)
		{
			if (occupancy[cell])
			{
				return false;
			}
		}

		return true;
	}

	private static void Footprint(List<int> cells, Vector2 a, Vector2 b, Vector2 c)
	{
		cells.Clear();

		int x0 = Mathf.Clamp((int)(Mathf.Min(a.X, Mathf.Min(b.X, c.X)) * Probe), 0, Probe - 1);
		int x1 = Mathf.Clamp((int)(Mathf.Max(a.X, Mathf.Max(b.X, c.X)) * Probe) + 1, 0, Probe - 1);
		int y0 = Mathf.Clamp((int)(Mathf.Min(a.Y, Mathf.Min(b.Y, c.Y)) * Probe), 0, Probe - 1);
		int y1 = Mathf.Clamp((int)(Mathf.Max(a.Y, Mathf.Max(b.Y, c.Y)) * Probe) + 1, 0, Probe - 1);

		for (int y = y0; y <= y1; y++)
		{
			for (int x = x0; x <= x1; x++)
			{
				Vector2 point = new Vector2((x + 0.5f) / Probe, (y + 0.5f) / Probe);

				if (Covers(point, a, b, c))
				{
					cells.Add(y * Probe + x);
				}
			}
		}

		if (cells.Count == 0)
		{
			Vector2 centre = (a + b + c) / 3f;
			int cx = Mathf.Clamp((int)(centre.X * Probe), 0, Probe - 1);
			int cy = Mathf.Clamp((int)(centre.Y * Probe), 0, Probe - 1);
			cells.Add(cy * Probe + cx);
		}
	}

	private static bool Covers(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
	{
		float d1 = Cross(p, a, b);
		float d2 = Cross(p, b, c);
		float d3 = Cross(p, c, a);

		return (d1 > 0f && d2 > 0f && d3 > 0f) || (d1 < 0f && d2 < 0f && d3 < 0f);
	}

	private static float Cross(Vector2 p, Vector2 a, Vector2 b)
	{
		return (p.X - b.X) * (a.Y - b.Y) - (a.X - b.X) * (p.Y - b.Y);
	}

	private static Godot.Collections.Array Unweld(Godot.Collections.Array arrays, int vertexCount,
		int[] indices, int[] layerOf, out int[] vertexLayer)
	{
		int triangles = indices.Length > 0 ? indices.Length / 3 : vertexCount / 3;

		List<int> source = new List<int>();
		List<int> layers = new List<int>();
		List<int> rebuilt = new List<int>();
		Dictionary<long, int> lookup = new Dictionary<long, int>();

		for (int t = 0; t < triangles; t++)
		{
			int i0 = indices.Length > 0 ? indices[t * 3] : t * 3;
			int i1 = indices.Length > 0 ? indices[t * 3 + 1] : t * 3 + 1;
			int i2 = indices.Length > 0 ? indices[t * 3 + 2] : t * 3 + 2;

			if (i0 >= vertexCount || i1 >= vertexCount || i2 >= vertexCount)
			{
				continue;
			}

			int layer = layerOf[t];
			rebuilt.Add(Claim(lookup, source, layers, i0, layer));
			rebuilt.Add(Claim(lookup, source, layers, i1, layer));
			rebuilt.Add(Claim(lookup, source, layers, i2, layer));
		}

		vertexLayer = layers.ToArray();

		Godot.Collections.Array output = new Godot.Collections.Array();
		output.Resize((int)Mesh.ArrayType.Max);

		Copy(arrays, output, Mesh.ArrayType.Vertex, source);
		Copy(arrays, output, Mesh.ArrayType.Normal, source);
		Copy(arrays, output, Mesh.ArrayType.TexUV, source);
		Copy(arrays, output, Mesh.ArrayType.TexUV2, source);
		Copy(arrays, output, Mesh.ArrayType.Color, source);
		CopyStrided(arrays, output, Mesh.ArrayType.Tangent, source, vertexCount);
		CopyStrided(arrays, output, Mesh.ArrayType.Bones, source, vertexCount);
		CopyStrided(arrays, output, Mesh.ArrayType.Weights, source, vertexCount);

		output[(int)Mesh.ArrayType.Index] = rebuilt.ToArray();
		return output;
	}

	private static int Claim(Dictionary<long, int> lookup, List<int> source, List<int> layers, int index, int layer)
	{
		long key = ((long)index << 5) | (uint)layer;

		if (lookup.TryGetValue(key, out int existing))
		{
			return existing;
		}

		int created = source.Count;
		lookup[key] = created;
		source.Add(index);
		layers.Add(layer);
		return created;
	}

	private static void Copy(Godot.Collections.Array from, Godot.Collections.Array to,
		Mesh.ArrayType type, List<int> source)
	{
		Variant value = from[(int)type];

		if (value.VariantType == Variant.Type.PackedVector3Array)
		{
			Vector3[] input = value.AsVector3Array();
			Vector3[] output = new Vector3[source.Count];
			for (int i = 0; i < source.Count; i++)
			{
				output[i] = input[source[i]];
			}
			to[(int)type] = output;
		}
		else if (value.VariantType == Variant.Type.PackedVector2Array)
		{
			Vector2[] input = value.AsVector2Array();
			Vector2[] output = new Vector2[source.Count];
			for (int i = 0; i < source.Count; i++)
			{
				output[i] = input[source[i]];
			}
			to[(int)type] = output;
		}
		else if (value.VariantType == Variant.Type.PackedColorArray)
		{
			Color[] input = value.AsColorArray();
			Color[] output = new Color[source.Count];
			for (int i = 0; i < source.Count; i++)
			{
				output[i] = input[source[i]];
			}
			to[(int)type] = output;
		}
	}

	private static void CopyStrided(Godot.Collections.Array from, Godot.Collections.Array to,
		Mesh.ArrayType type, List<int> source, int vertexCount)
	{
		Variant value = from[(int)type];

		if (value.VariantType == Variant.Type.PackedInt32Array)
		{
			int[] input = value.AsInt32Array();
			int stride = vertexCount > 0 ? input.Length / vertexCount : 0;
			if (stride == 0)
			{
				return;
			}

			int[] output = new int[source.Count * stride];
			for (int i = 0; i < source.Count; i++)
			{
				for (int s = 0; s < stride; s++)
				{
					output[i * stride + s] = input[source[i] * stride + s];
				}
			}
			to[(int)type] = output;
		}
		else if (value.VariantType == Variant.Type.PackedFloat32Array)
		{
			float[] input = value.AsFloat32Array();
			int stride = vertexCount > 0 ? input.Length / vertexCount : 0;
			if (stride == 0)
			{
				return;
			}

			float[] output = new float[source.Count * stride];
			for (int i = 0; i < source.Count; i++)
			{
				for (int s = 0; s < stride; s++)
				{
					output[i * stride + s] = input[source[i] * stride + s];
				}
			}
			to[(int)type] = output;
		}
	}

	private static Vector2[] Pack(Vector2[] uv, Vector2 origin, Vector2 scale, int[] layerOf, int layers)
	{
		Vector2[] uv2 = new Vector2[uv.Length];

		int columns = layers <= 1 ? 1 : Mathf.CeilToInt(Mathf.Sqrt(layers));
		int rows = Mathf.CeilToInt(layers / (float)columns);

		Vector2 cell = new Vector2(
			(1f - Gutter * (columns - 1)) / columns,
			(1f - Gutter * (rows - 1)) / rows);

		for (int i = 0; i < uv.Length; i++)
		{
			Vector2 slot = (uv[i] - origin) * scale;
			int layer = layerOf != null && i < layerOf.Length ? layerOf[i] : 0;

			int column = layer % columns;
			int row = layer / columns;

			uv2[i] = new Vector2(
				slot.X * cell.X + column * (cell.X + Gutter),
				slot.Y * cell.Y + row * (cell.Y + Gutter));
		}

		return uv2;
	}
}
