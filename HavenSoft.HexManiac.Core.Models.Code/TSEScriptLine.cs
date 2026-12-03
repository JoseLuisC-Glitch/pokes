namespace HavenSoft.HexManiac.Core.Models.Code;

public class TSEScriptLine : ScriptLine
{
	public override bool IsEndingCommand
	{
		get
		{
			if (LineCode.Count == 1)
			{
				return LineCode[0].IsAny(new byte[4] { 69, 71, 89, 90 });
			}
			return false;
		}
	}

	public TSEScriptLine(string engineLine)
		: base(engineLine)
	{
	}
}
