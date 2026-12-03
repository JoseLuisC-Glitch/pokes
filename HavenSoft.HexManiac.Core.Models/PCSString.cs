using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models;

public static class PCSString
{
	/// <summary>
	/// If it's the first line, there's been no newline.
	/// If the user species an explicit newline, then no auto-newline is needed.
	/// If there are 2 newlines in a row, read it as a Paragraph.
	/// If the most recent newline was a paragraph, the next line should be Wrap.
	/// If the most recent newline was Wrap or Feed, the next line should be Feed.
	/// </summary>
	private enum NewlineMode
	{
		None,
		Explicit,
		Wrap,
		Feed,
		Paragraph
	}

	private const string TextReferenceFileName = "resources/pcsReference.txt";

	public static readonly IReadOnlyList<string> PCS;

	public static readonly IReadOnlySet<string> ValidInProgressEscapes;

	public static readonly IReadOnlyList<byte> Newlines;

	public static readonly IReadOnlyDictionary<byte, byte> ControlCodeLengths;

	public static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, byte[]>> TextMacros;

	public static readonly IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, byte[]>>> TextMacrosIndex;

	public static readonly byte DynamicEscape;

	public static readonly byte FunctionEscape;

	public static readonly byte ButtonEscape;

	public static readonly byte SpecialCharacterEscape;

	public static readonly byte Escape;

	private static readonly string doubleNewline;

	private const int DefaultCharacterWidth = 6;

	static PCSString()
	{
		DynamicEscape = 247;
		FunctionEscape = 252;
		ButtonEscape = 248;
		SpecialCharacterEscape = 249;
		Escape = 253;
		doubleNewline = Environment.NewLine + Environment.NewLine;
		if (File.Exists("resources/pcsReference.txt"))
		{
			string[] reference = File.ReadAllLines("resources/pcsReference.txt");
			PCS = GetPCSFromReference(reference);
			ControlCodeLengths = GetControlCodeLengthsFromReference(reference);
			TextMacros = GetTextMacrosFromReference(reference);
			TextMacrosIndex = BuildTextMacrosIndex(TextMacros);
		}
		else
		{
			PCS = GetDefaultPCS();
			ControlCodeLengths = GetDefaultControlCodeLengths();
			TextMacros = new Dictionary<string, IReadOnlyDictionary<string, byte[]>>();
			TextMacrosIndex = BuildTextMacrosIndex(TextMacros);
		}
		ValidInProgressEscapes = new HashSet<string>(PCS.Where((string c) => c?.StartsWith("\\") ?? false).SelectMany((string c) => (c.Length - 1).Range((int i) => c.Substring(0, i + 1))));
		Newlines = new byte[3] { 250, 251, 254 };
	}

	private static IReadOnlyList<string> GetPCSFromReference(string[] reference)
	{
		string[] pcs = new string[256];
		for (int i = 0; i < reference.Length; i++)
		{
			if (!reference[i].StartsWith("0x"))
			{
				continue;
			}
			string[] parts = reference[i].Substring(2).Split('#').First()
				.Trim()
				.Split(new char[1] { '=' }, 2);
			if (parts.Length != 2)
			{
				continue;
			}
			parts[0] = parts[0].Trim();
			parts[1] = parts[1].Trim();
			if (!int.TryParse(parts[0], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var start))
			{
				continue;
			}
			if (parts[1].Length > 1 && parts[1].StartsWith("\"") && parts[1].EndsWith("\""))
			{
				parts[1] = parts[1].Substring(1, parts[1].Length - 2);
				for (int j = 0; j < parts[1].Length; j++)
				{
					pcs[start + j] = parts[1][j].ToString();
				}
			}
			else
			{
				pcs[start] = parts[1];
			}
		}
		return pcs;
	}

	private static IReadOnlyDictionary<byte, byte> GetControlCodeLengthsFromReference(string[] reference)
	{
		Dictionary<byte, byte> lengths = new Dictionary<byte, byte>();
		for (int i = 0; i < reference.Length; i++)
		{
			if (reference[i].StartsWith("CC_"))
			{
				string[] parts = reference[i].Substring(3).Split('#').First()
					.Trim()
					.Split(new char[1] { '=' }, 2);
				if (parts.Length == 2 && byte.TryParse(parts[0].Trim(), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var code) && byte.TryParse(parts[1].Trim(), out var argCount))
				{
					lengths[code] = (byte)(argCount + 1);
				}
			}
		}
		return lengths;
	}

