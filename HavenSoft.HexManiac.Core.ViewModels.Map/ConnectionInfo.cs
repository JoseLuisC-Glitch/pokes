namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public record ConnectionInfo(int Size, int Offset, MapDirection Direction)
{
	public MapDirection OppositeDirection => Direction.Reverse();

	public const string SingleConnectionContent = "direction:: offset:: mapGroup. mapNum. unused:";

	public const string SingleConnectionLength = "/count";

	public static readonly string SingleConnectionFormat = "[direction:: offset:: mapGroup. mapNum. unused:]/count";

	public static readonly string ConnectionTableContent = "count:: connections<" + SingleConnectionFormat + ">";
}
