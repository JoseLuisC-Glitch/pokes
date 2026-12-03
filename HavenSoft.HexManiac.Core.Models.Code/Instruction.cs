using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Code;

[DebuggerDisplay("{template}")]
public class Instruction : IInstruction
{
	private readonly List<InstructionPart> instructionParts = new List<InstructionPart>();

	private readonly string template;

	public int ByteLength { get; } = 2;

	public bool RequiresAlignment => false;

	public string Operator => template.Split(" ")[0];

	private Instruction(string compiled, string script)
	{
		string[] array = compiled.ToLower().Split(' ');
		foreach (string part in array)
		{
			if (part.StartsWith("0") || part.StartsWith("1"))
			{
				ushort code = ToBits(part);
				instructionParts.Add(new InstructionPart(InstructionArgType.OpCode, code, part.Length));
				continue;
			}
			if (part == "lr")
			{
				instructionParts.Add(new InstructionPart(InstructionArgType.Register, 0, 3, part));
				continue;
			}
			if (part.StartsWith("r"))
			{
				instructionParts.Add(new InstructionPart(InstructionArgType.Register, 0, 3, part));
				continue;
			}
			if (part.StartsWith("#"))
			{
				ushort code2 = 0;
				if (script.Contains("#=pc+#*"))
				{
					string[] encoding = script.Split("#=pc+#*")[1].Split('+');
					code2 = (ushort)(byte.TryParse(encoding[0], out var mult) ? mult : 0);
					code2 <<= 8;
					code2 = (ushort)(code2 | (byte.TryParse(encoding[1].Trim(']'), out var add) ? add : 0));
				}
				int length = 0;
				if (part.Length > 1)
				{
					int.TryParse(part.Substring(1), out length);
				}
				instructionParts.Add(new InstructionPart(InstructionArgType.Numeric, code2, length));
				continue;
			}
			switch (part)
			{
			case "h":
				instructionParts.Add(new InstructionPart(InstructionArgType.HighRegister, 0, 1));
				break;
			case "list":
				instructionParts.Add(new InstructionPart(InstructionArgType.List, 0, 8));
				break;
			case "tsil":
				instructionParts.Add(new InstructionPart(InstructionArgType.ReverseList, 0, 8));
				break;
			case "cond":
				instructionParts.Add(new InstructionPart(InstructionArgType.Condition, 0, 4));
				break;
			}
		}
		int totalLength = instructionParts.Sum((InstructionPart instructionPart) => instructionPart.Length);
		if (totalLength > 16)
		{
			ByteLength = totalLength / 8;
		}
		int remainingLength = ByteLength * 8 - totalLength;
		for (int i2 = 0; i2 < instructionParts.Count; i2++)
		{
			if (remainingLength <= 0)
			{
				break;
			}
			if (instructionParts[i2].Type == InstructionArgType.Numeric)
			{
				instructionParts[i2] = new InstructionPart(InstructionArgType.Numeric, instructionParts[i2].Code, remainingLength);
				totalLength += remainingLength;
			}
		}
		if (totalLength % 16 != 0)
		{
			throw new ArgumentException($"There were {totalLength} bits in the command, but commands must be a multiple of 16 bits long!");
		}
		template = script.ToLower();
		if (template.StartsWith("bl "))
		{
			ByteLength = 4;
		}
	}

	public static bool TryLoadInstruction(string line, out Instruction instruction)
	{
		instruction = null;
		line = line.Split('@')[0].Trim();
		string[] parts = line.Split('|');
		if (parts.Length != 2)
		{
			return false;
		}
		try
		{
			instruction = new Instruction(parts[0].Trim(), parts[1].Trim());
		}
		catch (ArgumentException)
		{
			Debugger.Break();
			return false;
		}
		return true;
	}

	public static ushort ToBits(string bits)
	{
		return (ushort)bits.Aggregate(0, (int a, char b) => a * 2 + b - 48);
	}

	public static ushort GrabBits(uint value, int start, int length)
	{
		value >>= start;
		int mask = (1 << length) - 1;
		value &= (ushort)mask;
		return (ushort)value;
	}

