using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Code;

/// <summary>
/// There are a variety of macros available in thumb that we just ignore. If you see one of these, just move along.
/// </summary>
public class SkipInstruction : IInstruction
{
	public int ByteLength => 0;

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
		results = new byte[0];
		string[] array = ".text .thumb .end .thumb_func .global .align".Split(' ');
		foreach (string start in array)
		{
			if (line.StartsWith(start))
			{
				return true;
			}
		}
		return false;
	}
}
