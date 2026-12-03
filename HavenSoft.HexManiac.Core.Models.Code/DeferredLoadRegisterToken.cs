using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Code;

/// <summary>
/// Represents an instruction like `ldr r0, =(0x8000000)`
/// The word to load and instruction address get cached, but nothing gets written.
/// Later, after an unconditional branch statement (b, bx, or pop pc), the new address is used.
/// </summary>
public class DeferredLoadRegisterToken
{
	private IList<int> InstructionAddresses { get; set; }

	public int Register { get; }

	public int WordToLoad { get; }

	public DeferredLoadRegisterToken(int address, int register, string word, LabelLibrary labels)
	{
		if (word.StartsWith("="))
		{
			word = word.Substring(1).Trim();
		}
		if (word.StartsWith("("))
		{
			word = word.Substring(1).Trim();
		}
		if (word.StartsWith("#"))
		{
			word = word.Substring(1).Trim();
		}
		if (word.EndsWith(")"))
		{
			word = word.Substring(0, word.Length - 1).Trim();
		}
		int more = 0;
		if (word.IndexOf("+") > word.IndexOf(">"))
		{
			string[] parts = word.Split("+");
			if (parts.Length == 2)
			{
				int.TryParse(parts[1], out more);
			}
			word = parts[0];
		}
		int wordValue;
		if (word.StartsWith("<") && word.EndsWith(">"))
		{
			word = word.Substring(1, word.Length - 2);
			if (!int.TryParse(word, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out wordValue))
			{
				wordValue = labels.ResolveLabel(word);
			}
			wordValue += 134217728;
		}
		else if (word.StartsWith("0x"))
		{
			int.TryParse(word.Substring(2), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out wordValue);
		}
		else
		{
			int.TryParse(word, out wordValue);
		}
		InstructionAddresses = new List<int> { address };
		Register = register;
		WordToLoad = wordValue + more;
	}

	public void Write(int dataStart, IList<byte> data, int wordAddress)
	{
		foreach (int instructionAddress in InstructionAddresses)
		{
			int instructionWord = instructionAddress;
			if ((dataStart + instructionWord) % 4 != 0)
			{
				instructionWord -= 2;
			}
			int offset = (wordAddress - instructionWord - 4) / 4;
			int instruction = 9;
			instruction <<= 3;
			instruction |= Register;
			instruction <<= 8;
			instruction |= offset;
			data[instructionAddress] = (byte)instruction;
			data[instructionAddress + 1] = (byte)(instruction >> 8);
			for (int i = 0; i < 4; i++)
			{
				data[wordAddress + i] = (byte)(WordToLoad >> 8 * i);
			}
		}
	}

	public static bool IsEndOfSection(string line)
	{
		if (!line.StartsWith("b ") && !line.StartsWith("bx "))
		{
			if (line.StartsWith("pop "))
			{
				return line.Contains("pc");
			}
			return false;
		}
		return true;
	}

	public static bool TryCompile(int address, string line, LabelLibrary labels, Queue<DeferredLoadRegisterToken> inlineWords)
	{
		if (!line.StartsWith("ldr "))
		{
			return false;
		}
		line = line.Substring(4);
		string[] parts = line.Split("=");
		if (parts.Length != 2)
		{
			return false;
		}
		string registerText = parts[0].Trim(' ', ',');
		if (registerText.Length != 2)
		{
			return false;
		}
		if (registerText[0] != 'r')
		{
			return false;
		}
		int register = registerText[1] - 48;
		if (register < 0 || register > 7)
		{
			return false;
		}
		DeferredLoadRegisterToken newToken = new DeferredLoadRegisterToken(address, register, parts[1].Trim(), labels);
		DeferredLoadRegisterToken existingToken = inlineWords.FirstOrDefault((DeferredLoadRegisterToken token) => token.WordToLoad == newToken.WordToLoad);
		if (existingToken != null)
		{
			existingToken.InstructionAddresses.Add(newToken.InstructionAddresses[0]);
		}
		else
		{
			inlineWords.Enqueue(newToken);
		}
		return true;
	}
}
