namespace HavenSoft.HexManiac.Core.Models;

public class SearchByte : ISearchByte
{
	private readonly byte value;

	public static ISearchByte Wild { get; } = new WildSearchByte();

	public SearchByte(int value)
	{
		this.value = (byte)value;
	}

	public static explicit operator SearchByte(byte value)
	{
		return new SearchByte(value);
	}

	public bool Match(byte value)
	{
		return value == this.value;
	}
}
