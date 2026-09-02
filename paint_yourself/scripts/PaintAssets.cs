using System.IO;
using System.Reflection;
using Godot;

public static class PaintAssets
{
	private static string _root;

	private static string Root
	{
		get
		{
			if (_root == null)
			{
				string location = Assembly.GetExecutingAssembly().Location;
				string directory = string.IsNullOrEmpty(location) ? "." : Path.GetDirectoryName(location);
				_root = Path.Combine(directory, "assets");
			}
			return _root;
		}
	}

	public static Texture2D LoadTexture(string fileName)
	{
		string path = Path.Combine(Root, fileName);

		if (!File.Exists(path))
		{
			GD.PrintErr($"[PaintYourself] missing asset {path}");
			return null;
		}

		Image image = Image.LoadFromFile(path);

		if (image == null)
		{
			GD.PrintErr($"[PaintYourself] could not decode {path}");
			return null;
		}

		if (image.GetFormat() != Image.Format.Rgba8)
		{
			image.Convert(Image.Format.Rgba8);
		}

		Error mips = image.GenerateMipmaps();

		GD.Print($"[PaintYourself] {fileName} is {image.GetWidth()}x{image.GetHeight()}px, "
			+ $"mipmaps {(mips == Error.Ok ? "on" : mips.ToString())}");

		return ImageTexture.CreateFromImage(image);
	}

	public static AudioStream LoadSound(string fileName)
	{
		string path = Path.Combine(Root, fileName);

		if (!File.Exists(path))
		{
			GD.PrintErr($"[PaintYourself] missing asset {path}");
			return null;
		}

		AudioStreamOggVorbis stream = AudioStreamOggVorbis.LoadFromFile(path);

		if (stream == null)
		{
			GD.PrintErr($"[PaintYourself] could not decode {path}");
			return null;
		}

		stream.Loop = true;
		GD.Print($"[PaintYourself] loaded {fileName}");
		return stream;
	}
}