	private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, byte[]>> GetTextMacrosFromReference(string[] reference)
	{
		Dictionary<string, IReadOnlyDictionary<string, byte[]>> macros = new Dictionary<string, IReadOnlyDictionary<string, byte[]>>();
		string[] array = new string[5] { "AXVE", "AXPE", "BPRE", "BPGE", "BPEE" };
		foreach (string game in array)
		{
			macros.Add(game, GetTextMacrosFromReference(reference, game));
		}
		return macros;
	}

	private static IReadOnlyDictionary<string, IReadOnlyList<IReadOnlyDictionary<string, byte[]>>> BuildTextMacrosIndex(IReadOnlyDictionary<string, IReadOnlyDictionary<string, byte[]>> allMacros)
	{
		Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, byte[]>>> allIndex = new Dictionary<string, IReadOnlyList<IReadOnlyDictionary<string, byte[]>>>();
		foreach (KeyValuePair<string, IReadOnlyDictionary<string, byte[]>> macroKvp in allMacros)
		{
			IReadOnlyDictionary<string, byte[]>[] index = new IReadOnlyDictionary<string, byte[]>[256];
			foreach (var (text2, bytes) in macroKvp.Value)
			{
				if (bytes.Length >= 1)
				{
					byte lead = bytes[0];
					if (index[lead] == null)
					{
						index[lead] = new Dictionary<string, byte[]>();
					}
					((Dictionary<string, byte[]>)index[lead])[text2] = bytes;
				}
			}
			allIndex[macroKvp.Key] = index;
		}
		return allIndex;
	}

	private static IReadOnlyDictionary<string, byte[]> GetTextMacrosFromReference(string[] reference, string gameCode)
	{
		bool isInMacroSection = true;
		Dictionary<string, byte[]> results = new Dictionary<string, byte[]>();
		for (int i = 0; i < reference.Length; i++)
		{
			if (reference[i].Trim().StartsWith("@!game("))
			{
				isInMacroSection = reference[i].Contains(gameCode);
			}
			if (isInMacroSection && reference[i].StartsWith("["))
			{
				int endOfMacro = reference[i].IndexOf("]");
				byte[] bytes = reference[i].Substring(endOfMacro + 1).Split("#")[0].Trim().ToByteArray();
				string name = reference[i].Substring(0, endOfMacro + 1);
				results.Add(name, bytes);
			}
		}
		return results;
	}

	private static IReadOnlyList<string> GetDefaultPCS()
	{
		string[] array = new string[256];
		array[0] = " ";
		Fill(array, "ÀÁÂÇÈÉÊËÌ", 1);
		Fill(array, "ÎÏÒÓÔ", 11);
		Fill(array, "ŒÙÚÛÑßàá", 16);
		Fill(array, "çèéêëì", 25);
		Fill(array, "îïòóôœùúûñºª", 32);
		array[44] = "\\e";
		Fill(array, "& \\+", 45);
		Fill(array, "\\Lv = ;", 52);
		array[72] = "\\r";
		Fill(array, "¿ ¡ \\pk \\mn \\Po \\Ke \\Bl \\Lo \\Ck Í", 81);
		Fill(array, "%()", 91);
		array[104] = "â";
		array[111] = "í";
		Fill(array, "\\au \\ad \\al \\ar", 121);
		array[132] = "\\d";
		Fill(array, "\\< \\>", 133);
		Fill(array, "0123456789", 161);
		Fill(array, "! ? . - ‧ \\. \\qo \\qc ‘ ' \\sm \\sf $ , * /", 171);
		Fill(array, "ABCDEFGHIJKLMNOPQRSTUVWXYZ", 187);
		Fill(array, "abcdefghijklmnopqrstuvwxyz", 213);
		Fill(array, ":ÄÖÜäöü", 240);
		array[247] = "\\?";
		array[248] = "\\btn";
		array[249] = "\\9";
		array[250] = "\\l";
		array[251] = "\\pn";
		array[252] = "\\CC";
		array[253] = "\\\\";
		array[254] = "\\n";
		array[255] = "\"";
		return array;
	}

