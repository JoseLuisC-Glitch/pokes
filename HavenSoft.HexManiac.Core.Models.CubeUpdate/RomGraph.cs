using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models.CubeUpdate;

/// <summary>
/// A ROM seen as a graph: nodes are the structs of tables (one element of an array run) and the other runs (text, sprites, scripts...),
/// edges are the pointers that the loaded metadata knows about.
/// A node is identified by its path from a named anchor (the anchor name, then for every step: the element index of an array, or the offset of the pointer that leads on).
/// Paths do not depend on addresses, so they stay the same when a build moves things around.
/// A node's "scalar hash" is a hash of its bytes with every pointer left out: it changes when the data of the node itself is edited, not when something it points to moves.
/// The graph works on a snapshot of the data, so it stays valid while the model it came from is changed.
/// </summary>
public class RomGraph
{
	/// <summary>
	/// True for a 4-byte-aligned word that is a pointer to the start of a run, even if the metadata does not know it as a pointer.
	/// Those are left out of hashes too, so a hash does not depend on how much the metadata knows. (A word that merely has the right top byte is not enough: base stats can look like that.)
	/// </summary>
	public enum Heuristic
	{
		None,
		Loose,
		RunAtTarget
	}

	public record Node(ulong Path, string Name, int Start, int Length, ulong ScalarHash, int Depth);

	private readonly IFormattedRun[] runs;

	private readonly int[] pointerSources;

	private readonly int[] pointerDestinations;

	private readonly Dictionary<int, ulong> subtreeMemo = new Dictionary<int, ulong>();

	private readonly Dictionary<int, int> scriptLengths = new Dictionary<int, int>();

	private const ulong FnvOffset = 14695981039346656037uL;

	private const ulong FnvPrime = 1099511628211uL;

	public const int MaxDepth = 8;

	public IDataModel Model { get; }

	public byte[] Data { get; }

	public IReadOnlyList<IFormattedRun> Runs => runs;

	public int PointerCount => pointerSources.Length;

	public static Heuristic PointerHeuristic { get; set; }

	public RomGraph(IDataModel model)
	{
		Model = model;
		Data = (byte[])model.RawData.Clone();
		List<IFormattedRun> known = (from formattedRun in model.All<IFormattedRun>()
			where formattedRun.Length > 0
			select formattedRun).ToList();
		(int start, int length)[] ranges = (from range in AddBlocksets(model, known)
			orderby range.start
			select range).ToArray();
		if (ranges.Length != 0)
		{
			known.RemoveAll((IFormattedRun formattedRun) => (formattedRun is PointerRun || formattedRun is NoInfoRun) && Inside(formattedRun.Start));
		}
		runs = known.OrderBy((IFormattedRun formattedRun) => formattedRun.Start).ToArray();
		List<(int, int)> list = new List<(int, int)>();
		IFormattedRun[] array = runs;
		foreach (IFormattedRun run in array)
		{
			if (run.PointerSources == null)
			{
				continue;
			}
			foreach (int source in run.PointerSources)
			{
				if (!Inside(source))
				{
					list.Add((source, run.Start));
				}
			}
		}
		list.Sort();
		pointerSources = list.Select(((int src, int dst) p) => p.src).ToArray();
		pointerDestinations = list.Select(((int src, int dst) p) => p.dst).ToArray();
		bool Inside(int address)
		{
			int lo = 0;
			int hi = ranges.Length - 1;
			while (lo <= hi)
			{
				int mid = (lo + hi) / 2;
				if (ranges[mid].start <= address)
				{
					lo = mid + 1;
				}
				else
				{
					hi = mid - 1;
				}
			}
			if (hi >= 0 && address > ranges[hi].start)
			{
				return address < ranges[hi].start + ranges[hi].length;
			}
			return false;
		}
	}

