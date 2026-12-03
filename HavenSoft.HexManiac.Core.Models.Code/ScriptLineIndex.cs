using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace HavenSoft.HexManiac.Core.Models.Code;

/// <summary>
/// Every script command (and macro) can only match data that starts with a specific byte.
/// Scanning the whole command list for every byte of every script is the single most expensive part of walking scripts,
/// so this groups the commands by that first byte. Within a group, the original order is preserved,
/// so the first match is the same one that a scan of the whole list would find.
/// </summary>
internal sealed class ScriptLineIndex
{
	private static readonly IScriptLine[] NoLines = new IScriptLine[0];

	private static readonly ConditionalWeakTable<IReadOnlyList<IScriptLine>, ScriptLineIndex> indexes = new ConditionalWeakTable<IReadOnlyList<IScriptLine>, ScriptLineIndex>();

	private readonly int lineCount;

	private readonly IScriptLine[][] macros = new IScriptLine[256][];

	private readonly IScriptLine[][] lines = new IScriptLine[256][];

	private readonly IScriptLine[][] all = new IScriptLine[256][];

	private readonly Dictionary<string, List<(int index, IScriptLine line)>> byCommand = new Dictionary<string, List<(int, IScriptLine)>>(StringComparer.CurrentCultureIgnoreCase);

	private readonly List<(int index, IScriptLine line)> unnamedCommands = new List<(int, IScriptLine)>();

	public static ScriptLineIndex For(IReadOnlyList<IScriptLine> engine)
	{
		if (indexes.TryGetValue(engine, out ScriptLineIndex index) && index.lineCount == engine.Count)
		{
			return index;
		}
		lock (indexes)
		{
			if (indexes.TryGetValue(engine, out index) && index.lineCount == engine.Count)
			{
				return index;
			}
			index = new ScriptLineIndex(engine);
			indexes.AddOrUpdate(engine, index);
			return index;
		}
	}

	private ScriptLineIndex(IReadOnlyList<IScriptLine> engine)
	{
		lineCount = engine.Count;
		List<IScriptLine>[] macroBuckets = new List<IScriptLine>[256];
		List<IScriptLine>[] lineBuckets = new List<IScriptLine>[256];
		List<IScriptLine>[] allBuckets = new List<IScriptLine>[256];
		for (int i = 0; i < 256; i++)
		{
			int num = i;
			List<IScriptLine>[] array = lineBuckets;
			int num2 = i;
			List<IScriptLine>[] array2 = allBuckets;
			int num3 = i;
			List<IScriptLine> list = new List<IScriptLine>();
			List<IScriptLine> list2 = new List<IScriptLine>();
			List<IScriptLine> list3 = new List<IScriptLine>();
			macroBuckets[num] = list;
			array[num2] = list2;
			array2[num3] = list3;
		}
		for (int j = 0; j < engine.Count; j++)
		{
			IScriptLine line = engine[j];
			if (line == null)
			{
				continue;
			}
			int firstByte = -1;
			if (line is MacroScriptLine macro)
			{
				if (macro.Args.Count > 0 && macro.Args[0] is SilentMatchArg silent)
				{
					firstByte = silent.ExpectedValue;
				}
				Add(macroBuckets, firstByte, line);
			}
			else
			{
				if (line.LineCode.Count > 0)
				{
					firstByte = line.LineCode[0];
				}
				Add(lineBuckets, firstByte, line);
			}
			Add(allBuckets, firstByte, line);
			string name = line.LineCommand;
			if (string.IsNullOrEmpty(name) || name.Any(char.IsWhiteSpace))
			{
				unnamedCommands.Add((j, line));
				continue;
			}
			if (!byCommand.TryGetValue(name, out List<(int, IScriptLine)> list4))
			{
				list4 = (byCommand[name] = new List<(int, IScriptLine)>());
			}
			list4.Add((j, line));
		}
		for (int k = 0; k < 256; k++)
		{
			macros[k] = ((macroBuckets[k].Count == 0) ? NoLines : macroBuckets[k].ToArray());
			lines[k] = ((lineBuckets[k].Count == 0) ? NoLines : lineBuckets[k].ToArray());
			all[k] = ((allBuckets[k].Count == 0) ? NoLines : allBuckets[k].ToArray());
		}
	}

	private static void Add(List<IScriptLine>[] buckets, int firstByte, IScriptLine line)
	{
		if (firstByte >= 0)
		{
			buckets[firstByte].Add(line);
			return;
		}
		for (int i = 0; i < buckets.Length; i++)
		{
			buckets[i].Add(line);
		}
	}

	public IScriptLine[] Macros(byte firstByte)
	{
		return macros[firstByte];
	}

	public IScriptLine[] Lines(byte firstByte)
	{
		return lines[firstByte];
	}

	public IScriptLine[] All(byte firstByte)
	{
		return all[firstByte];
	}

	/// <summary>
	/// The commands that could possibly compile the given line of script text, in script-reference order.
	/// A ScriptLine can only compile text whose first space-delimited word is its name (ignoring case),
	/// and a MacroScriptLine can only compile text whose first token is its name,
	/// so only the commands with those names need to be checked (callers still verify with CanCompile).
	/// </summary>
	public IEnumerable<IScriptLine> CandidatesForCompile(string line)
	{
		if (line == null)
		{
			return NoLines;
		}
		int spaceIndex = line.IndexOf(' ');
		string prefix = ((spaceIndex < 0) ? line : line.Substring(0, spaceIndex));
		string[] tokens = ScriptLine.Tokenize(line);
		string firstToken = ((tokens.Length != 0) ? tokens[0] : null);
		byCommand.TryGetValue(prefix, out List<(int, IScriptLine)> byPrefix);
		List<(int, IScriptLine)> byToken = null;
		if (firstToken != null && !string.Equals(firstToken, prefix, StringComparison.CurrentCultureIgnoreCase))
		{
			byCommand.TryGetValue(firstToken, out byToken);
		}
		if (unnamedCommands.Count == 0)
		{
			if (byToken == null)
			{
				if (byPrefix != null)
				{
					return byPrefix.Select(((int index, IScriptLine line) pair) => pair.line);
				}
				return NoLines;
			}
			if (byPrefix == null)
			{
				return byToken.Select(((int index, IScriptLine line) pair) => pair.line);
			}
		}
		List<(int, IScriptLine)> candidates = new List<(int, IScriptLine)>(unnamedCommands);
		if (byPrefix != null)
		{
			candidates.AddRange(byPrefix);
		}
		if (byToken != null)
		{
			candidates.AddRange(byToken);
		}
		candidates.Sort(((int index, IScriptLine line) a, (int index, IScriptLine line) b) => a.index.CompareTo(b.index));
		return candidates.Select(((int index, IScriptLine line) pair) => pair.line);
	}
}
