using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models.Code;

public class ScriptArg : IScriptArg
{
	public const string NamedFlagList = "scriptnamedflags";

	public const string AllFlagList = "scriptflagaliases";

	public const string AllVariableList = "scriptvariablealiases";

	private int length;

	/// <summary>The View menu's choice, saved with the other settings. Numbers is the default.</summary>
	public static ScriptNameDisplay NameDisplay { get; set; }

	public ArgType Type { get; }

	public ExpectedPointerType PointerType { get; }

	public string Name { get; }

	public string EnumTableName { get; }

	public int EnumOffset { get; }

	/// <summary>
	/// True for an argument written as 'name:list|h' (for example 'flag:scriptnamedflags|h').
	/// That is a number first: it is shown in hex and typed as a number, like every 'name:|h' argument.
	/// But the ROM's 'list' (a [[List]] in the TOML, indexed by the number) may also give some of the numbers a name.
	/// Those names are shown when decompiling, accepted when compiling, and only suggested while the user is typing a letter.
	/// A ROM without the list (or a list with gaps) simply keeps the plain numbers.
	/// </summary>
	public bool IsNumberOrName => IsNumberOrNameSpec(EnumTableName);

	/// <summary>The list or table of an EnumTableName, without a trailing '|h' or '|z'. Null if there is no EnumTableName.</summary>
	public string EnumListName => GetListName(EnumTableName);

	/// <summary>
	/// The list that gives the names the editor shows for a list of the script reference.
	/// Defines mode shows every flag (not only the named ones). Null means: show numbers (variables in Numbers mode).
	/// </summary>
	public static string ListForDisplay(string listName)
	{
		if (listName == "scriptvariablealiases" && NameDisplay == ScriptNameDisplay.Numbers)
		{
			return null;
		}
		if (listName == "scriptnamedflags" && NameDisplay == ScriptNameDisplay.Defines)
		{
			return "scriptflagaliases";
		}
		return listName;
	}

	public static string GetListName(string enumTableName)
	{
		if (enumTableName == null)
		{
			return null;
		}
		int bar = enumTableName.IndexOf('|');
		if (bar >= 0)
		{
			return enumTableName.Substring(0, bar);
		}
		return enumTableName;
	}

	/// <summary>True for 'list|h': a number that can also be written as a name from the list.</summary>
	public static bool IsNumberOrNameSpec(string enumTableName)
	{
		if (string.IsNullOrEmpty(enumTableName))
		{
			return false;
		}
		int bar = enumTableName.IndexOf('|');
		if (bar > 0)
		{
			return enumTableName.Substring(bar) == "|h";
		}
		return false;
	}

	/// <summary>
	/// The name of the table or list that holds the options for an EnumTableName.
	/// Only 'list|h' is split up, every other spelling (including '|h' on its own) is returned as it is.
	/// </summary>
	public static string GetOptionsName(string enumTableName)
	{
		if (!IsNumberOrNameSpec(enumTableName))
		{
			return enumTableName;
		}
		return GetListName(enumTableName);
	}

	public int Length(IDataModel model, int start)
	{
		return length;
	}

	public ScriptArg(string token)
	{
		(Type, PointerType, Name, EnumTableName, length) = Construct(token);
		if (EnumTableName == null)
		{
			return;
		}
		if (EnumTableName.Contains("+"))
		{
			string[] parts = EnumTableName.Split(new char[1] { '+' }, 2);
			EnumTableName = parts[0];
			if (parts[1].TryParseInt(out var result))
			{
				EnumOffset = result;
			}
		}
		else if (EnumTableName.Contains("-"))
		{
			string[] parts2 = EnumTableName.Split(new char[1] { '-' }, 2);
			EnumTableName = parts2[0];
			if (parts2[1].TryParseInt(out var result2))
			{
				EnumOffset = -result2;
			}
		}
	}

