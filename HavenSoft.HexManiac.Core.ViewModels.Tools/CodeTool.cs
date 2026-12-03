using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class CodeTool : ViewModelCore, IToolViewModel, INotifyPropertyChanged
{
	private CodeMode mode;

	private readonly Singletons singletons;

	private readonly ThumbParser thumb;

	private ScriptParser scriptParser;

	private IReadOnlyList<IScriptLine> scriptParserLines;

	private readonly ScriptParser battleScript;

	private readonly ScriptParser animationScript;

	private readonly ScriptParser battleAIScript;

	private readonly ViewPort viewPort;

	private readonly IDataModel model;

	private readonly Selection selection;

	private readonly ChangeHistory<ModelDelta> history;

	private readonly IRaiseMessageTab messageTab;

	private readonly IDelayWorkTimer recompileTimer;

	private bool isSelected;

	private bool insertAutoActive = true;

	private bool showErrorText;

	private string errorText;

	private int fontSize = 12;

	private StubCommand isEventScript;

	private bool canRepointThumb;

	private bool ignoreContentUpdates;

	public string Name => "Code Tool";

	/// <summary>
	/// The event-script parser. The model loads its metadata (including a ROM's own 'scriptmacros' commands) on a background
	/// thread, so the first parser built can predate those commands: rebuild it whenever the model's command set changes.
	/// </summary>
	private ScriptParser script
	{
		get
		{
			IReadOnlyList<IScriptLine> lines = model.GetScriptLines(singletons.ScriptLines);
			if (scriptParser == null || lines != scriptParserLines)
			{
				scriptParserLines = lines;
				bool requireCompleteAddresses = scriptParser?.RequireCompleteAddresses ?? true;
				scriptParser = new ScriptParser(model.GetShortGameCode(), lines, 2)
				{
					RequireCompleteAddresses = requireCompleteAddresses
				};
			}
			return scriptParser;
		}
	}

	public bool IsReadOnly => Mode == CodeMode.Raw;

	public bool UseSingleContent => !UseMultiContent;

	public bool UseMultiContent => Mode.IsAny(CodeMode.Script, CodeMode.BattleScript, CodeMode.AnimationScript, CodeMode.TrainerAiScript);

	public IDataInvestigator Investigator { get; set; }

	public bool IsSelected
	{
		get
		{
			return isSelected;
		}
		set
		{
			Set(ref isSelected, value, (bool old) =>
			{
				UpdateContent();
			}, "IsSelected");
		}
	}

	public bool InsertAutoActive
	{
		get
		{
			return insertAutoActive;
		}
		set
		{
			Set(ref insertAutoActive, value, "InsertAutoActive");
		}
	}

	public bool ShowErrorText
	{
		get
		{
			return showErrorText;
		}
		private set
		{
			TryUpdate(ref showErrorText, value, "ShowErrorText");
		}
	}

	public string ErrorText
	{
		get
		{
			return errorText;
		}
		private set
		{
			TryUpdate(ref errorText, value, "ErrorText");
		}
	}

	public int FontSize
	{
		get
		{
			return fontSize;
		}
		set
		{
			TryUpdate(ref fontSize, value, "FontSize");
		}
	}

	public CodeMode Mode
	{
		get
		{
			return mode;
		}
		set
		{
			if (TryUpdateEnum(ref mode, value, "Mode"))
			{
				UpdateContent();
				NotifyPropertyChanged("IsReadOnly");
				NotifyPropertyChanged("UseSingleContent");
				NotifyPropertyChanged("UseMultiContent");
			}
		}
	}

	public TextEditorViewModel Editor { get; } = new TextEditorViewModel();

	public string Content
	{
		get
		{
			return Editor.Content;
		}
		set
		{
			if (!ignoreContentUpdates)
			{
				if (Editor.Content != value)
				{
					Editor.Content = value;
				}
				else
				{
					CompileChanges();
				}
			}
		}
	}

	public ObservableCollection<CodeBody> Contents { get; } = new ObservableCollection<CodeBody>();

	public ThumbParser Parser => thumb;

	public ScriptParser ScriptParser => script;

	public ScriptParser BattleScriptParser => battleScript;

	public ScriptParser AnimationScriptParser => animationScript;

	public ScriptParser BattleAIScriptParser => battleAIScript;

	public ICommand IsEventScript => StubCommand(ref isEventScript, ExecuteIsEventScript);

	public double SingleBoxVerticalOffset { get; set; }

	public double MultiBoxVerticalOffset { get; set; }

	public bool CanRepointThumb
	{
		get
		{
			return canRepointThumb;
		}
		private set
		{
			Set(ref canRepointThumb, value, "CanRepointThumb");
		}
	}

	public event EventHandler<ErrorInfo> ModelDataChanged;

	public event EventHandler AttentionNewContent;

	public event EventHandler<(int originalLocation, int newLocation)> ModelDataMoved;

	private void ExecuteIsEventScript()
	{
		int searchPoint = selection.Scroll.ViewPointToDataIndex(selection.SelectionStart);
		ScriptParser.FormatScript<XSERun>(history.CurrentChange, model, searchPoint);
	}

	public CodeTool(Singletons singletons, ViewPort viewPort, Selection selection, ChangeHistory<ModelDelta> history, IRaiseMessageTab messageTab)
	{
		CodeTool codeTool = this;
		this.singletons = singletons;
		recompileTimer = singletons.WorkDispatcher.CreateDelayTimer();
		int gameHash = viewPort.Model.GetShortGameCode();
		thumb = new ThumbParser(singletons);
		model = viewPort.Model;
		battleScript = new ScriptParser(gameHash, singletons.BattleScriptLines, 61);
		animationScript = new ScriptParser(gameHash, singletons.AnimationScriptLines, 8);
		battleAIScript = new ScriptParser(gameHash, singletons.BattleAIScriptLines, 90);
		this.viewPort = viewPort;
		model = viewPort.Model;
		this.selection = selection;
		this.history = history;
		this.messageTab = messageTab;
		selection.PropertyChanged += (object? sender, PropertyChangedEventArgs e) =>
		{
			if (e.PropertyName == "SelectionStart")
			{
				if (selection.SelectionStart == selection.SelectionEnd)
				{
					codeTool.UpdateContent();
				}
			}
			else if (e.PropertyName == "SelectionEnd")
			{
				codeTool.UpdateContent();
			}
		};
		SetupThumbKeywords(singletons);
		Editor.Bind("Content", (TextEditorViewModel sender, PropertyChangedEventArgs e) =>
		{
			if (!codeTool.ignoreContentUpdates)
			{
				codeTool.NotifyPropertyChanged("Content");
				codeTool.CompileChanges();
			}
		});
	}

	private void SetupThumbKeywords(Singletons singletons)
	{
		Editor.LineCommentHeader = "@";
		Editor.MultiLineCommentHeader = "/*";
		Editor.MultiLineCommentFooter = "*/";
		Editor.Keywords.Clear();
		HashSet<string> set = new HashSet<string>();
		foreach (IInstruction thumbInstructionTemplate in singletons.ThumbInstructionTemplates)
		{
			if (thumbInstructionTemplate is Instruction instr)
			{
				set.Add(instr.Operator);
			}
		}
		set.AddRange(new string[4] { ".word", ".byte", ".hword", ".align" });
		set.AddRange("beq bne bhs blo bcs bcc bmi bpl bvs bvc bhi bls bge blt bgt ble bal bnv".Split(' '));
		Editor.Keywords.AddRange(set);
		Editor.Constants.Clear();
		for (int i = 0; i <= 15; i++)
		{
			Editor.Constants.Add($"r{i}");
		}
		Editor.Constants.AddRange(new string[3] { "lr", "sp", "pc" });
	}

	public void DataForCurrentRunChanged()
	{
		UpdateContent();
	}

	public void UpdateContent()
	{
		if (ignoreContentUpdates || !isSelected)
		{
			return;
		}
		int start = Math.Min(model.Count - 1, selection.Scroll.ViewPointToDataIndex(selection.SelectionStart));
		int end = Math.Min(model.Count - 1, selection.Scroll.ViewPointToDataIndex(selection.SelectionEnd));
		if (start > end)
		{
			int num = end;
			int num2 = start;
			start = num;
			end = num2;
		}
		int length = end - start + 1;
		using (ViewModelCore.Scope(ref ignoreContentUpdates, value: true, (bool old) =>
		{
			ignoreContentUpdates = old;
		}))
		{
			if (length > 4096)
			{
				Editor.Content = "Too many bytes selected.";
				NotifyPropertyChanged("Content");
				return;
			}
			if (mode == CodeMode.Raw)
			{
				Editor.Content = RawParse(model, start, end - start + 1);
				NotifyPropertyChanged("Content");
				return;
			}
			if (length < 2 && mode == CodeMode.Thumb)
			{
				Editor.Content = string.Empty;
				NotifyPropertyChanged("Content");
				UpdateContents(-1, null);
				CanRepointThumb = CalculateCanRepointThumb();
				return;
			}
			if (mode == CodeMode.Script)
			{
				UpdateContents(start, script);
				return;
			}
			if (mode == CodeMode.BattleScript)
			{
				UpdateContents(start, battleScript);
				return;
			}
			if (mode == CodeMode.AnimationScript)
			{
				UpdateContents(start, animationScript);
				return;
			}
			if (mode == CodeMode.TrainerAiScript)
			{
				UpdateContents(start, battleAIScript);
				return;
			}
			if (mode == CodeMode.Thumb)
			{
				Editor.Content = thumb.Parse(model, start, end - start + 1);
				NotifyPropertyChanged("Content");
				CanRepointThumb = CalculateCanRepointThumb();
				return;
			}
			throw new NotImplementedException();
		}
	}

	public void ClearConstantCache()
	{
		script.ClearConstantCache();
		battleScript.ClearConstantCache();
		animationScript.ClearConstantCache();
		battleAIScript.ClearConstantCache();
	}

	private bool CalculateCanRepointThumb()
	{
		int left = selection.Scroll.ViewPointToDataIndex(selection.SelectionStart);
		int right = selection.Scroll.ViewPointToDataIndex(selection.SelectionEnd);
		if (left > right)
		{
			int num = right;
			int num2 = left;
			left = num;
			right = num2;
		}
		int length = right - left + 1;
		return Parser.CanRepoint(model, left, length) != -1;
	}

	public void RepointThumb()
	{
		int left = selection.Scroll.ViewPointToDataIndex(selection.SelectionStart);
		int right = selection.Scroll.ViewPointToDataIndex(selection.SelectionEnd);
		if (left > right)
		{
			int num = right;
			int num2 = left;
			left = num;
			right = num2;
		}
		int register = Parser.CanRepoint(model, left, right - left + 1);
		if (register != -1)
		{
			int newAddress = Parser.Repoint(history.CurrentChange, model, left, register);
			messageTab.RaiseMessage($"Thumb code repointed to {newAddress:X6}");
			selection.Goto.Execute(newAddress);
			selection.SelectionEnd = selection.Scroll.DataIndexToViewPoint(newAddress + 19);
		}
	}

	/// <summary>
	/// Update all the content objects.
	/// If one of the content objects is the one being changed, don't update that one.
	/// </summary>
	/// <param name="start"></param>
	/// <param name="currentScriptStart"></param>
	private void UpdateContents(int start, ScriptParser parser, int currentScriptStart = -1, int currentScriptLength = -1)
	{
		if (currentScriptStart == -1)
		{
			ShowErrorText = false;
			ErrorText = string.Empty;
		}
		List<int> scripts = parser?.CollectScripts(model, start) ?? new List<int>();
		int skippedScripts = 0;
		int existingSectionCount = 0;
		for (int i = 0; i < scripts.Count; i++)
		{
			int scriptStart = scripts[i];
			if (scriptStart == currentScriptStart && Contents.Count > i && Contents[i].Address == scriptStart)
			{
				model.CurrentCacheScope.GetScriptInfo(parser, scriptStart, null, ref existingSectionCount);
				continue;
			}
			if (currentScriptStart < scriptStart && scriptStart < currentScriptStart + currentScriptLength)
			{
				skippedScripts++;
				continue;
			}
			string label = scriptStart.ToString("X6");
			CodeBody body;
			if (Contents.Count > i && Contents[i].Parser == parser)
			{
				body = Contents[i];
			}
			else
			{
				body = new CodeBody(model, parser, Investigator)
				{
					Address = scriptStart,
					Label = label
				};
				parser.AddKeywords(model, body);
			}
			ScriptInfo info = model.CurrentCacheScope.GetScriptInfo(parser, scriptStart, body, ref existingSectionCount);
			bool needsAnimation = false;
			if (Contents.Count > i)
			{
				body.ContentChanged -= ScriptChanged;
				body.HelpSourceChanged -= UpdateScriptHelpFromLine;
				body.Content = info.Content;
				body.Address = scriptStart;
				body.CompiledLength = info.Length;
				body.Label = label;
				body.HelpSourceChanged += UpdateScriptHelpFromLine;
				body.ContentChanged += ScriptChanged;
				if (Contents[i] != body)
				{
					Contents[i] = body;
				}
			}
			else
			{
				body.CompiledLength = info.Length;
				body.Content = info.Content;
				body.ContentChanged += ScriptChanged;
				body.HelpSourceChanged += UpdateScriptHelpFromLine;
				body.RequestShowSearchResult += ShowSearchResults;
				Contents.Add(body);
				needsAnimation = currentScriptLength != -1;
			}
			if (needsAnimation)
			{
				AttentionNewContent.Raise(this);
			}
		}
		while (Contents.Count > scripts.Count - skippedScripts)
		{
			Contents[Contents.Count - 1].ContentChanged -= ScriptChanged;
			Contents.RemoveAt(Contents.Count - 1);
		}
	}

	private void ScriptChanged(object viewModel, ExtendedPropertyChangedEventArgs<string> e)
	{
		ScriptParser parser = mode switch
		{
			CodeMode.Script => script, 
			CodeMode.BattleScript => battleScript, 
			CodeMode.AnimationScript => animationScript, 
			CodeMode.TrainerAiScript => battleAIScript, 
			_ => null, 
		};
		CodeBody body = (CodeBody)viewModel;
		body.TryCompleteCommandToken();
		if (InsertAutoActive && body.TryInsertAuto())
		{
			singletons.WorkDispatcher.DispatchWork(() =>
			{
				singletons.WorkDispatcher.BlockOnUIWork(() =>
				{
					body.Editor.CaretIndex += 6;
				});
			});
		}
		if (InsertAutoActive)
		{
			body.TryInsertAuto();
		}
		int delta = body.Content.Length - e.OldValue.Length;
		int deltaSize = Math.Abs(delta);
		if (body.CaretPosition >= deltaSize && body.CaretPosition < body.Content.Length - deltaSize)
		{
			if (body.Content.Substring(0, body.CaretPosition + delta).EndsWith("<auto>"))
			{
				InsertAutoActive = true;
			}
			if (body.Content.Substring(0, body.CaretPosition + delta).EndsWith("<auto"))
			{
				InsertAutoActive = false;
			}
		}
		string codeContent = body.Content;
		IFormattedRun run = model.GetNextRun(body.Address);
		if (run != null && run.Start != body.Address)
		{
			run = null;
		}
		int length = parser.FindLength(model, body.Address);
		Action action = () =>
		{
			int num = selection.Scroll.ViewPointToDataIndex(selection.SelectionStart);
			int num2 = selection.Scroll.ViewPointToDataIndex(selection.SelectionEnd);
			if (num > num2)
			{
				int num3 = num2;
				int num4 = num;
				num = num3;
				num2 = num4;
			}
			if (mode == CodeMode.Script)
			{
				CompileScriptChanges<XSERun>(body, run, ref codeContent, e.OldValue, parser, body == Contents[0]);
			}
			else if (mode == CodeMode.AnimationScript)
			{
				CompileScriptChanges<ASERun>(body, run, ref codeContent, e.OldValue, parser, body == Contents[0]);
			}
			else if (mode == CodeMode.BattleScript)
			{
				CompileScriptChanges<BSERun>(body, run, ref codeContent, e.OldValue, parser, body == Contents[0]);
			}
			else if (mode == CodeMode.TrainerAiScript)
			{
				CompileScriptChanges<TSERun>(body, run, ref codeContent, e.OldValue, parser, body == Contents[0]);
			}
			body.ContentChanged -= ScriptChanged;
			body.HelpSourceChanged -= UpdateScriptHelpFromLine;
			body.Content = codeContent;
			body.HelpSourceChanged += UpdateScriptHelpFromLine;
			body.ContentChanged += ScriptChanged;
			int num5 = Math.Min(model.Count - 1, selection.Scroll.ViewPointToDataIndex(selection.SelectionStart));
			int num6 = Math.Min(model.Count - 1, selection.Scroll.ViewPointToDataIndex(selection.SelectionEnd));
			if (num5 > num6)
			{
				int num7 = num6;
				int num4 = num5;
				num5 = num7;
				num6 = num4;
			}
			if (num == body.Address)
			{
				length = num6 - num5 + 1;
				body.Address = num5;
			}
			UpdateContents(num5, parser, body.Address, length);
		};
		body.CaretPosition += HavenSoft.HexManiac.Core.Models.Code.ScriptParser.InsertMissingClosers(ref codeContent, body.CaretPosition);
		body.Content = codeContent;
		recompileTimer.DelayCall(TimeSpan.FromSeconds(0.5), action);
	}

	private void UpdateScriptHelpFromLine(object sender, HelpContext context)
	{
		CodeBody codeBody = (CodeBody)sender;
		string help;
		if (mode == CodeMode.Script)
		{
			help = ScriptParser.GetHelp(model, codeBody, context);
		}
		else if (mode == CodeMode.BattleScript)
		{
			help = BattleScriptParser.GetHelp(model, codeBody, context);
		}
		else if (mode == CodeMode.AnimationScript)
		{
			help = AnimationScriptParser.GetHelp(model, codeBody, context);
		}
		else
		{
			if (mode != CodeMode.TrainerAiScript)
			{
				throw new NotImplementedException();
			}
			help = BattleAIScriptParser.GetHelp(model, codeBody, context);
		}
		codeBody.HelpContent = help;
	}

	private void ShowSearchResults(object sender, ISet<(int, int)> results)
	{
		viewPort.OpenSearchResultsTab("Script Search Results", results.ToList());
	}

	private void CompileChanges()
	{
		using (ModelCacheScope.CreateScope(model))
		{
			if (mode == CodeMode.Thumb)
			{
				CompileThumbChanges();
			}
		}
	}

	private void CompileThumbChanges()
	{
		int start = Math.Min(model.Count - 1, selection.Scroll.ViewPointToDataIndex(selection.SelectionStart));
		int end = Math.Min(model.Count - 1, selection.Scroll.ViewPointToDataIndex(selection.SelectionEnd));
		if (start > end)
		{
			int num = end;
			int num2 = start;
			start = num;
			end = num2;
		}
		int length = end - start + 1;
		int originalLength = length;
		IReadOnlyList<byte> code;
		IReadOnlyList<IFormattedRun> newRuns;
		for (code = thumb.Compile(model, start, out newRuns, Content.Split(new string[2]
		{
			Environment.NewLine,
			"\n"
		}, StringSplitOptions.None)); code.Count > length && model.Count > start + length + 1 && model[start + length] == byte.MaxValue && model[start + length + 1] == byte.MaxValue; length += 2)
		{
		}
		if (code.Count > length)
		{
			ErrorText = $"Thumb compiled to {code.Count} bytes, but only {length} bytes are available.";
			ShowErrorText = true;
			return;
		}
		ShowErrorText = false;
		model.ClearFormat(history.CurrentChange, start + 1, length - 1);
		for (int i = 0; i < code.Count; i++)
		{
			history.CurrentChange.ChangeData(model, start + i, code[i]);
		}
		for (int j = code.Count; j < length; j++)
		{
			history.CurrentChange.ChangeData(model, start + j, byte.MaxValue);
		}
		foreach (IFormattedRun run in newRuns)
		{
			model.ObserveRunWritten(history.CurrentChange, run);
		}
		ModelDataChanged?.Invoke(this, ErrorInfo.NoError);
		if (length <= originalLength)
		{
			return;
		}
		using (CreateRecursionGuard())
		{
			selection.SelectionStart = selection.Scroll.DataIndexToViewPoint(start);
			selection.SelectionEnd = selection.Scroll.DataIndexToViewPoint(start + length - 1);
		}
	}

	private SERun Construct<SERun>(int start, SortedSpan<int> sources) where SERun : IScriptStartRun
	{
		if (typeof(SERun) == typeof(XSERun))
		{
			return (SERun)(object)new XSERun(start, sources);
		}
		if (typeof(SERun) == typeof(ASERun))
		{
			return (SERun)(object)new ASERun(start, sources);
		}
		if (typeof(SERun) == typeof(BSERun))
		{
			return (SERun)(object)new BSERun(start, sources);
		}
		if (typeof(SERun) == typeof(TSERun))
		{
			return (SERun)(object)new TSERun(start, sources);
		}
		throw new NotImplementedException();
	}

	private IDisposable CreateRecursionGuard()
	{
		if (ignoreContentUpdates)
		{
			return new StubDisposable();
		}
		ignoreContentUpdates = true;
		return new StubDisposable
		{
			Dispose = () =>
			{
				ignoreContentUpdates = false;
			}
		};
	}

	private void CompileScriptChanges<SERun>(CodeBody body, IFormattedRun run, ref string codeContent, string previousText, ScriptParser parser, bool updateSelection) where SERun : IScriptStartRun
	{
		ShowErrorText = false;
		ErrorText = string.Empty;
		SortedSpan<int> sources = run?.PointerSources ?? null;
		int start = body.Address;
		int length = body.CompiledLength;
		using (CreateRecursionGuard())
		{
			List<int> oldScripts = parser.CollectScripts(model, start);
			List<(int, int)> staleCandidates = FindListedPointers(model, (from index in Enumerable.Range(start, Math.Max(0, Math.Min(length, model.Count - start)))
				select model[index]).ToArray(), start);
			string obj = codeContent;
			int caret = body.CaretPosition;
			body.ClearErrors();
			body.EvaluateTextLength();
			parser.CompileError += body.WatchForCompileErrors;
			byte[] code = parser.Compile(history.CurrentChange, model, start, ref codeContent, ref caret, body, out IReadOnlyList<(int, int)> movedData, out int ignoreCharacterCount);
			parser.CompileError -= body.WatchForCompileErrors;
			if (obj != codeContent)
			{
				body.Editor.CaretIndex = caret + codeContent.Length - previousText.Length - ignoreCharacterCount;
			}
			if (code == null)
			{
				return;
			}
			staleCandidates.AddRange(FindListedPointers(model, code, start));
			if (code.Length > length)
			{
				model.ExpandData(history.CurrentChange, start + code.Length - 1);
				selection.Scroll.DataLength = model.RawData.Length;
				if (run == null)
				{
					int availableLength = length;
					for (int i = start + length; i < start + code.Length; i++)
					{
						if (model[i] == byte.MaxValue)
						{
							availableLength++;
							continue;
						}
						if (model.GetNextRun(i) is IScriptStartRun scriptRun && scriptRun.Start == i && scriptRun.PointerSources.All((int num) => start < num && num < start + length))
						{
							int scriptLength = parser.FindLength(model, scriptRun.Start, model.CurrentCacheScope.ScriptDestinations(start));
							if (i + scriptLength <= start + code.Length)
							{
								i += scriptLength - 1;
								availableLength += scriptLength;
								continue;
							}
						}
						ErrorText = $"Script is {code.Length} bytes long, but only {availableLength} bytes are available.";
						ShowErrorText = true;
						return;
					}
				}
				else
				{
					if (run is NoInfoRun)
					{
						run = Construct<SERun>(run.Start, run.PointerSources);
					}
					run = model.RelocateForExpansion(history.CurrentChange, run, body.CompiledLength, code.Length);
					if (start != run.Start)
					{
						RemoveStaleSources(staleCandidates);
						ModelDataMoved?.Invoke(this, (start, run.Start));
						start = run.Start;
						int changedCaret = body.CaretPosition;
						code = parser.Compile(history.CurrentChange, model, start, ref codeContent, ref changedCaret, body, out movedData, out int _);
						sources = run.PointerSources;
					}
				}
			}
			int changeStart = code.Length;
			for (int i2 = 0; i2 < code.Length; i2++)
			{
				if (model[start + i2] != code[i2])
				{
					changeStart = Math.Max(1, i2);
					break;
				}
			}
			if (changeStart < code.Length)
			{
				ModelDelta change = history.InsertCustomChange(new NoDataChangeDeltaModel());
				model.ClearFormat(change, start + changeStart, code.Length - changeStart);
			}
			if (history.CurrentChange.ChangeData(model, start, code) || body.CompiledLength != code.Length)
			{
				body.CompiledLength = code.Length;
				model.ClearFormatAndData(history.CurrentChange, start + code.Length, length - code.Length);
			}
			IDictionary<int, int> formatted = parser.FormatScript<SERun>(history.CurrentChange, model, start, code.Length);
			if (sources != null)
			{
				foreach (int source in sources)
				{
					if (!formatted.Any((KeyValuePair<int, int> kvp) => source.InRange(kvp.Key, kvp.Key + kvp.Value)))
					{
						IFormattedRun existingRun = model.GetNextRun(source);
						if (existingRun.Start > source || !(existingRun is ITableRun))
						{
							model.ObserveRunWritten(history.CurrentChange, new PointerRun(source));
						}
					}
				}
			}
			RemoveStaleSources(staleCandidates);
			List<int> newScripts = parser.CollectScripts(model, start);
			foreach (int orphan in oldScripts.Except(newScripts).ToList())
			{
				IFormattedRun orphanRun = model.GetNextRun(orphan);
				if (orphanRun.Start != orphan || !orphanRun.PointerSources.IsNullOrEmpty() || !string.IsNullOrEmpty(model.GetAnchorFromAddress(-1, orphan)))
				{
					continue;
				}
				parser.FormatScript<SERun>(history.CurrentChange, model, orphan);
				if (typeof(SERun) == typeof(XSERun))
				{
					model.ObserveAnchorWritten(history.CurrentChange, $"orphans.xse{orphan:X6}", new XSERun(orphan));
					continue;
				}
				if (typeof(SERun) == typeof(BSERun))
				{
					model.ObserveAnchorWritten(history.CurrentChange, $"orphans.bse{orphan:X6}", new BSERun(orphan));
					continue;
				}
				if (typeof(SERun) == typeof(ASERun))
				{
					model.ObserveAnchorWritten(history.CurrentChange, $"orphans.ase{orphan:X6}", new ASERun(orphan));
					continue;
				}
				if (typeof(SERun) == typeof(TSERun))
				{
					model.ObserveAnchorWritten(history.CurrentChange, $"orphans.tse{orphan:X6}", new TSERun(orphan));
					continue;
				}
				throw new NotImplementedException();
			}
			if (updateSelection)
			{
				selection.SelectionStart = selection.Scroll.DataIndexToViewPoint(start);
				selection.SelectionEnd = selection.Scroll.DataIndexToViewPoint(start + code.Length - 1);
			}
			foreach (var movedResource in movedData)
			{
				ModelDataMoved?.Invoke(this, movedResource);
			}
		}
		ModelDataChanged?.Invoke(this, ErrorInfo.NoError);
	}

	/// <summary>
	/// Removes the pointers that are no longer pointers (the bytes at the source have changed) from the sources of their destination.
	/// </summary>
	private void RemoveStaleSources(IEnumerable<(int source, int destination)> candidates)
	{
		foreach (var (source, destination) in candidates.Distinct().ToList())
		{
			if (source < 0 || source + 3 >= model.Count || model.ReadPointer(source) != destination)
			{
				IFormattedRun destinationRun = model.GetNextRun(destination);
				if (destinationRun.Start == destination && destinationRun.PointerSources != null && destinationRun.PointerSources.Contains(source))
				{
					model.ClearPointer(history.CurrentChange, source, destination);
				}
			}
		}
	}

	/// <summary>
	/// Finds the pointers in a block of script data, where the run at the destination lists that pointer as one of its sources.
	/// </summary>
	private static List<(int source, int destination)> FindListedPointers(IDataModel model, byte[] data, int start)
	{
		List<(int, int)> results = new List<(int, int)>();
		for (int i = 0; i + 3 < data.Length; i++)
		{
			if (data[i + 3] != 8 && data[i + 3] != 9)
			{
				continue;
			}
			int destination = (data[i] | (data[i + 1] << 8) | (data[i + 2] << 16) | (data[i + 3] << 24)) - 134217728;
			if (destination >= 0 && destination < model.Count)
			{
				IFormattedRun run = model.GetNextRun(destination);
				if (run.Start == destination && run.PointerSources != null && run.PointerSources.Contains(start + i))
				{
					results.Add((start + i, destination));
				}
			}
		}
		return results;
	}

	private string RawParse(IDataModel model, int start, int length)
	{
		StringBuilder builder = new StringBuilder();
		while (length > 0)
		{
			builder.Append(model[start].ToHexString());
			builder.Append(" ");
			length--;
			start++;
			if (start % 16 == 0)
			{
				builder.AppendLine();
			}
		}
		return builder.ToString();
	}
}
