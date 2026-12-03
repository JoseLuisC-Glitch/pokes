using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.Models.Code;

public class ScriptParser
{
	private record StreamInfo(ExpectedPointerType PointerType, int Source, int Destination, DeferredStreamToken Deferred = null);

	public const int MaxRepeates = 20;

	private readonly IReadOnlyList<IScriptLine> engine;

	private readonly byte endToken;

	private int gameHash;

	private Dictionary<string, List<IScriptLine>> tableDependencyCache = new Dictionary<string, List<IScriptLine>>();

	private HashSet<string> constantCache;

	private HashSet<string> keywordCache;

	public bool RequireCompleteAddresses { get; set; } = true;

	public event EventHandler<ScriptErrorInfo> CompileError;

	public ScriptParser(int gameHash, IReadOnlyList<IScriptLine> engine, byte endToken)
	{
		byte b = endToken;
		this.engine = engine;
		this.endToken = b;
		this.gameHash = gameHash;
	}

	public void RefreshGameHash(IDataModel model)
	{
		gameHash = model.GetShortGameCode();
	}

	public int GetScriptSegmentLength(IDataModel model, int address)
	{
		return engine.GetScriptSegmentLength(gameHash, model, address, new Dictionary<int, int>());
	}

	/// <summary>
	/// How many arguments you have to write for this command in the current game, or -1 if the script reference has no such command.
	/// Templates use this to stay valid when a hack changes a command's signature (the expansion's setwildbattle takes 6 arguments, vanilla's takes 3).
	/// </summary>
	public int GetArgumentCount(string command)
	{
		foreach (IScriptLine line in engine)
		{
			if (line is ScriptLine && string.Equals(line.LineCommand, command, StringComparison.Ordinal) && line.MatchesGame(gameHash))
			{
				return Enumerable.Count(line.Args, (IScriptArg arg) => arg.Name != "filler");
			}
		}
		return -1;
	}

	/// <summary>
	/// Writes a line of script for a command, padding the arguments you give with zeros until there are as many as the script reference asks for.
	/// </summary>
	public string BuildCommand(string command, params string[] arguments)
	{
		int count = GetArgumentCount(command);
		List<string> all = new List<string>(arguments);
		while (all.Count < count)
		{
			all.Add("0");
		}
		if (all.Count != 0)
		{
			return command + " " + string.Join(" ", all);
		}
		return command;
	}

	public string Parse(IDataModel data, int start, int length, ref int existingSectionCount, CodeBody updateBody = null)
	{
		StringBuilder builder = new StringBuilder();
		string[] array = Decompile(data, start, length, updateBody, ref existingSectionCount);
		foreach (string line in array)
		{
			builder.AppendLine(line);
		}
		return builder.ToString();
	}

	public List<int> CollectScripts(IDataModel model, int address)
	{
		IFormattedRun currentRun = model.GetNextRun(address);
		List<int> scripts = new List<int>();
		if (address < 0 || address >= model.Count)
		{
			return scripts;
		}
		if (currentRun.Start < address)
		{
			return scripts;
		}
		if (currentRun.Start == address && !(currentRun is IScriptStartRun) && !(currentRun is NoInfoRun))
		{
			return scripts;
		}
		scripts.Add(address);
		List<int> lengths = new List<int>();
		int i;
		for (i = 0; i < scripts.Count; i++)
		{
			while (i < scripts.Count && i.Range().Any((int index) => scripts[index] <= scripts[i] && scripts[i] < scripts[index] + lengths[index]))
			{
				scripts.RemoveAt(i);
			}
			if (i == scripts.Count)
			{
				break;
			}
			address = scripts[i];
			int length = 0;
			Dictionary<int, int> destinations = new Dictionary<int, int>();
			int lastCommand = -1;
			int repeateLength = 0;
			do
			{
				ScriptLine line = engine.GetMatchingLine(gameHash, model, address + length);
				if (line == null)
				{
					break;
				}
				line.CompiledByteLength(model, address + length, destinations);
				length += line.LineCode.Count;
				foreach (IScriptArg arg in line.Args)
				{
					if (arg.Type == ArgType.Pointer)
					{
						int destination = model.ReadPointer(address + length);
						if (destination >= 0 && destination < model.Count && arg.PointerType == ExpectedPointerType.Script && !scripts.Contains(destination) && i.Range().All((int index) => destination < scripts[index] || scripts[index] + lengths[index] <= destination))
						{
							scripts.Add(destination);
						}
					}
					length += arg.Length(model, address + length);
				}
				if (line.IsEndingCommand)
				{
					break;
				}
				if (line.LineCode[0] != lastCommand)
				{
					lastCommand = line.LineCode[0];
					repeateLength = 1;
				}
				else
				{
					repeateLength++;
				}
				if (line.Args.Count > 0)
				{
					repeateLength = 0;
				}
			}
			while (repeateLength <= 20);
			while (true)
			{
				if (destinations.TryGetValue(address + length, out var childLength) && childLength > 0)
				{
					IFormattedRun anchor = model.GetNextAnchor(address + length);
					if (anchor.Start == address + length && anchor.PointerSources.Count == 1)
					{
						length += childLength;
						continue;
					}
				}
				if (destinations.TryGetValue(address + length + 1, out childLength))
				{
					IFormattedRun anchor2 = model.GetNextAnchor(address + length);
					if (anchor2.Start == address + length && anchor2.PointerSources.Count > 0)
					{
						break;
					}
					anchor2 = model.GetNextAnchor(address + length + 1);
					if (anchor2.Start == address + length + 1 && anchor2.PointerSources.Count == 1)
					{
						length += childLength + 1;
						continue;
					}
				}
				if (destinations.TryGetValue(address + length + 2, out childLength))
				{
					IFormattedRun anchor3 = model.GetNextAnchor(address + length);
					if (anchor3.Start == address + length && anchor3.PointerSources.Count > 0)
					{
						break;
					}
					anchor3 = model.GetNextAnchor(address + length + 2);
					if (anchor3.Start == address + length + 2 && anchor3.PointerSources.Count == 1 && !(anchor3 is IScriptStartRun))
					{
						length += childLength + 2;
						continue;
					}
				}
				if (!destinations.TryGetValue(address + length + 3, out childLength))
				{
					break;
				}
				IFormattedRun anchor4 = model.GetNextAnchor(address + length);
				if (anchor4.Start == address + length && anchor4.PointerSources.Count > 0)
				{
					break;
				}
				anchor4 = model.GetNextAnchor(address + length + 3);
				if (anchor4.Start != address + length + 3 || anchor4.PointerSources.Count != 1 || anchor4 is IScriptStartRun)
				{
					break;
				}
				length += childLength + 3;
			}
			lengths.Add(length);
			for (int j = lengths.Count - 1; j >= 0; j--)
			{
				if (scripts[j] > address && scripts[j] < address + length)
				{
					lengths.RemoveAt(j);
					scripts.RemoveAt(j);
					i--;
				}
			}
			foreach (int d in destinations.Keys)
			{
				if (!scripts.Contains(d) && model.GetNextRun(d) is IScriptStartRun scriptStart && scriptStart.Start == d && !Enumerable.Count(lengths).Range().Any((int index) => scripts[index] <= d && d < scripts[index] + lengths[index]))
				{
					scripts.Add(d);
				}
			}
		}
		return scripts;
	}