	private static IReadOnlyDictionary<byte, byte> GetDefaultControlCodeLengths()
	{
		return new Dictionary<byte, byte>
		{
			[4] = 4,
			[9] = 1,
			[10] = 1,
			[11] = 3,
			[16] = 3
		};
	}

	public static string Convert(IReadOnlyList<byte> data, int startIndex, int length)
	{
		return Convert(string.Empty, data, startIndex, length);
	}

	public static string Convert(string macroSet, IReadOnlyList<byte> data, int startIndex, int length, bool includeNewlineCharacters = false)
	{
		StringBuilder result = new StringBuilder("\"", length * 2);
		if (!TextMacrosIndex.TryGetValue(macroSet, out IReadOnlyList<IReadOnlyDictionary<string, byte[]>> textMacros))
		{
			textMacros = null;
		}
		NewlineMode nextExpectedNewline = NewlineMode.Wrap;
		bool afterPlainLineBreak = false;
		for (int i = 0; i < length; i++)
		{
			if (textMacros != null)
			{
				string macro = FindMacro(textMacros, data, startIndex + i);
				if (macro != null)
				{
					result.Append(macro);
					afterPlainLineBreak = false;
					i += TextMacros[macroSet][macro].Length - 1;
					continue;
				}
			}
			byte currentByte = data[startIndex + i];
			if (length > 1 && (currentByte == 250 || currentByte == 251 || currentByte == 254))
			{
				if (currentByte == 251)
				{
					if (includeNewlineCharacters | afterPlainLineBreak)
					{
						result.Append("\\pn");
					}
					result.AppendLine(Environment.NewLine);
					nextExpectedNewline = NewlineMode.Wrap;
					afterPlainLineBreak = false;
				}
				else if (currentByte == 254 && nextExpectedNewline == NewlineMode.Wrap)
				{
					if (includeNewlineCharacters)
					{
						result.Append("\\n");
					}
					result.AppendLine();
					nextExpectedNewline = NewlineMode.Feed;
					afterPlainLineBreak = !includeNewlineCharacters;
				}
				else if (currentByte == 250 && nextExpectedNewline == NewlineMode.Feed)
				{
					if (includeNewlineCharacters | afterPlainLineBreak)
					{
						result.Append("\\l");
					}
					result.AppendLine();
					nextExpectedNewline = NewlineMode.Feed;
					afterPlainLineBreak = !includeNewlineCharacters && !afterPlainLineBreak;
				}
				else
				{
					result.AppendLine(PCS[currentByte]);
					nextExpectedNewline = NewlineMode.Feed;
					afterPlainLineBreak = false;
				}
			}
			else if (PCS[currentByte] == null)
			{
				afterPlainLineBreak = false;
				result.Append("\\!" + currentByte.ToHexString());
			}
			else
			{
				afterPlainLineBreak = false;
				result.Append(PCS[currentByte]);
			}
			if (length == 1)
			{
				break;
			}
			if ((currentByte == Escape || currentByte == DynamicEscape || currentByte == ButtonEscape || currentByte == SpecialCharacterEscape) && i < length - 1)
			{
				result.Append(data[startIndex + i + 1].ToString("X2"));
				i++;
			}
			if (currentByte == FunctionEscape && i < length - 1)
			{
				int escapeLength = GetLengthForControlCode(data[startIndex + i + 1]);
				for (int j = 0; j < escapeLength && i + 1 + j < length; j++)
				{
					result.Append(data[startIndex + i + 1 + j].ToString("X2"));
				}
				i += escapeLength;
			}
			if (currentByte == byte.MaxValue)
			{
				break;
			}
		}
		return result.ToString();
	}

	public static List<byte> Convert(string input)
	{
		bool containsBadCharacters;
		return Convert(input, out containsBadCharacters);
	}

	public static List<byte> Convert(string input, out bool containsBadCharacters)
	{
		return Convert(input, string.Empty, out containsBadCharacters);
	}

