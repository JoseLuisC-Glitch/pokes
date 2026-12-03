namespace HavenSoft.HexManiac.Core.Models.Code;

public class BSEScriptLine : ScriptLine
{
	public override bool IsEndingCommand
	{
		get
		{
			if (LineCode.Count == 1)
			{
				return LineCode[0].IsAny(new byte[8] { 40, 60, 61, 62, 63, 239, 246, 247 });
			}
			return false;
		}
	}

	public BSEScriptLine(string engineLine)
		: base(engineLine)
	{
	}
}
