using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Shared resources that involve an expensive setup, (so we only want to do it once) but then cannot be edited after being initialized.
/// </summary>
public class Singletons
{
	private const string TableReferenceFileName = "resources/tableReference.txt";

	private const string TableReferenceFileNameItalian = "resources/tableReference.it.txt";

	private const string ConstantReferenceFileName = "resources/constantReference.txt";

	private const string ConstantReferenceFileNameItalian = "resources/constantReference.it.txt";

	private const string ThumbReferenceFileName = "resources/armReference.txt";

	private const string ScriptReferenceFileName = "resources/scriptReference.txt";

	private const string BattleScriptReferenceFileName = "resources/battleScriptReference.txt";

	private const string AnimationScriptReferenceFileName = "resources/animationScriptReference.txt";

	private const string BattleAIScriptReferenceFileName = "resources/battleAIScriptReference.txt";

	private const string ScriptReferenceDocumetationFileName = "resources/scriptReference.md";

	private const string DocReferenceFileName = "resources/docReference.txt";

	private const string PythonUtilityFileName = "resources/hma.py";

	private const int MaxExamples = 20;

	public IMetadataInfo MetadataInfo { get; }

	public IReadOnlyDictionary<string, GameReferenceTables> GameReferenceTables { get; }

	public IReadOnlyDictionary<string, GameReferenceConstants> GameReferenceConstants { get; }

	public IReadOnlyList<ConditionCode> ThumbConditionalCodes { get; }

	public IReadOnlyList<IInstruction> ThumbInstructionTemplates { get; }

	public IReadOnlyList<IScriptLine> ScriptLines { get; }

	public IReadOnlyList<IScriptLine> BattleScriptLines { get; }

	public IReadOnlyList<IScriptLine> AnimationScriptLines { get; }

	public IReadOnlyList<IScriptLine> BattleAIScriptLines { get; }

	public IReadOnlyDictionary<string, IReadOnlyList<DocLabel>> DocReference { get; }

	public IWorkDispatcher WorkDispatcher { get; }

	public string PythonUtility { get; }

	public int CopyLimit { get; }

	public static IReadOnlyList<string> ReferenceOrder { get; } = new string[11]
	{
		"name", "AXVE0", "AXPE0", "AXVE1", "AXPE1", "BPRE0", "BPGE0", "BPRE1", "BPGE1", "BPEE0",
		"format"
	};

	public static IReadOnlyList<string> ReferenceOrderItalian { get; } = new string[3] { "name", "BPRI0", "format" };

	public Singletons(IWorkDispatcher dispatcher = null, int copyLimit = 40000)
	{
		MetadataInfo = new MetadataInfo();
		GameReferenceTables = CreateGameReferenceTables();
		GameReferenceConstants = CreateGameReferenceConstants();
		(IReadOnlyList<ConditionCode>, IReadOnlyList<IInstruction>) tuple = LoadThumbReference();
		ThumbConditionalCodes = tuple.Item1;
		ThumbInstructionTemplates = tuple.Item2;
		ScriptLines = LoadScriptReference<XSEScriptLine>("resources/scriptReference.txt");
		BattleScriptLines = LoadScriptReference<BSEScriptLine>("resources/battleScriptReference.txt");
		AnimationScriptLines = LoadScriptReference<ASEScriptLine>("resources/animationScriptReference.txt");
		BattleAIScriptLines = LoadScriptReference<TSEScriptLine>("resources/battleAIScriptReference.txt");
		DocReference = LoadDocReference("resources/docReference.txt");
		WorkDispatcher = dispatcher ?? InstantDispatch.Instance;
		PythonUtility = File.ReadAllText("resources/hma.py");
		CopyLimit = copyLimit;
	}

	public Singletons(IMetadataInfo metadataInfo, IReadOnlyDictionary<string, GameReferenceTables> gameReferenceTables, int copyLimit = 40000)
		: this(metadataInfo, gameReferenceTables, null, copyLimit)
	{
	}

	public Singletons(IMetadataInfo metadataInfo, IReadOnlyDictionary<string, GameReferenceTables> gameReferenceTables, IReadOnlyDictionary<string, GameReferenceConstants> gameRefereneceConstants, int copyLimit = 40000)
	{
		MetadataInfo = metadataInfo;
		GameReferenceTables = gameReferenceTables;
		GameReferenceConstants = gameRefereneceConstants ?? new Dictionary<string, GameReferenceConstants>();
		ThumbConditionalCodes = new ConditionCode[0];
		ThumbInstructionTemplates = new IInstruction[0];
		ScriptLines = new ScriptLine[0];
		BattleScriptLines = new ScriptLine[0];
		AnimationScriptLines = new ScriptLine[0];
		BattleAIScriptLines = new ScriptLine[0];
		DocReference = new Dictionary<string, IReadOnlyList<DocLabel>>();
		WorkDispatcher = InstantDispatch.Instance;
		CopyLimit = copyLimit;
		PythonUtility = string.Empty;
	}