	public static List<byte> Convert(string input, string macroSet, out bool containsBadCharacters)
	{
		if (input.StartsWith("\""))
		{
			input = input.Substring(1);
		}
		List<byte> result = new List<byte>();
		containsBadCharacters = false;
		NewlineMode lastNewLine = NewlineMode.None;
		NewlineMode nextNewline = NewlineMode.Wrap;
		int escapeLineBreaks = 0;
		if (!TextMacros.TryGetValue(macroSet, out IReadOnlyDictionary<string, byte[]> textMacros))
		{
			textMacros = null;
		}
		int index = 0;
		while (index < input.Length)
		{
			bool foundMatch = false;
			if (input[index] == '[' && textMacros != null)
			{
				int closeMacro = input.Substring(index).IndexOf(']') + index;
				if (closeMacro > index)
				{
					string candidate = input.Substring(index, closeMacro + 1 - index);
					if (textMacros.TryGetValue(candidate, out var bytes))
					{
						index += candidate.Length;
						result.AddRange(bytes);
						continue;
					}
				}
			}
			if (index < input.Length - 4 && input[index] == '\\' && input[index + 1] == '!')
			{
				if (new string(new char[2]
				{
					input[index + 2],
					input[index + 3]
				}).TryParseHex(out var value))
				{
					result.Add((byte)value);
				}
				else
				{
					result.Add(0);
				}
				index += 4;
				continue;
			}
			if (index < input.Length)
			{
				bool isNewline = string.CompareOrdinal(input, index, Environment.NewLine, 0, Environment.NewLine.Length) == 0;
				if (isNewline && nextNewline == NewlineMode.Explicit && escapeLineBreaks > 0)
				{
					index += Environment.NewLine.Length;
					escapeLineBreaks--;
					if (escapeLineBreaks == 0)
					{
						nextNewline = ((lastNewLine == NewlineMode.Paragraph) ? NewlineMode.Wrap : NewlineMode.Feed);
					}
					continue;
				}
				if (isNewline)
				{
					if (string.CompareOrdinal(input, index, doubleNewline, 0, doubleNewline.Length) == 0)
					{
						lastNewLine = NewlineMode.Paragraph;
						nextNewline = NewlineMode.Wrap;
						result.Add(251);
						index += doubleNewline.Length;
					}
					else if (nextNewline == NewlineMode.Wrap)
					{
						lastNewLine = NewlineMode.Wrap;
						nextNewline = NewlineMode.Feed;
						result.Add(254);
						index += Environment.NewLine.Length;
					}
					else
					{
						lastNewLine = NewlineMode.Feed;
						nextNewline = NewlineMode.Feed;
						result.Add(250);
						index += Environment.NewLine.Length;
					}
					continue;
				}
			}
			for (int i = 0; i < 256; i++)
			{
				if (PCS[i] == null)
				{
					continue;
				}
				string checkCharacter = PCS[i];
				if (input.Length < index + checkCharacter.Length)
				{
					continue;
				}
				string checkInput = input.Substring(index, checkCharacter.Length);
				if (checkCharacter.Length > 0 && checkCharacter[0] == '\\' && !ValidInProgressEscapes.Contains(checkInput))
				{
					checkCharacter = checkCharacter.ToUpper();
					checkInput = checkInput.ToUpper();
				}
				if (checkInput != checkCharacter)
				{
					continue;
				}
				if (i != 255 || index == input.Length - 1)
				{
					result.Add((byte)i);
				}
				index += PCS[i].Length - 1;
				if ((i == Escape || i == DynamicEscape || i == ButtonEscape || i == SpecialCharacterEscape) && input.Length > index + 2)
				{
					if (byte.TryParse(input.Substring(index + 1, 2), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var parsed))
					{
						result.Add(parsed);
					}
					index += 2;
				}
				if (i == FunctionEscape && input.Length > index + 2)
				{
					if (byte.TryParse(input.Substring(index + 1, 2), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var parsed2))
					{
						int extraEscapedBytesCount = GetLengthForControlCode(parsed2);
						result.Add(parsed2);
						for (int j = 1; j < extraEscapedBytesCount; j++)
						{
							if (input.Length > index + 4 && byte.TryParse(input.Substring(index + 3, 2), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out parsed2))
							{
								result.Add(parsed2);
							}
							index += 2;
						}
					}
					index += 2;
				}
				if (i == 250 || i == 251 || i == 254)
				{
					nextNewline = NewlineMode.Explicit;
					escapeLineBreaks = ((i != 251) ? 1 : 2);
					lastNewLine = i switch
					{
						250 => NewlineMode.Feed, 
						251 => NewlineMode.Paragraph, 
						254 => NewlineMode.Wrap, 
						_ => NewlineMode.None, 
					};
				}
				else if (nextNewline == NewlineMode.Explicit)
				{
					nextNewline = ((lastNewLine == NewlineMode.Paragraph) ? NewlineMode.Wrap : NewlineMode.Feed);
				}
				foundMatch = true;
				break;
			}
			containsBadCharacters |= !foundMatch;
			index++;
		}
		if (result.Count == 0 || result[result.Count - 1] != byte.MaxValue)
		{
			result.Add(byte.MaxValue);
		}
		return result;
	}

