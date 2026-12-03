using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.CubeUpdate;

/// <summary>
/// The fingerprint of a CUBE ROM: for every node of its graph (see RomGraph), the scalar hash of the node, by path.
/// The fingerprint of the current CUBE is computed when "Update CUBE" runs (from the CUBE it builds).
/// What ships with the program is, for every older CUBE version, only how its fingerprint differs from the current one (a few thousand nodes):
/// that is enough to tell which nodes of a hacked ROM were edited by its author (they differ from the version they started from).
/// </summary>
public static class CubeFingerprint
{
	/// <summary>How one older version differs from the current one. A hash of 0 means: the version has no such node.</summary>
	public record VersionDelta(string Name, IReadOnlyList<(ulong path, ulong hash)> Changes);

	public record Detection(string Name, int Matches, int Total, VersionDelta Delta);

	public static Dictionary<ulong, ulong> Compute(RomGraph graph)
	{
		Dictionary<ulong, ulong> result = new Dictionary<ulong, ulong>();
		foreach (var (name, run) in graph.NamedRuns())
		{
			graph.Walk(run, RomGraph.PathOf(name), name, 0, (RomGraph.Node node) =>
			{
				result.TryAdd(node.Path, node.ScalarHash | 1);
			});
		}
		return result;
	}

	public static VersionDelta Diff(string name, IReadOnlyDictionary<ulong, ulong> version, IReadOnlyDictionary<ulong, ulong> current)
	{
		List<(ulong, ulong)> changes = new List<(ulong, ulong)>();
		ulong value;
		ulong key;
		foreach (KeyValuePair<ulong, ulong> item in current)
		{
			item.Deconstruct(out value, out key);
			ulong path = value;
			ulong hash = key;
			if (!version.TryGetValue(path, out var other))
			{
				changes.Add((path, 0uL));
			}
			else if (other != hash)
			{
				changes.Add((path, other));
			}
		}
		foreach (KeyValuePair<ulong, ulong> item2 in version)
		{
			item2.Deconstruct(out key, out value);
			ulong path2 = key;
			ulong hash2 = value;
			if (!current.ContainsKey(path2))
			{
				changes.Add((path2, hash2));
			}
		}
		changes.Sort();
		return new VersionDelta(name, changes);
	}

	/// <summary>The fingerprint of the older version.</summary>
	public static Dictionary<ulong, ulong> Apply(IReadOnlyDictionary<ulong, ulong> current, VersionDelta delta)
	{
		Dictionary<ulong, ulong> result = new Dictionary<ulong, ulong>(current);
		foreach (var (path, hash) in delta.Changes)
		{
			if (hash == 0L)
			{
				result.Remove(path);
			}
			else
			{
				result[path] = hash;
			}
		}
		return result;
	}

	/// <summary>
	/// Which version does a ROM come from? The one whose fingerprint agrees with the ROM's in the most nodes.
	/// 'current' counts as a version too (Delta is null for it).
	/// </summary>
	public static IReadOnlyList<Detection> Detect(IReadOnlyDictionary<ulong, ulong> rom, IReadOnlyDictionary<ulong, ulong> current, IReadOnlyList<VersionDelta> deltas, string currentName)
	{
		int matchesCurrent = Enumerable.Count(current, (KeyValuePair<ulong, ulong> pair) => rom.TryGetValue(pair.Key, out var value) && value == pair.Value);
		List<Detection> results = new List<Detection>
		{
			new Detection(currentName, matchesCurrent, current.Count, null)
		};
		foreach (VersionDelta delta in deltas)
		{
			int matches = matchesCurrent;
			int total = current.Count;
			foreach (var change in delta.Changes)
			{
				ulong path = change.path;
				ulong hash = change.hash;
				ulong currentHash = (current.TryGetValue(path, out var c) ? c : 0);
				ulong romHash = (rom.TryGetValue(path, out var r) ? r : 0);
				if (currentHash != 0L && romHash == currentHash)
				{
					matches--;
				}
				if (hash != 0L && romHash == hash)
				{
					matches++;
				}
				if (currentHash == 0L && hash != 0L)
				{
					total++;
				}
				if (currentHash != 0L && hash == 0L)
				{
					total--;
				}
			}
			results.Add(new Detection(delta.Name, matches, total, delta));
		}
		return results.OrderByDescending((Detection d) => d.Matches).ToList();
	}

	public static byte[] Write(IEnumerable<VersionDelta> deltas)
	{
		using MemoryStream memory = new MemoryStream();
		using (GZipStream gzip = new GZipStream(memory, CompressionLevel.Optimal, leaveOpen: true))
		{
			using BinaryWriter writer = new BinaryWriter(gzip);
			writer.Write("CUBEFP1");
			List<VersionDelta> list = deltas.ToList();
			writer.Write(list.Count);
			foreach (VersionDelta delta in list)
			{
				writer.Write(delta.Name);
				writer.Write(delta.Changes.Count);
				foreach (var (path, hash) in delta.Changes)
				{
					writer.Write(path);
					writer.Write(hash);
				}
			}
		}
		return memory.ToArray();
	}

	public static List<VersionDelta> Read(byte[] file)
	{
		using MemoryStream memory = new MemoryStream(file);
		using GZipStream gzip = new GZipStream(memory, CompressionMode.Decompress);
		using BinaryReader reader = new BinaryReader(gzip);
		if (reader.ReadString() != "CUBEFP1")
		{
			throw new InvalidDataException("not a CUBE fingerprint file");
		}
		List<VersionDelta> result = new List<VersionDelta>();
		int count = reader.ReadInt32();
		for (int i = 0; i < count; i++)
		{
			string name = reader.ReadString();
			List<(ulong, ulong)> changes = new List<(ulong, ulong)>(reader.ReadInt32());
			int n = changes.Capacity;
			for (int j = 0; j < n; j++)
			{
				changes.Add((reader.ReadUInt64(), reader.ReadUInt64()));
			}
			result.Add(new VersionDelta(name, changes));
		}
		return result;
	}
}
