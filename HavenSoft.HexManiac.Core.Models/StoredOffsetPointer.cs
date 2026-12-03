namespace HavenSoft.HexManiac.Core.Models;

public class StoredOffsetPointer
{
	public int Address { get; }

	public int Offset { get; }

	public StoredOffsetPointer(int address, int offset)
	{
		Address = address;
		Offset = offset;
	}
}
