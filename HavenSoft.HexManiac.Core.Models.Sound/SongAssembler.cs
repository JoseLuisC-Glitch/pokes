using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// A small GNU-assembler compatible assembler for mid2agb .s song files (the format Sappy's "Assemble Song" reads).
/// Supports labels, .equ/.set, .byte/.hword/.word, .align, .global, .include (MPlayDef.s is built in) and arithmetic expressions.
/// </summary>
public class SongAssembler
{
	public class Result
	{
		public byte[] Bytes { get; init; }

		public int HeaderOffset { get; init; }

		public string Error { get; init; }

		public IReadOnlyList<string> UndefinedSymbols { get; init; } = Array.Empty<string>();

		public bool Success => Error == null;

		public string SongName { get; init; }

		/// <summary>The symbol in the header's voicegroup word when the file leaves it undefined (the symbol the Sound tab replaces by the chosen voicegroup), otherwise null.</summary>
		public string VoicegroupSymbol { get; init; }
	}

	private class Item
	{
		public int Line;

		public string Directive;

		public List<string> Args = new List<string>();

		public int Offset;

		public int Size;
	}

	private class ExpressionParser
	{
		private readonly string text;

		private readonly Func<string, long> resolve;

		private int position;

		public ExpressionParser(string text, Func<string, long> resolve)
		{
			this.text = text;
			this.resolve = resolve;
		}

		public long Parse()
		{
			long result = ParseOr();
			SkipSpace();
			if (position < text.Length)
			{
				throw new InvalidOperationException($"Unexpected '{text.Substring(position)}' in expression '{text}'.");
			}
			return result;
		}

		private void SkipSpace()
		{
			while (position < text.Length && char.IsWhiteSpace(text[position]))
			{
				position++;
			}
		}

		private bool Accept(string token)
		{
			SkipSpace();
			if (string.CompareOrdinal(text, position, token, 0, token.Length) == 0)
			{
				position += token.Length;
				return true;
			}
			return false;
		}

		private long ParseOr()
		{
			long left = ParseXor();
			while (true)
			{
				SkipSpace();
				if (position >= text.Length || text[position] != '|' || (position + 1 < text.Length && text[position + 1] == '|'))
				{
					break;
				}
				position++;
				left |= ParseXor();
			}
			return left;
		}

		private long ParseXor()
		{
			long left = ParseAnd();
			while (Accept("^"))
			{
				left ^= ParseAnd();
			}
			return left;
		}

		private long ParseAnd()
		{
			long left = ParseShift();
			while (true)
			{
				SkipSpace();
				if (position >= text.Length || text[position] != '&' || (position + 1 < text.Length && text[position + 1] == '&'))
				{
					break;
				}
				position++;
				left &= ParseShift();
			}
			return left;
		}

		private long ParseShift()
		{
			long left = ParseAdditive();
			while (true)
			{
				if (Accept("<<"))
				{
					left <<= (int)ParseAdditive();
					continue;
				}
				if (!Accept(">>"))
				{
					break;
				}
				left >>= (int)ParseAdditive();
			}
			return left;
		}

		private long ParseAdditive()
		{
			long left = ParseMultiplicative();
			while (true)
			{
				if (Accept("+"))
				{
					left += ParseMultiplicative();
					continue;
				}
				if (!Accept("-"))
				{
					break;
				}
				left -= ParseMultiplicative();
			}
			return left;
		}

		private long ParseMultiplicative()
		{
			long left = ParseUnary();
			while (true)
			{
				if (Accept("*"))
				{
					left *= ParseUnary();
					continue;
				}
				if (Accept("/"))
				{
					long right = ParseUnary();
					if (right == 0L)
					{
						throw new InvalidOperationException("Division by zero.");
					}
					left /= right;
					continue;
				}
				if (!Accept("%"))
				{
					break;
				}
				long right2 = ParseUnary();
				if (right2 == 0L)
				{
					throw new InvalidOperationException("Division by zero.");
				}
				left %= right2;
			}
			return left;
		}