	public override string ToString()
	{
		return template;
	}

	public bool Matches(IDataModel data, int index)
	{
		if (data.Count < index + ByteLength)
		{
			return false;
		}
		int remainingBits = ByteLength * 8;
		uint assembled = (uint)data.ReadMultiByteValue(index, ByteLength);
		foreach (InstructionPart part in instructionParts)
		{
			remainingBits -= part.Length;
			if (part.Type == InstructionArgType.OpCode && GrabBits(assembled, remainingBits, part.Length) != part.Code)
			{
				return false;
			}
		}
		return true;
	}

	public string Disassemble(IDataModel data, int pcAddress, IReadOnlyList<ConditionCode> conditionCodes)
	{
		string instruction = template;
		uint assembled = (uint)data.ReadMultiByteValue(pcAddress, ByteLength);
		List<bool> highStack = new List<bool>();
		int remainingBits = ByteLength * 8;
		foreach (InstructionPart part in instructionParts)
		{
			remainingBits -= part.Length;
			ushort bits = GrabBits(assembled, remainingBits, part.Length);
			if (part.Type == InstructionArgType.HighRegister)
			{
				highStack.Add(bits != 0);
			}
			else if (part.Type == InstructionArgType.List)
			{
				int listStart = instruction.IndexOf("list");
				instruction = instruction.Replace("list", SerializeRegisterList(bits));
				if (instruction.Length > listStart && instruction[listStart] == ',')
				{
					instruction = instruction.Substring(0, listStart) + instruction.Substring(listStart + 1).Trim();
				}
			}
			else if (part.Type == InstructionArgType.ReverseList)
			{
				instruction = instruction.Replace("tsil", SerializeRegisterReverseList(bits));
			}
			else if (part.Type == InstructionArgType.Condition)
			{
				string suffix = conditionCodes.First((ConditionCode code) => code.Code == bits).Mnemonic;
				instruction = instruction.Replace("{cond}", suffix);
			}
			else if (part.Type == InstructionArgType.Numeric)
			{
				if (part.Code != 0)
				{
					instruction = CalculatePcRelativeAddress(data, instruction, pcAddress, part, bits);
				}
				else if (instruction.Contains("#=#*"))
				{
					int multiplierIndex = instruction.IndexOf("#=#*") + 4;
					int multiplier = instruction[multiplierIndex] - 48;
					instruction = instruction.Replace("#=#*" + instruction[multiplierIndex], $"#{bits * multiplier}");
				}
				else
				{
					instruction = instruction.Replace("#", $"#{bits}");
				}
			}
			else
			{
				if (part.Type != InstructionArgType.Register)
				{
					continue;
				}
				if (highStack.Count > 0)
				{
					if (highStack.Last())
					{
						bits += 8;
					}
					highStack.RemoveAt(highStack.Count - 1);
				}
				instruction = instruction.Replace(part.Name, "r" + bits);
			}
		}
		for (int i = 2; i < ByteLength; i += 2)
		{
			instruction += Environment.NewLine;
		}
		return "    " + instruction;
	}