	/// <summary>The length of a run as the update sees it: a script is as long as its commands (the model's run for a script is 1 byte).</summary>
	public int LengthOf(IFormattedRun run)
	{
		if (!(run is IScriptStartRun script))
		{
			return run.Length;
		}
		if (scriptLengths.TryGetValue(run.Start, out var known))
		{
			return known;
		}
		int length;
		try
		{
			length = Math.Max(run.Length, Model.GetScriptLength(script, new Dictionary<int, int>()));
		}
		catch (Exception)
		{
			length = run.Length;
		}
		scriptLengths[run.Start] = length;
		return length;
	}

	/// <summary>
	/// The blocks of a tileset and their attributes: the metadata knows only a pointer to each (blockset&lt;&gt;, attributes&lt;&gt;), so the model has a 1-byte run there,
	/// and the map editor writes the blocks raw. With 1 byte, an edit of the blocks would be invisible to the update and the new CUBE's blocks would win (the maps that use
	/// the edited blocks then show the wrong tiles). Here they get their real length, the way the map editor reads them, so edited blocks are carried over like any other data.
	/// </summary>
	private static List<(int start, int length)> AddBlocksets(IDataModel model, List<IFormattedRun> known)
	{
		List<(int, int)> added = new List<(int, int)>();
		Dictionary<int, int> byStart = new Dictionary<int, int>();
		for (int i = 0; i < known.Count; i++)
		{
			byStart[known[i].Start] = i;
		}
		foreach (IFormattedRun run in known.ToList())
		{
			if (!(run is ITableRun { ElementCount: 1, ElementLength: >=24 } table))
			{
				continue;
			}
			int blocksetOffset = -1;
			int attributesOffset = -1;
			int offset = 0;
			foreach (ArrayRunElementSegment segment in table.ElementContent)
			{
				if (segment.Name == "blockset")
				{
					blocksetOffset = offset;
				}
				if (segment.Name == "attributes")
				{
					attributesOffset = offset;
				}
				offset += segment.Length;
			}
			if (blocksetOffset < 0 || attributesOffset < 0)
			{
				continue;
			}
			int blockStart = model.ReadPointer(run.Start + blocksetOffset);
			int attributeStart = model.ReadPointer(run.Start + attributesOffset);
			if (blockStart >= 0 && blockStart < model.Count && attributeStart >= 0 && attributeStart < model.Count)
			{
				BlocksetModel blockset = new BlocksetModel(model, run.Start);
				int blockCount = (blockset.IsSecondary ? (1024 - blockset.PrimaryBlocks) : blockset.PrimaryBlocks);
				BlocksetModel.EstimateBlockCount(model, ref blockCount, blockStart, attributeStart);
				if (Replace(known, byStart, blockStart, blockCount * 16))
				{
					added.Add((blockStart, blockCount * 16));
				}
				if (Replace(known, byStart, attributeStart, blockCount * blockset.BytesPerAttribute))
				{
					added.Add((attributeStart, blockCount * blockset.BytesPerAttribute));
				}
			}
		}
		return added;
	}

	private static bool Replace(List<IFormattedRun> known, Dictionary<int, int> byStart, int start, int length)
	{
		if (length <= 0)
		{
			return false;
		}
		if (byStart.TryGetValue(start, out var index))
		{
			if (known[index] is FakeRun)
			{
				return false;
			}
			if (!(known[index] is NoInfoRun))
			{
				return false;
			}
			known[index] = new FakeRun(start, length, known[index].PointerSources);
		}
		else
		{
			byStart[start] = known.Count;
			known.Add(new FakeRun(start, length));
		}
		return true;
	}

	/// <summary>The run that starts exactly at the address, or null.</summary>
	public IFormattedRun RunAt(int address)
	{
		int lo = 0;
		int hi = runs.Length - 1;
		while (lo <= hi)
		{
			int mid = (lo + hi) / 2;
			if (runs[mid].Start == address)
			{
				return runs[mid];
			}
			if (runs[mid].Start < address)
			{
				lo = mid + 1;
			}
			else
			{
				hi = mid - 1;
			}
		}
		return null;
	}