	public int FindLength(IDataModel model, int address, Dictionary<int, int> destinations = null)
	{
		if (destinations == null)
		{
			destinations = model.CurrentCacheScope.ScriptDestinations(address);
		}
		int length = 0;
		int consecutiveNops = 0;
		int lastCommand = -1;
		int repeateLength = 1;
		do
		{
			ScriptLine line = engine.GetMatchingLine(gameHash, model, address + length);
			if (line == null)
			{
				break;
			}
			consecutiveNops = (line.LineCommand.StartsWith("nop") ? (consecutiveNops + 1) : 0);
			if (consecutiveNops > 16)
			{
				return 0;
			}
			length += line.CompiledByteLength(model, address + length, destinations);
			if (line.IsEndingCommand)
			{
				break;
			}
			if (line.LineCode[0] != lastCommand)
			{
				lastCommand = line.LineCode[0];
				repeateLength = 1;
			}
			else
			{
				repeateLength++;
			}
			if (line.Args.Count > 0)
			{
				repeateLength = 0;
			}
		}
		while (repeateLength <= 20);
		IFormattedRun initialAnchor = model.GetNextAnchor(address + length);
		bool consolidateAgain = true;
		while (consolidateAgain)
		{
			consolidateAgain = false;
			for (int i = 0; i < 4; i++)
			{
				if (!destinations.TryGetValue(address + length + i, out var argLength) || argLength <= 0)
				{
					continue;
				}
				if (i == 1 && initialAnchor.Start == address + length && initialAnchor.PointerSources.Count > 0)
				{
					break;
				}
				IFormattedRun spacedAnchor = model.GetNextAnchor(address + length + i);
				if (spacedAnchor.Start == address + length + i && spacedAnchor.PointerSources.Count == 1)
				{
					if (argLength == 1 && spacedAnchor is IScriptStartRun childScript)
					{
						destinations.Remove(address + length + i);
						argLength = (destinations[address + length + i] = model.GetScriptLength(childScript, destinations));
					}
					length += argLength + i;
					consolidateAgain = true;
					break;
				}
			}
		}
		return length;
	}

	public MacroScriptLine GetMacro(IDataModel model, int address)
	{
		return engine.GetMatchingMacro(gameHash, model, address);
	}

	public ScriptLine GetLine(IDataModel model, int address)
	{
		return engine.GetMatchingLine(gameHash, model, address);
	}

	public IEnumerable<IScriptLine> DependsOn(string basename)
	{
		lock (tableDependencyCache)
		{
			if (tableDependencyCache.ContainsKey(basename))
			{
				return tableDependencyCache[basename];
			}
		}
		List<IScriptLine> matches = new List<IScriptLine>();
		foreach (IScriptLine line in engine)
		{
			foreach (IScriptArg arg in line.Args)
			{
				if (arg.EnumTableName == basename)
				{
					matches.Add(line);
					break;
				}
			}
		}
		lock (tableDependencyCache)
		{
			return tableDependencyCache[basename] = matches;
		}
	}

	public void AddKeywords(IDataModel model, CodeBody body)
	{
		TextEditorViewModel editor = body.Editor;
		editor.LineCommentHeader = "#";
		editor.MultiLineCommentHeader = "/*";
		editor.MultiLineCommentFooter = "*/";
		if (constantCache == null || keywordCache == null)
		{
			constantCache = new HashSet<string>();
			keywordCache = new HashSet<string>();
			foreach (IScriptLine line in engine)
			{
				if (!line.MatchesGame(gameHash))
				{
					continue;
				}
				keywordCache.Add(line.LineCommand);
				foreach (IScriptArg arg in line.Args)
				{
					if (string.IsNullOrEmpty(arg.EnumTableName))
					{
						continue;
					}
					foreach (string option in model.GetOptions(ScriptArg.GetOptionsName(arg.EnumTableName)))
					{
						if (option != null && !"<>!=?".Any(option.Contains))
						{
							constantCache.Add(option);
						}
					}
				}
			}
		}
		editor.Constants.Clear();
		editor.Constants.AddRange(constantCache);
		editor.Keywords.Clear();
		editor.Keywords.AddRange(keywordCache);
		editor.Keywords.Add("auto");
	}

	public void ClearConstantCache()
	{
		constantCache = null;
	}

