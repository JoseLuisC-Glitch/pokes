namespace HavenSoft.HexManiac.Core.Models.Code;

public class ASEScriptLine : ScriptLine
{
	public override bool IsEndingCommand
	{
		get
		{
			if (LineCode.Count == 1)
			{
				return LineCode[0].IsAny(new byte[4] { 8, 15, 17, 19 });
			}
			return false;
		}
	}

	public ASEScriptLine(string engineLine)
		: base(engineLine)
	{
	}
}
