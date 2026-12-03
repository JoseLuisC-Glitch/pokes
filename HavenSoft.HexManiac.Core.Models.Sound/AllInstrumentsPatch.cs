using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// Finds out whether a ROM has the All Instruments patch: the voicegroup that holds the 128 General MIDI instruments (anchored as sound.voicegroups.all_instruments, the way the CUBE metadata names it),
/// which songs made with mid2agb -G_all_instruments and MIDI files are meant for.
/// </summary>
public static class AllInstrumentsPatch
{
	public const string NoBankNote = "This ROM has no General MIDI instrument bank; pick one of the voicegroups of the game";

	public const string VoicegroupName = "all_instruments";

	/// <summary>The anchor the CUBE metadata gives the voicegroup.</summary>
	public const string AnchorName = "sound.voicegroups.all_instruments";

	/// <summary>
	/// A ROM that has the patch without names for it is still recognized: its main voicegroup has the 128 General MIDI instruments of which most are key splits, and a drum kit.
	/// An ordinary game has a handful of key splits in a voicegroup.
	/// </summary>
	public const int MinimumKeySplits = 64;

	/// <summary>
	/// Looks for the All Instruments voicegroup: by its name first, then (for ROMs that do not name their voicegroups) by what it looks like among the voicegroups that are known.
	/// </summary>
	/// <param name="model">The ROM.</param>
	/// <param name="knownVoicegroups">The voicegroups the Sound tab found (the ones songs use and the named ones). Optional: without them only the name is looked for.</param>
	public static AllInstrumentsStatus Inspect(IDataModel model, IEnumerable<VoicegroupInfo> knownVoicegroups = null)
	{
		List<VoicegroupInfo> known = knownVoicegroups?.ToList() ?? new List<VoicegroupInfo>();
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
		string unreadableName = null;
		int unreadableAddress = -1;
		foreach (string anchor in model.Anchors)
		{
			if (!VoicegroupCatalog.IsVoicegroupAnchor(anchor, out string shortName) || !string.Equals(shortName, "all_instruments", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			int address = model.GetAddressFromAnchor(noChange, -1, anchor);
			if (address >= 0 && address < model.Count)
			{
				AllInstrumentsStatus status = Read(model, address, anchor, known.Count);
				if (status.IsApplied)
				{
					return status;
				}
				int num = address;
				unreadableName = anchor;
				unreadableAddress = num;
			}
		}
		foreach (VoicegroupInfo group in known)
		{
			if (!group.IsCustom && group.EntryCount >= 128)
			{
				AllInstrumentsStatus status2 = Read(model, group.Address, null, known.Count);
				if (status2.KeySplitCount >= 64 && status2.DrumKitCount >= 1)
				{
					return status2;
				}
			}
		}
		if (unreadableName != null)
		{
			return new AllInstrumentsStatus
			{
				State = AllInstrumentsState.Unreadable,
				Address = unreadableAddress,
				AnchorName = unreadableName,
				VoicegroupsChecked = known.Count
			};
		}
		return new AllInstrumentsStatus
		{
			State = AllInstrumentsState.NotApplied,
			VoicegroupsChecked = known.Count
		};
	}

	private static AllInstrumentsStatus Read(IDataModel model, int address, string anchorName, int voicegroupsChecked)
	{
		int count = VoicegroupCatalog.CountEntries(model, address);
		int keySplits = 0;
		int drums = 0;
		for (int i = 0; i < count; i++)
		{
			ToneKind kind = ToneData.Read(model, address + i * 12).Kind;
			if (kind == ToneKind.Keysplit)
			{
				keySplits++;
			}
			if (kind == ToneKind.DrumKit)
			{
				drums++;
			}
		}
		return new AllInstrumentsStatus
		{
			State = ((count > 0) ? AllInstrumentsState.Applied : AllInstrumentsState.Unreadable),
			Address = address,
			AnchorName = anchorName,
			InstrumentCount = count,
			KeySplitCount = keySplits,
			DrumKitCount = drums,
			VoicegroupsChecked = voicegroupsChecked
		};
	}
}
