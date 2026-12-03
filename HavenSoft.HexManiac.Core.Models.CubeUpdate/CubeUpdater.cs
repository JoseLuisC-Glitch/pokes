using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models.CubeUpdate;

/// <summary>
/// "Update CUBE": takes what the author of a hacked CUBE ROM changed and puts it into a ROM of the current CUBE.
///
/// Both ROMs are looked at as graphs of nodes (RomGraph). The author's edits are the nodes of the hacked ROM that differ from the CUBE version it started from
/// (CubeFingerprint knows that version). Every such edit is written into the same node of the new ROM; data that does not fit
/// (a longer text, a new table row, new sprites...) is copied to free space and the pointers are redirected, tables that were made longer grow with the model's own table growth,
/// and every node that the author did not touch stays as the new CUBE has it, so all new features arrive.
/// What can not be carried over is listed in the report.
/// </summary>
public class CubeUpdater
{
	private readonly IDataModel user;

	private readonly IDataModel target;

	private readonly RomGraph gu;

	private readonly RomGraph gn;

	private readonly IReadOnlyDictionary<ulong, ulong> old;

	private readonly ModelDelta token = new ModelDelta();

	private readonly Dictionary<int, int> copied = new Dictionary<int, int>();

	private readonly Dictionary<ulong, IFormattedRun> stockLeaves = new Dictionary<ulong, IFormattedRun>();

	private readonly HashSet<int> noted = new HashSet<int>();

	private readonly HashSet<int> editedNodes = new HashSet<int>();

	private readonly Dictionary<int, List<ulong>> uPathsByStart = new Dictionary<int, List<ulong>>();

	private readonly Dictionary<ulong, int> nStartByPath = new Dictionary<ulong, int>();

	private string currentAnchor;

	private readonly HashSet<(int, int)> merged = new HashSet<(int, int)>();

	private readonly Dictionary<(int length, int count), Dictionary<ulong, List<ITableRun>>> newRunsBySubtree = new Dictionary<(int, int), Dictionary<ulong, List<ITableRun>>>();

	public CubeUpdateReport Report { get; } = new CubeUpdateReport();

	public IDataModel Result => target;

	/// <param name="user">The hacked ROM, with the metadata the author has for it.</param>
	/// <param name="target">The new CUBE (a model of its own: it is changed by the update).</param>
	/// <param name="oldFingerprint">The fingerprint of the CUBE version that the hacked ROM started from.</param>
	public CubeUpdater(IDataModel user, IDataModel target, IReadOnlyDictionary<ulong, ulong> oldFingerprint)
	{
		this.user = user;
		this.target = target;
		old = oldFingerprint;
		gu = new RomGraph(user);
		gn = new RomGraph(target);
	}

	/// <summary>Where a run of the author's ROM was copied to in the new ROM, or -1 if it was not copied.</summary>
	public int CopiedAddressOf(int userStart)
	{
		if (!copied.TryGetValue(userStart, out var address))
		{
			return -1;
		}
		return address;
	}

	public void Run()
	{
		foreach (IFormattedRun run in gn.Runs)
		{
			if (!(run is ArrayRun) && !(run is IScriptStartRun))
			{
				stockLeaves.TryAdd(gn.SubtreeHash(run), run);
			}
		}
		List<(string, IFormattedRun)> roots = gn.NamedRuns().ToList();
		foreach (var (name, run2) in roots)
		{
			gn.Walk(run2, RomGraph.PathOf(name), name, 0, (RomGraph.Node node) =>
			{
				nStartByPath.TryAdd(node.Path, node.Start);
			});
		}
		foreach (var (name2, run3) in gu.NamedRuns())
		{
			gu.Walk(run3, RomGraph.PathOf(name2), name2, 0, (RomGraph.Node node) =>
			{
				if (!uPathsByStart.TryGetValue(node.Start, out List<ulong> value))
				{
					value = (uPathsByStart[node.Start] = new List<ulong>());
				}
				value.Add(node.Path);
			});
		}
		List<(string, IFormattedRun)> firstPass = roots.Where(((string name, IFormattedRun run) root) => !(root.run is ArrayRun arrayRun) || string.IsNullOrEmpty(arrayRun.LengthFromAnchor)).ToList();
		List<(string, IFormattedRun)> secondPass = roots.Except(firstPass).ToList();
		foreach (var (name3, run4) in firstPass.Concat(secondPass))
		{
			MergeRoot(name3, run4);
		}
	}

