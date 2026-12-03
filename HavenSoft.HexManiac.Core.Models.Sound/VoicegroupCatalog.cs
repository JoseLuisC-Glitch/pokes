using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>Finds and names the voicegroups of a ROM.</summary>
public static class VoicegroupCatalog
{
	public const int MaxEntries = 128;

	public const int EntrySize = 12;

	public const int Length = 1536;

	/// <summary>How many instruments in a row can fail to look like an instrument before the data is taken to be over.</summary>
	private const int MaxUnreadableGap = 4;

	/// <summary>The format given to voicegroups created by the Sound tab. The pointer/duty word and the key table are plain hex so the table tool never misreads a square wave's duty as a pointer.</summary>
	public const string TableFormat = "[type.|h key. length. pan_sweep.|h wave_or_group::|h attack. decay. sustain. release.]128";

	public const string AnchorPrefix = "sound.voicegroups.";

	/// <summary>The "unused instrument" the games put in the slots a voicegroup doesn't use: voice_square_1 60, 0, 0, 2, 0, 0, 15, 0</summary>
	public static byte[] FillerTone()
	{
		return new byte[12]
		{
			1, 60, 0, 0, 2, 0, 0, 0, 0, 0,
			15, 0
		};
	}

	/// <summary>How many of the first 'count' instruments of the voicegroup at 'address' are real ones, that is, not the games' unused-instrument filler.</summary>
	public static int CountRealInstruments(IDataModel model, int address, int count)
	{
		if (address < 0)
		{
			return 0;
		}
		byte[] filler = FillerTone();
		int real = 0;
		for (int slot = 0; slot < count && slot < 128; slot++)
		{
			int start = address + slot * 12;
			if (start + 12 > model.Count)
			{
				break;
			}
			bool same = true;
			for (int i = 0; (i < 12) & same; i++)
			{
				same = model[start + i] == filler[i];
			}
			if (!same)
			{
				real++;
			}
		}
		return real;
	}

	/// <summary>True when the address starts a table of 12-byte elements (a voicegroup the metadata declares) whose first instrument is not an instrument: the declaration does not fit the data.</summary>
	public static bool IsDeclaredVoicegroupWithoutInstruments(IDataModel model, int address)
	{
		ToneData tone;
		if (address >= 0 && address < model.Count && model.GetNextRun(address) is ITableRun table && table.Start == address && table.ElementLength == 12 && table.ElementCount > 0)
		{
			return !ToneData.TryRead(model, address, out tone);
		}
		return false;
	}

	/// <summary>The number of instruments in a row, from the start, that look valid.</summary>
	public static int CountEntries(IDataModel model, int address, int maxEntries = 128)
	{
		if (address < 0)
		{
			return 0;
		}
		int count;
		ToneData tone;
		for (count = 0; count < maxEntries && count < 128 && ToneData.TryRead(model, address + count * 12, out tone); count++)
		{
		}
		return count;
	}

	/// <summary>
	/// Anchors that hold a voicegroup are called something like 'sound.voicegroups.route110' or 'data.sound.voicegroup.mus_foo':
	/// the name has a 'voicegroup' or 'voicegroups' part followed by the voicegroup's own name.
	/// </summary>
	public static bool IsVoicegroupAnchor(string anchorName, out string shortName)
	{
		shortName = null;
		if (string.IsNullOrEmpty(anchorName))
		{
			return false;
		}
		string[] parts = anchorName.Split('.');
		for (int i = 0; i < parts.Length - 1; i++)
		{
			if (parts[i].Equals("voicegroups", StringComparison.OrdinalIgnoreCase) || parts[i].Equals("voicegroup", StringComparison.OrdinalIgnoreCase))
			{
				shortName = string.Join(".", parts.Skip(i + 1));
				return shortName.Length > 0;
			}
		}
		return false;
	}

