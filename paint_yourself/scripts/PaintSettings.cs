using Godot;

public static class PaintSettings
{
	public const int Resolution = 256;
	public const int DilatePasses = 8;

	public static float BrushRadius = 0.035f;
	public static float BrushHardness = 0.45f;
	public static float BrushFlow = 0.6f;
	public static Color BrushColor = new Color(0.85f, 0.1f, 0.15f);
	public static bool Erasing = false;

	public static float RestSearchScale = 3f;
	public static float NormalCutoff = 0.1f;
	public static float NeighbourCutoff = -0.35f;
	public static float RayLength = 12f;
}
