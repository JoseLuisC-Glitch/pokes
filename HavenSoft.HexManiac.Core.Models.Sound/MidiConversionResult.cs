using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>The song text of a conversion, and what was found in the MIDI file.</summary>
public class MidiConversionResult
{
	/// <summary>The song as mid2agb writes it: a .s file for the assembler.</summary>
	public string Text { get; init; }

	/// <summary>How many tracks the song has: one for every MIDI channel that plays a note.</summary>
	public int TrackCount { get; init; }

	/// <summary>The MIDI file's own format (0 or 1) and track count.</summary>
	public int MidiFormat { get; init; }

	public int MidiTrackCount { get; init; }

	/// <summary>The (MIDI track, MIDI channel) that each of the song's tracks was made from; channels are 1-16.</summary>
	public IReadOnlyList<(int midiTrack, int channel)> Channels { get; init; }
}