	/// <summary>
	/// Collects the voicegroups: every address a song uses, plus every anchor that is named like a voicegroup.
	/// A voicegroup ends where the next known one starts, or where the data stops looking like instruments.
	/// </summary>
	/// <param name="usages">(voicegroup address, name of the song using it) for each song</param>
	public static List<VoicegroupInfo> Scan(IDataModel model, IEnumerable<(int voicegroup, string song)> usages)
	{
		Dictionary<int, List<string>> users = new Dictionary<int, List<string>>();
		foreach (var (voicegroup, song) in usages)
		{
			if (voicegroup >= 0 && voicegroup < model.Count)
			{
				if (!users.TryGetValue(voicegroup, out var list))
				{
					list = (users[voicegroup] = new List<string>());
				}
				list.Add(song);
			}
		}
		Dictionary<int, (string, string)> names = new Dictionary<int, (string, string)>();
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
		foreach (string anchor in model.Anchors)
		{
			if (IsVoicegroupAnchor(anchor, out string shortName))
			{
				int address = model.GetAddressFromAnchor(noChange, -1, anchor);
				if (address >= 0 && address < model.Count && !names.ContainsKey(address))
				{
					names[address] = (anchor, shortName);
				}
			}
		}
		List<int> starts = (from result2 in users.Keys.Concat(names.Keys).Distinct()
			orderby result2
			select result2).ToList();
		List<VoicegroupInfo> result = new List<VoicegroupInfo>();
		for (int i = 0; i < starts.Count; i++)
		{
			int address2 = starts[i];
			int bound = 128;
			if (i + 1 < starts.Count)
			{
				bound = Math.Min(bound, (starts[i + 1] - address2) / 12);
			}
			names.TryGetValue(address2, out var name);
			users.TryGetValue(address2, out var usedBy);
			result.Add(Build(model, address2, bound, name.Item1, name.Item2, usedBy));
		}
		return result.OrderBy((VoicegroupInfo info) => (!info.IsCustom) ? ((info.Name == null) ? 1 : 0) : 2).ThenBy((VoicegroupInfo info) => info.Name ?? string.Empty, StringComparer.OrdinalIgnoreCase).ThenBy((VoicegroupInfo info) => info.Address)
			.ToList();
	}

	/// <summary>
	/// Looks at one address on its own (nothing known to follow it): what it is called and how many instruments it holds.
	/// Gives a custom voicegroup (EntryCount 0) when the data there doesn't look like instruments.
	/// </summary>
	public static VoicegroupInfo Inspect(IDataModel model, int address)
	{
		string anchor = null;
		string shortName = null;
		if (address >= 0 && address < model.Count)
		{
			string anchorName = model.GetAnchorFromAddress(-1, address);
			if (IsVoicegroupAnchor(anchorName, out string parsed))
			{
				string text = parsed;
				anchor = anchorName;
				shortName = text;
			}
		}
		return Build(model, address, 128, anchor, shortName, null);
	}

	private static VoicegroupInfo Build(IDataModel model, int address, int bound, string anchor, string name, IReadOnlyList<string> usedBy)
	{
		bound = Math.Max(0, Math.Min(bound, 128));
		int entries;
		int copy;
		if (address >= 0 && name != null && model.GetNextRun(address) is ITableRun table && table.Start == address && table.ElementLength == 12 && table.ElementCount > 0 && ToneData.TryRead(model, address, out ToneData tone))
		{
			entries = (copy = Math.Min(128, table.ElementCount));
		}
		else
		{
			entries = CountEntries(model, address, bound);
			int lastValid = entries - 1;
			for (int j = entries; j < bound && j - lastValid <= 4; j++)
			{
				if (ToneData.TryRead(model, address + j * 12, out tone))
				{
					lastValid = j;
				}
			}
			copy = ((entries == 0) ? Math.Min(bound, Math.Max(0, (model.Count - address) / 12)) : (lastValid + 1));
		}
		return new VoicegroupInfo
		{
			Address = address,
			EntryCount = entries,
			CopyCount = Math.Max(entries, copy),
			AnchorName = anchor,
			Name = name,
			UsedBy = (usedBy ?? Array.Empty<string>())
		};
	}

	/// <summary>"3 samples, 12 square waves..." - the first instruments of a voicegroup, to help tell voicegroups apart.</summary>
	public static string DescribeStart(IDataModel model, int address, int entryCount, int maxShown = 6)
	{
		List<string> kinds = new List<string>();
		for (int i = 0; i < Math.Min(entryCount, maxShown); i++)
		{
			ToneData tone = ToneData.Read(model, address + i * 12);
			kinds.Add((tone == null) ? "?" : ToneData.KindName(tone.Kind));
		}
		if (entryCount > maxShown)
		{
			kinds.Add("...");
		}
		return string.Join(", ", kinds);
	}
}
