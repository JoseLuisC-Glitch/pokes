using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// The edits of the Sound tab that involve voicegroups. They all write to the change token they are given, so a caller decides what one undo step covers.
/// </summary>
public static class VoicegroupEditor
{
	/// <summary>No GBA cartridge is larger than this: pointers are 0x08xxxxxx and 0x09xxxxxx.</summary>
	public const int MaxRomLength = 33554432;

	/// <summary>
	/// Finds room for new data: free space first, then the end of the ROM (as long as the ROM stays within the 32MB cartridge limit).
	/// </summary>
	/// <param name="maxRomLength">The size the ROM may grow to (the cartridge limit unless a caller wants a smaller one).</param>
	public static bool TryAllocate(IDataModel model, ModelDelta token, int length, out int address, out string error, int maxRomLength = 33554432)
	{
		error = null;
		address = model.FindFreeSpace(model.FreeSpaceStart, length);
		if (address >= 0)
		{
			return true;
		}
		int end = (model.Count + 3) / 4 * 4;
		if (end + length > maxRomLength)
		{
			error = $"There is no free space left for {length} bytes, and the ROM can't grow past {((maxRomLength % 1048576 == 0) ? (maxRomLength / 1048576 + "MB") : (maxRomLength + " bytes"))}.";
			return false;
		}
		address = end;
		model.ExpandData(token, end + length);
		return true;
	}

	/// <summary>An anchor name for a song's own voicegroup that isn't taken yet: 'sound.voicegroups.mus_foo', 'sound.voicegroups.mus_foo_2', ...</summary>
	public static string UniqueAnchorName(IDataModel model, string songName)
	{
		StringBuilder sb = new StringBuilder();
		string text = (songName ?? string.Empty).Trim().ToLowerInvariant();
		foreach (char c in text)
		{
			sb.Append(((char.IsLetterOrDigit(c) && c < '\u0080') || c == '_') ? c : '_');
		}
		string cleaned = sb.ToString().Trim('_');
		if (cleaned.Length == 0)
		{
			cleaned = "song";
		}
		if (char.IsDigit(cleaned[0]))
		{
			cleaned = "song_" + cleaned;
		}
		string baseName = "sound.voicegroups." + cleaned;
		string name = baseName;
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
		int i2 = 2;
		while (model.GetAddressFromAnchor(noChange, -1, name) >= 0)
		{
			name = baseName + "_" + i2;
			i2++;
		}
		return name;
	}

	/// <summary>The 128 instruments of a new voicegroup: the first 'copyCount' entries of the source, then the games' unused-instrument filler.</summary>
	public static byte[] BuildCopy(IDataModel model, int sourceAddress, int copyCount)
	{
		byte[] bytes = new byte[1536];
		byte[] filler = VoicegroupCatalog.FillerTone();
		copyCount = Math.Max(0, Math.Min(copyCount, 128));
		for (int slot = 0; slot < 128; slot++)
		{
			int sourceSlot = sourceAddress + slot * 12;
			bool copy = slot < copyCount && sourceAddress >= 0 && sourceSlot + 12 <= model.Count;
			for (int i = 0; i < 12; i++)
			{
				bytes[slot * 12 + i] = (copy ? model[sourceSlot + i] : filler[i]);
			}
		}
		return bytes;
	}

	/// <summary>
	/// Puts a new 128-instrument voicegroup, initialised as a copy of 'source', into free space and gives it a named anchor.
	/// Nothing is changed when this returns false.
	/// </summary>
	public static bool TryCreateCopy(IDataModel model, ModelDelta token, VoicegroupInfo source, string songName, out int address, out string anchorName, out string error)
	{
		anchorName = null;
		if (!TryAllocate(model, token, 1536, out address, out error))
		{
			return false;
		}
		byte[] bytes = BuildCopy(model, source?.Address ?? (-1), source?.CopyCount ?? 0);
		WriteNewVoicegroup(model, token, address, bytes, songName, out anchorName);
		return true;
	}