	private void MergeRoot(string name, IFormattedRun nOrig)
	{
		int uAddress = user.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, name);
		if (uAddress < 0 || uAddress >= gu.Data.Length)
		{
			return;
		}
		IFormattedRun uRun = gu.RunAt(uAddress);
		if (uRun == null)
		{
			return;
		}
		int nLive = target.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, name);
		if (nLive < 0)
		{
			return;
		}
		if (!SameKind(uRun, nOrig, out string why))
		{
			Report.Skipped.Add(name + ": " + why);
			return;
		}
		currentAnchor = name;
		int before = Report.NodesEdited;
		if (!(uRun is ArrayRun) && gu.LengthOf(uRun) != gn.LengthOf(nOrig))
		{
			ReplaceRoot(name, uRun, nLive, RomGraph.PathOf(name));
		}
		else
		{
			MergeTarget(uRun, nOrig, nLive, RomGraph.PathOf(name));
		}
		Report.AnchorsMerged++;
		if (Report.NodesEdited > before)
		{
			Report.EditsPerAnchor[name] = Report.NodesEdited - before;
		}
	}

	private static bool SameKind(IFormattedRun u, IFormattedRun n, out string why)
	{
		why = null;
		if (u is ArrayRun ua && n is ArrayRun na)
		{
			if (ua.ElementLength != na.ElementLength)
			{
				why = $"the table has a different layout (rows of {ua.ElementLength} bytes in your ROM, {na.ElementLength} in the new CUBE)";
				return false;
			}
			return true;
		}
		if (u is ArrayRun != n is ArrayRun)
		{
			why = "the table has a different kind of data in your ROM";
			return false;
		}
		return true;
	}

	/// <summary>The run can be changed where it is: it has the same shape, and the new CUBE does not share it more than your ROM does.</summary>
	private bool CanMergeInPlace(IFormattedRun u, IFormattedRun n)
	{
		if (u is ArrayRun ua && n is ArrayRun na)
		{
			if (ua.ElementLength != na.ElementLength)
			{
				return false;
			}
		}
		else if (gu.LengthOf(u) != gn.LengthOf(n) || u.GetType() != n.GetType())
		{
			return false;
		}
		return (n.PointerSources?.Count ?? 0) <= (u.PointerSources?.Count ?? 0);
	}

	private void MergeTarget(IFormattedRun uRun, IFormattedRun nOrig, int nLive, ulong path)
	{
		if (merged.Add((uRun.Start, nLive)))
		{
			if (uRun is ArrayRun ua && nOrig is ArrayRun na)
			{
				MergeArray(ua, na, nLive, path);
			}
			else
			{
				MergeStruct(uRun.Start, nOrig.Start, nLive, Math.Min(gu.LengthOf(uRun), gn.LengthOf(nOrig)), path, userAdded: false);
			}
		}
	}

	private void MergeArray(ArrayRun ua, ArrayRun na, int nLive, ulong path)
	{
		int length = na.ElementLength;
		int uCount = ua.ElementCount;
		int nCount = na.ElementCount;
		int lastAdded = -1;
		for (int i = nCount; i < uCount; i++)
		{
			ulong elementPath = RomGraph.ElementPath(path, i);
			ulong hash = gu.ScalarHash(ua.Start + i * length, length) | 1;
			if (!old.TryGetValue(elementPath, out var stock) || stock != hash)
			{
				lastAdded = i;
			}
		}
		if (lastAdded >= 0)
		{
			if (!(target.GetNextRun(nLive) is ArrayRun live) || live.Start != nLive)
			{
				Report.Skipped.Add(currentAnchor + ": could not make the table longer");
				lastAdded = -1;
			}
			else
			{
				int wanted = lastAdded + 1;
				ArrayRun grown = target.RelocateForExpansion(token, live, wanted * length);
				grown = grown.Append(token, wanted - grown.ElementCount);
				target.ObserveRunWritten(token, grown);
				nLive = grown.Start;
				Report.TablesGrown++;
				if (grown.ElementCount < wanted)
				{
					Report.Skipped.Add($"{currentAnchor}: the table could only grow to {grown.ElementCount} rows");
					lastAdded = grown.ElementCount - 1;
				}
			}
		}
		for (int j = 0; j < Math.Min(uCount, nCount); j++)
		{
			MergeStruct(ua.Start + j * length, na.Start + j * length, nLive + j * length, length, RomGraph.ElementPath(path, j), userAdded: false);
		}
		for (int k = nCount; k <= lastAdded; k++)
		{
			MergeStruct(ua.Start + k * length, -1, nLive + k * length, length, RomGraph.ElementPath(path, k), userAdded: true);
		}
	}

	private void MergeStruct(int uStart, int nOrigStart, int nLive, int length, ulong path, bool userAdded)
	{
		ulong uHash = gu.ScalarHash(uStart, length) | 1;
		bool changed = userAdded;
		if (!userAdded && old.TryGetValue(path, out var stock))
		{
			changed = uHash != stock;
			if (changed && nOrigStart >= 0 && (gn.ScalarHash(nOrigStart, length) | 1) != stock)
			{
				Report.Conflicts++;
			}
		}
		SortedSet<int> offsets = new SortedSet<int>(from p in gu.PointersIn(uStart, length)
			select p.source - uStart);
		if (nOrigStart >= 0)
		{
			foreach (var item in gn.PointersIn(nOrigStart, length))
			{
				offsets.Add(item.source - nOrigStart);
			}
		}
		if (changed)
		{
			CopyScalars(uStart, nLive, length, offsets);
			if (editedNodes.Add(uStart))
			{
				Report.NodesEdited++;
			}
		}
		foreach (int offset in offsets)
		{
			MergeChild(uStart, nOrigStart, nLive, offset, path, userAdded);
		}
	}

	/// <summary>Writes the bytes of the author's node over the new node, except the pointers (they are handled one by one).</summary>
	private void CopyScalars(int uStart, int nLive, int length, SortedSet<int> pointerOffsets)
	{
		bool[] skip = new bool[length];
		foreach (int offset in pointerOffsets)
		{
			for (int i = 0; i < 4 && offset + i < length; i++)
			{
				skip[offset + i] = true;
			}
		}
		for (int j = 0; j + 4 <= length; j++)
		{
			int address = uStart + j;
			if (!skip[j] && gu.IsPointerWord(address))
			{
				for (int k = 0; k < 4; k++)
				{
					skip[j + k] = true;
				}
			}
		}
		for (int l = 0; l < length; l++)
		{
			if (!skip[l])
			{
				token.ChangeData(target, nLive + l, gu.Data[uStart + l]);
			}
		}
	}

	private void MergeChild(int uStart, int nOrigStart, int nLive, int offset, ulong path, bool userAdded)
	{
		ulong childPath = RomGraph.ChildPath(path, offset);
		int uDestination = gu.PointerAt(uStart + offset);
		int nDestination = ((nOrigStart >= 0) ? gn.PointerAt(nOrigStart + offset) : (-1));
		bool hadOld = old.ContainsKey(childPath) || old.ContainsKey(RomGraph.ElementPath(childPath, 0));
		int source = nLive + offset;
		if (uDestination < 0)
		{
			if (((nDestination >= 0) & hadOld) && !userAdded)
			{
				WritePointerValue(source, 0);
			}
			return;
		}
		IFormattedRun uTarget = gu.RunAt(uDestination);
		if (uTarget == null)
		{
			IFormattedRun inside = gu.RunContaining(uDestination);
			if (inside != null)
			{
				int copy = CopyTree(inside);
				if (copy >= 0)
				{
					WritePointerValue(source, copy + (uDestination - inside.Start));
				}
			}
			else
			{
				Note(currentAnchor + ": a pointer to data that your ROM's metadata does not describe was left as the new CUBE has it");
			}
			return;
		}
		if (nDestination < 0)
		{
			if (!hadOld | userAdded)
			{
				int copy2 = CopyTree(uTarget);
				if (copy2 >= 0)
				{
					WritePointerValue(source, copy2);
				}
			}
			return;
		}
		IFormattedRun nTarget = gn.RunAt(nDestination);
		if (nTarget == null)
		{
			return;
		}
		bool stockHere = SubtreeIsStock(uTarget, childPath);
		int identity = (stockHere ? nDestination : IdentityOf(uTarget, childPath, nDestination));
		if (identity != nDestination)
		{
			IFormattedRun there = target.GetNextRun(identity);
			if (there != null && there.Start == identity)
			{
				WritePointerValue(source, identity);
				if (editedNodes.Add(source))
				{
					Report.NodesEdited++;
				}
				return;
			}
		}
		if (!stockHere && TryRedirect(uTarget, nTarget, source))
		{
			return;
		}
		if ((identity != nDestination || !SameKind(uTarget, nTarget, out string _) || (!(uTarget is ArrayRun) && gu.LengthOf(uTarget) != gn.LengthOf(nTarget))) && !CanMergeInPlace(uTarget, nTarget))
		{
			if ((old.TryGetValue(childPath, out var stock) || old.TryGetValue(RomGraph.ElementPath(childPath, 0), out stock)) && (gu.ScalarHash(uTarget.Start, (uTarget is ArrayRun { ElementLength: >0 } a) ? a.ElementLength : gu.LengthOf(uTarget)) | 1) != stock)
			{
				int copy3 = CopyTree(uTarget);
				if (copy3 >= 0)
				{
					WritePointerValue(source, copy3);
				}
			}
		}
		else
		{
			int live = ReadPointerValue(source);
			if (live >= 0)
			{
				MergeTarget(uTarget, nTarget, live, childPath);
			}
		}
	}

	/// <summary>
	/// Which node of the new CUBE is this node of the author's ROM? A node is known by the paths that lead to it (a tileset: the maps that use it).
	/// The other paths that lead to the author's node (not the one being merged) are followed in the new CUBE; of the nodes they lead to, the one that looks most like
	/// the author's node (the same data below it, as far as the author did not edit it) is the answer: a path that the author pointed somewhere else leads to the wrong node
	/// in the new CUBE, and the look settles it.
	/// The node the pointer led to before (nDestination) when no other path leads to it (the author's own data, or data that only this pointer reaches), or when nothing looks more like it.
	/// </summary>
	private int IdentityOf(IFormattedRun uTarget, ulong childPath, int nDestination)
	{
		if (!uPathsByStart.TryGetValue(uTarget.Start, out List<ulong> paths))
		{
			return nDestination;
		}
		HashSet<int> candidates = new HashSet<int>();
		ulong here = RomGraph.ElementPath(childPath, 0);
		foreach (ulong path in paths)
		{
			if (path != childPath && path != here && nStartByPath.TryGetValue(path, out var start) && start != nDestination)
			{
				candidates.Add(start);
			}
		}
		if (candidates.Count == 0)
		{
			return nDestination;
		}
		Dictionary<ulong, ulong> mine = Shape(gu, uTarget);
		int best = nDestination;
		IFormattedRun current = gn.RunAt(nDestination);
		double bestScore = ((current != null) ? Likeness(mine, Shape(gn, current)) : 0.0);
		foreach (int candidate in candidates.OrderBy((int c) => c))
		{
			IFormattedRun run = gn.RunAt(candidate);
			if (run != null)
			{
				double score = Likeness(mine, Shape(gn, run));
				if (score > bestScore)
				{
					bestScore = score;
					best = candidate;
				}
			}
		}
		return best;
	}

	/// <summary>True when every node below the author's run, on this path, is what the old CUBE had there: the author did not edit it (nor point it anywhere else).</summary>
	private bool SubtreeIsStock(IFormattedRun uRun, ulong path)
	{
		bool stock = true;
		gu.Walk(uRun, path, string.Empty, 0, (RomGraph.Node node) =>
		{
			if (stock && (!old.TryGetValue(node.Path, out var value) || value != (node.ScalarHash | 1)))
			{
				stock = false;
			}
		});
		return stock;
	}

	/// <summary>The scalar hash of every node below a run, by its path relative to the run.</summary>
	private static Dictionary<ulong, ulong> Shape(RomGraph graph, IFormattedRun run)
	{
		Dictionary<ulong, ulong> result = new Dictionary<ulong, ulong>();
		graph.Walk(run, 0uL, string.Empty, 0, (RomGraph.Node node) =>
		{
			result.TryAdd(node.Path, node.ScalarHash);
		});
		return result;
	}

	private static double Likeness(Dictionary<ulong, ulong> a, Dictionary<ulong, ulong> b)
	{
		int same = 0;
		foreach (var (path, hash) in a)
		{
			if (b.TryGetValue(path, out var other) && other == hash)
			{
				same++;
			}
		}
		return (double)same / (double)Math.Max(1, Math.Max(a.Count, b.Count));
	}

	/// <summary>
	/// The author pointed this pointer at another small struct (for example a map's layout at another tileset). Merging the two structs would
	/// change the struct that the new CUBE has here, and every other pointer to it (the other maps that use that tileset) would change too.
	/// When what the author points at looks exactly like another struct of the new CUBE, the pointer is simply pointed there.
	/// </summary>
	private bool TryRedirect(IFormattedRun uTarget, IFormattedRun nTarget, int source)
	{
		if (!(uTarget is ITableRun ua) || !(nTarget is ITableRun na))
		{
			return false;
		}
		if (ua.ElementLength <= 0 || ua.ElementLength != na.ElementLength || ua.ElementCount != na.ElementCount || ua.ElementCount > 4)
		{
			return false;
		}
		ulong uHash = gu.SubtreeHash(uTarget);
		if (uHash == gn.SubtreeHash(nTarget))
		{
			return false;
		}
		(int, int) key = (ua.ElementLength, ua.ElementCount);
		if (!newRunsBySubtree.TryGetValue(key, out Dictionary<ulong, List<ITableRun>> byHash))
		{
			byHash = new Dictionary<ulong, List<ITableRun>>();
			foreach (IFormattedRun run in gn.Runs)
			{
				if (!(run is ITableRun candidate) || candidate.ElementLength != key.Item1 || candidate.ElementCount != key.Item2)
				{
					continue;
				}
				SortedSpan<int> pointerSources = run.PointerSources;
				if (pointerSources != null && pointerSources.Count != 0)
				{
					ulong hash = gn.SubtreeHash(run);
					if (!byHash.TryGetValue(hash, out var list))
					{
						list = (byHash[hash] = new List<ITableRun>());
					}
					list.Add(candidate);
				}
			}
			newRunsBySubtree[key] = byHash;
		}
		if (!byHash.TryGetValue(uHash, out var matches) || matches.Count == 0)
		{
			return false;
		}
		WritePointerValue(source, matches[0].Start);
		if (editedNodes.Add(source))
		{
			Report.NodesEdited++;
		}
		return true;
	}

	private int ReadPointerValue(int address)
	{
		int value = target[address] | (target[address + 1] << 8) | (target[address + 2] << 16) | (target[address + 3] << 24);
		int top = (value >> 24) & 0xFF;
		if (top != 8 && top != 9)
		{
			return -1;
		}
		return value & 0x1FFFFFF;
	}

	private void WritePointerValue(int address, int destination)
	{
		int value = ((destination != 0) ? (destination + 134217728) : 0);
		for (int i = 0; i < 4; i++)
		{
			token.ChangeData(target, address + i, (byte)(value >> 8 * i));
		}
	}

	/// <summary>Copies a run of the author's ROM (and everything it points to) into free space of the new ROM, and returns where the copy lives. Plain data that the new ROM has already is shared instead.</summary>
	private int CopyTree(IFormattedRun uRun)
	{
		if (copied.TryGetValue(uRun.Start, out var known))
		{
			return known;
		}
		if (!(uRun is ArrayRun) && !(uRun is IScriptStartRun) && stockLeaves.TryGetValue(gu.SubtreeHash(uRun), out IFormattedRun shared))
		{
			copied[uRun.Start] = shared.Start;
			return shared.Start;
		}
		int length = gu.LengthOf(uRun);
		int address = target.FindFreeSpace(256, length);
		if (address < 0)
		{
			throw new CubeUpdateException("There is not enough free space left in the new CUBE for the data that you added. Remove unused data from your ROM first, or free up space, and run Update CUBE again.");
		}
		copied[uRun.Start] = address;
		Report.Copies++;
		Report.CopiedBytes += length;
		WriteRunData(uRun, address, length);
		return address;
	}

	/// <summary>Writes the bytes of the author's run at the address, and makes everything that the run points to exist in the new ROM too.</summary>
	private void WriteRunData(IFormattedRun uRun, int address, int length)
	{
		for (int i = 0; i < length; i++)
		{
			token.ChangeData(target, address + i, gu.Data[uRun.Start + i]);
		}
		foreach (var item in gu.PointersIn(uRun.Start, length).ToList())
		{
			int source = item.source;
			int destination = item.destination;
			IFormattedRun inner = gu.RunAt(destination);
			int offsetInside = 0;
			if (inner == null)
			{
				inner = gu.RunContaining(destination);
				if (inner != null)
				{
					offsetInside = destination - inner.Start;
				}
			}
			if (inner != null)
			{
				int copy = CopyTree(inner);
				WritePointerValue(address + (source - uRun.Start), copy + offsetInside);
			}
		}
	}

	/// <summary>
	/// A named piece of data (a compressed sprite, a text...) that has another length in the author's ROM than in the new CUBE.
	/// If the author edited it, theirs replaces the new one under the same name (the new data moves when it needs more room; the pointers to it follow).
	/// If not, the new CUBE's data stays, which is the usual case: the new CUBE may compress the same picture differently.
	/// </summary>
	private void ReplaceRoot(string name, IFormattedRun uRun, int nLive, ulong path)
	{
		int length = gu.LengthOf(uRun);
		if (!old.TryGetValue(path, out var stock) || (gu.ScalarHash(uRun.Start, length) | 1) == stock)
		{
			return;
		}
		IFormattedRun live = target.GetNextRun(nLive);
		if (live != null && live.Start == nLive)
		{
			int liveLength = gn.LengthOf(live);
			if (length > liveLength)
			{
				live = target.RelocateForExpansion(token, live, length);
				nLive = live.Start;
			}
			WriteRunData(uRun, nLive, length);
			for (int i = length; i < liveLength; i++)
			{
				token.ChangeData(target, nLive + i, byte.MaxValue);
			}
			if (editedNodes.Add(uRun.Start))
			{
				Report.NodesEdited++;
			}
			Report.EditsPerAnchor[name] = 1;
		}
	}

	private void Note(string text)
	{
		if (noted.Add(text.GetHashCode()))
		{
			Report.Notes.Add(text);
		}
	}
}
