using System.Collections.Generic;
using Godot;

public sealed class PaintSlot
{
	public string Id;
	public List<string> Preset;
}

public static class PaintStore
{
	public const string Current = "current";

	private const string Root = "user://paint_yourself";
	private const string Index = "user://paint_yourself/paint.json";

	public static readonly List<PaintSlot> Slots = new List<PaintSlot>();

	private static bool _loaded;

	public static void Load()
	{
		if (_loaded)
		{
			return;
		}

		_loaded = true;
		Slots.Clear();

		if (!FileAccess.FileExists(Index))
		{
			return;
		}

		Variant parsed = Json.ParseString(FileAccess.GetFileAsString(Index));

		if (parsed.VariantType != Variant.Type.Dictionary)
		{
			GD.PrintErr("[PaintYourself] preset index is unreadable, starting empty");
			return;
		}

		Godot.Collections.Dictionary root = parsed.AsGodotDictionary();

		if (!root.TryGetValue("slots", out Variant list) || list.VariantType != Variant.Type.Array)
		{
			return;
		}

		foreach (Variant entry in list.AsGodotArray())
		{
			if (entry.VariantType != Variant.Type.Dictionary)
			{
				continue;
			}

			Godot.Collections.Dictionary record = entry.AsGodotDictionary();

			if (!record.TryGetValue("id", out Variant id) || !record.TryGetValue("preset", out Variant preset))
			{
				continue;
			}

			List<string> values = new List<string>();

			foreach (Variant value in preset.AsGodotArray())
			{
				values.Add(value.AsString());
			}

			Slots.Add(new PaintSlot { Id = id.AsString(), Preset = values });
		}

		GD.Print($"[PaintYourself] loaded {Slots.Count} saved paint slot(s)");
	}

	public static void Write()
	{
		DirAccess.MakeDirRecursiveAbsolute(Root);

		Godot.Collections.Array list = new Godot.Collections.Array();

		foreach (PaintSlot slot in Slots)
		{
			Godot.Collections.Array preset = new Godot.Collections.Array();

			foreach (string value in slot.Preset)
			{
				preset.Add(value);
			}

			list.Add(new Godot.Collections.Dictionary
			{
				{ "id", slot.Id },
				{ "preset", preset }
			});
		}

		Godot.Collections.Dictionary root = new Godot.Collections.Dictionary { { "slots", list } };

		using FileAccess file = FileAccess.Open(Index, FileAccess.ModeFlags.Write);

		if (file == null)
		{
			GD.PrintErr($"[PaintYourself] cannot write {Index}: {FileAccess.GetOpenError()}");
			return;
		}

		file.StoreString(Json.Stringify(root, "\t"));
	}

	public static PaintSlot Add(List<string> preset)
	{
		PaintSlot slot = new PaintSlot
		{
			Id = System.Guid.NewGuid().ToString("N").Substring(0, 12),
			Preset = new List<string>(preset)
		};

		Slots.Add(slot);
		return slot;
	}

	public static void Remove(int index)
	{
		if (index < 0 || index >= Slots.Count)
		{
			return;
		}

		Erase(Slots[index].Id);
		Slots.RemoveAt(index);
		Write();
	}

	public static bool Aligned(List<List<string>> presets)
	{
		if (presets.Count != Slots.Count)
		{
			return false;
		}

		for (int i = 0; i < presets.Count; i++)
		{
			if (!Same(Slots[i].Preset, presets[i]))
			{
				return false;
			}
		}

		return true;
	}

	public static bool Appended(List<List<string>> presets)
	{
		if (presets.Count != Slots.Count + 1)
		{
			return false;
		}

		for (int i = 0; i < Slots.Count; i++)
		{
			if (!Same(Slots[i].Preset, presets[i]))
			{
				return false;
			}
		}

		return true;
	}

