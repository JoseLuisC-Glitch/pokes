using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace HavenSoft.HexManiac.Core.Models.Code;

public abstract class ScriptLine : IScriptLine
{
	private readonly List<string> documentation = new List<string>();

	private readonly IReadOnlyList<int> matchingGames;

	public const string Hex = "0123456789ABCDEF";

	public IReadOnlyList<IScriptArg> Args { get; }

	public IReadOnlyList<byte> LineCode { get; }

	public string LineCommand { get; }

	public IReadOnlyList<string> Documentation => documentation;

	public string Usage { get; }

	public virtual bool IsEndingCommand { get; }

	/// <param name="destinationLengths">If this line contains pointers, calculate the pointer data's lengths and include here.</param>
	public int CompiledByteLength(IDataModel model, int start, IDictionary<int, int> destinationLengths)
	{
		int length = LineCode.Count;
		foreach (IScriptArg arg in Args)
		{
			if (arg.Type == ArgType.Pointer)
			{
				int destination = model.ReadPointer(start + length);
				if (destinationLengths != null && !destinationLengths.ContainsKey(destination))
				{
					int argLength = ScriptParser.GetArgLength(model, arg, start + length, destinationLengths);
					if (argLength > 0)
					{
						destinationLengths[destination] = argLength;
					}
				}
			}
			length += arg.Length(model, start + length);
		}
		return length;
	}