	/// <summary>The run that contains the address (it may start earlier), or null.</summary>
	public IFormattedRun RunContaining(int address)
	{
		int lo = 0;
		int hi = runs.Length - 1;
		int best = -1;
		while (lo <= hi)
		{
			int mid = (lo + hi) / 2;
			if (runs[mid].Start <= address)
			{
				best = mid;
				lo = mid + 1;
			}
			else
			{
				hi = mid - 1;
			}
		}
		if (best < 0)
		{
			return null;
		}
		if (address >= runs[best].Start + LengthOf(runs[best]))
		{
			return null;
		}
		return runs[best];
	}

	/// <summary>The pointers whose own address is in [start, start+length): (address of the pointer, address it points to), in address order.</summary>
	public IEnumerable<(int source, int destination)> PointersIn(int start, int length)
	{
		int index = Array.BinarySearch(pointerSources, start);
		if (index < 0)
		{
			index = ~index;
		}
		for (; index < pointerSources.Length && pointerSources[index] < start + length; index++)
		{
			yield return (source: pointerSources[index], destination: pointerDestinations[index]);
		}
	}

	/// <summary>The address that the known pointer at 'source' leads to, or -1 if there is no known pointer there.</summary>
	public int PointerAt(int source)
	{
		int index = Array.BinarySearch(pointerSources, source);
		if (index < 0)
		{
			return -1;
		}
		return pointerDestinations[index];
	}

	public static ulong Mix(ulong h, ulong value)
	{
		h ^= value;
		h *= 1099511628211L;
		h ^= h >> 29;
		h *= 13787848793156543929uL;
		h ^= h >> 32;
		return h;
	}

	public bool IsPointerWord(int address)
	{
		if (PointerHeuristic == Heuristic.None)
		{
			return false;
		}
		if ((address & 3) != 0 || address + 4 > Data.Length)
		{
			return false;
		}
		byte top = Data[address + 3];
		if (top != 8 && top != 9)
		{
			return false;
		}
		int value = Data[address] | (Data[address + 1] << 8) | (Data[address + 2] << 16) | ((top & 1) << 24);
		if (value < Data.Length)
		{
			if (PointerHeuristic != Heuristic.Loose)
			{
				return RunAt(value) != null;
			}
			return true;
		}
		return false;
	}

	/// <summary>Hash of the bytes in [start, start+length) with every pointer left out (known pointers, and aligned words that look like one).</summary>
	public ulong ScalarHash(int start, int length)
	{
		ulong h = Mix(14695981039346656037uL, (ulong)length);
		int position = start;
		int end = start + length;
		using IEnumerator<(int, int)> known = PointersIn(start, length).GetEnumerator();
		bool hasKnown = known.MoveNext();
		while (position < end)
		{
			while (hasKnown && known.Current.Item1 < position)
			{
				hasKnown = known.MoveNext();
			}
			if (hasKnown && known.Current.Item1 == position)
			{
				h = Mix(h, 43981uL);
				position += 4;
			}
			else if (IsPointerWord(position) && position + 4 <= end && (!hasKnown || known.Current.Item1 >= position + 4))
			{
				h = Mix(h, 43981uL);
				position += 4;
			}
			else
			{
				h ^= Data[position];
				h *= 1099511628211L;
				position++;
			}
		}
		return h;
	}

	/// <summary>Hash of a run and everything it points to (pointer values do not count, only what they lead to).</summary>
	public ulong SubtreeHash(IFormattedRun run)
	{
		return SubtreeHash(run.Start, LengthOf(run), new HashSet<int>());
	}