	public static (ArgType type, ExpectedPointerType pointerType, string name, string enumTableName, int length) Construct(string token)
	{
		if (token.Contains("<>"))
		{
			ArgType type = ArgType.Pointer;
			int length = 4;
			string name = token.Split(new string[1] { "<>" }, StringSplitOptions.None).First();
			return (type: type, pointerType: ExpectedPointerType.Unknown, name: name, enumTableName: null, length: length);
		}
		if (token.Contains("<\"\">"))
		{
			ArgType type2 = ArgType.Pointer;
			int length2 = 4;
			string name2 = token.Split(new string[1] { "<\"\">" }, StringSplitOptions.None).First();
			return (type: type2, pointerType: ExpectedPointerType.Text, name: name2, enumTableName: null, length: length2);
		}
		if (token.Contains("<`mart`>"))
		{
			ArgType type3 = ArgType.Pointer;
			int length3 = 4;
			string name3 = token.Split(new string[1] { "<`mart`>" }, StringSplitOptions.None).First();
			return (type: type3, pointerType: ExpectedPointerType.Mart, name: name3, enumTableName: null, length: length3);
		}
		if (token.Contains("<`decor`>"))
		{
			ArgType type4 = ArgType.Pointer;
			int length4 = 4;
			string name4 = token.Split(new string[1] { "<`decor`>" }, StringSplitOptions.None).First();
			return (type: type4, pointerType: ExpectedPointerType.Decor, name: name4, enumTableName: null, length: length4);
		}
		if (token.Contains("<`move`>"))
		{
			ArgType type5 = ArgType.Pointer;
			int length5 = 4;
			string name5 = token.Split(new string[1] { "<`move`>" }, StringSplitOptions.None).First();
			return (type: type5, pointerType: ExpectedPointerType.Movement, name: name5, enumTableName: null, length: length5);
		}
		if (token.Contains("<`oam`>"))
		{
			ArgType type6 = ArgType.Pointer;
			int length6 = 4;
			string name6 = token.Split(new string[1] { "<`oam`>" }, StringSplitOptions.None).First();
			return (type: type6, pointerType: ExpectedPointerType.SpriteTemplate, name: name6, enumTableName: null, length: length6);
		}
		if (token.Contains("<`xse`>"))
		{
			ArgType type7 = ArgType.Pointer;
			int length7 = 4;
			string name7 = token.Split(new string[1] { "<`xse`>" }, StringSplitOptions.None).First();
			return (type: type7, pointerType: ExpectedPointerType.Script, name: name7, enumTableName: null, length: length7);
		}
		if (token.Contains("<`bse`>"))
		{
			ArgType type8 = ArgType.Pointer;
			int length8 = 4;
			string name8 = token.Split(new string[1] { "<`bse`>" }, StringSplitOptions.None).First();
			return (type: type8, pointerType: ExpectedPointerType.Script, name: name8, enumTableName: null, length: length8);
		}
		if (token.Contains("<`ase`>"))
		{
			ArgType type9 = ArgType.Pointer;
			int length9 = 4;
			string name9 = token.Split(new string[1] { "<`ase`>" }, StringSplitOptions.None).First();
			return (type: type9, pointerType: ExpectedPointerType.Script, name: name9, enumTableName: null, length: length9);
		}
		if (token.Contains("<`tse`>"))
		{
			ArgType type10 = ArgType.Pointer;
			int length10 = 4;
			string name10 = token.Split(new string[1] { "<`tse`>" }, StringSplitOptions.None).First();
			return (type: type10, pointerType: ExpectedPointerType.Script, name: name10, enumTableName: null, length: length10);
		}
		if (token.Contains("::"))
		{
			ArgType type11 = ArgType.Word;
			int length11 = 4;
			string name11 = token.Split(new string[1] { "::" }, StringSplitOptions.None).First();
			string enumTableName = token.Split("::").Last();
			return (type: type11, pointerType: ExpectedPointerType.Unknown, name: name11, enumTableName: enumTableName, length: length11);
		}
		if (token.Contains(':'))
		{
			int length12 = 2;
			string name12 = token.Split(':').First();
			string enumTableName2 = token.Split(':').Last();
			return (type: ArgType.Short, pointerType: ExpectedPointerType.Unknown, name: name12, enumTableName: enumTableName2, length: length12);
		}
		if (token.Contains('.'))
		{
			ArgType type12 = ArgType.Byte;
			int length13 = 1;
			string[] array = token.Split(new char[1] { '.' }, 2);
			string name13 = array[0];
			string enumTableName3 = array[1];
			return (type: type12, pointerType: ExpectedPointerType.Unknown, name: name13, enumTableName: enumTableName3, length: length13);
		}
		int length14 = 1;
		return (type: ArgType.Byte, pointerType: ExpectedPointerType.Unknown, name: token, enumTableName: null, length: length14);
	}