	public IDictionary<int, int> FormatScript<SERun>(ModelDelta token, IDataModel model, int address, int minLength = 0) where SERun : IScriptStartRun
	{
		if (!address.InRange(0, model.Count))
		{
			return null;
		}
		Func<int, SortedSpan<int>, IScriptStartRun> constructor = (int a, SortedSpan<int> s) => new XSERun(a, s);
		if (typeof(SERun) == typeof(BSERun))
		{
			constructor = (int a, SortedSpan<int> s) => new BSERun(a, s);
		}
		if (typeof(SERun) == typeof(ASERun))
		{
			constructor = (int a, SortedSpan<int> s) => new ASERun(a, s);
		}
		if (typeof(SERun) == typeof(TSERun))
		{
			constructor = (int a, SortedSpan<int> s) => new TSERun(a, s);
		}
		Dictionary<int, int> processed = new Dictionary<int, int>();
		List<int> toProcess = new List<int> { address };
		while (toProcess.Count > 0)
		{
			address = toProcess.Last();
			toProcess.RemoveAt(toProcess.Count - 1);
			IFormattedRun existingRun = model.GetNextRun(address);
			if (!(existingRun is SERun) && existingRun.Start == address)
			{
				string anchorName = model.GetAnchorFromAddress(-1, address);
				model.ObserveAnchorWritten(token, anchorName, constructor(address, existingRun.PointerSources));
			}
			if (processed.ContainsKey(address))
			{
				continue;
			}
			int length = 0;
			int desiredLength = minLength;
			minLength = 0;
			ScriptLine line;
			do
			{
				line = engine.GetMatchingLine(gameHash, model, address + length);
				if (line == null)
				{
					break;
				}
				if (model.GetNextRun(address + length) is PointerRun pRun && pRun.Start == address + length)
				{
					model.ClearFormat(token, address + length, line.LineCode.Count);
				}
				length += line.LineCode.Count;
				foreach (IScriptArg arg in line.Args)
				{
					if (arg.Type != ArgType.Pointer)
					{
						int start = address + length;
						int argLength = arg.Length(model, start);
						if (!(model.GetNextRun(start) is ITableRun tableRun) || tableRun.Start != start || tableRun.Length != argLength)
						{
							model.ClearFormat(token, start, argLength);
						}
					}
					else
					{
						int destination = model.ReadPointer(address + length);
						if (destination.InRange(0, model.Count) && !destination.InRange(address + length, address + length + 4))
						{
							IFormattedRun destinationRun = model.GetNextRun(destination);
							if (destinationRun.Start >= destination)
							{
								if (!(model.GetNextRun(address + length) is PointerRun pointerRun) || pointerRun.Start != address + length)
								{
									model.ClearFormat(token, address + length, 4);
									model.ObserveRunWritten(token, new PointerRun(address + length));
								}
								if (arg.PointerType == ExpectedPointerType.Script && (!(destinationRun is ITableRun) || destinationRun.Start != destination))
								{
									toProcess.Add(destination);
									if (destination.InRange(address, address + desiredLength))
									{
										desiredLength = destination - address;
									}
								}
								if (arg.PointerType == ExpectedPointerType.Text)
								{
									WriteTextStream(model, token, destination, address + length);
								}
								else if (arg.PointerType == ExpectedPointerType.Movement)
								{
									WriteMovementStream(model, token, destination, address + length);
								}
								else if (arg.PointerType == ExpectedPointerType.Mart)
								{
									WriteMartStream(model, token, destination, address + length);
								}
								else if (arg.PointerType == ExpectedPointerType.Decor)
								{
									WriteDecorStream(model, token, destination, address + length);
								}
								else if (arg.PointerType == ExpectedPointerType.SpriteTemplate)
								{
									WriteSpriteTemplateStream(model, token, destination, address + length);
								}
							}
						}
					}
					length += arg.Length(model, address + length);
				}
			}
			while (!line.IsEndingCommand || length < desiredLength);
			processed.Add(address, length);
		}
		return processed;
	}

	private void WriteTextStream(IDataModel model, ModelDelta token, int destination, int source)
	{
		if (destination < 0 || destination > model.Count)
		{
			return;
		}
		int destinationLength = PCSString.ReadString(model, destination, allowCharacterRepeates: true);
		if (destinationLength > 0)
		{
			IFormattedRun existingTextRun = model.GetNextRun(destination);
			if (existingTextRun.Start != destination)
			{
				model.ClearFormat(token, destination, destinationLength);
				model.ObserveRunWritten(token, new PCSRun(model, destination, destinationLength, SortedSpan.One(source)));
			}
			else if (!(existingTextRun is PCSRun) || destinationLength != existingTextRun.Length)
			{
				model.ClearAnchor(token, destination + existingTextRun.Length, destinationLength - existingTextRun.Length);
				model.ObserveRunWritten(token, new PCSRun(model, destination, destinationLength, SortedSpan.One(source)));
				model.ClearAnchor(token, destination + destinationLength, existingTextRun.Length - destinationLength);
			}
		}
	}

	private void WriteMovementStream(IDataModel model, ModelDelta token, int start, int source)
	{
		string format = "[move.movementtypes]!FE";
		WriteStream(model, token, start, source, format);
	}

	public void WriteMartStream(IDataModel model, ModelDelta token, int start, int source)
	{
		string format = "[item:data.items.stats]!0000";
		WriteStream(model, token, start, source, format);
	}

	public void WriteDecorStream(IDataModel model, ModelDelta token, int start, int source)
	{
		string format = "[item:data.decorations.stats]!0000";
		WriteStream(model, token, start, source, format);
	}

	private void WriteSpriteTemplateStream(IDataModel model, ModelDelta token, int start, int source)
	{
		string format = "[tileTag: paletteTag: oam<> anims<> images<> affineAnims<> callback<>]1";
		WriteStream(model, token, start, source, format);
	}

	private void WriteStream(IDataModel model, ModelDelta token, int start, int source, string format)
	{
		SortedSpan<int> sources = ((source >= 0) ? SortedSpan.One(source) : SortedSpan<int>.None);
		TableStreamRun.TryParseTableStream(model, start, sources, string.Empty, format, null, out TableStreamRun tsRun);
		if (tsRun == null)
		{
			return;
		}
		int endTokenLength = tsRun.Length - tsRun.ElementLength * tsRun.ElementCount;
		IReadOnlyList<int> changedOffsets;
		List<int> movedChildren;
		if (endTokenLength > 0 && model.IsFreespace(start, endTokenLength) && !(token is NoDataChangeDeltaModel))
		{
			model.ClearFormat(token, tsRun.Start, endTokenLength);
			tsRun = tsRun.DeserializeRunFromZero(string.Empty, token, out changedOffsets, out movedChildren);
			model.ObserveRunWritten(token, tsRun);
		}
		else if (!(model.GetNextRun(tsRun.Start) is ITableRun existingRun) || existingRun.Start != tsRun.Start || !tsRun.DataFormatMatches(existingRun))
		{
			model.ClearFormat(token, tsRun.Start, tsRun.Length);
			if (tsRun.ElementCount == 0)
			{
				tsRun.DeserializeRun(string.Empty, token, out changedOffsets, out movedChildren);
			}
			model.ObserveRunWritten(token, tsRun);
		}
	}

