namespace HavenSoft.HexManiac.Core.Models.Code;

public interface IScriptArg
{
	ArgType Type { get; }

	ExpectedPointerType PointerType { get; }

	string Name { get; }

	string EnumTableName { get; }

	int Length(IDataModel model, int start);
}
