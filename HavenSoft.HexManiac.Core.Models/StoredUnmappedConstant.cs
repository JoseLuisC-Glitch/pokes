namespace HavenSoft.HexManiac.Core.Models;

public class StoredUnmappedConstant
{
	public string Name { get; }

	public int Value { get; }

	public StoredUnmappedConstant(string name, int value)
	{
		Name = name;
		Value = value;
	}
}
