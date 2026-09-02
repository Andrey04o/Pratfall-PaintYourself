public struct PaintPatchEvent : INetworkEvent
{
	public NetworkId NetId;
	public string Mesh;
	public byte Surface;
	public ushort X;
	public ushort Y;
	public ushort Width;
	public ushort Height;
	public byte[] Data;

	public override string ToString()
	{
		return $"PaintPatchEvent, NetId: {NetId}, Mesh: {Mesh}[{Surface}], "
			+ $"Region: {X},{Y} {Width}x{Height}, Bytes: {Data?.Length ?? 0}";
	}

	public void Serialize(ByteBufferWriter writer)
	{
		writer.Write(NetId);
		writer.Write(Mesh);
		writer.Write(Surface);
		writer.Write(X);
		writer.Write(Y);
		writer.Write(Width);
		writer.Write(Height);
		writer.WriteBytesAndSize(new System.ReadOnlySpan<byte>(Data));
	}

	public void Deserialize(ByteBufferReader reader)
	{
		NetId = reader.ReadNetworkId();
		Mesh = reader.ReadString();
		Surface = reader.ReadByte();
		X = reader.ReadUInt16();
		Y = reader.ReadUInt16();
		Width = reader.ReadUInt16();
		Height = reader.ReadUInt16();
		Data = reader.ReadBytesAndSize().ToArray();
	}
}