	/// <summary>
	/// The voicegroup that a song file means by a symbol: the .s files of pokeemerald call it voicegroup_littleroot, and this ROM may name the voicegroup sound.voicegroups.littleroot.
	/// The symbol, or the symbol without its 'voicegroup_' / 'voicegroup' start, is compared with the names of the voicegroups (ignoring case). Null when none has that name.
	/// </summary>
	public static VoicegroupInfo FindByName(IEnumerable<VoicegroupInfo> voicegroups, string symbol)
	{
		if (string.IsNullOrWhiteSpace(symbol))
		{
			return null;
		}
		List<string> candidates = new List<string> { symbol };
		string[] array = new string[2] { "voicegroup_", "voicegroup" };
		foreach (string prefix in array)
		{
			if (symbol.Length > prefix.Length && symbol.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
			{
				candidates.Add(symbol.Substring(prefix.Length));
				break;
			}
		}
		foreach (string candidate in candidates)
		{
			VoicegroupInfo found = voicegroups.FirstOrDefault((VoicegroupInfo group) => !group.IsCustom && group.Name != null && string.Equals(group.Name, candidate, StringComparison.OrdinalIgnoreCase));
			if (found != null)
			{
				return found;
			}
		}
		return null;
	}

	/// <summary>
	/// The 128 instruments of a new voicegroup that holds only the instruments a song uses: slot n is a copy of slot n of the source for every voice n in 'voices',
	/// and every other slot is the games' unused-instrument filler. So the song sounds exactly as it does with the source voicegroup, but it can be changed without touching anything else.
	/// A voice that the source does not have (past its end, or no source) stays filler and is added to 'missing'.
	/// </summary>
	public static byte[] BuildForVoices(IDataModel model, int sourceAddress, int sourceCount, IEnumerable<int> voices, List<int> missing = null)
	{
		byte[] bytes = new byte[1536];
		byte[] filler = VoicegroupCatalog.FillerTone();
		for (int slot = 0; slot < 128; slot++)
		{
			Array.Copy(filler, 0, bytes, slot * 12, filler.Length);
		}
		sourceCount = Math.Max(0, Math.Min(sourceCount, 128));
		foreach (int voice in from result in voices.Distinct()
			orderby result
			select result)
		{
			if (voice < 0 || voice >= 128)
			{
				continue;
			}
			int sourceSlot = sourceAddress + voice * 12;
			if (sourceAddress < 0 || sourceSlot + 12 > model.Count)
			{
				missing?.Add(voice);
				continue;
			}
			if (voice >= sourceCount && !ToneData.TryRead(model, sourceSlot, out ToneData _))
			{
				missing?.Add(voice);
				continue;
			}
			for (int i = 0; i < 12; i++)
			{
				bytes[voice * 12 + i] = model[sourceSlot + i];
			}
		}
		return bytes;
	}

	/// <summary>
	/// Puts a new 128-instrument voicegroup that holds the instruments 'voices' of 'source' (see BuildForVoices) into free space and gives it a named anchor.
	/// Nothing is changed when this returns false.
	/// </summary>
	public static bool TryCreateForVoices(IDataModel model, ModelDelta token, VoicegroupInfo source, IEnumerable<int> voices, string songName, out int address, out string anchorName, out IReadOnlyList<int> missingVoices, out string error)
	{
		anchorName = null;
		address = -1;
		missingVoices = Array.Empty<int>();
		voices = voices.Where((int voice) => voice >= 0 && voice < 128).Distinct().ToList();
		List<int> missing = new List<int>();
		int sourceCount = ((source == null || !source.IsCustom) ? (source?.CopyCount ?? 0) : 0);
		byte[] bytes = BuildForVoices(model, source?.Address ?? (-1), sourceCount, voices, missing);
		if (missing.Count > 0 && missing.Count == voices.Count())
		{
			missingVoices = missing;
			error = "the voicegroup it was written for has none of the instruments it asks for";
			return false;
		}
		if (!TryAllocate(model, token, 1536, out address, out error))
		{
			return false;
		}
		WriteNewVoicegroup(model, token, address, bytes, songName, out anchorName);
		missingVoices = missing;
		return true;
	}

	/// <summary>Puts a ready-made 128-instrument voicegroup into free space and gives it a named anchor. Nothing is changed when this returns false.</summary>
	public static bool TryCreateFromBytes(IDataModel model, ModelDelta token, byte[] bytes, string songName, out int address, out string anchorName, out string error)
	{
		anchorName = null;
		address = -1;
		if (bytes == null || bytes.Length != 1536)
		{
			error = "the voicegroup is not 128 instruments long";
			return false;
		}
		if (!TryAllocate(model, token, 1536, out address, out error))
		{
			return false;
		}
		WriteNewVoicegroup(model, token, address, bytes, songName, out anchorName);
		return true;
	}

	/// <summary>Gives a 128-instrument voicegroup that is already in the ROM at 'address' its table format and a name after a song.</summary>
	public static string NameWrittenVoicegroup(IDataModel model, ModelDelta token, int address, string songName)
	{
		string anchorName = UniqueAnchorName(model, songName);
		if (ArrayRun.TryParse(model, "[type.|h key. length. pan_sweep.|h wave_or_group::|h attack. decay. sustain. release.]128", address, SortedSpan<int>.None, out ITableRun table).HasError)
		{
			return null;
		}
		model.ObserveAnchorWritten(token, anchorName, table);
		return anchorName;
	}

	private static void WriteNewVoicegroup(IDataModel model, ModelDelta token, int address, byte[] bytes, string songName, out string anchorName)
	{
		token.ChangeData(model, address, bytes);
		anchorName = UniqueAnchorName(model, songName);
		if (ArrayRun.TryParse(model, "[type.|h key. length. pan_sweep.|h wave_or_group::|h attack. decay. sustain. release.]128", address, SortedSpan<int>.None, out ITableRun table).HasError)
		{
			anchorName = null;
		}
		else
		{
			model.ObserveAnchorWritten(token, anchorName, table);
		}
	}

	/// <summary>Gives the voicegroup at an address a name in the metadata (without giving it a table format: its length isn't known for sure).</summary>
	public static void NameVoicegroup(IDataModel model, ModelDelta token, int address, string anchorName)
	{
		IFormattedRun existing = model.GetNextRun(address);
		IFormattedRun formattedRun2;
		if (existing.Start != address)
		{
			IFormattedRun formattedRun = new NoInfoRun(address);
			formattedRun2 = formattedRun;
		}
		else
		{
			formattedRun2 = existing;
		}
		IFormattedRun run = formattedRun2;
		model.ObserveAnchorWritten(token, anchorName, run);
	}

	/// <summary>
	/// Makes a song use another voicegroup: rewrites the pointer in its header (bytes 4-7) and keeps the editor's pointer bookkeeping in step.
	/// </summary>
	public static void AssignToSong(IDataModel model, ModelDelta token, int headerAddress, int voicegroupAddress)
	{
		int pointerAddress = headerAddress + 4;
		IFormattedRun existing = model.GetNextRun(pointerAddress);
		bool covered = existing.Start <= pointerAddress && pointerAddress < existing.Start + existing.Length;
		if (covered && existing is PointerRun && existing.Start == pointerAddress)
		{
			model.ClearFormat(token, pointerAddress, 4);
			covered = false;
		}
		model.WritePointer(token, pointerAddress, voicegroupAddress);
		if (!covered)
		{
			model.ObserveRunWritten(token, new PointerRun(pointerAddress));
		}
	}

	/// <summary>Copies one instrument (the 12 bytes, pointers included: samples stay shared) into a slot of a voicegroup.</summary>
	public static bool TryCopyTone(IDataModel model, ModelDelta token, int voicegroupAddress, int slot, int sourceToneAddress, out string error)
	{
		error = null;
		if (slot < 0 || slot >= 128)
		{
			error = $"Slot {slot} is out of range (0-{127}).";
			return false;
		}
		int destination = voicegroupAddress + slot * 12;
		if (voicegroupAddress < 0 || destination + 12 > model.Count)
		{
			error = "The voicegroup is outside the ROM.";
			return false;
		}
		if (sourceToneAddress < 0 || sourceToneAddress + 12 > model.Count)
		{
			error = "The instrument is outside the ROM.";
			return false;
		}
		byte[] bytes = new byte[12];
		for (int i = 0; i < bytes.Length; i++)
		{
			bytes[i] = model[sourceToneAddress + i];
		}
		token.ChangeData(model, destination, bytes);
		return true;
	}
}
