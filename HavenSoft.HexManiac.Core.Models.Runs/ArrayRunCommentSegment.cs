namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunCommentSegment : ArrayRunElementSegment
{
	public int Index { get; private set; }

	public string Comment { get; private set; }

	public override string SerializeFormat => $"{Name}|comment={Index}|{Comment}";

	public ArrayRunCommentSegment(string name, string contract)
		: base(name, ElementContentType.Integer, 0)
	{
		string[] parts = contract.Split('|', 2);
		if (parts[0].TryParseInt(out var index))
		{
			Index = index;
		}
		Comment = parts[1];
	}

	public string RenderCommentLine()
	{
		return "# " + Comment.Replace('_', ' ');
	}
}
