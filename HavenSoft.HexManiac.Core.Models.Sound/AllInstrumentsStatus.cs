namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>What the Sound tab knows about the All Instruments patch of a ROM, and how it says it.</summary>
public class AllInstrumentsStatus
{
	public AllInstrumentsState State { get; init; }

	public bool IsApplied => State == AllInstrumentsState.Applied;

	/// <summary>Where the All Instruments voicegroup starts, or -1.</summary>
	public int Address { get; init; } = -1;

	/// <summary>The name of the anchor of the voicegroup (sound.voicegroups.all_instruments), or null when the ROM does not name it.</summary>
	public string AnchorName { get; init; }

	/// <summary>How many instruments the voicegroup has, counted from the first (a complete one has 128, one for each General MIDI program).</summary>
	public int InstrumentCount { get; init; }

	/// <summary>How many of those instruments are key splits (a different instrument for each part of the keyboard) and how many are drum kits.</summary>
	public int KeySplitCount { get; init; }

	public int DrumKitCount { get; init; }

	/// <summary>How many voicegroups were looked at, to say what was not found.</summary>
	public int VoicegroupsChecked { get; init; }

	/// <summary>The line the Sound tab shows under its description.</summary>
	public string Summary
	{
		get
		{
			switch (State)
			{
			case AllInstrumentsState.Applied:
			{
				string where = ((AnchorName != null) ? "voicegroup all_instruments" : $"voicegroup at {Address:X6}");
				return $"All Instruments patch: applied ({InstrumentCount} {((InstrumentCount == 1) ? "instrument" : "instruments")} available, {where}) - MIDI and .s songs made for it will sound right.";
			}
			case AllInstrumentsState.Unreadable:
				return $"All Instruments patch: not usable - the voicegroup {"all_instruments"} at {Address:X6} does not look like a list of instruments, so it is not used.";
			default:
				return "All Instruments patch: not applied (standard voicegroups only) - This ROM has no General MIDI instrument bank; pick one of the voicegroups of the game. MIDI songs are made with the voicegroup you choose below and may not sound as intended.";
			}
		}
	}

	/// <summary>The longer explanation, for a tooltip.</summary>
	public string Details => State switch
	{
		AllInstrumentsState.Applied => "The All Instruments patch adds a voicegroup with the 128 General MIDI instruments (most of them key splits that pick a different sample for each part of the keyboard) and two drum kits. " + $"It starts at {Address:X6}{((AnchorName != null) ? (" (" + AnchorName + ")") : ", which this ROM does not give a name")}: {KeySplitCount} of its instruments are key splits and {DrumKitCount} are drum kits.", 
		AllInstrumentsState.Unreadable => "The All Instruments patch adds a voicegroup with the 128 General MIDI instruments (most of them key splits that pick a different sample for each part of the keyboard) and two drum kits. " + $"This ROM has a voicegroup named {AnchorName} at {Address:X6}, but the data there does not start with valid instruments.", 
		_ => "The All Instruments patch adds a voicegroup with the 128 General MIDI instruments (most of them key splits that pick a different sample for each part of the keyboard) and two drum kits. " + $"This ROM has none: no voicegroup is named {"sound.voicegroups.all_instruments"}, and none of the {VoicegroupsChecked} voicegroups that were looked at has that layout.", 
	};
}
