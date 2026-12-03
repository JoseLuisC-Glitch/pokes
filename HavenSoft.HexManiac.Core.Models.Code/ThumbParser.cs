using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models.Code;

public class ThumbParser
{
	private readonly List<ConditionCode> conditionalCodes = new List<ConditionCode>();

	private readonly List<IInstruction> instructionTemplates = new List<IInstruction>();

	private readonly StringBuilder parseResult = new StringBuilder();

	private readonly List<string> parsedLines = new List<string>();

	private static readonly IReadOnlyCollection<byte> nop = new byte[2];

	public ThumbParser(Singletons singletons)
	{
		conditionalCodes.AddRange(singletons.ThumbConditionalCodes);
		instructionTemplates.AddRange(singletons.ThumbInstructionTemplates);
		instructionTemplates.AddRange(new IInstruction[5]
		{
			new ByteInstruction(),
			new HalfWordInstruction(),
			new WordInstruction(),
			new AlignInstruction(),
			new SkipInstruction()
		});
	}

	public string Parse(IDataModel data, int start, int length)
	{
		if (data.Count < start + length)
		{
			return string.Empty;
		}
		parseResult.Clear();
		parsedLines.Clear();
		int initialStart = start;
		HashSet<int> interestingAddresses = new HashSet<int> { start };
		HashSet<int> wordLocations = new HashSet<int>();
		HashSet<int> sectionEndLocations = new HashSet<int>();
		while (length >= 2)
		{
			IInstruction template = instructionTemplates.FirstOrDefault((IInstruction instruction) => instruction.Matches(data, start));
			if (template == null)
			{
				parsedLines.Add(data.ReadMultiByteValue(start, 2).ToString("X4"));
				length -= 2;
				start += 2;
				continue;
			}
			string line = template.Disassemble(data, start, conditionalCodes);
			string[] tokens = line.ToLower().Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
			if (line.Contains("<") && line.Contains(">"))
			{
				string content = line.Split('<')[1].Split('>')[0];
				int address = data.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, content);
				if (address != -134217728 || content.TryParseHex(out address))
				{
					interestingAddresses.Add(address);
					if (tokens.Length > 1 && tokens[0] == "ldr" && tokens[1].StartsWith("r"))
					{
						wordLocations.Add(address);
						int value = data.ReadValue(address);
						string valueText = value.ToString();
						string anchor = data.GetAnchorFromAddress(-1, value - 134217728);
						if (!string.IsNullOrEmpty(anchor))
						{
							valueText = "<" + anchor + ">";
						}
						else if (value > 20100 || value.InRange(16384, 20000))
						{
							valueText = $"0x{value:X8}";
						}
						else if (value < -10000)
						{
							valueText = $"0x{(uint)value:X8}";
						}
						string gap = new string(' ', (30 - line.Length).LimitToRange(0, 30));
						line = line + gap + "@ = " + valueText;
					}
				}
			}
			parsedLines.AddRange(line.Split(Environment.NewLine));
			if (tokens.Length != 0 && (tokens[0] == "b" || tokens[0] == "bx"))
			{
				sectionEndLocations.Add(start);
			}
			if (tokens.Length > 1 && tokens[0] == "pop" && tokens.Last().EndsWith("pc}"))
			{
				sectionEndLocations.Add(start);
			}
			if (tokens.Length > 1 && tokens[0] == "push" && tokens.Last().EndsWith("lr}"))
			{
				interestingAddresses.Add(start);
			}
			length -= template.ByteLength;
			start += template.ByteLength;
		}
		for (int address2 = Math.Min(interestingAddresses.Concat(sectionEndLocations).Max(), initialStart + parsedLines.Count * 2 - 2); address2 >= initialStart; address2 -= 2)
		{
			int index = (address2 - initialStart) / 2;
			if (wordLocations.Contains(address2))
			{
				int wordValue = data.ReadValue(address2);
				parsedLines[index] = "    .word ";
				string anchor2 = data.GetAnchorFromAddress(-1, wordValue - 134217728);
				if (string.IsNullOrEmpty(anchor2))
				{
					parsedLines[index] += $"0x{wordValue:X8}";
				}
				else
				{
					List<string> list = parsedLines;
					int index2 = index;
					list[index2] = list[index2] + "<" + anchor2 + ">";
				}
				if (index < parsedLines.Count - 1)
				{
					parsedLines.RemoveAt(index + 1);
				}
				while (index < parsedLines.Count - 1 && parsedLines[index + 1].StartsWith(" "))
				{
					parsedLines.RemoveAt(index + 1);
				}
			}
			if (sectionEndLocations.Contains(address2))
			{
				while (index < parsedLines.Count - 1 && parsedLines[index + 1].StartsWith(" "))
				{
					parsedLines.RemoveAt(index + 1);
				}
			}
			if (string.IsNullOrEmpty(parsedLines[index]))
			{
				parsedLines.RemoveAt(index);
			}
			if (interestingAddresses.Contains(address2))
			{
				parsedLines.Insert(index, address2.ToString("X6") + ":");
			}
		}
		foreach (string line2 in parsedLines)
		{
			parseResult.AppendLine(line2);
		}
		return parseResult.ToString();
	}

	/// <returns>
	/// If a thumb repoint is possible, returns the scratch register that can be safely used for the repoint. -1 if no thumb repoint is possible.
	/// </returns>
	public int CanRepoint(IDataModel data, int start, int length)
	{
		if (length != 8)
		{
			return -1;
		}
		if (start % 4 != 0)
		{
			return -1;
		}
		string[] content = Parse(data, start, length).Trim().SplitLines().Skip(1)
			.ToArray();
		if (content.Length != 4)
		{
			return -1;
		}
		if (content.Any((string line) => "bl b beq bne bhs blo bcs bcc bmi bpl bvs bvc bhi bls bge blt bgt ble bal bnv".Split(' ').Any((string token) => line.Contains(" " + token + " "))))
		{
			return -1;
		}
		if (content.Any((string line) => line.Contains(" ldr ") && line.Contains(" [pc, ")))
		{
			return -1;
		}
		if (content.Any((string line) => line.Length == 4 && line.All("0123456789ABCDEFabcdef".Contains)))
		{
			return -1;
		}
		for (int i = 0; i < 4; i++)
		{
			if (content[i].Contains("mov ") && content[i].Contains(", #"))
			{
				string register = content[i].Trim().Substring(4).Split(",")[0].Trim();
				if (!content.Take(i).Any((string line) => line.Contains(register)) && int.TryParse(register.Substring(1), out var r))
				{
					return r;
				}
			}
		}
		return -1;
	}

	public int Repoint(ModelDelta token, IDataModel model, int start, int register)
	{
		string scratchRegister = "r" + register;
		byte[] existingCode = new byte[8];
		Array.Copy(model.RawData, start, existingCode, 0, 8);
		int newAddress = model.FindFreeSpace(0, 20);
		Compile(token, model, start, $"ldr {scratchRegister}, =<{newAddress + 1:X6}>", "bx " + scratchRegister);
		Compile(token, model, newAddress, $"ldr {scratchRegister}, [pc, <{newAddress + 16:X6}>]", "mov lr, " + scratchRegister);
		token.ChangeData(model, newAddress + 4, existingCode);
		Compile(token, model, newAddress + 12, "bx lr", "nop");
		model.WritePointer(token, newAddress + 16, start + 9);
		model.ObserveRunWritten(token, new PointerRun(newAddress + 16));
		return newAddress;
	}

	/// <summary>
	/// If you give the ThumbParser a token, it will make the data changes and the metadata changes
	/// </summary>
	public IReadOnlyList<byte> Compile(ModelDelta token, IDataModel model, int start, params string[] lines)
	{
		string initialAnchor = model.GetAnchorFromAddress(-1, start);
		IReadOnlyList<byte> result = Compile(model, start, out IReadOnlyList<IFormattedRun> newRuns, lines);
		model.ClearFormat(token, start, 1);
		if (result.Count > 1)
		{
			model.ClearFormat(token, start + 1, result.Count - 1);
		}
		if (!string.IsNullOrEmpty(initialAnchor))
		{
			model.ObserveAnchorWritten(token, initialAnchor, new NoInfoRun(start));
		}
		for (int i = 0; i < result.Count; i++)
		{
			token.ChangeData(model, start + i, result[i]);
		}
		foreach (IFormattedRun run in newRuns)
		{
			model.ObserveRunWritten(token, run);
		}
		return result;
	}

	/// <summary>
	/// If you don't give the ThumbParser a token, it will return a set of new Pointers that it expects you to add.
	/// </summary>
	public IReadOnlyList<byte> Compile(IDataModel model, int start, out IReadOnlyList<IFormattedRun> newRuns, params string[] lines)
	{
		List<byte> result = new List<byte>();
		List<IFormattedRun> addedRuns = new List<IFormattedRun>();
		RemoveMultilineComments(lines);
		HandleEquDirectives(lines);
		lines = MacroPass(new LabelLibrary(model, null), lines);
		lines = lines.SelectMany((string text) =>
		{
			text = text.ToLower().Split('@')[0].Trim();
			if (!(text == string.Empty))
			{
				string[] array2 = text.Split(":");
				if (array2.Length > 1 && array2[1].Length > 0)
				{
					return new string[2]
					{
						array2[0].Trim() + ":",
						array2[1].Trim()
					};
				}
				return new string[1] { text };
			}
			return Enumerable.Empty<string>();
		}).ToArray();
		SkipInstruction skip = new SkipInstruction();
		Dictionary<string, int> labels = new Dictionary<string, int>();
		Queue<DeferredLoadRegisterToken> inlineWords = new Queue<DeferredLoadRegisterToken>();
		int position = start;
		string[] array = lines;
		foreach (string line in array)
		{
			if (line.EndsWith(":"))
			{
				string label = line.Substring(0, line.Length - 1);
				if (!labels.ContainsKey(label))
				{
					labels.Add(label, position);
				}
				continue;
			}
			position += 2;
			if (line.StartsWith("bl "))
			{
				position += 2;
			}
			if (line.StartsWith(".word"))
			{
				position += 2;
			}
			if (line.StartsWith(".byte"))
			{
				position--;
			}
			else if (position % 2 != 0)
			{
				position++;
			}
			if (line.StartsWith(".word") && position % 4 != 0)
			{
				position += 2;
				foreach (string label2 in labels.Keys.Where((string key) => labels[key] == position - 6).ToList())
				{
					labels[label2] = position - 4;
				}
			}
			if (line.StartsWith("ldr ") && line.Contains("="))
			{
				DeferredLoadRegisterToken.TryCompile(position - 2, line, new LabelLibrary(model, labels), inlineWords);
			}
			if (DeferredLoadRegisterToken.IsEndOfSection(line) && inlineWords.Count > 0)
			{
				if (position % 4 != 0)
				{
					position += 2;
				}
				position += 4 * inlineWords.Count;
				inlineWords.Clear();
			}
			if (skip.TryAssemble(line, null, 0, null, out byte[] _))
			{
				position -= 2;
			}
		}
		if (inlineWords.Count > 0)
		{
			if (position % 4 != 0)
			{
				position += 2;
			}
			position += 4 * inlineWords.Count;
			inlineWords.Clear();
		}
		LabelLibrary labelLibrary = new LabelLibrary(model, labels);
		Dictionary<int, DeferredUniversalBranchLinkToken> longBranchTokens = new Dictionary<int, DeferredUniversalBranchLinkToken>();
		array = lines;
		foreach (string rawLine in array)
		{
			if (rawLine.EndsWith(":"))
			{
				continue;
			}
			string line2 = PatchInstruction(rawLine);
			bool foundMatch = false;
			foreach (IInstruction instruction in instructionTemplates)
			{
				if (!instruction.TryAssemble(line2, conditionalCodes, start + result.Count, labelLibrary, out byte[] code))
				{
					continue;
				}
				if (line2.StartsWith("bl "))
				{
					string pointerContent = line2.Substring(3).Trim();
					int address = 0;
					if (Instruction.ReadPointer(ref pointerContent, ref address, labelLibrary) && !DeferredUniversalBranchLinkToken.CanBranch(start + result.Count, address))
					{
						address -= -134217728;
						if (!longBranchTokens.TryGetValue(address, out var ubl))
						{
							ubl = (longBranchTokens[address] = new DeferredUniversalBranchLinkToken(address));
						}
						ubl.InstructionAddresses.Add(start + result.Count);
					}
				}
				if (instruction.RequiresAlignment && (result.Count + start) % 4 != 0)
				{
					result.AddRange(nop);
				}
				if (!(instruction is ByteInstruction) && result.Count % 2 != 0)
				{
					result.Add(0);
				}
				result.AddRange(code);
				foundMatch = true;
				if (instruction is WordInstruction && (code[3] == 8 || code[3] == 9))
				{
					addedRuns.Add(new PointerRun(start + result.Count - 4));
				}
				break;
			}
			if (!foundMatch)
			{
				if (DeferredLoadRegisterToken.TryCompile(result.Count, line2, labelLibrary, inlineWords))
				{
					result.AddRange(nop);
				}
				else
				{
					result.AddRange(nop);
				}
			}
			else
			{
				if (!DeferredLoadRegisterToken.IsEndOfSection(line2) || inlineWords.Count <= 0)
				{
					continue;
				}
				if ((result.Count + start) % 4 != 0)
				{
					result.AddRange(nop);
				}
				while (inlineWords.Count > 0)
				{
					DeferredLoadRegisterToken token = inlineWords.Dequeue();
					result.AddRange(new byte[4]);
					token.Write(start, result, result.Count - 4);
					int highByte = token.WordToLoad >> 24;
					if (highByte == 8 || highByte == 9)
					{
						addedRuns.Add(new PointerRun(start + result.Count - 4));
					}
				}
			}
		}
		if (inlineWords.Count > 0)
		{
			if (position % 4 != 0)
			{
				result.AddRange(nop);
			}
			while (inlineWords.Count > 0)
			{
				DeferredLoadRegisterToken token2 = inlineWords.Dequeue();
				result.AddRange(new byte[4]);
				token2.Write(start, result, result.Count - 4);
			}
		}
		foreach (DeferredUniversalBranchLinkToken token3 in longBranchTokens.Values)
		{
			while ((start + result.Count) % 4 != 0)
			{
				result.Add(0);
			}
			token3.Write(start + result.Count, result);
		}
		newRuns = addedRuns;
		return result;
	}

	public static string[] MacroPass(LabelLibrary labels, params string[] lines)
	{
		Stack<List<int>> ifStack = new Stack<List<int>>();
		List<string> results = new List<string>();
		for (int i = 0; i < lines.Length; i++)
		{
			string line = lines[i].Split('@')[0].Trim().Replace(";", "").ToLower();
			if (line.StartsWith("if ") && line.EndsWith("{"))
			{
				string[] tokens = line.Substring(3, line.Length - 4).Split(' ', StringSplitOptions.RemoveEmptyEntries);
				if (tokens.Length == 3)
				{
					string branch = InstructionForComparator(tokens[1]);
					if (branch != null)
					{
						ifStack.Push(new List<int> { i + 1 });
						results.Add("cmp " + tokens[0] + " " + tokens[2]);
						results.Add($"{branch} else{i + 1}");
						continue;
					}
				}
				results.Add(lines[i]);
			}
			else if (line == "} else {" && ifStack.Count > 0 && ifStack.Peek().Any((int num3) => num3 > 0))
			{
				List<int> match = ifStack.Pop();
				int scope = match.First((int p) => p > 0);
				results.Add($"b close{scope}");
				results.Add($"else{scope}:");
				match.Remove(scope);
				match.Add(-scope);
				ifStack.Push(match);
			}
			else if (line.StartsWith("} else if ") && line.EndsWith("{") && ifStack.Peek().Any((int num3) => num3 > 0))
			{
				string[] tokens2 = line.Substring(10, line.Length - 11).Split(' ', StringSplitOptions.RemoveEmptyEntries);
				if (tokens2.Length == 3)
				{
					string branch2 = InstructionForComparator(tokens2[1]);
					if (branch2 != null)
					{
						List<int> match2 = ifStack.Pop();
						int scope2 = match2.First((int p) => p > 0);
						results.Add($"b close{scope2}");
						results.Add($"else{scope2}:");
						match2.Remove(scope2);
						match2.Add(-scope2);
						match2.Add(i + 1);
						ifStack.Push(match2);
						results.Add("cmp " + tokens2[0] + ", " + tokens2[2]);
						results.Add($"{branch2} else{i + 1}");
						continue;
					}
				}
				results.Add(lines[i]);
			}
			else if (line == "}" && ifStack.Count > 0)
			{
				List<int> match3 = ifStack.Pop();
				int scope3 = match3.FirstOrDefault((int p) => p > 0);
				if (scope3 > 0)
				{
					results.Add($"else{scope3}:");
					match3.Remove(scope3);
				}
				foreach (int m in match3)
				{
					results.Add($"close{-m}:");
				}
			}
			else if (line.Contains("(") && line.Contains(")") && line.IndexOf("(") < line.IndexOf(")"))
			{
				string[] parts = line.Split("(");
				string funcName = parts[0];
				parts = parts[1].Split(")");
				string args = parts[0];
				string math = parts[1];
				parts = funcName.Split("=");
				string target = "r0";
				if (parts.Length > 1)
				{
					string text = parts[0].Trim();
					string obj = parts[1];
					target = text;
					funcName = obj;
				}
				int j = 0;
				if (funcName.Length > 0)
				{
					string[] array = args.Split(",");
					foreach (string arg in array)
					{
						if (!string.IsNullOrEmpty(arg))
						{
							if (arg.Trim() != $"r{j}")
							{
								results.AddRange(MacroPass(labels, $"r{j}={arg}"));
							}
							j++;
						}
					}
					results.Add("bl <" + funcName + ">");
					if (!string.IsNullOrWhiteSpace(math) || target != "r0")
					{
						results.AddRange(MacroPass(labels, target + " = r0 " + math));
					}
				}
				else
				{
					results.Add(line);
				}
			}
			else if (line.StartsWith("r") && "=[].".All(line.Contains))
			{
				string[] tokens3 = line.Split('=', 2);
				string rA = tokens3[0];
				if (tokens3.Length != 2)
				{
					continue;
				}
				tokens3 = tokens3[1].Split('[', 2);
				string table = tokens3[0].Trim();
				if (tokens3.Length != 2)
				{
					continue;
				}
				tokens3 = tokens3[1].Split("].", 2);
				string rB = tokens3[0];
				if (tokens3.Length == 2)
				{
					string field = tokens3[1];
					ITableRun tableRun = labels.Table(table);
					int num2 = tableRun.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg.Name == field)?.Length ?? 4;
					string loadCommand = "ldr";
					if (num2 == 2)
					{
						loadCommand = "ldrh";
					}
					if (num2 == 1)
					{
						loadCommand = "ldrb";
					}
					results.Add("push {" + rB + "}");
					results.Add($"mov {rA}, {tableRun.ElementLength}");
					results.Add("mul " + rA + ", " + rB);
					results.Add($"ldr {rB}, =0x{tableRun.Start + 134217728:X8}");
					results.Add("add " + rA + ", " + rB);
					results.Add($"mov {rB}, #{tableRun.ElementContent.Until((ArrayRunElementSegment seg) => seg.Name == field).Sum((ArrayRunElementSegment seg) => seg.Length)}");
					results.Add($"{loadCommand} {rA}, [{rA}, {rB}]");
					results.Add("pop {" + rB + "}");
				}
			}
			else if (line.StartsWith("r") && line.Contains("="))
			{
				string[] tokens4 = line.Split('=', 2);
				string firstInstruction = "mov";
				if (tokens4.Length == 1)
				{
					results.Add(lines[i]);
					continue;
				}
				string valueText = tokens4[1];
				if (tokens4[0].EndsWith("+"))
				{
					string text = tokens4[0];
					tokens4[0] = text.Substring(0, text.Length - 1);
					firstInstruction = "add";
				}
				if (tokens4[0].EndsWith("-"))
				{
					string text = tokens4[0];
					tokens4[0] = text.Substring(0, text.Length - 1);
					firstInstruction = "sub";
				}
				if (tokens4[0].EndsWith("*"))
				{
					string text = tokens4[0];
					tokens4[0] = text.Substring(0, text.Length - 1);
					firstInstruction = "mul";
				}
				if (tokens4[0].EndsWith("&"))
				{
					string text = tokens4[0];
					tokens4[0] = text.Substring(0, text.Length - 1);
					firstInstruction = "and";
				}
				if (tokens4[0].EndsWith("^"))
				{
					string text = tokens4[0];
					tokens4[0] = text.Substring(0, text.Length - 1);
					firstInstruction = "xor";
				}
				if (tokens4[0].EndsWith("|"))
				{
					string text = tokens4[0];
					tokens4[0] = text.Substring(0, text.Length - 1);
					firstInstruction = "orr";
				}
				if (tokens4[0].EndsWith("<<"))
				{
					string text = tokens4[0];
					tokens4[0] = text.Substring(0, text.Length - 2);
					firstInstruction = "lsl";
				}
				if (tokens4[0].EndsWith(">>"))
				{
					string text = tokens4[0];
					tokens4[0] = text.Substring(0, text.Length - 2);
					firstInstruction = "lsr";
				}
				Stack<string> extraInstructions = ReadMath(tokens4[0], ref valueText);
				valueText = valueText.Trim();
				int value;
				if (valueText.StartsWith('<') && valueText.EndsWith('>'))
				{
					valueText = valueText.Substring(1, valueText.Length - 2);
					if (valueText.TryParseHex(out value))
					{
						value -= -134217728;
						valueText = "0x" + value.ToAddress();
					}
					else if (labels.TryResolveLabel(valueText, out value))
					{
						valueText = "0x" + (value - -134217728).ToAddress();
					}
				}
				if (!valueText.TryParseInt(out value))
				{
					results.Add($"{firstInstruction} {tokens4[0]}, {valueText}");
				}
				else if (value >= 256 || value < 0)
				{
					results.Add($"ldr {tokens4[0]}, ={value}");
				}
				else
				{
					results.Add($"{firstInstruction} {tokens4[0]}, {valueText}");
				}
				string instruction;
				while (extraInstructions.TryPop(out instruction))
				{
					results.Add(instruction);
				}
			}
			else
			{
				results.Add(lines[i]);
			}
		}
		return results.ToArray();
	}

	public static Stack<string> ReadMath(string register, ref string expression)
	{
		Stack<string> result = new Stack<string>();
		while (true)
		{
			int addIndex = expression.LastIndexOf("+");
			int subIndex = expression.LastIndexOf("-");
			if (addIndex == -1 && subIndex == -1)
			{
				break;
			}
			int last = Math.Max(subIndex, addIndex);
			char c = expression[last];
			string arg = expression.Substring(last + 1);
			expression = expression.Substring(0, last);
			if (c == '-')
			{
				result.Push("sub " + register + ", " + arg);
			}
			else
			{
				result.Push("add " + register + ", " + arg);
			}
		}
		return result;
	}

	public static string InstructionForComparator(string comparator)
	{
		return comparator switch
		{
			"<" => "bge", 
			"<=" => "bgt", 
			">" => "ble", 
			">=" => "blt", 
			"==" => "bne", 
			"!=" => "beq", 
			_ => null, 
		};
	}

	public static void RemoveMultilineComments(string[] lines)
	{
		int i = 0;
		int characterIndex = 0;
		bool insideComment = false;
		while (i < lines.Length)
		{
			if (!insideComment)
			{
				int commentStart = lines[i].IndexOf("/*");
				if (commentStart == -1)
				{
					i++;
					continue;
				}
				characterIndex = commentStart + 2;
				insideComment = true;
				continue;
			}
			int commentStart2 = lines[i].Substring(characterIndex).IndexOf("*/");
			if (commentStart2 == -1)
			{
				if (characterIndex > 0)
				{
					lines[i] = lines[i].Substring(0, characterIndex - 2);
				}
				else
				{
					lines[i] = string.Empty;
				}
				characterIndex = 0;
				i++;
			}
			else
			{
				if (characterIndex > 0)
				{
					lines[i] = lines[i].Substring(0, characterIndex - 2) + " " + lines[i].Substring(characterIndex + commentStart2 + 2);
				}
				else
				{
					lines[i] = lines[i].Substring(commentStart2 + 2);
				}
				insideComment = false;
				characterIndex = 0;
			}
		}
	}

	public static void HandleEquDirectives(string[] lines)
	{
		Dictionary<string, string> replacers = new Dictionary<string, string>();
		for (int i = 0; i < lines.Length; i++)
		{
			string line = lines[i].Trim();
			if (line.StartsWith(".equ"))
			{
				string[] content = line.Substring(4).Trim().Split(",");
				if (content.Length == 2)
				{
					replacers[content[0].Trim()] = content[1].Trim();
				}
				lines[i] = string.Empty;
				continue;
			}
			List<string> keys = replacers.Keys.ToList();
			for (int j = 0; j < keys.Count; j++)
			{
				int index = lines[i].IndexOf(keys[j]);
				while (index != -1 && ((index > 0 && char.IsLetterOrDigit(lines[i][index - 1])) || (index + keys[j].Length < line.Length - 1 && char.IsLetterOrDigit(lines[i][index + keys[j].Length]))))
				{
					index = (lines[i].Substring(index + 1).Contains(keys[j]) ? (lines[i].Substring(index + 1).IndexOf(keys[j]) + index + 1) : (-1));
				}
				if (index != -1)
				{
					lines[i] = lines[i].Substring(0, index) + replacers[keys[j]] + lines[i].Substring(index + keys[j].Length);
					j--;
				}
			}
		}
	}

	public static bool IsThumbSelection(IDataModel data, int start, int length)
	{
		IFormattedRun run = data.GetNextRun(start);
		if (run.Start == start && run is NoInfoRun && !string.IsNullOrEmpty(data.GetAnchorFromAddress(-1, start)))
		{
			run = data.GetNextRun(start + 1);
		}
		while (run.Start < start + length)
		{
			if (!(run is PointerRun))
			{
				return false;
			}
			run = data.GetNextRun(run.Start + run.Length);
		}
		if (start < 0 || start + length > data.Count)
		{
			return false;
		}
		if (data[start + 1] != 181)
		{
			return false;
		}
		if (start + length == data.Count)
		{
			return true;
		}
		if (start + length + 1 == data.Count)
		{
			return false;
		}
		if (data[start + length] == byte.MaxValue && data[start + length + 1] == byte.MaxValue)
		{
			return true;
		}
		return data[start + length + 1] == 181;
	}

	public static int GetSelectionLength(IReadOnlyList<byte> data, int start)
	{
		if (start < 0 || start >= data.Count - 1)
		{
			return -1;
		}
		if (data[start + 1] != 181)
		{
			return -1;
		}
		int i;
		for (i = start + 3; i < data.Count && data[i] != 181 && data.ReadMultiByteValue(i - 1, 2) != 65535; i += 2)
		{
		}
		if (i >= data.Count)
		{
			return -1;
		}
		int length = i - 1 - start;
		if (length > 1000)
		{
			return -1;
		}
		return length;
	}

	public static bool TryWriteUniversalBranchLink(IDataModel data, ModelDelta token, int start, int length)
	{
		if (!(data.GetNextRun(start) is NoInfoRun))
		{
			return false;
		}
		if (string.IsNullOrEmpty(data.GetAnchorFromAddress(-1, start)))
		{
			return false;
		}
		List<byte> write = "03 B4 01 49 01 91 02 BD".ToByteArray().ToList();
		token.ChangeData(data, start, write);
		data.WritePointer(token, start + write.Count, start + 1);
		data.ObserveRunWritten(token, new OffsetPointerRun(start + write.Count, 1));
		data.ClearFormat(token, start, 1);
		if (length > write.Count + 4)
		{
			data.ClearFormat(token, start + write.Count + 4, length - write.Count - 4);
		}
		for (int i = write.Count + 4; i < length; i++)
		{
			token.ChangeData(data, start + i, byte.MaxValue);
		}
		return true;
	}

	private string PatchInstruction(string line)
	{
		if (line.StartsWith("add ") && line.Contains(" sp, ") && line.Contains(" #-"))
		{
			line = line.Replace("add ", "sub ");
			line = line.Replace(" #-", " #");
		}
		else if (line.StartsWith("add ") && line.Contains(" sp,#-"))
		{
			line = line.Replace("add ", "sub ");
			line = line.Replace(" sp,#-", " sp,#");
		}
		if (line.StartsWith("push ") && line.Contains("{lr,"))
		{
			line = line.Replace("push ", "push lr, ");
			line = line.Replace("{lr,", "{");
		}
		else if (line.StartsWith("push ") && line.Contains(",lr}"))
		{
			line = line.Replace("push ", "push lr, ");
			line = line.Replace(",lr}", "}");
		}
		string[] tokens = line.Replace(',', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (tokens[0] == "add" && tokens.Length == 3 && tokens.Skip(1).All((string token) => token.StartsWith("r")))
		{
			int[] r = (from token in tokens.Skip(1)
				select (!int.TryParse(token.Substring(1), out var result)) ? (-1) : result).ToArray();
			if (Enumerable.All(r, (int i) => i >= 0 && i < 8))
			{
				line = $"add r{r[0]}, r{r[0]}, r{r[1]}";
			}
		}
		else if (tokens[0] == "sub" && tokens.Length == 3 && tokens.Skip(1).All((string token) => token.StartsWith("r")))
		{
			int[] r2 = (from token in tokens.Skip(1)
				select (!token.Substring(1, token.Length - 1).TryParseInt(out var result)) ? (-1) : result).ToArray();
			if (Enumerable.All(r2, (int i) => i.InRange(0, 8)))
			{
				line = $"sub r{r2[0]}, r{r2[0]}, r{r2[1]}";
			}
		}
		return line;
	}
}
