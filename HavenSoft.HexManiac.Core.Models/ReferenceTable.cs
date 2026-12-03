namespace HavenSoft.HexManiac.Core.Models;

public class ReferenceTable
{
	public string Name { get; }

	public int Offset { get; }

	public int Address { get; }

	public string Format { get; }

	public ReferenceTable(string name, int offset, int address, string format)
	{
		Name = name;
		Offset = offset;
		Address = address;
		Format = format;
	}

	public override string ToString()
	{
		return $"{Address:X6} -> {Name}, {Offset}, {Format}";
	}
}
