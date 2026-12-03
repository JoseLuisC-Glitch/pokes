using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>A voicegroup found in the ROM: where it is, how many instruments it holds and what it is called.</summary>
public class VoicegroupInfo
{
	public int Address { get; init; }

	/// <summary>How many instruments from the start look valid (0: this address isn't recognizable as a voicegroup).</summary>
	public int EntryCount { get; init; }

	/// <summary>How many entries a copy of this voicegroup carries over (at least EntryCount, so odd instruments in the middle aren't lost).</summary>
	public int CopyCount { get; init; }

	/// <summary>The name of the anchor (from the metadata) that starts here, or null.</summary>
	public string AnchorName { get; init; }

	/// <summary>The anchor's name without the 'sound.voicegroups.' style prefix, or null when it has no name.</summary>
	public string Name { get; init; }

	public IReadOnlyList<string> UsedBy { get; init; } = Array.Empty<string>();

	public bool IsCustom => EntryCount == 0;
}
