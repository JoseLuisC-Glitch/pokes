using System.Collections.Generic;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models.Code;

public class ArrayArg : IScriptArg
{
	public ArgType Type { get; }

	public string Name { get; }

	public string EnumTableName { get; }

	public int TokenLength { get; }

	public ExpectedPointerType PointerType => ExpectedPointerType.Unknown;

	public int Length(IDataModel model, int start)
	{
		return model[start] * TokenLength + 1;
	}

	public ArrayArg(string token)
	{
		(Type, _, Name, EnumTableName, TokenLength) = ScriptArg.Construct(token);
	}

	public string ConvertMany(IDataModel model, int start)
	{
		StringBuilder result = new StringBuilder();
		byte count = model[start];
		start++;
		for (int i = 0; i < count; i++)
		{
			int value = model.ReadMultiByteValue(start, TokenLength);
			start += TokenLength;
			string tokenText = "0x" + value.ToString($"X{TokenLength * 2}");
			if (!string.IsNullOrEmpty(EnumTableName))
			{
				IReadOnlyList<string> table = model.GetOptions(EnumTableName);
				if ((table?.Count ?? 0) > value)
				{
					tokenText = table[value];
				}
			}
			result.Append(tokenText);
			if (i < count - 1)
			{
				result.Append(' ');
			}
		}
		return result.ToString();
	}

	public IEnumerable<int> ConvertMany(IDataModel model, IEnumerable<string> info)
	{
		foreach (string token in info)
		{
			int enumValue;
			if (string.IsNullOrEmpty(EnumTableName))
			{
				if (token.StartsWith("0x") && token.Substring(2).TryParseHex(out var result))
				{
					yield return result;
				}
				else if (token.StartsWith("0X") && token.Substring(2).TryParseHex(out result))
				{
					yield return result;
				}
				else if (token.StartsWith("$") && token.Substring(1).TryParseHex(out result))
				{
					yield return result;
				}
				else if (int.TryParse(token, out result))
				{
					yield return result;
				}
				else
				{
					yield return 0;
				}
			}
			else if (ArrayRunEnumSegment.TryParse(EnumTableName, model, token, out enumValue))
			{
				yield return enumValue;
			}
			else
			{
				yield return 0;
			}
		}
	}
}