	public static void Repair(List<List<string>> presets)
	{
		List<PaintSlot> spare = new List<PaintSlot>(Slots);
		List<PaintSlot> rebuilt = new List<PaintSlot>();

		for (int i = 0; i < presets.Count; i++)
		{
			int best = -1;
			int distance = int.MaxValue;

			for (int k = 0; k < spare.Count; k++)
			{
				if (!Same(spare[k].Preset, presets[i]))
				{
					continue;
				}

				int gap = Mathf.Abs(Slots.IndexOf(spare[k]) - i);

				if (gap < distance)
				{
					distance = gap;
					best = k;
				}
			}

			if (best >= 0)
			{
				rebuilt.Add(spare[best]);
				spare.RemoveAt(best);
				continue;
			}

			rebuilt.Add(new PaintSlot
			{
				Id = System.Guid.NewGuid().ToString("N").Substring(0, 12),
				Preset = new List<string>(presets[i])
			});
		}

		foreach (PaintSlot dropped in spare)
		{
			Erase(dropped.Id);
		}

		Slots.Clear();
		Slots.AddRange(rebuilt);

		GD.Print($"[PaintYourself] realigned paint slots to {presets.Count} preset(s), "
			+ $"{spare.Count} orphan(s) removed");
	}

	public static void Begin(string id)
	{
		Erase(id);
		DirAccess.MakeDirRecursiveAbsolute(Root + "/" + id);
	}

	public static bool Keep(string id, PaintTarget target)
	{
		if (target.Stale || target.Layer.Blank)
		{
			return false;
		}

		byte[] data = target.Layer.Encode(Whole());

		if (data == null || data.Length == 0)
		{
			return false;
		}

		using FileAccess file = FileAccess.Open(Root + "/" + id + "/" + Key(target) + ".png",
			FileAccess.ModeFlags.Write);

		if (file == null)
		{
			return false;
		}

		file.StoreBuffer(data);
		return true;
	}

	public static int Live(List<PaintTarget> targets)
	{
		int count = 0;

		foreach (PaintTarget target in targets)
		{
			if (!target.Stale)
			{
				count++;
			}
		}

		return count;
	}

	public static int Store(string id, List<PaintTarget> targets)
	{
		if (Live(targets) == 0)
		{
			return 0;
		}

		Begin(id);
		int written = 0;

		foreach (PaintTarget target in targets)
		{
			if (Keep(id, target))
			{
				written++;
			}
		}

		return written;
	}

	public static Dictionary<string, byte[]> Fetch(string id)
	{
		Dictionary<string, byte[]> found = new Dictionary<string, byte[]>();
		string folder = Root + "/" + id;

		if (!DirAccess.DirExistsAbsolute(folder))
		{
			return found;
		}

		foreach (string name in DirAccess.GetFilesAt(folder))
		{
			int dot = name.LastIndexOf('.');

			if (dot <= 0)
			{
				continue;
			}

			byte[] data = FileAccess.GetFileAsBytes(folder + "/" + name);

			if (data != null && data.Length > 0)
			{
				found[name.Substring(0, dot)] = data;
			}
		}

		return found;
	}

	public static string Key(PaintTarget target)
	{
		return target.Instance.Name + "#" + target.Surface;
	}

	public static Rect2I Whole()
	{
		return new Rect2I(0, 0, PaintSettings.Resolution, PaintSettings.Resolution);
	}

	private static void Erase(string id)
	{
		string folder = Root + "/" + id;

		if (!DirAccess.DirExistsAbsolute(folder))
		{
			return;
		}

		foreach (string name in DirAccess.GetFilesAt(folder))
		{
			DirAccess.RemoveAbsolute(folder + "/" + name);
		}

		DirAccess.RemoveAbsolute(folder);
	}

	private static bool Same(List<string> left, List<string> right)
	{
		if (left == null || right == null || left.Count != right.Count)
		{
			return false;
		}

		for (int i = 0; i < left.Count; i++)
		{
			if (left[i] != right[i])
			{
				return false;
			}
		}

		return true;
	}
}
