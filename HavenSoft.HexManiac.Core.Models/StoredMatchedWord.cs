namespace HavenSoft.HexManiac.Core.Models;

public class StoredMatchedWord
{
	public int Address { get; }

	public string Name { get; }

	public int Length { get; }

	public int AddOffset { get; }

	public int MultOffset { get; }

	public string Note { get; }

	public StoredMatchedWord(int address, string name, int length, int offset, int multOffset, string note)
	{
		Address = address;
		Name = name;
		Length = length;
		AddOffset = offset;
		MultOffset = multOffset;
		Note = note;
	}
}