	private ulong SubtreeHash(int start, int length, HashSet<int> inProgress)
	{
		if (subtreeMemo.TryGetValue(start, out var known))
		{
			return known;
		}
		if (!inProgress.Add(start))
		{
			return 24095uL;
		}
		ulong h = Mix(14695981039346656037uL, (ulong)length);
		int position = start;
		int end = start + length;
		using IEnumerator<(int, int)> pointers = PointersIn(start, length).GetEnumerator();
		bool hasKnown = pointers.MoveNext();
		while (position < end)
		{
			while (hasKnown && pointers.Current.Item1 < position)
			{
				hasKnown = pointers.MoveNext();
			}
			if (hasKnown && pointers.Current.Item1 == position)
			{
				IFormattedRun target = RunAt(pointers.Current.Item2);
				h = Mix(h, (target == null) ? 65261 : SubtreeHash(target.Start, LengthOf(target), inProgress));
				position += 4;
			}
			else if (IsPointerWord(position) && position + 4 <= end && (!hasKnown || pointers.Current.Item1 >= position + 4))
			{
				h = Mix(h, 43981uL);
				position += 4;
			}
			else
			{
				h ^= Data[position];
				h *= 1099511628211L;
				position++;
			}
		}
		inProgress.Remove(start);
		subtreeMemo[start] = h;
		return h;
	}

	/// <summary>The named anchors with a run, in name order.</summary>
	public IEnumerable<(string name, IFormattedRun run)> NamedRuns()
	{
		foreach (string name in Model.Anchors.OrderBy((string n) => n, StringComparer.Ordinal))
		{
			int address = Model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, name);
			if (address >= 0 && address < Data.Length)
			{
				IFormattedRun run = RunAt(address);
				if (run != null)
				{
					yield return (name: name, run: run);
				}
			}
		}
	}

	public static ulong PathOf(string anchor)
	{
		ulong h = 14695981039346656037uL;
		foreach (char c in anchor)
		{
			h = Mix(h, c);
		}
		return h;
	}

	public static ulong ElementPath(ulong path, int index)
	{
		return Mix(path, (ulong)index + 1uL);
	}

	public static ulong ChildPath(ulong path, int pointerOffset)
	{
		return Mix(path, 16777216uL + (ulong)pointerOffset);
	}

	/// <summary>
	/// Visits every node below a run: the elements of an array run (and what they point to), or the run itself (and what it points to).
	/// A run that is reached on two paths is visited on both.
	/// </summary>
	public void Walk(IFormattedRun run, ulong path, string name, int depth, Action<Node> visit)
	{
		Walk(run, path, name, depth, visit, new HashSet<int>());
	}

	private void Walk(IFormattedRun run, ulong path, string name, int depth, Action<Node> visit, HashSet<int> ancestors)
	{
		if (!ancestors.Add(run.Start))
		{
			return;
		}
		try
		{
			if (run is ArrayRun { ElementLength: >0 } array)
			{
				for (int i = 0; i < array.ElementCount; i++)
				{
					int start = array.Start + i * array.ElementLength;
					ulong elementPath = ElementPath(path, i);
					visit(new Node(elementPath, name, start, array.ElementLength, ScalarHash(start, array.ElementLength), depth));
					if (depth < 8)
					{
						WalkChildren(start, array.ElementLength, elementPath, name, depth, visit, ancestors);
					}
				}
			}
			else
			{
				int length = LengthOf(run);
				visit(new Node(path, name, run.Start, length, ScalarHash(run.Start, length), depth));
				if (depth < 8)
				{
					WalkChildren(run.Start, length, path, name, depth, visit, ancestors);
				}
			}
		}
		finally
		{
			ancestors.Remove(run.Start);
		}
	}

	private void WalkChildren(int start, int length, ulong path, string name, int depth, Action<Node> visit, HashSet<int> ancestors)
	{
		foreach (var item in PointersIn(start, length).ToList())
		{
			int source = item.source;
			int destination = item.destination;
			IFormattedRun target = RunAt(destination);
			if (target != null)
			{
				Walk(target, ChildPath(path, source - start), name, depth + 1, visit, ancestors);
			}
		}
	}
}