		private long ParseUnary()
		{
			if (Accept("-"))
			{
				return -ParseUnary();
			}
			if (Accept("+"))
			{
				return ParseUnary();
			}
			if (Accept("~"))
			{
				return ~ParseUnary();
			}
			if (Accept("!"))
			{
				return (ParseUnary() == 0L) ? 1 : 0;
			}
			if (Accept("("))
			{
				long result = ParseOr();
				if (!Accept(")"))
				{
					throw new InvalidOperationException("Missing ')' in expression '" + text + "'.");
				}
				return result;
			}
			SkipSpace();
			int start = position;
			if (position < text.Length && (char.IsLetterOrDigit(text[position]) || text[position] == '_' || text[position] == '.' || text[position] == '$' || text[position] == '\''))
			{
				if (text[position] == '\'' && position + 2 < text.Length && text[position + 2] == '\'')
				{
					position += 3;
					return text[start + 1];
				}
				while (position < text.Length && (char.IsLetterOrDigit(text[position]) || text[position] == '_' || text[position] == '.' || text[position] == '$'))
				{
					position++;
				}
				string token = text.Substring(start, position - start);
				if (char.IsDigit(token[0]))
				{
					if (TryParseNumber(token, out var number))
					{
						return number;
					}
					throw new InvalidOperationException("'" + token + "' is not a valid number.");
				}
				return resolve(token);
			}
			throw new InvalidOperationException((position >= text.Length) ? ("Expression '" + text + "' ended unexpectedly.") : $"Unexpected '{text[position]}' in expression '{text}'.");
		}
	}

	private readonly Dictionary<string, string> equates = new Dictionary<string, string>();

	private readonly Dictionary<string, int> labels = new Dictionary<string, int>();

	private readonly Dictionary<string, int> externals = new Dictionary<string, int>();

	private readonly HashSet<string> undefined = new HashSet<string>();

	private readonly List<Item> items = new List<Item>();

	private readonly List<string> globals = new List<string>();

	private readonly HashSet<string> evaluating = new HashSet<string>();

	private int baseAddress;

	public static readonly string[] IgnoredDirectives = new string[17]
	{
		".include", ".section", ".text", ".data", ".rodata", ".end", ".arm", ".thumb", ".syntax", ".type",
		".size", ".file", ".ident", ".cpu", ".fpu", ".eabi_attribute", ".p2align"
	};

	/// <summary>
	/// Assemble the file as if it were placed at the given ROM address (used for absolute .word pointers).
	/// </summary>
	public static Result Assemble(string text, int baseAddress, IReadOnlyDictionary<string, int> externalSymbols = null)
	{
		SongAssembler assembler = new SongAssembler();
		if (externalSymbols != null)
		{
			foreach (KeyValuePair<string, int> pair in externalSymbols)
			{
				assembler.externals[pair.Key] = pair.Value;
			}
		}
		return assembler.Run(text, baseAddress);
	}

