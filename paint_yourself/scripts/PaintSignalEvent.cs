public struct PaintSignalEvent : INetworkEvent
{
	public const byte KindAsk = 0;
	public const byte KindDone = 1;
	public const byte KindClear = 2;

	public NetworkId NetId;
	public byte Kind;

	public override string ToString()
	{
		return $"PaintSignalEvent, NetId: {NetId}, Kind: {Kind}";
	}

	public void Serialize(ByteBufferWriter writer)
	{
		writer.Write(NetId);
		writer.Write(Kind);
	}

	public void Deserialize(ByteBufferReader reader)
	{
		NetId = reader.ReadNetworkId();
		Kind = reader.ReadByte();
	}
}