	public static bool IsValidToken(string token)
	{
		return "<> <`xse`> <`bse`> <`ase`> <`tse`> <\"\"> <`mart`> <`decor`> <`move`> <`oam`> : .".Split(' ').Any(token.Contains);
	}

	public bool FitsInRange(IDataModel model, int address)
	{
		if (string.IsNullOrEmpty(EnumTableName) || EnumTableName.StartsWith("|") || IsNumberOrName)
		{
			return true;
		}
		return model.ReadMultiByteValue(address, length) < model.GetOptions(EnumTableName).Count;
	}

	/// <summary>
	/// Reads the text of one argument the way the compiler does: a number, or a name from the argument's list.
	/// </summary>
	/// <returns>True if the text could be understood.</returns>
	public bool TryParseValue(IDataModel model, string text, out int value)
	{
		return Convert(model, text, out value) == null;
	}

	private static bool TryParseNumber(string text, out int result)
	{
		result = 0;
		if ((!text.StartsWith("0x") || !text.Substring(2).TryParseHex(out result)) && (!text.StartsWith("0X") || !text.Substring(2).TryParseHex(out result)) && (!text.StartsWith("$") || !text.Substring(1).TryParseHex(out result)))
		{
			return int.TryParse(text, out result);
		}
		return true;
	}

	private string Convert(IDataModel model, int value, int bytes)
	{
		bool preferHex = EnumTableName?.EndsWith("|h") ?? false;
		bool preferSign = EnumTableName?.EndsWith("|z") ?? false;
		string enumTableName = EnumTableName;
		string enumName = ListForDisplay((enumTableName != null) ? enumTableName.Split('|')[0] : null);
		IReadOnlyList<string> table = (string.IsNullOrEmpty(enumName) ? null : model.GetOptions(enumName));
		if (table == null || value - EnumOffset < 0 || table.Count <= value - EnumOffset || string.IsNullOrEmpty(table[value]))
		{
			if (value != int.MinValue)
			{
				preferHex |= Math.Abs(value).InRange(16384, 20000) || Math.Abs(value) > 20100;
			}
			if (preferHex || value == int.MinValue)
			{
				return "0x" + ((uint)(value - EnumOffset)).ToString($"X{length * 2}");
			}
			if ((bytes == 1) & preferSign)
			{
				value = (sbyte)value;
			}
			if ((bytes == 2) & preferSign)
			{
				value = (short)value;
			}
			return (value - EnumOffset).ToString();
		}
		return table[value - EnumOffset];
	}

	private string Convert(IDataModel model, string value, out int result)
	{
		result = 0;
		string parseType = "as a number";
		if (IsNumberOrName)
		{
			if (TryParseNumber(value, out result))
			{
				result += EnumOffset;
				return null;
			}
			string listName = ListForDisplay(EnumListName) ?? EnumListName;
			if (model.GetOptions(listName).Count == 0)
			{
				return $"Could not parse '{value}' {parseType}.";
			}
			if (ArrayRunEnumSegment.TryParse(listName, model, value, out result))
			{
				result += EnumOffset;
				return null;
			}
			return $"Could not parse '{value}' as a number or from {EnumListName}.";
		}
		if (!string.IsNullOrEmpty(EnumTableName))
		{
			if (!EnumTableName.StartsWith("|"))
			{
				parseType = "from " + EnumTableName;
			}
			if (ArrayRunEnumSegment.TryParse(EnumTableName, model, value, out result))
			{
				result += EnumOffset;
				return null;
			}
		}
		if ((value.StartsWith("0x") && value.Substring(2).TryParseHex(out result)) || (value.StartsWith("0X") && value.Substring(2).TryParseHex(out result)) || (value.StartsWith("$") && value.Substring(1).TryParseHex(out result)) || int.TryParse(value, out result))
		{
			result += EnumOffset;
			return null;
		}
		return $"Could not parse '{value}' {parseType}.";
	}

	/// <summary>
	/// Build from compiled bytes to text.
	/// </summary>
	public bool Build(bool allFillerIsZero, IDataModel data, int start, StringBuilder builder, List<string> streamContent, DecompileLabelLibrary labels, IList<ExpectedPointerType> streamTypes)
	{
		return Build(allFillerIsZero, data, start, builder, streamContent, 0, 0, labels, streamTypes);
	}