	private static string CalculatePcRelativeAddress(IDataModel model, string instruction, int pcAddress, InstructionPart part, ushort bits)
	{
		ushort mult = GrabBits(part.Code, 8, 8);
		ushort add = GrabBits(part.Code, 0, 8);
		short numeric = (short)bits;
		if (mult != 4 || add != 4)
		{
			numeric = (short)(numeric << 16 - part.Length);
			numeric = (short)(numeric >> 16 - part.Length);
		}
		if (instruction.Contains("#"))
		{
			int address = pcAddress - pcAddress % mult + numeric * mult + add;
			string end = (instruction.EndsWith("]") ? "]" : string.Empty);
			instruction = instruction.Split("#=")[0] + "#" + end;
			string addressText = model.GetAnchorFromAddress(-1, address);
			if (string.IsNullOrEmpty(addressText))
			{
				addressText = address.ToString("X6");
			}
			instruction = instruction.Replace("#", "<" + addressText + ">");
		}
		else
		{
			string content = instruction.Split('<')[1].Split('>')[0];
			int address2 = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, content);
			if (address2 == -134217728)
			{
				address2 = int.Parse(content, NumberStyles.HexNumber);
			}
			address2 -= pcAddress - pcAddress % mult + add;
			address2 /= mult;
			address2 &= (1 << part.Length) - 1;
			address2 += bits << part.Length;
			address2 <<= 32 - part.Length * 2;
			address2 >>= 32 - part.Length * 2;
			address2 *= mult;
			address2 += pcAddress - pcAddress % mult + add;
			string addressText2 = model.GetAnchorFromAddress(-1, address2);
			if (string.IsNullOrEmpty(addressText2))
			{
				addressText2 = address2.ToString("X6");
			}
			instruction = instruction.Split('<')[0] + "<" + addressText2 + ">" + (instruction + " ").Split('>')[1].Trim();
		}
		return instruction;
	}

	public bool TryAssemble(string line, IReadOnlyList<ConditionCode> conditionCodes, int codeLocation, LabelLibrary labels, out byte[] results)
	{
		line = line.ToLower().Replace('\t', ' ');
		uint result = 0u;
		results = new byte[ByteLength];
		string thisTemplate = template;
		ConditionCode ccode = null;
		if (thisTemplate.Contains("{cond}"))
		{
			int condIndex = thisTemplate.IndexOf("{cond}");
			if (thisTemplate.Substring(0, condIndex) != line.Substring(0, condIndex))
			{
				return false;
			}
			if (condIndex + 2 > line.Length)
			{
				return false;
			}
			string condition = line.Substring(condIndex, 2);
			ccode = conditionCodes.FirstOrDefault((ConditionCode code) => code.Mnemonic == condition);
			if (ccode == null)
			{
				return false;
			}
			string start = thisTemplate.Substring(0, condIndex + 6);
			string newStart = line.Substring(0, condIndex + 2);
			thisTemplate = thisTemplate.Replace(start, newStart);
		}
		string commandToken = line.Split(' ')[0];
		if (!thisTemplate.StartsWith(commandToken + " ") && thisTemplate != line)
		{
			return false;
		}
		if (commandToken.Length > line.Length)
		{
			return false;
		}
		line = line.Substring(commandToken.Length);
		thisTemplate = thisTemplate.Substring(commandToken.Length);
		SortedList<int, int> registersValues = new SortedList<int, int>();
		if (!MatchLinePartsToTemplateParts(line, thisTemplate, registersValues, labels, out var numeric, out var list))
		{
			return false;
		}
		int remainingBits = ByteLength * 8;
		List<KeyValuePair<int, int>> registerListForHighCheck = registersValues.ToList();
		List<KeyValuePair<int, int>> registerListForRegisters = registersValues.ToList();
		bool firstNumeric = true;
		foreach (InstructionPart part in instructionParts)
		{
			remainingBits -= part.Length;
			result <<= part.Length;
			if (part.Type == InstructionArgType.OpCode)
			{
				result |= part.Code;
			}
			else if (part.Type == InstructionArgType.Condition)
			{
				result |= ccode.Code;
			}
			else if (part.Type == InstructionArgType.HighRegister)
			{
				if (registerListForHighCheck.Last().Value > 7)
				{
					result |= 1;
				}
				registerListForHighCheck.RemoveAt(registerListForHighCheck.Count - 1);
			}
			else if (part.Type == InstructionArgType.Numeric)
			{
				if ((part.Code != 0) & firstNumeric)
				{
					byte mult = (byte)(part.Code >> 8);
					byte add = (byte)part.Code;
					numeric -= codeLocation - codeLocation % mult;
					numeric -= add;
					numeric /= mult;
					firstNumeric = false;
				}
				int mask = (1 << part.Length) - 1;
				result |= (ushort)(numeric & mask);
				numeric >>= part.Length;
			}
			else if (part.Type == InstructionArgType.Register)
			{
				result |= (ushort)(((registerListForRegisters.Count > 0) ? registerListForRegisters[0].Value : 0) & 7);
				registerListForRegisters.RemoveAt(0);
			}
			else if (part.Type == InstructionArgType.List)
			{
				result |= list;
			}
		}
		results[0] = (byte)result;
		results[1] = (byte)(result >> 8);
		if (results.Length == 4)
		{
			results[2] = (byte)(result >> 16);
			results[3] = (byte)(result >> 24);
		}
		return true;
	}

	private bool MatchLinePartsToTemplateParts(string line, string template, SortedList<int, int> registerValues, LabelLibrary labels, out int numeric, out ushort list)
	{
		numeric = 0;
		list = 0;
		while (line.Length > 0 && template.Length > 0)
		{
			while (template.Length > 0 && (template[0] == ' ' || template[0] == ','))
			{
				template = template.Substring(1);
			}
			while (line.Length > 0 && (line[0] == ' ' || line[0] == '!' || line[0] == ','))
			{
				line = line.Substring(1);
			}
			if (template.Length == 0 || line.Length == 0)
			{
				continue;
			}
			if (template[0] == '[')
			{
				if (line[0] != '[')
				{
					if (!template.StartsWith("[pc, ") || !template.EndsWith("]") || labels.ResolveLabel(line) == -134217728)
					{
						return false;
					}
					template = template.Substring(5);
					template = template.Substring(0, template.Length - 1);
				}
				else
				{
					template = template.Substring(1);
					line = line.Substring(1);
				}
			}
			else if (template[0] == ']')
			{
				if (line[0] != ']')
				{
					return false;
				}
				template = template.Substring(1);
				line = line.Substring(1);
			}
			else if (template[0] == 'r')
			{
				if (line.StartsWith("sp"))
				{
					line = "r13" + line.Substring(2);
				}
				if (line.StartsWith("lr"))
				{
					line = "r14" + line.Substring(2);
				}
				if (line.StartsWith("pc"))
				{
					line = "r15" + line.Substring(2);
				}
				if (line[0] != 'r')
				{
					return false;
				}
				string name = "r" + template[1];
				if (int.TryParse(line.Split(',', ']', '!', ' ')[0].Substring(1), out var value))
				{
					if (value > 7 && !instructionParts.Any((InstructionPart part) => part.Type == InstructionArgType.HighRegister))
					{
						return false;
					}
					for (int index = 0; index < instructionParts.Count; index++)
					{
						if (!(instructionParts[index].Name != name))
						{
							if (registerValues.ContainsKey(index) && registerValues[index] != value)
							{
								return false;
							}
							registerValues[index] = value;
						}
					}
				}
				template = template.Substring(2);
				if (("r" + value).Length > line.Length)
				{
					return false;
				}
				line = line.Substring(("r" + value).Length);
			}
			else if (template.StartsWith("#=pc"))
			{
				if (!ReadPointer(ref line, ref numeric, labels))
				{
					return false;
				}
				template = template.Substring(template.IndexOf('+') + 1);
				template = template.Substring(template.IndexOf('+') + 2);
			}
			else if (template[0] == '#')
			{
				if (line[0] == '#')
				{
					line = line.Substring(1);
				}
				string numberAsText = line.Split(',', ']')[0];
				if (numberAsText.StartsWith("0x"))
				{
					if (!int.TryParse(numberAsText.Substring(2), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out numeric))
					{
						return false;
					}
				}
				else if (!int.TryParse(numberAsText, out numeric))
				{
					return false;
				}
				template = template.Substring(1);
				line = line.Substring(numberAsText.Length);
				if (template.StartsWith("=#*"))
				{
					int multiplier = template[3] - 48;
					template = template.Substring(4);
					numeric /= multiplier;
				}
			}
			else if (template[0] == '{')
			{
				int templateListLength = template.IndexOf("}") + 1;
				if (templateListLength == 0)
				{
					return false;
				}
				if (line[0] != '{')
				{
					return false;
				}
				int listEnd = line.IndexOf('}');
				if (listEnd == -1)
				{
					return false;
				}
				string serializedList = line.Substring(1, listEnd - 1);
				line = line.Substring(listEnd + 1);
				if (template.Contains("lr}") || template.Contains("{lr"))
				{
					if (!serializedList.Contains("lr"))
					{
						return false;
					}
					serializedList = serializedList.Replace("lr", string.Empty);
				}
				else if (template.Contains("pc}") || template.Contains("{pc"))
				{
					if (!serializedList.Contains("pc"))
					{
						return false;
					}
					serializedList = serializedList.Replace("pc", string.Empty);
				}
				if (serializedList.Contains("lr") || serializedList.Contains("pc"))
				{
					return false;
				}
				list = ParseList(serializedList);
				template = template.Substring(templateListLength);
			}
			else
			{
				if (template.Length < 2 || line.Length < 2 || !(template.Substring(0, 2) == line.Substring(0, 2)))
				{
					return false;
				}
				template = template.Substring(2);
				line = line.Substring(2);
			}
		}
		if (template.Length == 0)
		{
			return line.Length == 0;
		}
		return false;
	}

	public static bool ReadPointer(ref string line, ref int numeric, LabelLibrary labels)
	{
		if (line[0] == '<')
		{
			line = line.Substring(1);
		}
		string content = line;
		if (content.Contains('>'))
		{
			content = content.Split('>')[0];
		}
		int extraLength = 0;
		if (content.StartsWith("0x"))
		{
			content = content.Substring(2);
			extraLength += 2;
		}
		numeric = labels.ResolveLabel(content);
		if (numeric == -134217728 && !int.TryParse(content, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out numeric))
		{
			return false;
		}
		if (line.Length < content.Length)
		{
			return false;
		}
		if (numeric >= 134217728)
		{
			numeric -= 134217728;
		}
		line = line.Substring(content.Length + extraLength);
		if (line.StartsWith(">"))
		{
			line = line.Substring(1);
		}
		return true;
	}

	private static ushort ParseList(string list)
	{
		ushort result = 0;
		int start = 0;
		while (list.Length > start)
		{
			if (list[start] == ',' || list[start] == ' ')
			{
				start++;
			}
			else if (list.Length > start + 4 && list[start + 2] == '-')
			{
				int num = list[start + 1] - 48;
				int subEnd = list[start + 4] - 48;
				for (int i = num; i <= subEnd; i++)
				{
					result |= (ushort)(1 << i);
				}
				start += 5;
			}
			else
			{
				if (list.Length <= start + 1)
				{
					return 0;
				}
				int index = list[start + 1] - 48;
				result |= (ushort)(1 << index);
				start += 2;
			}
		}
		return result;
	}

	public static string SerializeRegisterList(ushort registerList)
	{
		string result = string.Empty;
		for (int bit = 0; bit < 8; bit++)
		{
			if ((registerList & (1 << bit)) == 0)
			{
				continue;
			}
			if (bit == 0 || (registerList & (1 << bit - 1)) == 0)
			{
				if (result.Length > 0)
				{
					result += ", ";
				}
				result = result + "r" + bit;
				if ((registerList & (1 << bit + 1)) != 0)
				{
					result += "-";
				}
			}
			else if (bit == 7 || (registerList & (1 << bit + 1)) == 0)
			{
				result = result + "r" + bit;
			}
		}
		return result;
	}

	public static string SerializeRegisterReverseList(ushort registerList)
	{
		string result = string.Empty;
		for (int bit = 7; bit >= 0; bit--)
		{
			if ((registerList & (1 << bit)) != 0)
			{
				if (bit == 7 || (registerList & (1 << bit + 1)) == 0)
				{
					if (result.Length > 0)
					{
						result += ", ";
					}
					result = result + "r" + (7 - bit);
					if ((registerList & (1 << bit - 1)) != 0)
					{
						result += "-";
					}
				}
				else if (bit == 0 || (registerList & (1 << bit - 1)) == 0)
				{
					result = result + "r" + (7 - bit);
				}
			}
		}
		return result;
	}
}