	/// <summary>
	/// Figure out the length of a string starting at a given location in the data.
	/// If the data doesn't represent a string, return -1.
	/// </summary>
	public static int ReadString(IReadOnlyList<byte> data, int start, bool allowCharacterRepeates, int maxLength = int.MaxValue)
	{
		int length = 0;
		byte recent = data[start];
		int repeatCount = 0;
		int spacesCount = 0;
		for (; start + length < data.Count && length <= maxLength; length++)
		{
			if (data[start + length] == recent)
			{
				repeatCount++;
			}
			else
			{
				repeatCount = 1;
				recent = data[start + length];
			}
			if (data[start + length] == 0)
			{
				spacesCount++;
			}
			if (repeatCount > 3 && !allowCharacterRepeates)
			{
				return -1;
			}
			if (PCS[recent] == null)
			{
				return -1;
			}
			if (data[start + length] == byte.MaxValue)
			{
				if (spacesCount * 2 > length + 1 && spacesCount != length)
				{
					return -1;
				}
				return length + 1;
			}
			if (data[start + length] == Escape)
			{
				length++;
			}
			else if (data[start + length] == DynamicEscape)
			{
				length++;
			}
			else if (data[start + length] == ButtonEscape)
			{
				length++;
			}
			else if (data[start + length] == SpecialCharacterEscape)
			{
				length++;
			}
			else if (data[start + length] == FunctionEscape)
			{
				if (start + length + 1 >= data.Count)
				{
					return -1;
				}
				length += GetLengthForControlCode(data[start + length + 1]);
			}
		}
		return -1;
	}

