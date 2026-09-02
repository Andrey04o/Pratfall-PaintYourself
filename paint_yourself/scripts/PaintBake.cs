using Godot;

public sealed class PaintBake
{
	public int Resolution;
	public Vector3[] Position;
	public Vector3[] Normal;
	public bool[] Covered;
	public int[] Triangle;
	public Vector3[] Bary;
	public Vector2 UvOffset;
	public Vector2 UvScale = Vector2.One;

	private int _current;

	public Vector2 Remap(Vector2 uv)
	{
		return (uv - UvOffset) * UvScale;
	}

	public Vector2 Unmap(Vector2 uv)
	{
		return new Vector2(uv.X / UvScale.X, uv.Y / UvScale.Y) + UvOffset;
	}

	public static PaintBake Build(Vector3[] vertices, Vector3[] normals, Vector2[] uv, int[] indices, int resolution)
	{
		PaintBake bake = new PaintBake
		{
			Resolution = resolution,
			Position = new Vector3[resolution * resolution],
			Normal = new Vector3[resolution * resolution],
			Covered = new bool[resolution * resolution],
			Triangle = new int[resolution * resolution],
			Bary = new Vector3[resolution * resolution]
		};

		for (int i = 0; i < bake.Triangle.Length; i++)
		{
			bake.Triangle[i] = -1;
		}


		int triangles = indices.Length > 0 ? indices.Length / 3 : vertices.Length / 3;

		for (int t = 0; t < triangles; t++)
		{
			int i0 = indices.Length > 0 ? indices[t * 3] : t * 3;
			int i1 = indices.Length > 0 ? indices[t * 3 + 1] : t * 3 + 1;
			int i2 = indices.Length > 0 ? indices[t * 3 + 2] : t * 3 + 2;

			if (i0 >= uv.Length || i1 >= uv.Length || i2 >= uv.Length)
			{
				continue;
			}

			bake._current = t;
			bake.Rasterize(
				uv[i0], uv[i1], uv[i2],
				vertices[i0], vertices[i1], vertices[i2],
				Pick(normals, i0), Pick(normals, i1), Pick(normals, i2));
		}

		for (int pass = 0; pass < PaintSettings.DilatePasses; pass++)
		{
			bake.Dilate();
		}

		return bake;
	}

	private void Fit(Vector2[] uv)
	{
		if (uv.Length == 0)
		{
			return;
		}

		Vector2 min = uv[0];
		Vector2 max = uv[0];

		foreach (Vector2 point in uv)
		{
			min = new Vector2(Mathf.Min(min.X, point.X), Mathf.Min(min.Y, point.Y));
			max = new Vector2(Mathf.Max(max.X, point.X), Mathf.Max(max.Y, point.Y));
		}

		Vector2 extent = max - min;
		Vector2 pad = new Vector2(Mathf.Max(extent.X, 0.001f), Mathf.Max(extent.Y, 0.001f)) * 0.02f;

		min -= pad;
		max += pad;
		extent = max - min;

		UvOffset = min;
		UvScale = new Vector2(
			1f / Mathf.Max(extent.X, 0.0001f),
			1f / Mathf.Max(extent.Y, 0.0001f));
	}

	private static Vector3 Pick(Vector3[] source, int index)
	{
		return index < source.Length ? source[index] : Vector3.Up;
	}

	private void Rasterize(
		Vector2 a, Vector2 b, Vector2 c,
		Vector3 pa, Vector3 pb, Vector3 pc,
		Vector3 na, Vector3 nb, Vector3 nc)
	{
		float minX = Mathf.Min(a.X, Mathf.Min(b.X, c.X));
		float maxX = Mathf.Max(a.X, Mathf.Max(b.X, c.X));
		float minY = Mathf.Min(a.Y, Mathf.Min(b.Y, c.Y));
		float maxY = Mathf.Max(a.Y, Mathf.Max(b.Y, c.Y));

		int x0 = Mathf.Clamp((int)(minX * Resolution) - 1, 0, Resolution - 1);
		int x1 = Mathf.Clamp((int)(maxX * Resolution) + 1, 0, Resolution - 1);
		int y0 = Mathf.Clamp((int)(minY * Resolution) - 1, 0, Resolution - 1);
		int y1 = Mathf.Clamp((int)(maxY * Resolution) + 1, 0, Resolution - 1);

		float area = Edge(a, b, c);
		if (Mathf.IsZeroApprox(area))
		{
			return;
		}

		for (int y = y0; y <= y1; y++)
		{
			for (int x = x0; x <= x1; x++)
			{
				Vector2 point = new Vector2((x + 0.5f) / Resolution, (y + 0.5f) / Resolution);

				float w0 = Edge(b, c, point) / area;
				float w1 = Edge(c, a, point) / area;
				float w2 = Edge(a, b, point) / area;

				if (w0 < -0.02f || w1 < -0.02f || w2 < -0.02f)
				{
					continue;
				}

				int index = y * Resolution + x;
				Position[index] = pa * w0 + pb * w1 + pc * w2;
				Normal[index] = (na * w0 + nb * w1 + nc * w2).Normalized();
				Triangle[index] = _current;
				Bary[index] = new Vector3(w0, w1, w2);
				Covered[index] = true;
			}
		}
	}

	private static float Edge(Vector2 a, Vector2 b, Vector2 p)
	{
		return (p.X - a.X) * (b.Y - a.Y) - (p.Y - a.Y) * (b.X - a.X);
	}

	private void Dilate()
	{
		bool[] before = (bool[])Covered.Clone();

		for (int y = 0; y < Resolution; y++)
		{
			for (int x = 0; x < Resolution; x++)
			{
				int index = y * Resolution + x;
				if (before[index])
				{
					continue;
				}

				Vector3 position = Vector3.Zero;
				Vector3 normal = Vector3.Zero;
				int triangle = -1;
				Vector3 bary = Vector3.Zero;
				int found = 0;

				for (int dy = -1; dy <= 1; dy++)
				{
					for (int dx = -1; dx <= 1; dx++)
					{
						int nx = x + dx;
						int ny = y + dy;

						if (nx < 0 || ny < 0 || nx >= Resolution || ny >= Resolution)
						{
							continue;
						}

						int neighbour = ny * Resolution + nx;
						if (!before[neighbour])
						{
							continue;
						}

						position += Position[neighbour];
						normal += Normal[neighbour];

						if (triangle < 0)
						{
							triangle = Triangle[neighbour];
							bary = Bary[neighbour];
						}

						found++;
					}
				}

				if (found == 0)
				{
					continue;
				}

				Position[index] = position / found;
				Normal[index] = (normal / found).Normalized();
				Triangle[index] = triangle;
				Bary[index] = bary;
				Covered[index] = true;
			}
		}
	}
}
