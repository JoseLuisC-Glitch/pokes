using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class CodeBody : ViewModelCore
{
	public const int MaxEventTextWidth = 214;

	private readonly IDataModel model;

	private readonly ScriptParser parser;

	private readonly IDataInvestigator investigator;

	private readonly int gameHash;

	private string label;

	private int address;

	private int compiledLength;

	private bool hasError;

	private string errorText;

	private StubCommand findUsesCommand;

	private StubCommand gotoSourceCommand;

	private StubCommand gotoAddressCommand;

	private string selectedText;

	private bool ignoreEditorContentUpdates;

	private string helpContent;

	public string Label
	{
		get
		{
			return label;
		}
		set
		{
			TryUpdate(ref label, value, "Label");
		}
	}

	public int Address
	{
		get
		{
			return address;
		}
		set
		{
			TryUpdate(ref address, value, "Address");
		}
	}

	public int CompiledLength
	{
		get
		{
			return compiledLength;
		}
		set
		{
			Set(ref compiledLength, value, "CompiledLength");
		}
	}

	public bool HasError
	{
		get
		{
			return hasError;
		}
		set
		{
			Set(ref hasError, value, "HasError");
		}
	}

	public string ErrorText
	{
		get
		{
			return errorText;
		}
		set
		{
			Set(ref errorText, value, "ErrorText");
		}
	}

	public ScriptParser Parser => parser;

	public bool CanInsertFlag
	{
		get
		{
			if (investigator == null || model.SpartanMode)
			{
				return false;
			}
			HelpContext context = SplitCurrentLine();
			if (context.ContentBoundaryCount != 0)
			{
				return false;
			}
			if (context.Index == 0 || context.Line[context.Index - 1] != ' ')
			{
				return false;
			}
			IScriptLine line = parser.FirstMatch(context.Line.Trim());
			if (line == null)
			{
				return false;
			}
			string[] tokens = ScriptLine.Tokenize(context.Line.Substring(0, context.Index));
			if (tokens.Length == 0)
			{
				return false;
			}
			IReadOnlyList<IScriptArg> args = ((line is MacroScriptLine macro) ? macro.ShortFormArgs : line.Args);
			if (args.Count < tokens.Length)
			{
				return false;
			}
			IScriptArg currentArg = args[tokens.Length - 1];
			if (currentArg.Name == "flag" && currentArg.Type == ArgType.Short)
			{
				if (!(currentArg.EnumTableName == "|h"))
				{
					return ScriptArg.IsNumberOrNameSpec(currentArg.EnumTableName);
				}
				return true;
			}
			return false;
		}
	}

	public bool CanInsertVar
	{
		get
		{
			if (investigator == null || model.SpartanMode)
			{
				return false;
			}
			HelpContext context = SplitCurrentLine();
			if (context.ContentBoundaryCount != 0)
			{
				return false;
			}
			if (context.Index == 0 || context.Line[context.Index - 1] != ' ')
			{
				return false;
			}
			IScriptLine line = parser.FirstMatch(context.Line.Trim());
			if (line == null)
			{
				return false;
			}
			string[] tokens = ScriptLine.Tokenize(context.Line.Substring(0, context.Index));
			if (tokens.Length == 0)
			{
				return false;
			}
			IReadOnlyList<IScriptArg> args = ((line is MacroScriptLine macro) ? macro.ShortFormArgs : line.Args);
			if (args.Count < tokens.Length)
			{
				return false;
			}
			IScriptArg currentArg = args[tokens.Length - 1];
			if (currentArg.Name == "variable" && currentArg.Type == ArgType.Short)
			{
				return currentArg.EnumTableName == "scriptvariablealiases";
			}
			return false;
		}
	}

	/// <summary>
	/// true if the user right-clicked on a variable or flag
	/// </summary>
	public bool CanFindUses
	{
		get
		{
			if (CaretPosition < 0 || model.SpartanMode)
			{
				return false;
			}
			HelpContext context = SplitCurrentLine();
			if (context.ContentBoundaryCount != 0)
			{
				return false;
			}
			int left = context.Index;
			int right = context.Index;
			while (left.InRange(1, context.Line.Length) && context.Line[left] != ' ')
			{
				left--;
			}
			for (; right < context.Line.Length && context.Line[right] != ' '; right++)
			{
			}
			string token = context.Line.Substring(left, right - left).Trim();
			bool isNumber = token.TryParseInt(out var value);
			if (!isNumber && !LooksLikeName(token))
			{
				return false;
			}
			IScriptLine line = parser.FirstMatch(context.Line.Trim());
			if (line == null)
			{
				return false;
			}
			if (!isNumber && !TryParseFlagName(line, token, out value))
			{
				return false;
			}
			if (line.Args.All((IScriptArg arg) => arg.Name != "variable" && arg.Name != "flag"))
			{
				return false;
			}
			return true;
		}
	}

	public bool CanGotoAddress
	{
		get
		{
			if (CaretPosition < 0 || model.SpartanMode)
			{
				return false;
			}
			HelpContext context = SplitCurrentLine();
			if (context.ContentBoundaryCount != 0)
			{
				return false;
			}
			int left = context.Index;
			int right = context.Index;
			while (left.InRange(1, context.Line.Length) && context.Line[left] != ' ')
			{
				left--;
			}
			for (; right < context.Line.Length && context.Line[right] != ' '; right++)
			{
			}
			string token = context.Line.Substring(left, right - left).Trim();
			if (token.StartsWith("<"))
			{
				string text = token;
				token = text.Substring(1, text.Length - 1);
			}
			if (token.EndsWith(">"))
			{
				string text = token;
				token = text.Substring(0, text.Length - 1);
			}
			if (!token.TryParseHex(out var _))
			{
				return model.GetAddressFromAnchor(new ModelDelta(), -1, token) != -134217728;
			}
			return true;
		}
	}

	public bool CanGotoSource
	{
		get
		{
			string table;
			string parsedToken;
			return TryGetSourceInfo(out table, out parsedToken);
		}
	}

	public ICommand FindUsesCommand => StubCommand(ref findUsesCommand, FindUses, () => CanFindUses);

	public ICommand GotoSourceCommand => StubCommand(ref gotoSourceCommand, GotoSource, () => CanGotoSource);

	public ICommand GotoAddressCommand => StubCommand(ref gotoAddressCommand, GotoAddress, () => CanGotoAddress);

	public int CaretPosition
	{
		get
		{
			return Editor.CaretIndex;
		}
		set
		{
			if (Editor.CaretIndex != value)
			{
				Editor.CaretIndex = value;
				HelpContext context = SplitCurrentLine();
				HelpSourceChanged.Raise(this, context);
				NotifyPropertiesChanged("CanInsertFlag", "CanInsertVar", "CanFindUses", "CanGotoSource", "CanGotoAddress");
				findUsesCommand.RaiseCanExecuteChanged();
				gotoSourceCommand.RaiseCanExecuteChanged();
			}
		}
	}

	public string SelectedText
	{
		get
		{
			return selectedText;
		}
		set
		{
			Set(ref selectedText, value, (string old) =>
			{
				if (!string.IsNullOrEmpty(selectedText) && !selectedText.Contains(Environment.NewLine))
				{
					HelpContext helpContext = SplitCurrentLine();
					HelpSourceChanged.Raise(this, helpContext with
					{
						Index = helpContext.Index + selectedText.TrimEnd().Length,
						IsSelection = true
					});
				}
			}, "SelectedText");
		}
	}

	public TextEditorViewModel Editor { get; } = new TextEditorViewModel
	{
		PreFormatter = new CodeTextFormatter()
	};

	public IReadOnlyList<ExpectedPointerType> StreamTypes { get; set; }

	public string Content
	{
		get
		{
			return Editor.Content;
		}
		set
		{
			if (Editor.Content != value)
			{
				using (ViewModelCore.Scope(ref ignoreEditorContentUpdates, value: true, (bool old) =>
				{
					ignoreEditorContentUpdates = old;
				}))
				{
					ClearErrors();
					string previousValue = Editor.Content;
					Editor.Content = value;
					NotifyPropertyChanged("Content");
					ContentChanged.Raise(this, new ExtendedPropertyChangedEventArgs<string>(previousValue, "Content"));
					EvaluateTextLength();
				}
			}
		}
	}

	public string HelpContent
	{
		get
		{
			return helpContent;
		}
		set
		{
			TryUpdate(ref helpContent, value, "HelpContent");
		}
	}

	public event EventHandler<ExtendedPropertyChangedEventArgs<string>> ContentChanged;

	public event EventHandler<ISet<(int, int)>> RequestShowSearchResult;

	public event EventHandler<HelpContext> HelpSourceChanged;

	public void InsertFlag()
	{
		StringBuilder content = new StringBuilder(Content.Substring(0, CaretPosition));
		string afterContent = Content.Substring(CaretPosition);
		int flag = investigator.FindNextUnusedFlag();
		string newContent = $"0x{flag:X4}";
		HelpContext context = SplitCurrentLine();
		string lineContent = context.Line.Substring(0, context.Index) + newContent;
		IScriptLine line = parser.FirstMatch(lineContent.Trim());
		if (line != null)
		{
			if (line.ErrorCheck(lineContent, out string[] _) != null)
			{
				newContent += " ";
			}
			content.Append(newContent);
			content.Append(afterContent);
			int caret = Editor.CaretIndex;
			Content = content.ToString();
			Editor.CaretIndex = caret + newContent.Length;
			NotifyPropertyChanged("CanInsertFlag");
		}
		Editor.FocusKeyboard();
	}

	public void InsertVar()
	{
		StringBuilder content = new StringBuilder(Content.Substring(0, CaretPosition));
		string afterContent = Content.Substring(CaretPosition);
		int variable = investigator.FindNextUnusedVariable();
		string newContent = $"0x{variable:X4}";
		HelpContext context = SplitCurrentLine();
		string lineContent = context.Line.Substring(0, context.Index) + newContent;
		IScriptLine line = parser.FirstMatch(lineContent.Trim());
		if (line != null)
		{
			if (line.ErrorCheck(lineContent, out string[] _) != null)
			{
				newContent += " ";
			}
			content.Append(newContent);
			content.Append(afterContent);
			int caret = Editor.CaretIndex;
			Content = content.ToString();
			Editor.CaretIndex = caret + newContent.Length;
			NotifyPropertyChanged("CanInsertVar");
		}
		Editor.FocusKeyboard();
	}

	public void InsertFlagOrVar()
	{
		if (CanInsertFlag)
		{
			InsertFlag();
		}
		else if (CanInsertVar)
		{
			InsertVar();
		}
	}

	private static bool LooksLikeName(string token)
	{
		if (token.Length > 0)
		{
			if (!char.IsLetter(token[0]))
			{
				return token[0] == '_';
			}
			return true;
		}
		return false;
	}

	/// <summary>
	/// A flag that has a name (the battle options, badges and start menu flags) is written as that name instead of a number.
	/// </summary>
	private bool TryParseFlagName(IScriptLine line, string token, out int value)
	{
		value = 0;
		if (!LooksLikeName(token))
		{
			return false;
		}
		foreach (IScriptArg arg in line.Args)
		{
			if (arg is ScriptArg { Name: "flag", IsNumberOrName: not false } scriptArg && scriptArg.TryParseValue(model, token, out value))
			{
				return true;
			}
		}
		return false;
	}

	public void FindUses()
	{
		HelpContext context = SplitCurrentLine();
		if (context.ContentBoundaryCount != 0)
		{
			return;
		}
		int left = context.Index;
		int right;
		for (right = context.Index; right < context.Line.Length && context.Line[right] != ' '; right++)
		{
		}
		while (left.InRange(0, context.Line.Length) && context.Line[left] != ' ')
		{
			left--;
		}
		string token = context.Line.Substring(left, right - left).Trim();
		bool isNumber = token.TryParseInt(out var value);
		if (!isNumber && !LooksLikeName(token))
		{
			return;
		}
		IScriptLine line = parser.FirstMatch(context.Line.Trim());
		if (line != null && (isNumber || TryParseFlagName(line, token, out value)))
		{
			if (value < 16384)
			{
				HashSet<(int, int)> flags = Flags.FindFlagUsages(model, parser, value);
				RequestShowSearchResult.Raise(this, flags);
			}
			else
			{
				HashSet<(int, int)> variables = Flags.FindVarUsages(model, parser, value);
				RequestShowSearchResult.Raise(this, variables);
			}
		}
	}

	public void GotoAddress()
	{
		if (CaretPosition < 0)
		{
			return;
		}
		HelpContext context = SplitCurrentLine();
		if (context.ContentBoundaryCount != 0)
		{
			return;
		}
		int left = context.Index;
		int right = context.Index;
		while (left.InRange(1, context.Line.Length) && context.Line[left] != ' ')
		{
			left--;
		}
		for (; right < context.Line.Length && context.Line[right] != ' '; right++)
		{
		}
		string token = context.Line.Substring(left, right - left).Trim();
		if (token.StartsWith("<"))
		{
			string text = token;
			token = text.Substring(1, text.Length - 1);
		}
		if (token.EndsWith(">"))
		{
			string text = token;
			token = text.Substring(0, text.Length - 1);
		}
		if (token.TryParseHex(out var result))
		{
			RequestShowSearchResult.Raise(this, new HashSet<(int, int)> { (result, result) });
			return;
		}
		int address = model.GetAddressFromAnchor(new ModelDelta(), -1, token);
		if (address != -134217728)
		{
			RequestShowSearchResult.Raise(this, new HashSet<(int, int)> { (address, address) });
		}
	}

	private bool TryGetSourceInfo(out string table, out string parsedToken)
	{
		table = null;
		parsedToken = null;
		if (model.SpartanMode)
		{
			return false;
		}
		HelpContext context = SplitCurrentLine();
		string[] tokens = ScriptLine.Tokenize(context.Line);
		int token = 0;
		int caret = 0;
		while (caret < context.Index)
		{
			if (context.Line[caret] == ' ')
			{
				caret++;
				continue;
			}
			caret += tokens[token].Length;
			if (caret >= context.Index)
			{
				break;
			}
			token++;
		}
		if (token == 0)
		{
			return false;
		}
		IScriptLine line = parser.FirstMatch(context.Line.Trim());
		if (line == null)
		{
			return false;
		}
		if (token >= tokens.Length)
		{
			return false;
		}
		parsedToken = tokens[token];
		IReadOnlyList<IScriptArg> args = line.Args;
		if (line is MacroScriptLine macro)
		{
			args = macro.ShortFormArgs;
			token--;
		}
		else if (line is ScriptLine script)
		{
			token -= script.LineCode.Count;
		}
		if (args.Count <= token || token < 0)
		{
			return false;
		}
		table = args[token].EnumTableName;
		if (table == null)
		{
			return false;
		}
		if (model.GetTable(table) == null)
		{
			return false;
		}
		return true;
	}

	public void GotoSource()
	{
		if (TryGetSourceInfo(out string tableName, out string token) && ArrayRunEnumSegment.TryParse(tableName, model, token, out var index))
		{
			ITableRun run = model.GetTable(tableName);
			int destination = run.Start + run.ElementLength * index;
			RequestShowSearchResult.Raise(this, new HashSet<(int, int)> { (destination, destination) });
		}
	}

	public bool TryInsertAuto()
	{
		if (model.SpartanMode)
		{
			return false;
		}
		HelpContext context = SplitCurrentLine();
		if (context.ContentBoundaryCount != 0)
		{
			return false;
		}
		string[] tokens = ScriptLine.Tokenize(context.Line);
		if (context.Line.Length > context.Index + 1)
		{
			return false;
		}
		if (!context.Line.EndsWith(" "))
		{
			return false;
		}
		IScriptLine line = parser.FirstMatch(context.Line.Trim());
		if (line == null)
		{
			return false;
		}
		IReadOnlyList<IScriptArg> args = line.Args;
		int token = tokens.Length;
		if (line is MacroScriptLine macro)
		{
			args = macro.ShortFormArgs;
			token--;
		}
		else if (line is ScriptLine script)
		{
			token -= script.LineCode.Count;
		}
		if (token < 0 || token >= args.Count)
		{
			return false;
		}
		if (args[token].Type == ArgType.Pointer && args[token].PointerType.IsAny(ExpectedPointerType.Mart, ExpectedPointerType.SpriteTemplate, ExpectedPointerType.Text, ExpectedPointerType.Movement, ExpectedPointerType.Decor))
		{
			string before = Content.Substring(0, CaretPosition + 1);
			string after = Content.Substring(CaretPosition + 1);
			using (ViewModelCore.Scope(ref ignoreEditorContentUpdates, value: true, (bool old) =>
			{
				ignoreEditorContentUpdates = old;
			}))
			{
				Editor.Content = before + "<auto>" + after;
				return true;
			}
		}
		return false;
	}

	public bool TryCompleteCommandToken()
	{
		if (model.SpartanMode)
		{
			return false;
		}
		HelpContext context = SplitCurrentLine();
		if (context.ContentBoundaryCount != 0)
		{
			return false;
		}
		string[] tokens = ScriptLine.Tokenize(context.Line);
		if (tokens.Length != 1)
		{
			return false;
		}
		if (context.Line.Length > context.Index + 1)
		{
			return false;
		}
		if (!context.Line.EndsWith(" "))
		{
			return false;
		}
		if (parser.FirstMatch(context.Line.Trim()) != null)
		{
			return false;
		}
		List<IScriptLine> candidates = parser.PartialMatches(tokens[0]);
		if (candidates.Count == 0)
		{
			return false;
		}
		candidates = ScriptParser.SortOptions(candidates, tokens[0], (IScriptLine c) => c.LineCommand).ToList();
		string before = Content.Substring(0, CaretPosition - tokens[0].Length);
		string content = Content;
		int caretPosition = CaretPosition;
		string after = content.Substring(caretPosition, content.Length - caretPosition);
		using (ViewModelCore.Scope(ref ignoreEditorContentUpdates, value: true, (bool old) =>
		{
			ignoreEditorContentUpdates = old;
		}))
		{
			Editor.Content = before + candidates[0].LineCommand + after;
			Editor.CaretIndex += candidates[0].LineCommand.Length - tokens[0].Length + 1;
			return true;
		}
	}

	public HelpContext SplitCurrentLine()
	{
		int value = Math.Min(CaretPosition, Content.Length);
		List<string> lines = Content.Split('\r', '\n').ToList();
		int contentBoundaryCount = 0;
		int contentBoundaryIndex = 0;
		int i;
		for (i = 0; value > lines[i].Length; i++)
		{
			if (lines[i].Trim() == "{")
			{
				contentBoundaryCount++;
				contentBoundaryIndex++;
			}
			if (lines[i].Trim() == "}")
			{
				contentBoundaryCount--;
			}
			value -= lines[i].Length + 1;
		}
		return new HelpContext(lines[i], value, contentBoundaryCount, contentBoundaryIndex - 1);
	}

	private HelpContext SplitLine(int lineIndex, int characterIndex)
	{
		List<string> lines = Content.Split('\n').ToList();
		if (!lineIndex.InRange(0, lines.Count))
		{
			return null;
		}
		int contentBoundaryCount = 0;
		int contentBoundaryIndex = 0;
		for (int i = 0; i < lineIndex; i++)
		{
			if (lines[i].Trim() == "{")
			{
				contentBoundaryCount++;
				contentBoundaryIndex++;
			}
			if (lines[i].Trim() == "}")
			{
				contentBoundaryCount--;
			}
		}
		string[] cleanLine = lines[lineIndex].Split('\r', StringSplitOptions.RemoveEmptyEntries);
		if (cleanLine.Length == 0)
		{
			return null;
		}
		return new HelpContext(cleanLine[0], characterIndex, contentBoundaryCount, contentBoundaryIndex - 1);
	}

	public CodeBody(IDataModel model, ScriptParser parser, IDataInvestigator investigator)
	{
		this.model = model;
		this.parser = parser;
		this.investigator = investigator;
		gameHash = model.GetShortGameCode();
		Editor.Bind("Content", (TextEditorViewModel sender, PropertyChangedEventArgs e) =>
		{
			if (!ignoreEditorContentUpdates)
			{
				NotifyPropertyChanged("Content");
				ContentChanged.Raise(this, (ExtendedPropertyChangedEventArgs<string>)e);
				EvaluateTextLength();
			}
		});
		Editor.Bind("CaretIndex", (TextEditorViewModel sender, PropertyChangedEventArgs e) =>
		{
			NotifyPropertyChanged("CaretPosition");
		});
	}

	public void SaveCaret(int lengthDelta)
	{
		Editor.CaretIndex += lengthDelta;
	}

	public void ClearErrors()
	{
		HasError = false;
		ErrorText = string.Empty;
		Editor.ErrorLocations.Clear();
	}

	public void EvaluateTextLength()
	{
		if (model.SpartanMode)
		{
			return;
		}
		foreach (ScriptLineFormatInfo streamLine in LookForStreamLines())
		{
			if (streamLine.Type != ExpectedPointerType.Text)
			{
				continue;
			}
			foreach (TextSegment error in model.TextConverter.GetOverflow(streamLine.Text, 214))
			{
				Editor.ErrorLocations.Add(error with
				{
					Line = error.Line + streamLine.LineNumber
				});
			}
		}
	}

	public void WatchForCompileErrors(object? sender, ScriptErrorInfo e)
	{
		HasError = true;
		ErrorText = e.Message;
		Editor.ErrorLocations.Add(e.Segment);
	}

	public IList<ScriptLineFormatInfo> LookForStreamLines()
	{
		List<ScriptLineFormatInfo> results = new List<ScriptLineFormatInfo>();
		Queue<ExpectedPointerType> queue = new Queue<ExpectedPointerType>();
		string[] lines = Content.SplitLines();
		for (int i = 0; i < lines.Length; i++)
		{
			if (lines[i].Trim() == "{")
			{
				ExpectedPointerType type = ((queue.Count != 0) ? queue.Dequeue() : ExpectedPointerType.Unknown);
				i++;
				while (i < lines.Length && lines[i].Trim() != "}")
				{
					results.Add(new ScriptLineFormatInfo(i, type, lines[i]));
					i++;
					if (lines.Length <= i)
					{
						break;
					}
				}
				continue;
			}
			IScriptLine command = parser.FirstMatch(lines[i]);
			if (command == null)
			{
				continue;
			}
			queue.Clear();
			foreach (IScriptArg arg in command.Args)
			{
				if (arg.Type == ArgType.Pointer && !arg.PointerType.IsAny(ExpectedPointerType.Script, ExpectedPointerType.Unknown))
				{
					queue.Enqueue(arg.PointerType);
				}
			}
		}
		return results;
	}

	public IReadOnlyList<AutocompleteItem> GetTokenComplete(string line, int lineIndex, int characterIndex)
	{
		if (characterIndex < line.Length && line[characterIndex] != ' ')
		{
			return null;
		}
		List<AutocompleteItem> results = new List<AutocompleteItem>();
		HelpContext context = SplitLine(lineIndex, characterIndex);
		if (context == null)
		{
			return null;
		}
		string before = line.Substring(0, characterIndex);
		string after = line.Substring(characterIndex);
		string[] tokens = ScriptLine.Tokenize(before.Trim());
		if (tokens.Length == 0)
		{
			return null;
		}
		if (before.EndsWith(" "))
		{
			tokens = tokens.Concat(new string[1] { string.Empty }).ToArray();
		}
		if (context.ContentBoundaryCount > 0)
		{
			if (StreamTypes == null || !context.ContentBoundaryIndex.InRange(0, StreamTypes.Count))
			{
				return null;
			}
			switch (StreamTypes[context.ContentBoundaryIndex])
			{
			case ExpectedPointerType.Mart:
			{
				List<string> options2 = parser.ReadOptions(model, "data.items.stats", context.Line);
				results.AddRange(options2.Select((string op) => new AutocompleteItem(op, op)));
				break;
			}
			case ExpectedPointerType.Movement:
			{
				List<string> options = parser.ReadOptions(model, "movementtypes", context.Line);
				results.AddRange(options.Select((string op) => new AutocompleteItem(op, op)));
				break;
			}
			default:
				return null;
			}
		}
		else if (tokens.Length == 1)
		{
			List<IScriptLine> candidates = (from scriptLine in parser.PartialMatches(tokens[0])
				where scriptLine.MatchesGame(gameHash)
				select scriptLine).ToList();
			candidates = candidates.Where((IScriptLine scriptLine) => scriptLine.LineCommand.MatchesPartial(tokens[0])).ToList();
			if (!context.IsSelection)
			{
				foreach (IScriptLine line2 in candidates)
				{
					if (line2.LineCommand == tokens[0] && line2.CountShowArgs() == 0)
					{
						return null;
					}
				}
			}
			candidates = ScriptParser.SortOptions(candidates, tokens[0], (IScriptLine c) => c.LineCommand).ToList();
			int length = before.Length - tokens[0].Length;
			if (length >= 0)
			{
				before = before.Substring(0, length);
				results.AddRange(candidates.Select((IScriptLine op) =>
				{
					string text = after;
					if (string.IsNullOrEmpty(text) && op.Args.Count + op.LineCode.Count > 1)
					{
						text = " ";
					}
					return new AutocompleteItem(op.Usage, before + op.LineCommand + text);
				}));
			}
		}
		else
		{
			List<IScriptLine> candidates2 = (from scriptLine in parser.PartialMatches(tokens[0])
				where scriptLine.MatchesGame(gameHash)
				select scriptLine).ToList();
			candidates2 = candidates2.Where((IScriptLine scriptLine) => scriptLine.LineCommand.Equals(tokens[0], StringComparison.CurrentCultureIgnoreCase)).ToList();
			int checkToken = 1;
			while (candidates2.Count > 1 && checkToken < tokens.Length)
			{
				if (!tokens[checkToken].TryParseHex(out var codeValue))
				{
					break;
				}
				candidates2 = candidates2.Where((IScriptLine scriptLine) => scriptLine.LineCode.Count <= checkToken || scriptLine.LineCode[checkToken] == codeValue).ToList();
				int num = checkToken;
				checkToken = num + 1;
			}
			IScriptLine syntax = candidates2.FirstOrDefault();
			if (syntax != null)
			{
				IReadOnlyList<IScriptArg> args = syntax.Args.Where((IScriptArg scriptArg) => scriptArg is ScriptArg).ToList();
				if (syntax is MacroScriptLine macro)
				{
					args = macro.ShortFormArgs;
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
					List<string> options3 = parser.ReadOptions(model, arg.EnumTableName, token);
					if (options3 == null)
					{
						return null;
					}
					if (args.Count == tokens.Length - skipCount && options3.Any((string option) => ScriptParser.OptionName(option) == token))
					{
						return null;
					}
					before = before.Substring(0, before.Length - token.Length);
					if (string.IsNullOrEmpty(after) && tokens.Length - skipCount < args.Count)
					{
						after = " ";
					}
					results.AddRange(options3.Select((string op) => new AutocompleteItem(op, before + op.Split('#').First().Trim() + after)));
				}
			}
		}
		return results;
	}
}