	public bool Build(bool allFillerIsZero, IDataModel data, int start, StringBuilder builder, List<string> streamContent, int shift, int carry, DecompileLabelLibrary labels, IList<ExpectedPointerType> streamTypes)
	{
		if (allFillerIsZero && Name == "filler")
		{
			return true;
		}
		if (Type == ArgType.Byte)
		{
			builder.Append(Convert(data, (data[start] << shift) + carry, 1));
		}
		if (Type == ArgType.Short)
		{
			builder.Append(Convert(data, (data.ReadMultiByteValue(start, 2) << shift) + carry, 2));
		}
		if (Type == ArgType.Word)
		{
			builder.Append(Convert(data, data.ReadMultiByteValue(start, 4), 4));
		}
		if (Type == ArgType.Pointer)
		{
			int address = data.ReadMultiByteValue(start, 4);
			if (address < 134217728)
			{
				StringBuilder stringBuilder = builder;
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 1, stringBuilder);
				handler.AppendLiteral("<");
				handler.AppendFormatted(labels.AddressToLabel(address + -134217728, Type == ArgType.Pointer && PointerType == ExpectedPointerType.Script));
				handler.AppendLiteral(">");
				stringBuilder2.Append(ref handler);
			}
			else
			{
				address -= 134217728;
				StringBuilder stringBuilder = builder;
				StringBuilder stringBuilder3 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 1, stringBuilder);
				handler.AppendLiteral("<");
				handler.AppendFormatted(labels.AddressToLabel(address, Type == ArgType.Pointer && PointerType == ExpectedPointerType.Script));
				handler.AppendLiteral(">");
				stringBuilder3.Append(ref handler);
				if (PointerType != ExpectedPointerType.Unknown && data.GetNextRun(address) is IStreamRun stream && stream.Start == address)
				{
					streamContent.Add(stream.SerializeRun());
					streamTypes.Add(PointerType);
				}
			}
		}
		return false;
	}

	public string Build(IDataModel model, int address, string token, IList<byte> results, LabelLibrary labels)
	{
		return Build(model, address, token, 0, results, labels);
	}

	/// <summary>
	/// Build from text to compiled bytes.
	/// </summary>
	public string Build(IDataModel model, int address, string token, int shift, IList<byte> results, LabelLibrary labels)
	{
		int value;
		if (Type == ArgType.Byte)
		{
			string error = Convert(model, token, out value);
			if (error != null)
			{
				return error;
			}
			results.Add((byte)(value >> shift));
		}
		else if (Type == ArgType.Short)
		{
			string error2 = Convert(model, token, out value);
			if (error2 != null)
			{
				return error2;
			}
			results.Add((byte)(value >> shift));
			results.Add((byte)(value >> shift + 8));
		}
		else if (Type == ArgType.Word)
		{
			string error3 = Convert(model, token, out value);
			if (error3 != null)
			{
				return error3;
			}
			results.Add((byte)value);
			results.Add((byte)(value >> 8));
			results.Add((byte)(value >> 16));
			results.Add((byte)(value >> 24));
		}
		else
		{
			if (Type != ArgType.Pointer)
			{
				throw new NotImplementedException();
			}
			if (token.StartsWith("<"))
			{
				if (!token.EndsWith(">"))
				{
					return "Unmatched <>";
				}
				token = token.Substring(1, token.Length - 2);
			}
			if (token.StartsWith("0x"))
			{
				token = token.Substring(2);
			}
			if (token == "auto")
			{
				if (PointerType == ExpectedPointerType.Script || PointerType == ExpectedPointerType.Unknown)
				{
					return "<auto> only supported for text/data.";
				}
				value = -134261418;
			}
			else if (!labels.TryResolveLabel(token, out value))
			{
				if (token == "null")
				{
					value = -134217728;
				}
				else if (token.TryParseHex(out value))
				{
					if (value > 134217728)
					{
						value += -134217728;
					}
					if (labels.RequireCompleteAddresses && (token.Length < 6 || token.Length > 7))
					{
						return "Script addresses must be 6 or 7 characters long.";
					}
				}
				else
				{
					if (PointerType != ExpectedPointerType.Script)
					{
						return "'" + token + "' is not a valid pointer.";
					}
					labels.AddUnresolvedLabel(token, address);
					value = -134217728;
				}
			}
			if (value < 33554432)
			{
				value -= -134217728;
			}
			results.Add((byte)value);
			results.Add((byte)(value >> 8));
			results.Add((byte)(value >> 16));
			results.Add((byte)(value >> 24));
		}
		return null;
	}
}