	public static int InsertMissingClosers(ref string script, int caret)
	{
		int caretMove = 0;
		bool isStartOfLine = true;
		List<char> text = script.ToList();
		for (int i = 0; i < text.Count; i++)
		{
			if (text[i] == '\n' || text[i] == '\r')
			{
				isStartOfLine = true;
			}
			else if (text[i] != ' ' && text[i] != '{')
			{
				isStartOfLine = false;
			}
			if (text[i] != '{')
			{
				continue;
			}
			if (!isStartOfLine)
			{
				text.Insert(i, '\r');
				text.Insert(i + 1, '\n');
				if (i <= caret)
				{
					caret += 2;
				}
				i += 2;
			}
			isStartOfLine = true;
			int close = -1;
			for (int j = i + 1; j < text.Count && text[j] != '{'; j++)
			{
				if (text[j] == '\n' || text[j] == '\r')
				{
					isStartOfLine = true;
				}
				else if (text[j] != ' ' && text[j] != '}')
				{
					isStartOfLine = false;
				}
				if (text[j] != '}')
				{
					continue;
				}
				if (!isStartOfLine)
				{
					text.Insert(j, '\r');
					text.Insert(j + 1, '\n');
					if (j < caret)
					{
						caret += 2;
						caretMove += 2;
					}
					j += 2;
				}
				close = j;
				break;
			}
			if (close == -1)
			{
				if (i == caret || (i == caret - 1 && caret == text.Count))
				{
					text.Insert(i + 1, '\r');
					text.Insert(i + 2, '\n');
				}
				while (text.Count < i + 3)
				{
					text.Add(' ');
				}
				text.Insert(i + 3, '}');
				close = i + 3;
				if (i == caret)
				{
					caretMove -= 3;
				}
				if (close < text.Count - 4 && text[close + 1] == '\r' && text[close + 2] == '\n' && text[close + 3] == '\r' && text[close + 4] == '\n')
				{
					text.RemoveAt(close + 1);
					text.RemoveAt(close + 1);
				}
			}
			if (i + 1 < text.Count && text[i + 1] != '\r')
			{
				text.Insert(i + 1, '\r');
				text.Insert(i + 2, '\n');
				if (i < caret)
				{
					caret += 2;
					caretMove += 2;
				}
				close += 2;
			}
			if (close + 1 < text.Count && text[close + 1] != '\r')
			{
				text.Insert(close + 1, '\r');
				text.Insert(close + 2, '\n');
				if (close < caret)
				{
					caret += 2;
				}
				isStartOfLine = true;
				close += 2;
			}
			if (close == i + 3)
			{
				while (text.Count < i)
				{
					text.Add(' ');
				}
				text.Insert(i + 1, '\r');
				text.Insert(i + 2, '\n');
				if (i < caret)
				{
					caret += 2;
					caretMove -= 2;
				}
				close += 2;
			}
			i = close;
		}
		script = new string(text.ToArray());
		return caretMove;
	}

	public byte[] CompileWithoutErrors(ModelDelta token, IDataModel model, int scriptStart, ref string script)
	{
		List<ScriptErrorInfo> errors = new List<ScriptErrorInfo>();
		CompileError += Handler;
		byte[] array = Compile(token, model, scriptStart, ref script, out IReadOnlyList<(int, int)> _, out int _);
		CompileError -= Handler;
		if (array == null)
		{
			throw new ScriptCompileException(errors.Select((ScriptErrorInfo error) => error.Message).ToList());
		}
		return array;
		void Handler(object sender, ScriptErrorInfo info)
		{
			errors.Add(info);
		}
	}

	public byte[] Compile(ModelDelta token, IDataModel model, int start, ref string script, out IReadOnlyList<(int originalLocation, int newLocation)> movedData, out int ignoreCharacterCount)
	{
		int ignoreCaret = 0;
		return Compile(token, model, start, ref script, ref ignoreCaret, null, out movedData, out ignoreCharacterCount);
	}