	private Result Run(string text, int baseAddress)
	{
		this.baseAddress = baseAddress;
		string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
		int offset = 0;
		for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
		{
			string line = StripComment(lines[lineIndex]);
			if (string.IsNullOrWhiteSpace(line))
			{
				continue;
			}
			while (true)
			{
				string trimmed = line.TrimStart();
				int colon = trimmed.IndexOf(':');
				if (colon <= 0)
				{
					break;
				}
				string candidate = trimmed.Substring(0, colon).Trim();
				if (!IsSymbol(candidate))
				{
					break;
				}
				if (labels.ContainsKey(candidate))
				{
					return Fail($"Line {lineIndex + 1}: label '{candidate}' is defined twice.");
				}
				labels[candidate] = offset;
				line = trimmed.Substring(colon + 1);
			}
			line = line.Trim();
			if (line.Length == 0)
			{
				continue;
			}
			int space = line.IndexOfAny(new char[2] { ' ', '\t' });
			string directive;
			string rest;
			if (space < 0)
			{
				directive = line;
				rest = string.Empty;
			}
			else
			{
				directive = line.Substring(0, space);
				rest = line.Substring(space + 1).Trim();
			}
			string lower = directive.ToLowerInvariant();
			switch (lower)
			{
			case ".equ":
			case ".set":
			case ".equiv":
			{
				int comma = rest.IndexOf(',');
				if (comma < 0)
				{
					return Fail($"Line {lineIndex + 1}: expected '.equ name, value'.");
				}
				string name = rest.Substring(0, comma).Trim();
				if (!IsSymbol(name))
				{
					return Fail($"Line {lineIndex + 1}: '{name}' is not a valid symbol name.");
				}
				equates[name] = rest.Substring(comma + 1).Trim();
				continue;
			}
			}
			if (!lower.StartsWith(".") && rest.StartsWith("="))
			{
				if (!IsSymbol(directive))
				{
					return Fail($"Line {lineIndex + 1}: '{directive}' is not a valid symbol name.");
				}
				equates[directive] = rest.Substring(1).Trim();
				continue;
			}
			switch (lower)
			{
			case ".global":
			case ".globl":
				foreach (string name2 in SplitArgs(rest))
				{
					globals.Add(name2.Trim());
				}
				continue;
			case ".byte":
			case ".hword":
			case ".2byte":
			case ".short":
			case ".word":
			case ".4byte":
			case ".int":
			case ".long":
			{
				List<string> args = SplitArgs(rest);
				if (args.Count == 0)
				{
					return Fail($"Line {lineIndex + 1}: {directive} needs a value.");
				}
				int num;
				switch (lower)
				{
				default:
					num = 4;
					break;
				case ".hword":
				case ".2byte":
				case ".short":
					num = 2;
					break;
				case ".byte":
					num = 1;
					break;
				}
				int size = num;
				Item item = new Item
				{
					Line = lineIndex + 1,
					Directive = size switch
					{
						2 => ".hword", 
						1 => ".byte", 
						_ => ".word", 
					},
					Args = args,
					Offset = offset,
					Size = size * args.Count
				};
				items.Add(item);
				offset += item.Size;
				continue;
			}
			case ".align":
			case ".balign":
			{
				if (!TryParseNumber(rest.Trim(), out var amount))
				{
					return Fail($"Line {lineIndex + 1}: {directive} needs a number.");
				}
				int alignment = (int)((lower == ".align") ? (1 << (int)amount) : amount);
				if (alignment <= 0 || alignment > 4096)
				{
					return Fail($"Line {lineIndex + 1}: bad alignment.");
				}
				int padding = (alignment - offset % alignment) % alignment;
				if (padding > 0)
				{
					items.Add(new Item
					{
						Line = lineIndex + 1,
						Directive = ".align",
						Offset = offset,
						Size = padding
					});
				}
				offset += padding;
				continue;
			}
			case ".space":
			case ".skip":
			case ".zero":
			{
				if (!TryParseNumber(SplitArgs(rest)[0].Trim(), out var amount2))
				{
					return Fail($"Line {lineIndex + 1}: {directive} needs a number.");
				}
				items.Add(new Item
				{
					Line = lineIndex + 1,
					Directive = ".align",
					Offset = offset,
					Size = (int)amount2
				});
				offset += (int)amount2;
				continue;
			}
			}
			if (!Enumerable.Contains(IgnoredDirectives, lower))
			{
				if (lower.StartsWith("."))
				{
					return Fail($"Line {lineIndex + 1}: unsupported directive '{directive}'.");
				}
				return Fail($"Line {lineIndex + 1}: unexpected text '{line}'.");
			}
		}
		byte[] bytes = new byte[offset];
		foreach (Item item2 in items)
		{
			if (item2.Directive == ".align")
			{
				continue;
			}
			int size2 = item2.Size / item2.Args.Count;
			for (int i = 0; i < item2.Args.Count; i++)
			{
				if (!TryEvaluate(item2.Args[i], out long value, out string error))
				{
					if (undefined.Count <= 0)
					{
						return Fail($"Line {item2.Line}: {error}");
					}
				}
				else
				{
					for (int b = 0; b < size2; b++)
					{
						bytes[item2.Offset + i * size2 + b] = (byte)(value >> 8 * b);
					}
				}
			}
		}
		if (undefined.Count > 0)
		{
			return new Result
			{
				Error = "Undefined symbol(s): " + string.Join(", ", undefined.OrderBy((string s) => s)),
				UndefinedSymbols = undefined.OrderBy((string s) => s).ToList(),
				VoicegroupSymbol = FindVoicegroupSymbol()
			};
		}
		string songName = globals.LastOrDefault(labels.ContainsKey);
		if (songName == null)
		{
			songName = (from pair in labels
				orderby pair.Value descending
				select pair.Key).FirstOrDefault();
		}
		if (songName == null)
		{
			return Fail("Could not find the song header label (expected a .global symbol).");
		}
		int header = labels[songName];
		if (header + 8 > bytes.Length)
		{
			return Fail("The song header '" + songName + "' is too short.");
		}
		int trackCount = bytes[header];
		if (trackCount > 16 || header + 8 + 4 * trackCount > bytes.Length)
		{
			return Fail($"The song header '{songName}' has an invalid track count ({trackCount}).");
		}
		return new Result
		{
			Bytes = bytes,
			HeaderOffset = header,
			SongName = songName
		};
	}

	private Result Fail(string error)
	{
		return new Result
		{
			Error = error
		};
	}

