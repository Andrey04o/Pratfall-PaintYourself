using System.Collections.Generic;
using Godot;

public partial class PaintPresets : Node
{
	private const double RestoreWindow = 3.0;

	private readonly List<ulong> _hooked = new List<ulong>();

	private PaintSession _session;
	private Dictionary<string, byte[]> _pending;
	private double _restoring;
	private List<PaintTarget> _saving;
	private int _saved;
	private int _clean = -1;
	private int _generation = -1;
	private bool _open;

	public void Setup(PaintSession session)
	{
		_session = session;
	}

	public override void _Ready()
	{
		ProcessPriority = 640;
		PaintStore.Load();
	}

	public override void _Process(double delta)
	{
		if (_session == null)
		{
			return;
		}

		Collected();
		Restoring(delta);
		Saving();
		Track();
	}

	private void Collected()
	{
		if (_session.Generation == _generation)
		{
			return;
		}

		_generation = _session.Generation;
		_clean = -1;

		if (_session.Targets.Count == 0)
		{
			return;
		}

		Restore(PaintStore.Current, "the last look");
	}

	private void Restoring(double delta)
	{
		if (_pending == null)
		{
			return;
		}

		_restoring -= delta;

		foreach (PaintTarget target in _session.Targets)
		{
			if (target.Stale || !target.Layer.Blank)
			{
				continue;
			}

			if (!_pending.TryGetValue(PaintStore.Key(target), out byte[] data))
			{
				continue;
			}

			if (target.Layer.Apply(PaintStore.Whole(), data))
			{
				target.Layer.MarkAll();
			}
		}

		if (_restoring > 0.0)
		{
			return;
		}

		_pending = null;
	}

	private void Commit()
	{
		if (_pending != null || Revision() == _clean || PaintStore.Live(_session.Targets) == 0)
		{
			return;
		}

		_clean = Revision();
		PaintStore.Begin(PaintStore.Current);
		_saving = new List<PaintTarget>(_session.Targets);
		_saved = 0;

		GD.Print($"[PaintYourself] character editor closed, saving {_saving.Count} paint layer(s)");
	}

	public void Flush()
	{
		if (_session == null)
		{
			return;
		}

		if (_saving != null)
		{
			while (_saved < _saving.Count)
			{
				PaintStore.Keep(PaintStore.Current, _saving[_saved]);
				_saved++;
			}

			_saving = null;
			return;
		}

		if (_pending != null || Revision() == _clean)
		{
			return;
		}

		if (PaintStore.Store(PaintStore.Current, _session.Targets) > 0)
		{
			_clean = Revision();
		}
	}

	private void Saving()
	{
		if (_saving == null)
		{
			return;
		}

		if (_saved >= _saving.Count)
		{
			_saving = null;
			return;
		}

		PaintStore.Keep(PaintStore.Current, _saving[_saved]);
		_saved++;
	}

	private int Revision()
	{
		int sum = 0;

		foreach (PaintTarget target in _session.Targets)
		{
			if (!target.Stale)
			{
				sum += target.Layer.Revision;
			}
		}

		return sum;
	}

	private void Track()
	{
		CharacterEditorUIController editor = CharacterEditorUIController.Instance;
		bool open = GodotObject.IsInstanceValid(editor) && editor.IsVisible();

		if (_open && !open)
		{
			Commit();
		}

		_open = open;

		if (!open
			|| !GodotObject.IsInstanceValid(editor.PresetParent)
			|| SavegameManager.CurrentSavegame == null)
		{
			return;
		}

		List<List<string>> presets = SavegameManager.CurrentSavegame.SavedCharacterEditorPresets;

		if (presets == null)
		{
			return;
		}

		Sync(presets);
		Hook(editor.PresetParent, presets.Count);
	}

	private void Sync(List<List<string>> presets)
	{
		if (PaintStore.Aligned(presets))
		{
			return;
		}

		if (PaintStore.Appended(presets))
		{
			PaintSlot slot = PaintStore.Add(presets[presets.Count - 1]);
			int saved = PaintStore.Store(slot.Id, _session.Targets);
			PaintStore.Write();

			GD.Print($"[PaintYourself] preset {presets.Count} stored with {saved} painted mesh(es)");
			return;
		}

		PaintStore.Repair(presets);
		PaintStore.Write();
	}

	private void Hook(Control parent, int count)
	{
		List<CharacterEditorPresetControl> live = new List<CharacterEditorPresetControl>();

		foreach (Node child in parent.GetChildren())
		{
			if (child is CharacterEditorPresetControl control && !control.IsQueuedForDeletion())
			{
				live.Add(control);
			}
		}

		if (live.Count != count || Hooked(live))
		{
			return;
		}

		_hooked.Clear();

		for (int i = 0; i < live.Count; i++)
		{
			int index = i;
			CharacterEditorPresetControl control = live[i];
			_hooked.Add(control.GetInstanceId());

			if (GodotObject.IsInstanceValid(control.Button))
			{
				control.Button.Pressed += () => Load(index);
			}

			if (GodotObject.IsInstanceValid(control.DeleteButton))
			{
				control.DeleteButton.Pressed += () => Drop(index);
			}
		}
	}

	private bool Hooked(List<CharacterEditorPresetControl> live)
	{
		if (live.Count != _hooked.Count)
		{
			return false;
		}

		for (int i = 0; i < live.Count; i++)
		{
			if (live[i].GetInstanceId() != _hooked[i])
			{
				return false;
			}
		}

		return true;
	}

	private void Load(int index)
	{
		if (index < 0 || index >= PaintStore.Slots.Count)
		{
			return;
		}

		Restore(PaintStore.Slots[index].Id, $"preset {index + 1}");
	}

	private void Drop(int index)
	{
		PaintStore.Remove(index);
		_hooked.Clear();
	}

	private void Restore(string id, string label)
	{
		Dictionary<string, byte[]> stored = PaintStore.Fetch(id);

		foreach (PaintTarget target in _session.Targets)
		{
			target.Clear();
		}

		if (GodotObject.IsInstanceValid(NetworkPaint.Instance))
		{
			NetworkPaint.Instance.SendClear();
		}

		_pending = stored;
		_restoring = RestoreWindow;
		_clean = -1;
		_saving = null;

		GD.Print($"[PaintYourself] restoring paint from {label}: {stored.Count} mesh(es)");
	}
}
