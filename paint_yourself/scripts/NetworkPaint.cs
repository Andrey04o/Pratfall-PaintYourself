using System.Collections.Generic;
using Godot;

public partial class NetworkPaint : Node
{
	private const ushort PatchEventId = 40120;
	private const ushort SignalEventId = 40121;
	private const double SendInterval = 0.1;
	private const double AnswerCooldown = 3.0;
	private const double AskDelay = 4.0;
	private const double AskSpacing = 8.0;
	private const int AskLimit = 3;
	private const double SweepInterval = 1.0;

	private readonly Dictionary<ulong, PaintRemote> _remotes = new Dictionary<ulong, PaintRemote>();
	private readonly HashSet<ulong> _answered = new HashSet<ulong>();

	private PaintSession _session;
	private Player _owner;
	private double _sinceSend;
	private double _sinceAnswer = AnswerCooldown;
	private double _sinceSweep;
	private double _alive;
	private int _cursor;
	private int _asks;
	private bool _listening;
	private bool _finishing;

	public static NetworkPaint Instance { get; private set; }

	public void Setup(PaintSession session)
	{
		_session = session;
	}

	public override void _Ready()
	{
		ProcessPriority = 630;
		Instance = this;
		Listen(true);
	}

	public override void _ExitTree()
	{
		if (Instance == this)
		{
			Instance = null;
		}

		Listen(false);

		foreach (PaintRemote remote in _remotes.Values)
		{
			remote.Detach();
		}

		_remotes.Clear();
	}

	public override void _Process(double delta)
	{
		Player local = Player.LocalPlayer;

		if (local != _owner)
		{
			Restart(GodotObject.IsInstanceValid(local) ? local : null);
		}

		_sinceAnswer += delta;
		_sinceSweep += delta;
		_sinceSend += delta;

		if (_sinceSweep >= SweepInterval)
		{
			_sinceSweep = 0.0;
			Sweep();
		}

		Chase(delta);

		if (_sinceSend < SendInterval)
		{
			return;
		}

		_sinceSend = 0.0;

		ulong mark = PaintProfile.Begin();
		Flush();
		PaintProfile.End("net-flush", mark);
	}

	private void Listen(bool on)
	{
		if (on == _listening || Network.EventManager == null)
		{
			return;
		}

		if (on)
		{
			Network.EventManager.OnNetworkEventReceived += OnNetworkEventReceived;
		}
		else
		{
			Network.EventManager.OnNetworkEventReceived -= OnNetworkEventReceived;
		}

		_listening = on;
		GD.Print($"[PaintYourself] paint sync {(on ? "listening" : "stopped")} "
			+ $"on events {PatchEventId} and {SignalEventId}");
	}

	private void Restart(Player local)
	{
		_owner = local;
		_alive = 0.0;
		_asks = 0;
		_cursor = 0;
		_finishing = false;
		_answered.Clear();
	}

	private void Sweep()
	{
		List<ulong> stale = null;

		foreach (KeyValuePair<ulong, PaintRemote> pair in _remotes)
		{
			if (!GodotObject.IsInstanceValid(pair.Value.Player))
			{
				(stale ??= new List<ulong>()).Add(pair.Key);
				continue;
			}

			pair.Value.Validate();
		}

		if (stale == null)
		{
			return;
		}

		foreach (ulong id in stale)
		{
			_remotes.Remove(id);
		}
	}

	private void Chase(double delta)
	{
		if (_asks >= AskLimit || Sender() == null)
		{
			return;
		}

		_alive += delta;

		if (_alive < AskDelay + _asks * AskSpacing || !Unanswered())
		{
			return;
		}

		_asks++;
		AskState();
	}

	private bool Unanswered()
	{
		List<Player> players = Roster();

		if (players == null)
		{
			return false;
		}

		foreach (Player player in players)
		{
			if (!GodotObject.IsInstanceValid(player) || player.IsLocalPlayer() || player == _owner)
			{
				continue;
			}

			if (!_answered.Contains(player.GetInstanceId()))
			{
				return true;
			}
		}

		return false;
	}

	private static List<Player> Roster()
	{
		PlayerManager manager = PlayerManager.Instance;
		return GodotObject.IsInstanceValid(manager) ? manager.GetAllPlayer() : null;
	}

	private void Flush()
	{
		if (_session == null || Sender() == null)
		{
			return;
		}

		List<PaintTarget> targets = _session.Targets;

		for (int i = 0; i < targets.Count; i++)
		{
			_cursor = (_cursor + 1) % targets.Count;
			PaintTarget target = targets[_cursor];

			if (target.Stale || !target.Layer.Dirty)
			{
				continue;
			}

			Rect2I band = target.Layer.TakeBand();

			if (band.Size.X <= 0 || band.Size.Y <= 0)
			{
				continue;
			}

			SendPatch(target, band);
			return;
		}

		if (!_finishing)
		{
			return;
		}

		_finishing = false;
		SendDone();
	}