	private IReadOnlyList<IScriptLine> LoadScriptReference<TLine>(string file) where TLine : ScriptLine
	{
		if (!File.Exists(file))
		{
			return new List<ScriptLine>();
		}
		Func<string, IScriptLine> factory = (string engineLine) => new XSEScriptLine(engineLine);
		if (typeof(TLine) == typeof(BSEScriptLine))
		{
			factory = (string engineLine) => new BSEScriptLine(engineLine);
		}
		if (typeof(TLine) == typeof(ASEScriptLine))
		{
			factory = (string engineLine) => new ASEScriptLine(engineLine);
		}
		if (typeof(TLine) == typeof(TSEScriptLine))
		{
			factory = (string engineLine) => new TSEScriptLine(engineLine);
		}
		string[] array = File.ReadAllLines(file);
		List<IScriptLine> scriptLines = new List<IScriptLine>();
		IScriptLine active = null;
		string[] array2 = array;
		foreach (string line in array2)
		{
			if (string.IsNullOrEmpty(line))
			{
				continue;
			}
			if (!line.StartsWith(" ") && active != null)
			{
				active = null;
			}
			if (line.StartsWith("#"))
			{
				continue;
			}
			if (line.Trim().StartsWith("#"))
			{
				active?.AddDocumentation(line.Trim());
				continue;
			}
			if (MacroScriptLine.IsMacroLine(line))
			{
				MacroScriptLine macro = new MacroScriptLine(line);
				if (macro.IsValid)
				{
					active = macro;
				}
			}
			else
			{
				active = factory(line);
			}
			if (active != null)
			{
				scriptLines.Add(active);
			}
		}
		return scriptLines.ToArray();
	}

	private IReadOnlyDictionary<string, IReadOnlyList<DocLabel>> LoadDocReference(string file)
	{
		Dictionary<string, IReadOnlyList<DocLabel>> dict = new Dictionary<string, IReadOnlyList<DocLabel>>();
		if (!File.Exists(file))
		{
			return dict;
		}
		string[] array = File.ReadAllLines(file);
		List<List<DocLabel>> lists = new List<List<DocLabel>>();
		string[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			string trim = array2[i].Trim();
			if (string.IsNullOrWhiteSpace(trim))
			{
				continue;
			}
			if (trim.StartsWith("["))
			{
				lists.Clear();
				string[] array3 = trim.Split(new char[2] { '[', ']' }, StringSplitOptions.RemoveEmptyEntries)[0].Split("_");
				foreach (string key in array3)
				{
					if (!dict.TryGetValue(key, out var list))
					{
						list = (dict[key] = new List<DocLabel>());
					}
					lists.Add((List<DocLabel>)list);
				}
			}
			else
			{
				if (trim.StartsWith("#"))
				{
					continue;
				}
				string[] content = trim.Split(" ", StringSplitOptions.RemoveEmptyEntries);
				if (content.Length == 2)
				{
					DocLabel label = new DocLabel(content[0], content[1]);
					lists.ForEach((List<DocLabel> list2) =>
					{
						list2.Add(label);
					});
				}
			}
		}
		return dict;
	}

	private IReadOnlyDictionary<string, GameReferenceTables> CreateGameReferenceTables()
	{
		IReadOnlyDictionary<string, GameReferenceTables> readOnlyDictionary = CreateGameReferenceTablesEnglish();
		IReadOnlyDictionary<string, GameReferenceTables> tableIt = CreateGameReferenceTablesItalian();
		Dictionary<string, GameReferenceTables> readonlyTables = new Dictionary<string, GameReferenceTables>();
		foreach (KeyValuePair<string, GameReferenceTables> pair in readOnlyDictionary)
		{
			readonlyTables.Add(pair.Key, pair.Value);
		}
		foreach (KeyValuePair<string, GameReferenceTables> pair2 in tableIt)
		{
			readonlyTables.Add(pair2.Key, pair2.Value);
		}
		return readonlyTables;
	}

