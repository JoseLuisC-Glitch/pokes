using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Code;

public class AlignInstruction : IInstruction
{
	public int ByteLength => 4;

	public bool RequiresAlignment => true;

	public string Disassemble(IDataModel data, int address, IReadOnlyList<ConditionCode> conditionalCodes)
	{
		throw new NotImplementedException();
	}

	public bool Matches(IDataModel data, int index)
	{
		return false;
	}

	public bool TryAssemble(string line, IReadOnlyList<ConditionCode> conditionCodes, int address, LabelLibrary labels, out byte[] results)
	{
		results = new byte[0];
		return line.StartsWith(".align");
	}
}