	private Player Sender()
	{
		Player local = _owner;

		if (!GodotObject.IsInstanceValid(local)
			|| Network.EventManager == null
			|| local.NetworkComponent == null
			|| !local.NetworkComponent.HasAuthority())
		{
			return null;
		}

		return local;
	}

	private void SendPatch(PaintTarget target, Rect2I band)
	{
		Player local = Sender();

		if (local == null || !GodotObject.IsInstanceValid(target.Instance))
		{
			return;
		}

		byte[] data = target.Layer.Encode(band);

		if (data == null || data.Length == 0)
		{
			return;
		}

		PaintPatchEvent patch = new PaintPatchEvent
		{
			NetId = local.NetworkComponent.NetworkId,
			Mesh = target.Instance.Name,
			Surface = (byte)target.Surface,
			X = (ushort)band.Position.X,
			Y = (ushort)band.Position.Y,
			Width = (ushort)band.Size.X,
			Height = (ushort)band.Size.Y,
			Data = data
		};

		Network.EventManager.SendEvent(PatchEventId, patch, NetworkMessageSendOption.Reliable,
			"PaintYourself.Patch");
	}

	private void PatchCall(PaintPatchEvent patch)
	{
		if (patch.Width == 0 || patch.Height == 0 || string.IsNullOrEmpty(patch.Mesh))
		{
			return;
		}

		Player player = Resolve(patch.NetId);

		if (player == null)
		{
			return;
		}

		Mirror(player).Apply(patch);
	}

	public void AskState()
	{
		Player local = Sender();

		if (local == null)
		{
			return;
		}

		Signal(local, PaintSignalEvent.KindAsk);
		GD.Print($"[PaintYourself] asked the lobby for existing paint (attempt {_asks})");
	}

	private void AskStateCall(Player sender)
	{
		if (_sinceAnswer < AnswerCooldown || _session == null || Sender() == null)
		{
			return;
		}

		_sinceAnswer = 0.0;
		int queued = 0;

		foreach (PaintTarget target in _session.Targets)
		{
			if (target.Stale || target.Layer.Blank)
			{
				continue;
			}

			target.Layer.MarkAll();
			queued++;
		}

		_finishing = true;
		GD.Print($"[PaintYourself] {sender.Name} asked for paint, queued {queued} painted mesh(es)");
	}

	private void SendDone()
	{
		Player local = Sender();

		if (local == null)
		{
			return;
		}

		Signal(local, PaintSignalEvent.KindDone);
	}

	private void DoneCall(Player sender)
	{
		_answered.Add(sender.GetInstanceId());
	}

	public void SendClear()
	{
		Player local = Sender();

		if (local == null)
		{
			return;
		}

		Signal(local, PaintSignalEvent.KindClear);
	}

	private void ClearCall(Player sender)
	{
		if (_remotes.TryGetValue(sender.GetInstanceId(), out PaintRemote remote))
		{
			remote.Clear();
		}
	}

	private void Signal(Player local, byte kind)
	{
		PaintSignalEvent signal = new PaintSignalEvent
		{
			NetId = local.NetworkComponent.NetworkId,
			Kind = kind
		};

		Network.EventManager.SendEvent(SignalEventId, signal, NetworkMessageSendOption.Reliable,
			"PaintYourself.Signal");
	}

	private PaintRemote Mirror(Player player)
	{
		ulong id = player.GetInstanceId();

		if (_remotes.TryGetValue(id, out PaintRemote existing))
		{
			return existing;
		}

		PaintRemote remote = new PaintRemote(player);
		_remotes[id] = remote;
		return remote;
	}

	private void OnNetworkEventReceived(ushort eventId, NetworkFrameEvent eventData)
	{
		if (eventId == PatchEventId)
		{
			PatchCall(eventData.GetEvent<PaintPatchEvent>());
			return;
		}

		if (eventId != SignalEventId)
		{
			return;
		}

		PaintSignalEvent signal = eventData.GetEvent<PaintSignalEvent>();
		Player sender = Resolve(signal.NetId);

		if (sender == null)
		{
			return;
		}

		if (signal.Kind == PaintSignalEvent.KindAsk)
		{
			AskStateCall(sender);
			return;
		}

		if (signal.Kind == PaintSignalEvent.KindDone)
		{
			DoneCall(sender);
			return;
		}

		if (signal.Kind == PaintSignalEvent.KindClear)
		{
			ClearCall(sender);
		}
	}

	private Player Resolve(NetworkId netId)
	{
		NetworkComponent component = Network.ComponentManager?.GetNetworkComponent(netId);

		if (!GodotObject.IsInstanceValid(component))
		{
			return null;
		}

		for (Node node = component.RootNode; node != null; node = node.GetParent())
		{
			if (node is Player player)
			{
				return GodotObject.IsInstanceValid(player) && player != _owner && !player.IsLocalPlayer()
					? player
					: null;
			}
		}

		return null;
	}
}
