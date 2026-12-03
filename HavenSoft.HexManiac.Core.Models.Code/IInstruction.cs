using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Code;

public interface IInstruction
{
	int ByteLength { get; }

	bool RequiresAlignment { get; }

	bool Matches(IDataModel data, int index);

	string Disassemble(IDataModel data, int address, IReadOnlyList<ConditionCode> conditionalCodes);

	bool TryAssemble(string line, IReadOnlyList<ConditionCode> conditionCodes, int address, LabelLibrary labels, out byte[] results);
}
