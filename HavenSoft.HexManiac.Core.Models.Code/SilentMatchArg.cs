namespace HavenSoft.HexManiac.Core.Models.Code;

public class SilentMatchArg : IScriptArg
{
	public ArgType Type => ArgType.Byte;

	public ExpectedPointerType PointerType => ExpectedPointerType.Unknown;

	public string Name => null;

	public string EnumTableName => null;

	public int EnumOffset => 0;

	public byte ExpectedValue { get; }

	public int Length(IDataModel model, int start)
	{
		return 1;
	}

	public SilentMatchArg(byte value)
	{
		ExpectedValue = value;
	}
}
