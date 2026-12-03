using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models.Code;

public static class ScriptExtensions
{
	public static MacroScriptLine GetMatchingMacro(this IReadOnlyList<IScriptLine> self, int gameHash, IReadOnlyList<byte> data, int start)
	{
		if (start < 0 || start >= data.Count)
		{
			return null;
		}
		IScriptLine[] array = ScriptLineIndex.For(self).Macros(data[start]);
		foreach (IScriptLine option in array)
		{
			if (option.Matches(gameHash, data, start))
			{
				return (MacroScriptLine)option;
			}
		}
		return null;
	}

	/// <summary>
	/// Does not consider macros. Only returns individual lines.
	/// </summary>
	public static ScriptLine GetMatchingLine(this IReadOnlyList<IScriptLine> self, int gameHash, IReadOnlyList<byte> data, int start)
	{
		if (start < 0 || start >= data.Count)
		{
			return null;
		}
		IScriptLine[] array = ScriptLineIndex.For(self).Lines(data[start]);
		foreach (IScriptLine option in array)
		{
			if (option.Matches(gameHash, data, start))
			{
				return (ScriptLine)option;
			}
		}
		return null;
	}

	/// <summary>
	/// Considers both macros and individual lines, in the order they appear in the script reference.
	/// </summary>
	public static IScriptLine GetMatchingLineOrMacro(this IReadOnlyList<IScriptLine> self, int gameHash, IReadOnlyList<byte> data, int start)
	{
		if (start < 0 || start >= data.Count)
		{
			return null;
		}
		IScriptLine[] array = ScriptLineIndex.For(self).All(data[start]);
		foreach (IScriptLine option in array)
		{
			if (option.Matches(gameHash, data, start))
			{
				return option;
			}
		}
		return null;
	}

	public static int GetScriptSegmentLength(this IReadOnlyList<IScriptLine> self, int gameHash, IDataModel model, int address, IDictionary<int, int> destinationLengths)
	{
		int length = 0;
		int lastCommand = -1;
		int repeateLength = 1;
		do
		{
			ScriptLine line = self.GetMatchingLine(gameHash, model, address + length);
			if (line == null)
			{
				break;
			}
			length += line.CompiledByteLength(model, address + length, destinationLengths);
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
				if (!destinationLengths.TryGetValue(address + length + i, out var argLength) || argLength <= 0)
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
						destinationLengths.Remove(address + length + i);
						argLength = (destinationLengths[address + length + i] = model.GetScriptLength(childScript, destinationLengths));
					}
					length += argLength + i;
					consolidateAgain = true;
					break;
				}
			}
		}
		return length;
	}
}