	/// <summary>
	/// Potentially edits the script text and returns a set of data repoints.
	/// The data is moved, but the script itself has not written by this method.
	/// </summary>
	/// <param name="movedData">Related data runs that moved during compilation.</param>
	/// <param name="ignoreCharacterCount">Number of new characters added that should be ignored by the caret.</param>
	/// <returns></returns>
	public byte[] Compile(ModelDelta token, IDataModel model, int start, ref string script, ref int caret, CodeBody updateBody, out IReadOnlyList<(int originalLocation, int newLocation)> movedData, out int ignoreCharacterCount)
	{
		ignoreCharacterCount = 0;
		movedData = new List<(int, int)>();
		List<DeferredStreamToken> deferredContent = new List<DeferredStreamToken>();
		int adjustCaret = InsertMissingClosers(ref script, caret);
		caret += adjustCaret;
		List<ExpectedPointerType> streamTypes = new List<ExpectedPointerType>();
		string[] lines = (from text in script.Split(new string[3] { "\r\n", "\r", "\n" }, StringSplitOptions.None)
			select text.Split('#').First()).ToArray();
		List<byte> result = new List<byte>();
		List<StreamInfo> streamInfo = new List<StreamInfo>();
		LabelLibrary labels = ExtractLocalLabels(model, start, lines);
		bool lastCommandIsEndCommand = false;
		for (int i = 0; i < lines.Length; i++)
		{
			if (string.IsNullOrWhiteSpace(lines[i]))
			{
				continue;
			}
			string line = lines[i].Trim();
			if (line.EndsWith(":"))
			{
				continue;
			}
			if (line == "{")
			{
				int streamStart = i + 1;
				int indentCount = 1;
				i++;
				while (indentCount > 0 && lines.Length > i)
				{
					line = lines[i].Trim();
					if (line == "{")
					{
						indentCount++;
					}
					if (line == "}")
					{
						indentCount--;
					}
					i++;
				}
				i--;
				int streamEnd = i;
				List<string> streamLines = lines.Skip(streamStart).Take(streamEnd - streamStart).ToList();
				string stream = Environment.NewLine.Join(streamLines);
				if (streamInfo.Count <= 0)
				{
					continue;
				}
				StreamInfo info = streamInfo[0];
				streamTypes.Add(info.PointerType);
				if (info.Destination == -134261418)
				{
					info.Deferred.UpdateContent(model, info.PointerType, stream);
				}
				else if (model.GetNextRun(info.Destination) is IStreamRun streamRun && streamRun.Start == info.Destination)
				{
					IStreamRun newStreamRun = streamRun.DeserializeRun(stream, token, out IReadOnlyList<int> _, out IReadOnlyList<int> _);
					if (newStreamRun.Start != info.Destination)
					{
						script = script.Replace(info.Destination.ToAddress(), newStreamRun.Start.ToAddress());
						result[info.Source - start] = (byte)newStreamRun.Start;
						result[info.Source - start + 1] = (byte)(newStreamRun.Start >> 8);
						result[info.Source - start + 2] = (byte)(newStreamRun.Start >> 16);
						result[info.Source - start + 3] = (byte)((newStreamRun.Start >> 24) + 8);
						((List<(int, int)>)movedData).Add((info.Destination, newStreamRun.Start));
					}
					if (newStreamRun != streamRun)
					{
						model.ObserveRunWritten(token, newStreamRun);
					}
				}
				streamInfo.RemoveAt(0);
				continue;
			}
			streamInfo.Clear();
			if (TryParseRawByte(line, out var rawByte))
			{
				result.Add(rawByte);
				continue;
			}
			IScriptLine command = FirstMatch(line);
			if (command != null)
			{
				int currentSize = result.Count;
				if (line.Contains("<??????>"))
				{
					int newAddress = -1;
					if (command.Args.Any((IScriptArg scriptArg) => scriptArg.PointerType == ExpectedPointerType.Movement))
					{
						if (model.FreeSpaceStart == start)
						{
							model.FreeSpaceStart += model.FreeSpaceBuffer;
						}
						newAddress = model.FindFreeSpace(0, 16);
						token.ChangeData(model, newAddress, 254);
						WriteMovementStream(model, token, newAddress, -1);
					}
					else if (command.Args.Any((IScriptArg scriptArg) => scriptArg.PointerType == ExpectedPointerType.Text))
					{
						newAddress = model.FindFreeSpace(0, 16);
						if (newAddress == -1)
						{
							int endLength = model.Count;
							model.ExpandData(token, endLength + 16);
							newAddress = endLength + 16;
						}
						token.ChangeData(model, newAddress, byte.MaxValue);
						model.ObserveRunWritten(token, new PCSRun(model, newAddress, 1));
					}
					else if (command.Args.Any((IScriptArg scriptArg) => scriptArg.PointerType == ExpectedPointerType.Mart))
					{
						newAddress = model.FindFreeSpace(0, 16);
						token.ChangeData(model, newAddress, 0);
						token.ChangeData(model, newAddress + 1, 0);
						WriteMartStream(model, token, newAddress, -1);
					}
					else if (command.Args.Any((IScriptArg scriptArg) => scriptArg.PointerType == ExpectedPointerType.Decor))
					{
						newAddress = model.FindFreeSpace(0, 16);
						token.ChangeData(model, newAddress, 0);
						token.ChangeData(model, newAddress + 1, 0);
						WriteDecorStream(model, token, newAddress, -1);
					}
					else if (command.Args.Any((IScriptArg scriptArg) => scriptArg.PointerType == ExpectedPointerType.SpriteTemplate))
					{
						newAddress = model.FindFreeSpace(0, 24);
						for (int j = 0; j < 24; j++)
						{
							token.ChangeData(model, newAddress + j, 0);
						}
						WriteSpriteTemplateStream(model, token, newAddress, -1);
					}
					else if (command.Args.Any((IScriptArg scriptArg) => scriptArg.PointerType == ExpectedPointerType.Script))
					{
						newAddress = model.FindFreeSpace(0, 16);
						token.ChangeData(model, newAddress, endToken);
					}
					if (newAddress != -1)
					{
						string originalLine = line;
						line = line.ReplaceOne("<??????>", $"<{newAddress:X6}>");
						if (command.Args.Any((IScriptArg scriptArg) => scriptArg.PointerType == ExpectedPointerType.Script))
						{
							script = script.ReplaceOne("<??????>", $"<{newAddress:X6}>");
						}
						else if (script.IndexOf(originalLine) != script.IndexOf(originalLine + Environment.NewLine + "{" + Environment.NewLine))
						{
							script = script.ReplaceOne(originalLine, $"{line}{Environment.NewLine}{{{Environment.NewLine}}}");
							ignoreCharacterCount += Environment.NewLine.Length * 2 + 2;
						}
						else
						{
							script = script.ReplaceOne("<??????>", $"<{newAddress:X6}>");
						}
					}
				}
				string error = command.Compile(model, start + currentSize, line, labels, out byte[] code);
				if (error == null)
				{
					result.AddRange(code);
					int pointerOffset = command.LineCode.Count;
					foreach (IScriptArg arg in command.Args)
					{
						if (arg.Type == ArgType.Pointer && arg.PointerType != ExpectedPointerType.Unknown)
						{
							int destination = result.ReadMultiByteValue(currentSize + pointerOffset, 4) + -134217728;
							if (destination == -134261418)
							{
								(string, byte[], int) tuple = arg.PointerType switch
								{
									ExpectedPointerType.Text => ("\"\"", new byte[1] { 255 }, 1), 
									ExpectedPointerType.Mart => ("[item:data.items.stats]!0000", new byte[2], 4), 
									ExpectedPointerType.Decor => ("[item:data.decorations.stats]!0000", new byte[2], 1), 
									ExpectedPointerType.Movement => ("[move.movementtypes]!FE", new byte[1] { 254 }, 1), 
									_ => ("^", new byte[0], 1), 
								};
								string format = tuple.Item1;
								byte[] defaultContent = tuple.Item2;
								int alignment = tuple.Item3;
								DeferredStreamToken deferredToken = new DeferredStreamToken(currentSize + pointerOffset, format, defaultContent, alignment);
								deferredContent.Add(deferredToken);
								streamInfo.Add(new StreamInfo(arg.PointerType, start + currentSize + pointerOffset, destination, deferredToken));
							}
							else if (destination >= 0 && arg.PointerType != ExpectedPointerType.Script)
							{
								streamInfo.Add(new StreamInfo(arg.PointerType, start + currentSize + pointerOffset, destination));
								if (arg.PointerType == ExpectedPointerType.Text)
								{
									WriteTextStream(model, token, destination, start + currentSize + pointerOffset);
								}
								else if (arg.PointerType == ExpectedPointerType.Movement)
								{
									WriteMovementStream(model, token, destination, start + currentSize + pointerOffset);
								}
							}
						}
						pointerOffset += arg.Length(model, currentSize + pointerOffset);
					}
					lastCommandIsEndCommand = command.IsEndingCommand || (lastCommandIsEndCommand && command.LineCommand != null && command.LineCommand.StartsWith("nop"));
					continue;
				}
				TextSegment segment = new TextSegment(i, 0, lines[i].Length, SegmentType.Error);
				CompileError?.Invoke(this, new ScriptErrorInfo(i + ": " + error, segment));
				return null;
			}
			CompileError.Raise(this, new ScriptErrorInfo($"{i}: {line} is not a valid command", new TextSegment(i, 0, lines[i].Length, SegmentType.Error)));
			return null;
		}
		if (!lastCommandIsEndCommand)
		{
			result.Add(endToken);
		}
		labels.ResolveUnresolvedLabels(start, result, endToken);
		foreach (DeferredStreamToken item in deferredContent)
		{
			item.WriteData(result, start);
		}
		if (updateBody != null)
		{
			updateBody.StreamTypes = streamTypes;
		}
		return result.ToArray();
	}

