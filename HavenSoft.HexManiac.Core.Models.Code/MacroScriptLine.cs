using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models.Code;

public class MacroScriptLine : IScriptLine
{
	private static readonly IReadOnlyList<byte> emptyByteList = new byte[0];

	private readonly List<string> documentation = new List<string>();

	private bool hasShortForm;

	private readonly Dictionary<int, int> shortIndexFromLongIndex = new Dictionary<int, int>();

	private readonly IReadOnlyList<int> matchingGames;

	public IReadOnlyList<IScriptArg> Args { get; }

	public IReadOnlyList<IScriptArg> ShortFormArgs { get; private set; }

	public IReadOnlyList<byte> LineCode => emptyByteList;

	public IReadOnlyList<string> Documentation => documentation;

	public string LineCommand { get; }

	public bool IsEndingCommand => false;

	public bool IsValid { get; } = true;

	public string Usage { get; private set; }

	public static bool IsMacroLine(string engineLine)
	{
		engineLine = engineLine.Trim();
		string[] tokens = engineLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (tokens.Length == 0)
		{
			return false;
		}
		string token = tokens[0];
		if (token.StartsWith("[") && tokens.Length > 1)
		{
			token = tokens[1];
		}
		if (token.StartsWith("#"))
		{
			return false;
		}
		if (token.Length == 2 && token.TryParseHex(out var _))
		{
			return false;
		}
		return true;
	}

	public MacroScriptLine(string engineLine)
	{
		string[] docSplit = engineLine.Split(new char[1] { '#' }, 2);
		if (docSplit.Length > 1)
		{
			documentation.Add("#" + docSplit[1]);
		}
		engineLine = docSplit[0].Trim();
		matchingGames = ScriptLine.ExtractMatchingGames(ref engineLine);
		ExtractShortformInfo(ref engineLine);
		if (!hasShortForm)
		{
			Usage = " ".Join(from text in engineLine.Split(' ')
				where text.Length != 2 || !text.TryParseHex(out var _)
				select text);
		}
		string[] usageTokens = Usage.Split(" ", StringSplitOptions.RemoveEmptyEntries);
		Usage = usageTokens[0] + " " + " ".Join(from t in usageTokens.Skip(1)
			select t.Split(".:|<".ToCharArray())[0]);
		string[] tokens = engineLine.Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		List<IScriptArg> args = new List<IScriptArg>();
		LineCommand = tokens[0];
		for (int i = 1; i < tokens.Length; i++)
		{
			string token = tokens[i];
			if (token.Length == 2 && token.TryParseHex(out var number))
			{
				args.Add(new SilentMatchArg((byte)number));
			}
			else if (ScriptArg.IsValidToken(token))
			{
				args.Add(new ScriptArg(token));
			}
			else
			{
				IsValid = false;
			}
		}
		Args = args;
		if (ShortFormArgs == null)
		{
			IReadOnlyList<IScriptArg> readOnlyList = (ShortFormArgs = Args.Where((IScriptArg arg) => !(arg is SilentMatchArg)).ToList());
		}
	}