	private IReadOnlyDictionary<string, GameReferenceTables> CreateGameReferenceTablesEnglish()
	{
		if (!File.Exists("resources/tableReference.txt"))
		{
			return new Dictionary<string, GameReferenceTables>();
		}
		string[] lines = File.ReadAllLines("resources/tableReference.txt");
		Dictionary<string, List<ReferenceTable>> tables = new Dictionary<string, List<ReferenceTable>>();
		for (int i = 0; i < ReferenceOrder.Count - 2; i++)
		{
			tables[ReferenceOrder[i + 1]] = new List<ReferenceTable>();
		}
		string[] array = lines;
		for (int j = 0; j < array.Length; j++)
		{
			string row = array[j].Trim();
			if (row.StartsWith("//"))
			{
				continue;
			}
			string[] segments = row.Split("//")[0].Split(",");
			if (segments.Length != ReferenceOrder.Count)
			{
				continue;
			}
			string name = segments[0].Trim();
			int offset = 0;
			if (name.Contains("+"))
			{
				string[] array2 = name.Split("+");
				name = array2[0];
				int.TryParse(array2[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out offset);
			}
			else if (name.Contains("-"))
			{
				string[] array3 = name.Split("-");
				name = array3[0];
				int.TryParse(array3[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out offset);
				offset = -offset;
			}
			string format = segments.Last().Trim();
			for (int k = 0; k < ReferenceOrder.Count - 2; k++)
			{
				string addressHex = segments[k + 1].Trim();
				if (!(addressHex == string.Empty) && int.TryParse(addressHex, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var address))
				{
					tables[ReferenceOrder[k + 1]].Add(new ReferenceTable(name, offset, address, format));
				}
			}
		}
		Dictionary<string, GameReferenceTables> readonlyTables = new Dictionary<string, GameReferenceTables>();
		foreach (KeyValuePair<string, List<ReferenceTable>> pair in tables)
		{
			readonlyTables.Add(pair.Key, new GameReferenceTables(pair.Value));
		}
		return readonlyTables;
	}

	private IReadOnlyDictionary<string, GameReferenceTables> CreateGameReferenceTablesItalian()
	{
		if (!File.Exists("resources/tableReference.it.txt"))
		{
			return new Dictionary<string, GameReferenceTables>();
		}
		string[] lines = File.ReadAllLines("resources/tableReference.it.txt");
		Dictionary<string, List<ReferenceTable>> tables = new Dictionary<string, List<ReferenceTable>>();
		for (int i = 0; i < ReferenceOrderItalian.Count - 2; i++)
		{
			tables[ReferenceOrderItalian[i + 1]] = new List<ReferenceTable>();
		}
		string[] array = lines;
		for (int j = 0; j < array.Length; j++)
		{
			string row = array[j].Trim();
			if (row.StartsWith("//"))
			{
				continue;
			}
			string[] segments = row.Split("//")[0].Split(",");
			if (segments.Length != ReferenceOrderItalian.Count)
			{
				continue;
			}
			string name = segments[0].Trim();
			int offset = 0;
			if (name.Contains("+"))
			{
				string[] array2 = name.Split("+");
				name = array2[0];
				int.TryParse(array2[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out offset);
			}
			else if (name.Contains("-"))
			{
				string[] array3 = name.Split("-");
				name = array3[0];
				int.TryParse(array3[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out offset);
				offset = -offset;
			}
			string format = segments.Last().Trim();
			for (int k = 0; k < ReferenceOrderItalian.Count - 2; k++)
			{
				string addressHex = segments[k + 1].Trim();
				if (!(addressHex == string.Empty) && int.TryParse(addressHex, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var address))
				{
					tables[ReferenceOrderItalian[k + 1]].Add(new ReferenceTable(name, offset, address, format));
				}
			}
		}
		Dictionary<string, GameReferenceTables> readonlyTables = new Dictionary<string, GameReferenceTables>();
		foreach (KeyValuePair<string, List<ReferenceTable>> pair in tables)
		{
			readonlyTables.Add(pair.Key, new GameReferenceTables(pair.Value));
		}
		return readonlyTables;
	}

	private IReadOnlyDictionary<string, GameReferenceConstants> CreateGameReferenceConstants()
	{
		IReadOnlyDictionary<string, GameReferenceConstants> readOnlyDictionary = CreateGameReferenceConstantsEnglish();
		IReadOnlyDictionary<string, GameReferenceConstants> constantsIt = CreateGameReferenceConstantsItalian();
		Dictionary<string, GameReferenceConstants> readonlyConstants = new Dictionary<string, GameReferenceConstants>();
		foreach (KeyValuePair<string, GameReferenceConstants> pair in readOnlyDictionary)
		{
			readonlyConstants.Add(pair.Key, pair.Value);
		}
		foreach (KeyValuePair<string, GameReferenceConstants> pair2 in constantsIt)
		{
			readonlyConstants.Add(pair2.Key, pair2.Value);
		}
		return readonlyConstants;
	}

	private IReadOnlyDictionary<string, GameReferenceConstants> CreateGameReferenceConstantsEnglish()
	{
		if (!File.Exists("resources/constantReference.txt"))
		{
			return new Dictionary<string, GameReferenceConstants>();
		}
		string[] array = File.ReadAllLines("resources/constantReference.txt");
		Dictionary<string, List<ReferenceConstant>> constants = new Dictionary<string, List<ReferenceConstant>>();
		string[] array2 = array;
		foreach (string line in array2)
		{
			if (string.IsNullOrWhiteSpace(line))
			{
				continue;
			}
			string cleanLine = line.Trim();
			if (cleanLine.Length >= 6 && char.IsLetter(cleanLine[0]))
			{
				string gameCode = cleanLine.Substring(0, 5).ToUpper();
				if (!constants.TryGetValue(gameCode, out var collection))
				{
					collection = (constants[gameCode] = new List<ReferenceConstant>());
				}
				collection.Add(new ReferenceConstant(cleanLine.Substring(5)));
			}
		}
		Dictionary<string, GameReferenceConstants> readonlyConstants = new Dictionary<string, GameReferenceConstants>();
		foreach (KeyValuePair<string, List<ReferenceConstant>> pair in constants)
		{
			readonlyConstants.Add(pair.Key, new GameReferenceConstants(pair.Value));
		}
		return readonlyConstants;
	}

	private IReadOnlyDictionary<string, GameReferenceConstants> CreateGameReferenceConstantsItalian()
	{
		if (!File.Exists("resources/constantReference.it.txt"))
		{
			return new Dictionary<string, GameReferenceConstants>();
		}
		string[] array = File.ReadAllLines("resources/constantReference.it.txt");
		Dictionary<string, List<ReferenceConstant>> constants = new Dictionary<string, List<ReferenceConstant>>();
		string[] array2 = array;
		foreach (string line in array2)
		{
			if (string.IsNullOrWhiteSpace(line))
			{
				continue;
			}
			string cleanLine = line.Trim();
			if (cleanLine.Length >= 6 && char.IsLetter(cleanLine[0]))
			{
				string gameCode = cleanLine.Substring(0, 5).ToUpper();
				if (!constants.TryGetValue(gameCode, out var collection))
				{
					collection = (constants[gameCode] = new List<ReferenceConstant>());
				}
				collection.Add(new ReferenceConstant(cleanLine.Substring(5)));
			}
		}
		Dictionary<string, GameReferenceConstants> readonlyConstants = new Dictionary<string, GameReferenceConstants>();
		foreach (KeyValuePair<string, List<ReferenceConstant>> pair in constants)
		{
			readonlyConstants.Add(pair.Key, new GameReferenceConstants(pair.Value));
		}
		return readonlyConstants;
	}

	private (IReadOnlyList<ConditionCode>, IReadOnlyList<IInstruction>) LoadThumbReference()
	{
		List<ConditionCode> conditionalCodes = new List<ConditionCode>();
		List<IInstruction> instructionTemplates = new List<IInstruction>();
		if (!File.Exists("resources/armReference.txt"))
		{
			return (new List<ConditionCode>(), new List<IInstruction>());
		}
		string[] array = File.ReadAllLines("resources/armReference.txt");
		foreach (string line in array)
		{
			Instruction instruction;
			if (ConditionCode.TryLoadConditionCode(line, out ConditionCode condition))
			{
				conditionalCodes.Add(condition);
			}
			else if (Instruction.TryLoadInstruction(line, out instruction))
			{
				instructionTemplates.Add(instruction);
			}
		}
		return (conditionalCodes, instructionTemplates);
	}

	public void ExportReadableScriptReference(EditorViewModel editor)
	{
		Dictionary<string, StoredList> specials = new Dictionary<string, StoredList>(new string[5] { "axve", "axpe", "bpre", "bpge", "bpee" }.Select((string code) => new KeyValuePair<string, StoredList>(code, BaseModel.GetDefaultMetadatas(code).SelectMany((StoredMetadata md) => md.Lists).Single((StoredList list) => list.Name == "specials"))));
		ExportReadableScriptReference(editor, ScriptLines, specials, "resources/scriptReference.md");
	}

	/// <summary>
	/// For consistency, run this when the following tabs are open in the following order:
	/// FireRed 1.0, Emerald 1.0, Ruby 1.0
	/// </summary>
	private void ExportReadableScriptReference(EditorViewModel editor, IReadOnlyList<IScriptLine> lines, Dictionary<string, StoredList> specials, string filename)
	{
		foreach (ITabContent item in editor)
		{
			if (!(item is IEditableViewPort evp))
			{
				continue;
			}
			foreach (int script in Flags.GetAllTopLevelScripts(evp.Model))
			{
				evp.Tools.CodeTool.ScriptParser.FormatScript<XSERun>(new ModelDelta(), evp.Model, script);
			}
		}
		Random rnd = new Random(24301);
		StringBuilder text = new StringBuilder();
		string nl = Environment.NewLine;
		text.AppendLine("\r\nThis is a list of all the commands currently available within HexManiacAdvance when writing scripts.\r\nFor example scripts and tutorials, see the [HexManiacAdvance Wiki](https://github.com/haven1433/HexManiacAdvance/wiki).\r\n");
		text.AppendLine("# Commands");
		string lastCommand = null;
		foreach (IScriptLine line in lines.OrderBy((IScriptLine scriptLine) => scriptLine.LineCommand))
		{
			if (lastCommand != null && lastCommand != line.LineCommand)
			{
				text.AppendLine("</details>");
				text.AppendLine();
			}
			if (lastCommand != line.LineCommand)
			{
				StringBuilder stringBuilder = text;
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder);
				handler.AppendLiteral("## ");
				handler.AppendFormatted(line.LineCommand);
				stringBuilder2.AppendLine(ref handler);
				text.AppendLine();
				text.AppendLine("<details>");
				stringBuilder = text;
				StringBuilder stringBuilder3 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(20, 1, stringBuilder);
				handler.AppendLiteral("<summary> ");
				handler.AppendFormatted(line.LineCommand);
				handler.AppendLiteral("</summary>");
				stringBuilder3.AppendLine(ref handler);
				text.AppendLine();
			}
			lastCommand = line.LineCommand;
			text.AppendLine();
			text.Append(line.LineCommand);
			if (line.LineCode.Count > 1)
			{
				text.Append(" " + line.LineCode[1]);
			}
			foreach (IScriptArg arg in line.Args)
			{
				if (!(arg is SilentMatchArg) && !(arg.Name == "filler"))
				{
					if (arg is ArrayArg)
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder4 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(5, 1, stringBuilder);
						handler.AppendLiteral(" `[");
						handler.AppendFormatted(arg.Name);
						handler.AppendLiteral("]`");
						stringBuilder4.Append(ref handler);
					}
					else
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder5 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder);
						handler.AppendLiteral(" `");
						handler.AppendFormatted(arg.Name);
						handler.AppendLiteral("`");
						stringBuilder5.Append(ref handler);
					}
				}
			}
			text.AppendLine();
			IReadOnlyList<string> matches = ScriptLine.GetMatchingGames(line);
			if (matches.Count < 5)
			{
				text.AppendLine(nl + "  Only available in " + " ".Join(matches));
			}
			foreach (IScriptArg arg2 in line.Args)
			{
				if (arg2 is SilentMatchArg || arg2.Name == "filler")
				{
					continue;
				}
				if (!string.IsNullOrEmpty(arg2.EnumTableName) && !arg2.EnumTableName.StartsWith("|") && !ScriptArg.IsNumberOrNameSpec(arg2.EnumTableName))
				{
					StringBuilder stringBuilder = text;
					StringBuilder stringBuilder6 = stringBuilder;
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(14, 3, stringBuilder);
					handler.AppendFormatted(nl);
					handler.AppendLiteral("*  `");
					handler.AppendFormatted(arg2.Name);
					handler.AppendLiteral("` is from ");
					handler.AppendFormatted(arg2.EnumTableName);
					stringBuilder6.AppendLine(ref handler);
				}
				else if (arg2.Type != ArgType.Pointer)
				{
					if (string.IsNullOrEmpty(arg2.EnumTableName))
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder7 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(18, 2, stringBuilder);
						handler.AppendFormatted(nl);
						handler.AppendLiteral("*  `");
						handler.AppendFormatted(arg2.Name);
						handler.AppendLiteral("` is a number.");
						stringBuilder7.AppendLine(ref handler);
					}
					else if (ScriptArg.IsNumberOrNameSpec(arg2.EnumTableName))
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder8 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(120, 3, stringBuilder);
						handler.AppendFormatted(nl);
						handler.AppendLiteral("*  `");
						handler.AppendFormatted(arg2.Name);
						handler.AppendLiteral("` is a number (hex). If the ROM's metadata has a list named ");
						handler.AppendFormatted(ScriptArg.GetListName(arg2.EnumTableName));
						handler.AppendLiteral(", the numbers in that list can also be written as names.");
						stringBuilder8.AppendLine(ref handler);
					}
					else
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder9 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(24, 2, stringBuilder);
						handler.AppendFormatted(nl);
						handler.AppendLiteral("*  `");
						handler.AppendFormatted(arg2.Name);
						handler.AppendLiteral("` is a number (hex).");
						stringBuilder9.AppendLine(ref handler);
					}
				}
				else if (arg2.Type == ArgType.Pointer)
				{
					if (arg2.PointerType == ExpectedPointerType.Script)
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder10 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(35, 2, stringBuilder);
						handler.AppendFormatted(nl);
						handler.AppendLiteral("*  `");
						handler.AppendFormatted(arg2.Name);
						handler.AppendLiteral("` points to a script or section");
						stringBuilder10.AppendLine(ref handler);
					}
					else if (arg2.PointerType == ExpectedPointerType.Mart)
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder11 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder);
						handler.AppendFormatted(nl);
						handler.AppendLiteral("*  `");
						handler.AppendFormatted(arg2.Name);
						handler.AppendLiteral("` points to pokemart data or auto");
						stringBuilder11.AppendLine(ref handler);
					}
					else if (arg2.PointerType == ExpectedPointerType.Movement)
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder12 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(37, 2, stringBuilder);
						handler.AppendFormatted(nl);
						handler.AppendLiteral("*  `");
						handler.AppendFormatted(arg2.Name);
						handler.AppendLiteral("` points to movement data or auto");
						stringBuilder12.AppendLine(ref handler);
					}
					else if (arg2.PointerType == ExpectedPointerType.SpriteTemplate)
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder13 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(44, 2, stringBuilder);
						handler.AppendFormatted(nl);
						handler.AppendLiteral("*  `");
						handler.AppendFormatted(arg2.Name);
						handler.AppendLiteral("` points to sprite-template data or auto");
						stringBuilder13.AppendLine(ref handler);
					}
					else if (arg2.PointerType == ExpectedPointerType.Decor)
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder14 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(34, 2, stringBuilder);
						handler.AppendFormatted(nl);
						handler.AppendLiteral("*  `");
						handler.AppendFormatted(arg2.Name);
						handler.AppendLiteral("` points to decor data or auto");
						stringBuilder14.AppendLine(ref handler);
					}
					else if (arg2.PointerType == ExpectedPointerType.Text)
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder15 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(28, 2, stringBuilder);
						handler.AppendFormatted(nl);
						handler.AppendLiteral("*  `");
						handler.AppendFormatted(arg2.Name);
						handler.AppendLiteral("` points to text or auto");
						stringBuilder15.AppendLine(ref handler);
					}
					else if (arg2.PointerType == ExpectedPointerType.Unknown)
					{
						StringBuilder stringBuilder = text;
						StringBuilder stringBuilder16 = stringBuilder;
						StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(19, 2, stringBuilder);
						handler.AppendFormatted(nl);
						handler.AppendLiteral("*  `");
						handler.AppendFormatted(arg2.Name);
						handler.AppendLiteral("` is a pointer.");
						stringBuilder16.AppendLine(ref handler);
					}
				}
			}
			text.AppendLine("");
			text.AppendLine("Example:");
			text.AppendLine("```");
			bool exampleFound = false;
			if (line is ScriptLine && line.Args.Count > 0)
			{
				IReadOnlyList<string> examples = GetExamplesForBasicCommandReference(editor, line.LineCode);
				if (examples != null && examples.Count > 0)
				{
					text.Append(rnd.From(examples));
					exampleFound = true;
				}
			}
			else if (line is MacroScriptLine macro)
			{
				IReadOnlyList<string> examples2 = GetExamplesForMacroCommandReference(editor, macro);
				if (examples2 != null && examples2.Count > 0)
				{
					text.Append(rnd.From(examples2));
					exampleFound = true;
				}
			}
			if (!exampleFound)
			{
				text.Append(line.LineCommand);
				if (line.LineCode.Count > 1)
				{
					text.Append(" " + line.LineCode[1]);
				}
				foreach (IScriptArg arg3 in line.Args)
				{
					if (arg3 is SilentMatchArg || arg3.Name == "filler")
					{
						continue;
					}
					if (!string.IsNullOrEmpty(arg3.EnumTableName) && !arg3.EnumTableName.StartsWith("|") && !ScriptArg.IsNumberOrNameSpec(arg3.EnumTableName))
					{
						IReadOnlyList<string> options = ((IViewPort)editor[0]).Model.GetOptions(arg3.EnumTableName);
						if (options.Count == 0 && int.TryParse(arg3.EnumTableName, out var count))
						{
							options = (from i in count.Range()
								select i.ToString()).ToList();
						}
						text.Append(" " + rnd.From(options));
					}
					else if (arg3.Type != ArgType.Pointer)
					{
						if (string.IsNullOrEmpty(arg3.EnumTableName))
						{
							StringBuilder stringBuilder = text;
							StringBuilder stringBuilder17 = stringBuilder;
							StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(1, 1, stringBuilder);
							handler.AppendLiteral(" ");
							handler.AppendFormatted(rnd.Next(5));
							stringBuilder17.Append(ref handler);
						}
						else
						{
							StringBuilder stringBuilder = text;
							StringBuilder stringBuilder18 = stringBuilder;
							StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder);
							handler.AppendLiteral(" 0x");
							handler.AppendFormatted(rnd.Next(16), "X2");
							stringBuilder18.Append(ref handler);
						}
					}
					else if (arg3.Type == ArgType.Pointer)
					{
						if (arg3.PointerType == ExpectedPointerType.Script)
						{
							text.Append(" <section1>");
						}
						else if (arg3.PointerType == ExpectedPointerType.Unknown)
						{
							text.AppendLine(" <F00000>");
						}
						else
						{
							text.Append(" <auto>");
						}
					}
				}
			}
			text.AppendLine();
			text.AppendLine("```");
			if (line.Documentation == null || line.Documentation.Count <= 0)
			{
				continue;
			}
			text.AppendLine("Notes:");
			text.AppendLine("```");
			foreach (string doc in line.Documentation)
			{
				StringBuilder stringBuilder = text;
				StringBuilder stringBuilder19 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 1, stringBuilder);
				handler.AppendLiteral("  ");
				handler.AppendFormatted(doc);
				stringBuilder19.AppendLine(ref handler);
			}
			text.AppendLine("```");
		}
		text.AppendLine("</details>");
		text.AppendLine();
		text.AppendLine("# Specials");
		text.AppendLine("\r\nThis is a list of all the specials available within HexManiacAdvance when writing scripts.\r\n\r\nUse `special name` when doing an action with no result.\r\n\r\nUse `special2 variable name` when doing an action that has a result.\r\n* The result will be returned to the variable.\r\n");
		IReadOnlyDictionary<string, int> variableForSpecial = GetVariableForSpecialReference(editor);
		((IViewPort)editor[0]).Model.TryGetList("scriptvariablealiases", out ValidationList varNames);
		foreach (string name in (from result in specials.Values.SelectMany((StoredList list) => list.Contents).Distinct()
			orderby result
			select result).ToList())
		{
			if (string.IsNullOrEmpty(name) || name.Length < 2)
			{
				continue;
			}
			List<string> supportedGames = specials.Keys.Where((string key) => specials[key].Contents.Contains(name)).ToList();
			StringBuilder stringBuilder = text;
			StringBuilder stringBuilder20 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 1, stringBuilder);
			handler.AppendLiteral("## ");
			handler.AppendFormatted(name);
			stringBuilder20.AppendLine(ref handler);
			text.AppendLine();
			text.AppendLine("<details>");
			stringBuilder = text;
			StringBuilder stringBuilder21 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder);
			handler.AppendLiteral("<summary> ");
			handler.AppendFormatted(name);
			handler.AppendLiteral(" </summary>");
			stringBuilder21.AppendLine(ref handler);
			text.AppendLine();
			if (supportedGames.Count == specials.Count)
			{
				text.AppendLine("*(Supports all games.)*");
			}
			else
			{
				stringBuilder = text;
				StringBuilder stringBuilder22 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
				handler.AppendLiteral("*(Supports ");
				handler.AppendFormatted(", ".Join(supportedGames));
				handler.AppendLiteral(")*");
				stringBuilder22.AppendLine(ref handler);
			}
			text.AppendLine();
			string usage = "special " + name;
			if (variableForSpecial.TryGetValue(name, out var variableID))
			{
				string resultVar = varNames[variableID] ?? $"0x{variableID:X4}";
				usage = "special2 " + resultVar + " " + name;
			}
			text.AppendLine("Example Usage:");
			text.AppendLine("```");
			text.AppendLine(usage);
			text.AppendLine("```");
			foreach (string game in supportedGames)
			{
				if (specials[game].Comments.TryGetValue(specials[game].IndexOf(name), out string comment))
				{
					text.AppendLine(comment);
					text.AppendLine();
					break;
				}
			}
			text.AppendLine("</details>");
			text.AppendLine();
		}
		File.WriteAllText(filename, text.ToString());
	}

	public static IReadOnlyList<string> GetExamplesForMacroCommandReference(EditorViewModel editor, MacroScriptLine line)
	{
		List<string> collection = new List<string>();
		foreach (ITabContent item in editor)
		{
			if (!(item is IEditableViewPort viewPort))
			{
				continue;
			}
			IDataModel model = viewPort.Model;
			int hash = model.GetShortGameCode();
			ISet<int> top = Flags.GetAllTopLevelScripts(model);
			byte start = ((SilentMatchArg)line.Args[0]).ExpectedValue;
			string header = "# From " + model.GetGameCode() + ", ";
			foreach (ScriptSpot spot in from scriptSpot in Flags.GetAllScriptSpots(model, viewPort.Tools.CodeTool.ScriptParser, top, start)
				where line.Matches(hash, model, scriptSpot.Address)
				select scriptSpot)
			{
				if (spot.Line != line)
				{
					continue;
				}
				int argStart = spot.Address + spot.Line.LineCode.Count;
				bool reasonableArgs = true;
				foreach (IScriptArg arg in spot.Line.Args)
				{
					if (arg is ScriptArg scriptArg && !scriptArg.FitsInRange(model, argStart))
					{
						reasonableArgs = false;
						break;
					}
					argStart += arg.Length(model, argStart);
				}
				if (reasonableArgs)
				{
					DecompileLabelLibrary library = new DecompileLabelLibrary(model, spot.Address - 4096, 8192);
					List<ExpectedPointerType> streams = new List<ExpectedPointerType>();
					string text = spot.Line.Decompile(model, spot.Address, library, streams);
					int sectionCount = 0;
					IReadOnlyDictionary<string, string> labels = library.FinalizeLabels(ref sectionCount);
					text = library.FinalizeLine(labels, text);
					collection.Add(header + spot.Address.ToAddress() + Environment.NewLine + text);
					if (collection.Count >= 20)
					{
						return collection;
					}
				}
			}
		}
		return collection;
	}

	public static IReadOnlyList<string> GetExamplesForBasicCommandReference(EditorViewModel editor, IReadOnlyList<byte> command)
	{
		List<string> collection = new List<string>();
		foreach (ITabContent item in editor)
		{
			if (item is IEditableViewPort viewPort)
			{
				CollectBasicCommandExamples(viewPort.Model, viewPort.Tools.CodeTool.ScriptParser, collection, command, "# From " + viewPort.Model.GetGameCode() + ", ");
			}
		}
		return collection;
	}

	public static void CollectBasicCommandExamples(IDataModel model, ScriptParser parser, List<string> collection, IReadOnlyList<byte> command, string prefix)
	{
		if (collection.Count >= 20)
		{
			return;
		}
		foreach (ScriptSpot spot in Flags.GetAllScriptSpots(model, parser, Flags.GetAllTopLevelScripts(model), false, command[0]))
		{
			if (collection.Count >= 20)
			{
				break;
			}
			if (!command.Count.Range().All((int i) => model[spot.Address + i] == command[i]))
			{
				continue;
			}
			int argStart = spot.Address + spot.Line.LineCode.Count;
			bool reasonableArgs = true;
			foreach (IScriptArg arg in spot.Line.Args)
			{
				if (arg is ScriptArg scriptArg && !scriptArg.FitsInRange(model, argStart))
				{
					reasonableArgs = false;
					break;
				}
				argStart += arg.Length(model, argStart);
			}
			if (reasonableArgs)
			{
				DecompileLabelLibrary library = new DecompileLabelLibrary(model, spot.Address - 4096, 8192);
				List<ExpectedPointerType> streams = new List<ExpectedPointerType>();
				string text = spot.Line.Decompile(model, spot.Address, library, streams);
				int sectionCount = 0;
				IReadOnlyDictionary<string, string> labels = library.FinalizeLabels(ref sectionCount);
				text = library.FinalizeLine(labels, text);
				collection.Add(prefix + spot.Address.ToAddress() + ":" + Environment.NewLine + text);
			}
		}
	}

	public static IReadOnlyDictionary<string, int> GetVariableForSpecialReference(EditorViewModel editor)
	{
		Dictionary<string, int> collection = new Dictionary<string, int>();
		foreach (ITabContent item in editor)
		{
			if (item is IEditableViewPort viewPort)
			{
				CollectSpecialReference(viewPort.Model, viewPort.Tools.CodeTool.ScriptParser, collection);
			}
		}
		return collection;
	}

	public static void CollectSpecialReference(IDataModel model, ScriptParser parser, Dictionary<string, int> collection)
	{
		if (!model.TryGetList("specials", out ValidationList list))
		{
			return;
		}
		foreach (ScriptSpot spot in Flags.GetAllScriptSpots(model, parser, Flags.GetAllTopLevelScripts(model), 38))
		{
			int variable = model.ReadMultiByteValue(spot.Address + 1, 2);
			if (variable < 256)
			{
				continue;
			}
			int specialID = model.ReadMultiByteValue(spot.Address + 3, 2);
			if (specialID.InRange(0, list.Count) && list[specialID] != null)
			{
				string name = list[specialID];
				if (!collection.ContainsKey(name))
				{
					collection[name] = variable;
				}
			}
		}
	}
}
