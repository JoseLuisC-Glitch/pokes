namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunSplitterSegment : ArrayRunElementSegment
{
	public const string Separator = "|";

	public override string SerializeFormat => "|";

	public ArrayRunSplitterSegment()
		: base(string.Empty, ElementContentType.Integer, 0)
	{
	}
}
