using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>What one MIDI channel plays: its program, how loud the file sets it, and how many notes it has.</summary>
public class MidiChannelInfo
{
	public int Channel { get; init; }

	public bool IsDrums => Channel == 9;

	public int Program { get; init; } = -1;

	public IReadOnlyList<int> Programs { get; init; } = Array.Empty<int>();

	public int Notes { get; init; }

	public int Volume { get; init; } = 127;

	public int Expression { get; init; } = 127;

	public double AverageVelocity { get; init; }

	public int LowestNote { get; init; }

	public int HighestNote { get; init; }

	/// <summary>What the game would hear from this channel: volume x expression, on the 0-127 scale, before any master volume.</summary>
	public double EffectiveVolume => (double)(Volume * Expression) / 127.0;
}