	/// <summary>
	/// The undefined symbol that the voicegroup word of the song header (the word after the four bytes of counts, priority and reverb) is made of, following .equ aliases:
	/// "test_grp" in ".word test_grp" with ".equ test_grp, voicegroup000" gives "voicegroup000". Null if that word is a number or a defined symbol, or the header is not found.
	/// </summary>
	private string FindVoicegroupSymbol()
	{
		string songName = globals.LastOrDefault(labels.ContainsKey) ?? (from pair in labels
			orderby pair.Value descending
			select pair.Key).FirstOrDefault();
		if (songName == null)
		{
			return null;
		}
		int word = labels[songName] + 4;
		foreach (Item item in items)
		{
			if (item.Directive != ".word" || word < item.Offset || word >= item.Offset + item.Size || (word - item.Offset) % 4 != 0)
			{
				continue;
			}
			string name = item.Args[(word - item.Offset) / 4].Trim();
			for (int hops = 0; hops < 16; hops++)
			{
				if (!equates.TryGetValue(name, out string expression))
				{
					break;
				}
				if (!IsSymbol(expression.Trim()))
				{
					break;
				}
				name = expression.Trim();
			}
			return undefined.Contains(name) ? name : null;
		}
		return null;
	}

	private static string StripComment(string line)
	{
		StringBuilder sb = new StringBuilder();
		bool inString = false;
		for (int i = 0; i < line.Length; i++)
		{
			char c = line[i];
			if (c == '"')
			{
				inString = !inString;
			}
			if ((!inString && (c == '@' || c == ';' || (c == '#' && i == 0))) || (!inString && c == '/' && i + 1 < line.Length && line[i + 1] == '/'))
			{
				break;
			}
			sb.Append(c);
		}
		return sb.ToString();
	}

	private static bool IsSymbol(string text)
	{
		if (string.IsNullOrEmpty(text))
		{
			return false;
		}
		if (!char.IsLetter(text[0]) && text[0] != '_' && text[0] != '.' && text[0] != '$')
		{
			return false;
		}
		return Enumerable.All(text, (char c) => char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '$');
	}

	private static List<string> SplitArgs(string text)
	{
		List<string> result = new List<string>();
		int depth = 0;
		StringBuilder current = new StringBuilder();
		foreach (char c in text)
		{
			if (c == '(')
			{
				depth++;
			}
			if (c == ')')
			{
				depth--;
			}
			if (c == ',' && depth == 0)
			{
				result.Add(current.ToString().Trim());
				current.Clear();
			}
			else
			{
				current.Append(c);
			}
		}
		if (current.ToString().Trim().Length > 0)
		{
			result.Add(current.ToString().Trim());
		}
		return result;
	}

	private static bool TryParseNumber(string text, out long value)
	{
		value = 0L;
		text = text.Trim();
		if (text.Length == 0)
		{
			return false;
		}
		if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
		{
			return long.TryParse(text.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
		}
		if (text.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
		{
			try
			{
				value = Convert.ToInt64(text.Substring(2), 2);
				return true;
			}
			catch
			{
				return false;
			}
		}
		if (text.Length > 1 && text[0] == '0' && text.All(char.IsDigit))
		{
			try
			{
				value = Convert.ToInt64(text, 8);
				return true;
			}
			catch
			{
				return false;
			}
		}
		if (text.EndsWith("'") && text.StartsWith("'") && text.Length == 3)
		{
			value = text[1];
			return true;
		}
		return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
	}

	public bool TryEvaluate(string expression, out long value, out string error)
	{
		value = 0L;
		error = null;
		try
		{
			ExpressionParser parser = new ExpressionParser(expression, ResolveSymbol);
			value = parser.Parse();
			return true;
		}
		catch (Exception ex)
		{
			error = ex.Message;
			return false;
		}
	}

	private long ResolveSymbol(string name)
	{
		if (labels.TryGetValue(name, out var offset))
		{
			return offset + baseAddress;
		}
		if (equates.TryGetValue(name, out string expression))
		{
			if (!evaluating.Add(name))
			{
				throw new InvalidOperationException("Symbol '" + name + "' is defined in terms of itself.");
			}
			try
			{
				return new ExpressionParser(expression, ResolveSymbol).Parse();
			}
			finally
			{
				evaluating.Remove(name);
			}
		}
		if (externals.TryGetValue(name, out var external))
		{
			return external;
		}
		if (MPlayDef.Symbols.TryGetValue(name, out var builtin))
		{
			return builtin;
		}
		if (name == ".")
		{
			return baseAddress;
		}
		undefined.Add(name);
		throw new InvalidOperationException("Undefined symbol '" + name + "'.");
	}
}
