using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Code;

public class ByteInstruction : IInstruction
{
	public int ByteLength => 1;

	public bool RequiresAlignment => false;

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
		line = line.Replace(".byte", " ").Trim();
		results = null;
		if (!line.TryParseInt(out var result))
		{
			return false;
		}
		results = new byte[1] { (byte)result };
		return true;
	}
}
