using Godot;

public static class PaintProfile
{
	private const double Threshold = 4.0;

	public static ulong Begin()
	{
		return Time.GetTicksUsec();
	}

	public static void End(string label, ulong start)
	{
		double ms = (Time.GetTicksUsec() - start) / 1000.0;

		if (ms >= Threshold)
		{
			GD.Print($"[PaintYourself] {label} took {ms:F1} ms");
		}
	}
}