	public IScriptLine FirstMatch(string line)
	{
		foreach (IScriptLine command in ScriptLineIndex.For(engine).CandidatesForCompile(line))
		{
			if (command.MatchesGame(gameHash) && command.CanCompile(line))
			{
				return command;
			}
		}
		return null;
	}

	private LabelLibrary ExtractLocalLabels(IDataModel model, int start, string[] lines)
	{
		Dictionary<string, int> labels = new Dictionary<string, int>();
		int length = 0;
		for (int i = 0; i < lines.Length; i++)
		{
			string line = lines[i].Trim();
			if (line.EndsWith(":"))
			{
				labels[line.Substring(0, line.Length - 1)] = start + length;
				continue;
			}
			if (TryParseRawByte(line, out var _))
			{
				length++;
				continue;
			}
			IScriptLine command = FirstMatch(line);
			if (command != null)
			{
				length += command.CompiledByteLength(model, line);
			}
		}
		return new LabelLibrary(model, labels)
		{
			RequireCompleteAddresses = RequireCompleteAddresses
		};
	}

	private static bool TryParseRawByte(string line, out byte value)
	{
		value = 0;
		if (!line.StartsWith(".raw ", StringComparison.Ordinal))
		{
			return false;
		}
		string text = line.Substring(5).Trim();
		if (text.Length == 2)
		{
			return byte.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
		}
		return false;
	}

	public static IEnumerable<T> SortOptions<T>(IEnumerable<T> options, string token, Func<T, string> compare)
	{
		if (token.Length > 0)
		{
			options = options.OrderBy((T a) => compare(a).Length);
			options = options.OrderBy((T a) => compare(a).SkipCount(token));
			options = options.OrderBy((T a) => compare(a).IndexOf(token[0], StringComparison.CurrentCultureIgnoreCase));
		}
		return options;
	}

	/// <summary>An option from ReadOptions is the name, followed by the list's comment for that name (if the list has one).</summary>
	public static string OptionName(string option)
	{
		return option.Split('#')[0].Trim();
	}

	/// <summary>
	/// The options to suggest for a token that is being typed, for an argument that takes values from the table or list 'tableName'.
	/// 'list|h' arguments are numbers first: names from the list are only suggested once the token starts with a letter,
	/// so typing a number (or nothing yet) never opens a list of names.
	/// </summary>
	/// <returns>null if the argument has no table or list, otherwise the options (empty if there is nothing to suggest).</returns>
	public List<string> ReadOptions(IDataModel model, string tableName, string token)
	{
		if (ScriptArg.IsNumberOrNameSpec(tableName))
		{
			if (string.IsNullOrEmpty(token) || (!char.IsLetter(token[0]) && token[0] != '_'))
			{
				return new List<string>();
			}
			tableName = ScriptArg.ListForDisplay(ScriptArg.GetListName(tableName)) ?? ScriptArg.GetListName(tableName);
		}
		if (!string.IsNullOrEmpty(tableName))
		{
			bool isList = model.TryGetList(tableName, out ValidationList list);
			IReadOnlyList<string> allOptions = model.GetOptions(tableName);
			List<string> options = new List<string>();
			for (int i = 0; i < allOptions.Count; i++)
			{
				if (allOptions[i] != null && allOptions[i].Length != 0 && (token.Length == 0 || allOptions[i].MatchesPartial(token)))
				{
					string comment = ((isList && list.Comments != null && list.Comments.TryGetValue(i, out comment)) ? (" # " + comment) : string.Empty);
					options.Add(allOptions[i] + comment);
				}
			}
			options = SortOptions(options, token, OptionName).ToList();
			if (options.Count > 10)
			{
				while (options.Count > 9)
				{
					options.RemoveAt(options.Count - 1);
				}
				options.Add("...");
			}
			return options;
		}
		return null;
	}

	public List<IScriptLine> PartialMatches(string token)
	{
		return engine.Where((IScriptLine line) => line.LineCommand.MatchesPartial(token)).ToList();
	}

