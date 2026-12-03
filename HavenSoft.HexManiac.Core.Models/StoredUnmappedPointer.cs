namespace HavenSoft.HexManiac.Core.Models;

public class StoredUnmappedPointer
{
	public int Address { get; }

	public string Name { get; }

	public StoredUnmappedPointer(int address, string name)
	{
		Address = address;
		Name = name;
	}
}
