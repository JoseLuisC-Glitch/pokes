using System;
using System.Collections.Generic;
using System.Globalization;

namespace HavenSoft.HexManiac.Core.Models.Code;

public class WordInstruction : IInstruction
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
		line = line.Replace(".word", " ").Trim();
		results = null;
		int result;
		if (line.StartsWith("<") && line.EndsWith(">"))
		{
			line = line.Substring(1, line.Length - 2);
			result = labels.ResolveLabel(line);
			if (result == -134217728 && !int.TryParse(line, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out result))
			{
				return false;
			}
			result -= -134217728;
		}
		else if (!labels.TryResolveValue(line, out result))
		{
			if (line.StartsWith("0x"))
			{
				line = line.Substring(2);
			}
			int add = 0;
			if (line.Contains("+"))
			{
				string[] parts = line.Split("+");
				if (!int.TryParse(parts[1], out add))
				{
					return false;
				}
				line = parts[0];
			}
			if (!int.TryParse(line, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out result))
			{
				return false;
			}
			result += add;
		}
		results = new byte[4]
		{
			(byte)result,
			(byte)(result >> 8),
			(byte)(result >> 16),
			(byte)(result >> 24)
		};
		return true;
	}
}
