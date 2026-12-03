namespace HavenSoft.HexManiac.Core.Models.Code;

public class XSEScriptLine : ScriptLine
{
	public override bool IsEndingCommand
	{
		get
		{
			if (LineCode.Count == 1)
			{
				return LineCode[0].IsAny(new byte[7] { 2, 3, 5, 8, 10, 12, 13 });
			}
			return false;
		}
	}

	public XSEScriptLine(string engineLine)
		: base(engineLine)
	{
	}
}