	public int CompiledByteLength(IDataModel model, string line)
	{
		int length = LineCode.Count;
		string[] tokens = line.Trim().Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < Args.Count; i++)
		{
			if (Args[i] is ScriptArg sarg)
			{
				length += sarg.Length(null, -1);
			}
			if (Args[i] is ArrayArg aarg)
			{
				length += aarg.ConvertMany(model, tokens.Skip(i + 1)).Count() * aarg.TokenLength + 1;
			}
		}
		return length;
	}

	public ScriptLine(string engineLine)
	{
		string[] docSplit = engineLine.Split(new char[1] { '#' }, 2);
		if (docSplit.Length > 1)
		{
			documentation.Add("#" + docSplit[1]);
		}
		engineLine = docSplit[0].Trim();
		matchingGames = ExtractMatchingGames(ref engineLine);
		Usage = engineLine.Split(new char[1] { ' ' }, 2).Last();
		string[] usageTokens = Usage.Split(" ", StringSplitOptions.RemoveEmptyEntries);
		Usage = usageTokens[0] + " " + " ".Join(usageTokens.Skip(1).Select((string t) =>
		{
			int num2;
			if (t.StartsWith('['))
			{
				num2 = (t.EndsWith(']') ? 1 : 0);
				if (num2 != 0)
				{
					t = t.Substring(1, t.Length - 2);
				}
			}
			else
			{
				num2 = 0;
			}
			t = t.Split(".:|<".ToCharArray())[0];
			if (num2 != 0)
			{
				t = "[" + t + "]";
			}
			return t;
		}));
		string[] array = engineLine.Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		List<byte> lineCode = new List<byte>();
		List<IScriptArg> args = new List<IScriptArg>();
		string[] array2 = array;
		foreach (string token in array2)
		{
			if (token.Length == 2 && token.All("0123456789ABCDEFabcdef".Contains))
			{
				lineCode.Add(byte.Parse(token, NumberStyles.HexNumber));
			}
			else if (token.StartsWith("[") && token.EndsWith("]"))
			{
				string content = token.Substring(1, token.Length - 2);
				args.Add(new ArrayArg(content));
			}
			else if (ScriptArg.IsValidToken(token) && !IsDottedCommandName(token, LineCommand, args.Count, lineCode.Count))
			{
				args.Add(new ScriptArg(token));
			}
			else
			{
				LineCommand = token;
			}
		}
		LineCode = lineCode;
		Args = args;
	}

	/// <summary>
	/// A command name may contain a dot ("createmon.native"), but a dot also marks a one-byte argument ("slot.").
	/// The command is always the first word after the code bytes and before the first argument, and it never has argument decorations like ':' or '&lt;&gt;'.
	/// Without this, such a line had no name at all (null), and scanning a script for its length threw a NullReferenceException.
	/// </summary>
	private static bool IsDottedCommandName(string token, string commandSoFar, int argCount, int codeLength)
	{
		if (commandSoFar != null || argCount > 0 || codeLength == 0)
		{
			return false;
		}
		if (token.IndexOfAny(new char[4] { ':', '<', '>', '|' }) == -1 && token.Trim('.').Length > 0)
		{
			return !token.EndsWith(".");
		}
		return false;
	}

	public static IReadOnlyList<int> ExtractMatchingGames(ref string line)
	{
		if (!line.StartsWith("["))
		{
			return null;
		}
		int gamesEnd = line.IndexOf("]");
		if (gamesEnd == -1)
		{
			return null;
		}
		string text = line.Substring(1, gamesEnd - 1);
		line = line.Substring(gamesEnd + 1).TrimStart();
		return text.Split("_").Select(ConvertAscii).ToList();
	}

	public static IReadOnlyList<string> GetMatchingGames(IScriptLine line)
	{
		return new string[5] { "AXVE", "AXPE", "BPRE", "BPGE", "BPEE" }.Where((string name) => line.MatchesGame(ConvertAscii(name))).ToList();
	}

	public static int ConvertAscii(string letters)
	{
		return letters.Reverse().Aggregate(0, (int current, char letter) => (current << 8) | (byte)letter);
	}

	public bool MatchesGame(int game)
	{
		return matchingGames?.Contains(game) ?? true;
	}

	public void AddDocumentation(string doc)
	{
		documentation.Add(doc);
	}

	public bool PartialMatchLine(string line)
	{
		return LineCommand.MatchesPartial(line.Split(' ')[0]);
	}

	public bool Matches(int gameCodeHash, IReadOnlyList<byte> data, int index)
	{
		if (index + LineCode.Count >= data.Count)
		{
			return false;
		}
		if (MatchesGame(gameCodeHash))
		{
			bool result = true;
			int i = 0;
			while (result && i < LineCode.Count)
			{
				result = data[index + i] == LineCode[i];
				i++;
			}
			return result;
		}
		return false;
	}

	public bool CanCompile(string line)
	{
		if (!(line + " ").StartsWith(LineCommand + " ", StringComparison.CurrentCultureIgnoreCase))
		{
			return false;
		}
		if (LineCode.Count == 1)
		{
			return true;
		}
		List<string> tokens = Tokenize(line).ToList();
		if (tokens.Count < LineCode.Count)
		{
			return false;
		}
		tokens.RemoveAt(0);
		for (int i = 1; i < LineCode.Count; i++)
		{
			if (!byte.TryParse(tokens[0], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var value))
			{
				return false;
			}
			if (value != LineCode[i])
			{
				return false;
			}
			tokens.RemoveAt(0);
		}
		return true;
	}

	public string ErrorCheck(string scriptLine, out string[] tokens)
	{
		tokens = Tokenize(scriptLine);
		if (!tokens[0].Equals(LineCommand, StringComparison.CurrentCultureIgnoreCase))
		{
			throw new ArgumentException($"Command {LineCommand} was expected, but received {tokens[0]} instead.");
		}
		string commandText = LineCommand;
		for (int i = 1; i < LineCode.Count; i++)
		{
			commandText = commandText + " " + LineCode[i].ToString("X2");
		}
		int fillerCount = Enumerable.Count(Args, (IScriptArg arg) => arg.Name == "filler");
		for (int i2 = 0; i2 < fillerCount; i2++)
		{
			if (tokens.Length < Args.Count + LineCode.Count)
			{
				tokens = tokens.Append("0").ToArray();
			}
		}
		if (Args.Count > 0 && Args.Last() is ArrayArg)
		{
			if (Args.Count > tokens.Length)
			{
				return $"Command {commandText} expects {Args.Count} arguments, but received {tokens.Length - LineCode.Count} instead.";
			}
		}
		else if (Args.Count != tokens.Length - LineCode.Count)
		{
			return $"Command {commandText} expects {Args.Count} arguments, but received {tokens.Length - LineCode.Count} instead.";
		}
		return null;
	}

	public string Compile(IDataModel model, int start, string scriptLine, LabelLibrary labels, out byte[] result)
	{
		result = null;
		string error = ErrorCheck(scriptLine, out string[] tokens);
		if (error != null)
		{
			return error;
		}
		List<byte> results = new List<byte>(LineCode);
		start += LineCode.Count;
		for (int i = 0; i < Args.Count; i++)
		{
			if (Args[i] is ScriptArg scriptArg)
			{
				string token = tokens[i + LineCode.Count];
				string message = scriptArg.Build(model, start, token, results, labels);
				if (message != null)
				{
					return message;
				}
				start += scriptArg.Length(model, start);
			}
			else
			{
				if (!(Args[i] is ArrayArg arrayArg))
				{
					continue;
				}
				List<int> values = arrayArg.ConvertMany(model, tokens.Skip(i + 1)).ToList();
				results.Add((byte)values.Count);
				start++;
				foreach (int value in values)
				{
					if (Args[i].Type == ArgType.Byte)
					{
						results.Add((byte)value);
						start++;
						continue;
					}
					if (Args[i].Type == ArgType.Short)
					{
						results.Add((byte)value);
						results.Add((byte)(value >> 8));
						start += 2;
						continue;
					}
					if (Args[i].Type == ArgType.Word)
					{
						results.Add((byte)value);
						results.Add((byte)(value >> 8));
						results.Add((byte)(value >> 16));
						results.Add((byte)(value >> 24));
						start += 4;
						continue;
					}
					throw new NotImplementedException();
				}
			}
		}
		result = results.ToArray();
		return null;
	}

	public string Decompile(IDataModel data, int start, DecompileLabelLibrary labels, IList<ExpectedPointerType> streamTypes)
	{
		for (int i = 0; i < LineCode.Count; i++)
		{
			if (LineCode[i] != data[start + i])
			{
				throw new ArgumentException($"Data at {start:X6} does not match the {LineCommand} command.");
			}
		}
		bool allFillerIsZero = IsAllFillerZero(data, start);
		start += LineCode.Count;
		StringBuilder builder = new StringBuilder(LineCommand);
		for (int j = 1; j < LineCode.Count; j++)
		{
			builder.Append(" " + LineCode[j].ToHexString());
		}
		List<string> streamContent = new List<string>();
		foreach (IScriptArg arg in Args)
		{
			builder.Append(" ");
			if (arg is ScriptArg scriptArg)
			{
				if (scriptArg.Build(allFillerIsZero, data, start, builder, streamContent, labels, streamTypes))
				{
					continue;
				}
			}
			else
			{
				if (!(arg is ArrayArg arrayArg))
				{
					throw new NotImplementedException();
				}
				builder.Append(arrayArg.ConvertMany(data, start));
			}
			start += arg.Length(data, start);
		}
		foreach (string content in streamContent)
		{
			builder.AppendLine();
			builder.AppendLine("{");
			builder.AppendLine(content);
			builder.Append("}");
		}
		return builder.ToString();
	}

	private bool IsAllFillerZero(IDataModel data, int start)
	{
		start += LineCode.Count;
		foreach (IScriptArg arg in Args)
		{
			if (arg.Name == "filler" && data.ReadMultiByteValue(start, arg.Length(data, start)) != 0)
			{
				return false;
			}
			start += arg.Length(data, start);
		}
		return true;
	}

	public static string ReadString(IDataModel data, int start)
	{
		int length = PCSString.ReadString(data, start, allowCharacterRepeates: true);
		return data.TextConverter.Convert(data, start, length);
	}

	public static string[] Tokenize(string scriptLine)
	{
		List<string> result = new List<string>();
		string[] quoteCut = scriptLine.Split('"');
		for (int i = 0; i < quoteCut.Length; i++)
		{
			if (i % 2 != 0 || quoteCut[i].Length != 0)
			{
				if (i % 2 == 1)
				{
					result.Add("\"" + quoteCut[i] + "\"");
					continue;
				}
				result.AddRange(quoteCut[i].Split(new char[2] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
			}
		}
		return result.ToArray();
	}

	public override string ToString()
	{
		return string.Join(" ", LineCode.Select((byte code) => code.ToHexString()).Concat(Args.Select((IScriptArg arg) => arg.Name)).ToArray());
	}
}