	public string GetContentHelp(IDataModel model, CodeBody body, HelpContext context)
	{
		if (context == null || body == null || body.StreamTypes == null)
		{
			return null;
		}
		if (!context.ContentBoundaryIndex.InRange(0, body.StreamTypes.Count))
		{
			return null;
		}
		switch (body.StreamTypes[context.ContentBoundaryIndex])
		{
		case ExpectedPointerType.Mart:
		{
			List<string> options2 = ReadOptions(model, "data.items.stats", context.Line);
			return Environment.NewLine.Join(options2);
		}
		case ExpectedPointerType.Movement:
		{
			List<string> options = ReadOptions(model, "movementtypes", context.Line);
			return Environment.NewLine.Join(options);
		}
		default:
			return null;
		}
	}

	public string GetHelp(IDataModel model, HelpContext context)
	{
		return GetHelp(model, null, context);
	}

	public string GetHelp(IDataModel model, CodeBody body, HelpContext context)
	{
		string currentLine = context.Line;
		if (string.IsNullOrWhiteSpace(currentLine))
		{
			return null;
		}
		if (context.Index == currentLine.Length && !currentLine.EndsWith(" "))
		{
			return null;
		}
		if (context.ContentBoundaryCount > 0 && body != null)
		{
			return GetContentHelp(model, body, context);
		}
		string[] tokens = ScriptLine.Tokenize(currentLine.Trim());
		List<IScriptLine> candidates = (from scriptLine in PartialMatches(tokens[0])
			where scriptLine.MatchesGame(gameHash)
			select scriptLine).ToList();
		if (tokens.Length > 1 && candidates.Any((IScriptLine candidate) => candidate.LineCode.Count > 1) && tokens[1].TryParseInt(out var num))
		{
			candidates = candidates.Where((IScriptLine scriptLine) => scriptLine.LineCode.Count < 2 || scriptLine.LineCode[1] == num).ToList();
		}
		if (context.Index > 0 && context.Index < context.Line.Length && (context.Line.Length == context.Index || context.Line[context.Index] == ' ') && (char.IsLetterOrDigit(context.Line[context.Index - 1]) || context.Line[context.Index - 1].IsAny("_~'\"-.".ToCharArray())))
		{
			tokens = ScriptLine.Tokenize(currentLine.Substring(0, context.Index).Trim());
			if (tokens.Length == 1)
			{
				candidates = candidates.Where((IScriptLine scriptLine) => scriptLine.LineCommand.MatchesPartial(tokens[0])).ToList();
				if (!context.IsSelection)
				{
					foreach (IScriptLine line in candidates)
					{
						if (line.LineCommand == tokens[0] && line.CountShowArgs() == 0)
						{
							return null;
						}
					}
				}
				candidates = SortOptions(candidates, tokens[0], (IScriptLine c) => c.LineCommand).ToList();
				return Environment.NewLine.Join(from scriptLine in candidates.Take(10)
					select scriptLine.Usage);
			}
			candidates = candidates.Where((IScriptLine scriptLine) => scriptLine.LineCommand.Equals(tokens[0], StringComparison.CurrentCultureIgnoreCase)).ToList();
			int checkToken = 1;
			while (candidates.Count > 1 && checkToken < tokens.Length)
			{
				if (!tokens[checkToken].TryParseHex(out var codeValue))
				{
					break;
				}
				candidates = candidates.Where((IScriptLine scriptLine) => scriptLine.LineCode.Count <= checkToken || scriptLine.LineCode[checkToken] == codeValue).ToList();
				int num2 = checkToken;
				checkToken = num2 + 1;
			}
			IScriptLine syntax = candidates.FirstOrDefault();
			if (syntax != null)
			{
				List<IScriptArg> args = syntax.Args.Where((IScriptArg scriptArg) => scriptArg is ScriptArg).ToList();
				if (syntax is MacroScriptLine macro)
				{
					args = macro.ShortFormArgs.ToList();
				}
				int skipCount = syntax.LineCode.Count;
				if (skipCount == 0)
				{
					skipCount = 1;
				}
				if (args.Count + skipCount >= tokens.Length && tokens.Length >= skipCount + 1)
				{
					IScriptArg arg = args[tokens.Length - 1 - skipCount];
					string token = tokens[tokens.Length - 1];
					List<string> options = ReadOptions(model, arg.EnumTableName, token);
					if (options != null)
					{
						if (args.Count == tokens.Length - skipCount && options.Any((string option) => OptionName(option) == token))
						{
							return null;
						}
						return Environment.NewLine.Join(options);
					}
				}
			}
		}
		if (candidates.Count > 15)
		{
			return null;
		}
		if (candidates.Count == 0)
		{
			return null;
		}
		string partialDocumentation = string.Empty;
		if (candidates.Count == 1 && !candidates[0].Documentation.All(string.IsNullOrWhiteSpace))
		{
			if (candidates[0].CountShowArgs() <= tokens.Length - 1)
			{
				return null;
			}
			partialDocumentation = candidates[0].Usage + Environment.NewLine + string.Join(Environment.NewLine, candidates[0].Documentation);
		}
		if (context.Index > 0 && context.Index < context.Line.Length && context.Line[context.Index - 1] == ' ' && tokens.Length != 0)
		{
			int skipCount2 = candidates[0].LineCode.Count;
			if (skipCount2 == 0)
			{
				skipCount2 = 1;
			}
			List<IScriptArg> args2 = candidates[0].Args.Where((IScriptArg scriptArg) => scriptArg is ScriptArg).ToList();
			if (candidates[0] is MacroScriptLine macro2)
			{
				args2 = macro2.ShortFormArgs.ToList();
			}
			if ((tokens.Length - skipCount2).InRange(0, args2.Count))
			{
				IScriptArg arg2 = args2[tokens.Length - skipCount2];
				List<string> options2 = ReadOptions(model, arg2.EnumTableName, string.Empty);
				if (options2 != null)
				{
					if (partialDocumentation.Length > 0)
					{
						partialDocumentation += Environment.NewLine;
					}
					partialDocumentation += Environment.NewLine.Join(options2);
				}
			}
		}
		if (partialDocumentation.Length > 0)
		{
			return partialDocumentation;
		}
		IScriptLine perfectMatch = candidates.FirstOrDefault((IScriptLine candidate) => (currentLine + " ").StartsWith(candidate.LineCommand + " "));
		if (perfectMatch != null)
		{
			if (perfectMatch.CountShowArgs() == tokens.Length - 1)
			{
				return null;
			}
			return perfectMatch.Usage + Environment.NewLine + string.Join(Environment.NewLine, perfectMatch.Documentation);
		}
		IScriptLine bestMatch = candidates.FirstOrDefault((IScriptLine candidate) => tokens[0].Contains(candidate.LineCommand));
		if (bestMatch != null)
		{
			if (bestMatch.CountShowArgs() + bestMatch.LineCode.Count == tokens.Length)
			{
				return null;
			}
			return bestMatch.Usage + Environment.NewLine + Environment.NewLine.Join(bestMatch.Documentation);
		}
		return string.Join(Environment.NewLine, candidates.Select((IScriptLine scriptLine) => scriptLine.Usage));
	}