	public static IReadOnlyList<TextSegment> GetOverflow(IReadOnlyDictionary<string, byte[]> textMacros, int[] fontWidth, ReadOnlySpan<char> input, int maxWidth)
	{
		List<TextSegment> results = new List<TextSegment>();
		int currentLineWidth = 0;
		_ = input.Length;
		ReadOnlySpan<char> readOnlySpan;
		if (input.StartsWith("\""))
		{
			readOnlySpan = input;
			input = readOnlySpan.Slice(1, readOnlySpan.Length - 1);
		}
		int lineNumber = 0;
		int lineStart = 0;
		int index = 0;
		while (index < input.Length)
		{
			int initialIndex = index;
			int num;
			if (input[index] == '[' && textMacros != null)
			{
				readOnlySpan = input;
				num = index;
				int closeMacro = readOnlySpan.Slice(num, readOnlySpan.Length - num).IndexOf(']') + index;
				if (closeMacro > index)
				{
					readOnlySpan = input.Slice(index, closeMacro + 1 - index);
					string candidate = readOnlySpan.ToString();
					if (textMacros.TryGetValue(candidate, out byte[] _))
					{
						index += candidate.Length;
						if (candidate.IsAny("[player]", "[rival]", "[buffer1]", "[buffer2]", "[buffer3]"))
						{
							currentLineWidth += 54;
						}
						continue;
					}
				}
			}
			if (index < input.Length - 4 && input[index] == '\\' && input[index + 1] == '!')
			{
				new string(new char[2]
				{
					input[index + 2],
					input[index + 3]
				});
				currentLineWidth += 6;
				index += 4;
				continue;
			}
			readOnlySpan = input;
			num = index;
			if (readOnlySpan.Slice(num, readOnlySpan.Length - num).StartsWith(Environment.NewLine))
			{
				currentLineWidth = 0;
				lineNumber++;
				index += Environment.NewLine.Length;
				lineStart = index;
				continue;
			}
			for (int i = 0; i < 256; i++)
			{
				if (PCS[i] == null)
				{
					continue;
				}
				string checkCharacter = PCS[i];
				if (input.Length < index + checkCharacter.Length)
				{
					continue;
				}
				readOnlySpan = input.Slice(index, checkCharacter.Length);
				string checkInput = readOnlySpan.ToString();
				if (checkCharacter.Length > 0 && checkCharacter[0] == '\\' && !ValidInProgressEscapes.Contains(checkInput))
				{
					checkCharacter = checkCharacter.ToUpper();
					checkInput = checkInput.ToUpper();
				}
				if (checkInput != checkCharacter)
				{
					continue;
				}
				index += PCS[i].Length - 1;
				if (i == 250 || i == 251 || i == 254)
				{
					currentLineWidth = 0;
					break;
				}
				if ((i == Escape || i == DynamicEscape || i == ButtonEscape || i == SpecialCharacterEscape) && input.Length > index + 2)
				{
					if (byte.TryParse(input.Slice(index + 1, 2), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var _))
					{
						currentLineWidth += 6;
					}
					index += 2;
					break;
				}
				if (i != FunctionEscape || input.Length <= index + 2)
				{
					currentLineWidth = ((fontWidth.Length <= i) ? (currentLineWidth + 6) : (currentLineWidth + fontWidth[i]));
					break;
				}
				if (byte.TryParse(input.Slice(index + 1, 2), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var parsed2))
				{
					int extraEscapedBytesCount = GetLengthForControlCode(parsed2);
					for (int j = 1; j < extraEscapedBytesCount; j++)
					{
						index += 2;
					}
				}
				index += 2;
				break;
			}
			index++;
			if (currentLineWidth <= maxWidth)
			{
				continue;
			}
			int start = initialIndex - lineStart;
			if (results.Count > 0)
			{
				if (results[results.Count - 1].Line == lineNumber)
				{
					start = results[results.Count - 1].Start;
					results.RemoveAt(results.Count - 1);
				}
			}
			results.Add(new TextSegment(lineNumber, start, index - lineStart - start, SegmentType.Warning));
		}
		return results;
	}

	private static string FindMacro(IReadOnlyList<IReadOnlyDictionary<string, byte[]>> macrosIndex, IReadOnlyList<byte> data, int index)
	{
		if (!index.InRange(0, data.Count))
		{
			return null;
		}
		IReadOnlyDictionary<string, byte[]> macros = macrosIndex[data[index]];
		if (macros == null)
		{
			return null;
		}
		foreach (KeyValuePair<string, byte[]> kvp in macros)
		{
			bool matches = true;
			for (int i = 0; (i < kvp.Value.Length) & matches; i++)
			{
				matches = data.Count > index + i && kvp.Value[i] == data[index + i];
			}
			if (matches)
			{
				return kvp.Key;
			}
		}
		return null;
	}

	private static int GetLengthForControlCode(byte code)
	{
		if (ControlCodeLengths.TryGetValue(code, out var length))
		{
			return length;
		}
		if (code > 20)
		{
			return 1;
		}
		return 2;
	}

	public static bool IsEscaped(IReadOnlyList<byte> data, int index)
	{
		if (index == 0)
		{
			return false;
		}
		if (data[index - 1].IsAny(Escape, DynamicEscape, ButtonEscape, SpecialCharacterEscape, FunctionEscape))
		{
			return true;
		}
		if (index == 1)
		{
			return false;
		}
		for (int codeDist = 2; codeDist <= 4; codeDist++)
		{
			if (index >= codeDist && data[index - codeDist] == FunctionEscape && GetLengthForControlCode(data[index - codeDist + 1]) >= codeDist)
			{
				return true;
			}
		}
		return false;
	}

	private static void Fill(string[] array, string characters, int startIndex)
	{
		if (characters.Contains(" "))
		{
			string[] array2 = characters.Split(' ');
			foreach (string part in array2)
			{
				array[startIndex] = part;
				startIndex++;
			}
		}
		else
		{
			for (int j = 0; j < characters.Length; j++)
			{
				array[startIndex + j] = characters.Substring(j, 1);
			}
		}
	}
}