	/// <summary>
	/// Once the short form is exatracted, the long form is left behind.
	/// So either way, engineLine is now just the long form.
	/// </summary>
	private void ExtractShortformInfo(ref string engineLine)
	{
		if (!engineLine.Contains("->"))
		{
			return;
		}
		string[] parts = engineLine.Split("->");
		if (parts.Length != 2)
		{
			return;
		}
		engineLine = parts[1];
		string[] shortTokens = parts[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
		string[] longTokens = parts[1].Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (shortTokens[0] != longTokens[0])
		{
			return;
		}
		shortTokens = shortTokens.Skip(1).ToArray();
		longTokens = longTokens.Skip(1).ToArray();
		for (int i = 0; i < longTokens.Length; i++)
		{
			int index = shortTokens.IndexOf(longTokens[i]);
			if (index != -1)
			{
				shortIndexFromLongIndex.Add(i, index);
			}
		}
		ShortFormArgs = shortTokens.Select((string token) => new ScriptArg(token)).ToList();
		hasShortForm = true;
		Usage = parts[0];
	}

	public bool MatchesGame(int game)
	{
		return matchingGames?.Contains(game) ?? true;
	}

	public int CompiledByteLength(IDataModel model, int start, IDictionary<int, int> destinationLengths)
	{
		int length = LineCode.Count;
		foreach (IScriptArg arg in Args)
		{
			if (destinationLengths != null)
			{
				int argLength = ScriptParser.GetArgLength(model, arg, start + length, destinationLengths);
				if (argLength > 0)
				{
					destinationLengths[model.ReadPointer(start + length)] = argLength;
				}
			}
			length += arg.Length(null, -1);
		}
		return length;
	}

	public int CompiledByteLength(IDataModel model, string line)
	{
		if (!CanCompile(line))
		{
			return 0;
		}
		int length = LineCode.Count;
		foreach (IScriptArg arg in Args)
		{
			length += arg.Length(null, -1);
		}
		return length;
	}

	public bool Matches(int gameCodeHash, IReadOnlyList<byte> data, int index)
	{
		if (Args.Count == 0)
		{
			return false;
		}
		if (index < 0 || index >= data.Count)
		{
			return false;
		}
		if (Args[0] is SilentMatchArg firstSilent && data[index] != firstSilent.ExpectedValue)
		{
			return false;
		}
		if (!MatchesGame(gameCodeHash))
		{
			return false;
		}
		Dictionary<string, int> expectedVariableValues = null;
		for (int i = 0; i < Args.Count; i++)
		{
			IScriptArg arg = Args[i];
			int argLength = arg.Length(null, -1);
			if (index + argLength > data.Count)
			{
				return false;
			}
			if (arg is SilentMatchArg smarg)
			{
				if (data[index] != smarg.ExpectedValue)
				{
					return false;
				}
			}
			else
			{
				if (!(arg is ScriptArg sarg))
				{
					throw new NotImplementedException();
				}
				if ((ShortFormArgs.FirstOrDefault((IScriptArg shortArg) => shortArg.Name == arg.Name)?.Length(null, -1) ?? 0) == argLength)
				{
					int value = data.ReadMultiByteValue(index, argLength);
					if (expectedVariableValues == null)
					{
						expectedVariableValues = new Dictionary<string, int>();
					}
					if (!expectedVariableValues.TryGetValue(sarg.Name, out var expectedValue))
					{
						expectedVariableValues[sarg.Name] = value;
					}
					else if (expectedValue != value)
					{
						return false;
					}
				}
			}
			index += argLength;
		}
		return true;
	}

	public string Decompile(IDataModel data, int start, DecompileLabelLibrary labels, IList<ExpectedPointerType> streamTypes)
	{
		StringBuilder builder = new StringBuilder(LineCommand);
		List<string> streamContent = new List<string>();
		List<string> args = new List<string>();
		Dictionary<string, int> shiftNames = new Dictionary<string, int>();
		Dictionary<string, int> carryNames = new Dictionary<string, int>();
		int i = 0;
		foreach (IScriptArg arg in Args)
		{
			ScriptArg sarg = arg as ScriptArg;
			if (sarg != null)
			{
				StringBuilder tempBuilder = new StringBuilder();
				int shift = 0;
				int carry = 0;
				int argLength = sarg.Length(data, start);
				if (!shortIndexFromLongIndex.TryGetValue(i, out var _))
				{
					IScriptArg shortArg = ShortFormArgs.FirstOrDefault((IScriptArg scriptArg) => scriptArg.Name == sarg.Name);
					if (shortArg != null && shortArg.Length(data, start) != argLength)
					{
						if (!carryNames.TryGetValue(sarg.Name, out carry))
						{
							carry = 0;
						}
						if (!shiftNames.TryGetValue(sarg.Name, out shift))
						{
							shift = 0;
						}
						shiftNames[sarg.Name] = shift + 8 * argLength;
						carryNames[sarg.Name] = carry + (data.ReadMultiByteValue(start, argLength) << shift);
					}
				}
				sarg.Build(allFillerIsZero: false, data, start, tempBuilder, streamContent, shift, carry, labels, streamTypes);
				args.Add(tempBuilder.ToString());
				i++;
			}
			start += arg.Length(data, start);
		}
		if (args.Count > 0)
		{
			builder.Append(" ");
			builder.Append(" ".Join(ConvertLongFormToShortForm(args.ToArray())));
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

	public bool CanCompile(string line)
	{
		string[] tokens = ScriptLine.Tokenize(line);
		if (tokens.Length == 0)
		{
			return false;
		}
		if (tokens[0] != LineCommand)
		{
			return false;
		}
		return true;
	}

	public string ErrorCheck(string scriptLine, out string[] tokens)
	{
		tokens = ScriptLine.Tokenize(scriptLine);
		for (int i = 1; i < scriptLine.Length - 1; i++)
		{
			if (scriptLine[i] == '"' && scriptLine[i - 1] != ' ' && scriptLine[i + 1] != ' ')
			{
				return "Cannot have \"quotes\" in the middle of a name.";
			}
		}
		if (tokens[0] != LineCommand)
		{
			throw new ArgumentException($"Command {LineCommand} was expected, but received {tokens[0]} instead.");
		}
		string[] args = tokens.Skip(1).ToArray();
		string[] shortArgs = args;
		string commandText = LineCommand;
		if (hasShortForm && shortArgs.Length != ShortFormArgs.Count)
		{
			return $"Command {commandText} expects {ShortFormArgs.Count} arguments, but received {shortArgs.Length} instead.";
		}
		args = ConvertShortFormToLongForm(args);
		int specifiedArgs = Args.Where((IScriptArg arg) => arg is ScriptArg).Count();
		if (!hasShortForm && specifiedArgs != args.Length)
		{
			return $"Command {commandText} expects {specifiedArgs} arguments, but received {shortArgs.Length} instead.";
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
		string[] args = tokens.Skip(1).ToArray();
		args = ConvertShortFormToLongForm(args);
		List<byte> results = new List<byte>();
		int specifiedArgIndex = 0;
		Dictionary<string, int> shiftNames = new Dictionary<string, int>();
		for (int i = 0; i < Args.Count; i++)
		{
			if (Args[i] is ScriptArg scriptArg)
			{
				int shift = 0;
				if (!shortIndexFromLongIndex.ContainsKey(i))
				{
					if (!shiftNames.TryGetValue(scriptArg.Name, out shift))
					{
						shift = 0;
					}
					shiftNames[scriptArg.Name] = shift + scriptArg.Length(model, start + results.Count) * 8;
				}
				string token = args[specifiedArgIndex];
				string message = scriptArg.Build(model, start + results.Count, token, shift, results, labels);
				if (message != null)
				{
					return message;
				}
				specifiedArgIndex++;
			}
			else if (Args[i] is SilentMatchArg silentArg)
			{
				results.Add(silentArg.ExpectedValue);
			}
		}
		result = results.ToArray();
		return null;
	}

	public void AddDocumentation(string doc)
	{
		documentation.Add(doc);
	}

	private string[] ConvertShortFormToLongForm(string[] args)
	{
		if (!hasShortForm || args.Length == 0)
		{
			return args;
		}
		List<string> longForm = new List<string>();
		for (int i = 0; i < Args.Count; i++)
		{
			if (Args[i] is SilentMatchArg)
			{
				continue;
			}
			if (shortIndexFromLongIndex.TryGetValue(i, out var shortIndex))
			{
				if (shortIndex < args.Length)
				{
					longForm.Add(args[shortIndex]);
				}
			}
			else
			{
				int shortformIndex = ShortFormArgs.Count.Range().FirstOrDefault((int index) => ShortFormArgs[index].Name == Args[index].Name);
				longForm.Add(args[shortformIndex]);
			}
		}
		return longForm.ToArray();
	}

	private string[] ConvertLongFormToShortForm(string[] args)
	{
		if (!hasShortForm)
		{
			return args;
		}
		Dictionary<int, string> shortForm = new Dictionary<int, string>();
		int j = 0;
		for (int i = 0; i < Args.Count; i++)
		{
			if (Args[i] is SilentMatchArg)
			{
				continue;
			}
			if (shortIndexFromLongIndex.TryGetValue(i, out var shortIndex))
			{
				shortForm[shortIndex] = args[j];
			}
			else
			{
				int shortformIndex = ShortFormArgs.Count.Range().FirstOrDefault((int index) => ShortFormArgs[index].Name == Args[index].Name);
				shortForm[shortformIndex] = args[j];
			}
			j++;
		}
		return shortForm.Count.Range((int key) => shortForm[key]).ToArray();
	}
}