	public static int GetArgLength(IDataModel model, IScriptArg arg, int start, IDictionary<int, int> destinationLengths)
	{
		if (arg.Type == ArgType.Pointer && arg.PointerType != ExpectedPointerType.Unknown)
		{
			int destination = model.ReadPointer(start);
			if (destination >= 0 && destination < model.Count)
			{
				IFormattedRun run = model.GetNextRun(destination);
				IScriptStartRun scriptStart = run as IScriptStartRun;
				if (run is IScriptStartRun && scriptStart.Start == destination && scriptStart.Start > start)
				{
					return model.GetScriptLength(scriptStart, destinationLengths);
				}
				if (run.Start == destination)
				{
					if (run is NoInfoRun || run.PointerSources == null)
					{
						return -1;
					}
					if (run is IScriptStartRun && scriptStart.Start < start)
					{
						return 1;
					}
					if (run is IScriptStartRun)
					{
						return -1;
					}
					if (run.PointerSources.Count == 1 && string.IsNullOrEmpty(model.GetAnchorFromAddress(-1, destination)))
					{
						return run.Length;
					}
				}
				else if (arg.PointerType == ExpectedPointerType.Text)
				{
					return PCSString.ReadString(model, destination, allowCharacterRepeates: true);
				}
			}
		}
		return -1;
	}

	private string[] Decompile(IDataModel data, int index, int length, CodeBody updateBody, ref int existingSectionCount)
	{
		List<string> results = new List<string>();
		IFormattedRun nextAnchor = data.GetNextAnchor(index);
		Dictionary<int, int> destinations = new Dictionary<int, int>();
		ISet<int> linesWithLabelsToUpdate = new HashSet<int>();
		DecompileLabelLibrary labels = new DecompileLabelLibrary(data, index, length);
		List<ExpectedPointerType> streamTypes = new List<ExpectedPointerType>();
		while (length > 0)
		{
			if (index == nextAnchor.Start)
			{
				if (nextAnchor is IScriptStartRun)
				{
					if (results.Count > 0)
					{
						results.Add(string.Empty);
					}
					results.Add($"{labels.AddressToLabel(nextAnchor.Start, isScriptAddress: true)}: # {nextAnchor.Start:X6}");
					linesWithLabelsToUpdate.Add(results.Count - 1);
				}
				else if (nextAnchor is IStreamRun && destinations.ContainsKey(index))
				{
					index += nextAnchor.Length;
					length -= nextAnchor.Length;
				}
				nextAnchor = data.GetNextAnchor(nextAnchor.Start + nextAnchor.Length);
				continue;
			}
			if (index > nextAnchor.Start)
			{
				nextAnchor = data.GetNextAnchor(nextAnchor.Start + nextAnchor.Length);
				continue;
			}
			IScriptLine line = engine.GetMatchingLineOrMacro(gameHash, data, index);
			if (line == null)
			{
				results.Add($".raw {data[index]:X2}");
				index++;
				length--;
				continue;
			}
			results.Add("  " + line.Decompile(data, index, labels, streamTypes));
			if (line.Args.Any((IScriptArg arg) => arg.Type == ArgType.Pointer && arg.PointerType == ExpectedPointerType.Script))
			{
				linesWithLabelsToUpdate.Add(results.Count - 1);
			}
			int compiledByteLength = line.CompiledByteLength(data, index, destinations);
			index += compiledByteLength;
			length -= compiledByteLength;
			if ((!destinations.ContainsKey(index) || !(nextAnchor is IScriptStartRun) || nextAnchor.Start != index) && (!destinations.ContainsKey(index + 1) || !(nextAnchor is IScriptStartRun) || nextAnchor.Start != index + 1) && (!destinations.ContainsKey(index) || !(nextAnchor is IStreamRun) || nextAnchor.Start != index) && (!destinations.ContainsKey(index + 1) || !(nextAnchor is IStreamRun) || nextAnchor.Start != index + 1) && (!destinations.ContainsKey(index + 2) || !(nextAnchor is IStreamRun) || nextAnchor.Start != index + 2) && (!destinations.ContainsKey(index + 3) || !(nextAnchor is IStreamRun) || nextAnchor.Start != index + 3) && line.IsEndingCommand)
			{
				break;
			}
		}
		foreach (int label in labels.AutoLabels.ToList())
		{
			int autoIndex = results.Count.Range().FirstOrDefault((int index2) => results[index2].Contains($"<{label:X6}>"));
			if (data.GetNextRun(label) is IStreamRun)
			{
				results[autoIndex] = results[autoIndex].Replace($"<{label:X6}>", "<auto>");
			}
		}
		IReadOnlyDictionary<string, string> sections = labels.FinalizeLabels(ref existingSectionCount);
		foreach (int i in linesWithLabelsToUpdate)
		{
			results[i] = labels.FinalizeLine(sections, results[i]);
		}
		if (updateBody != null)
		{
			updateBody.StreamTypes = streamTypes;
		}
		return results.ToArray();
	}
}
