using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// Brings the volumes of a MIDI file to the levels of the games' own music.
///
/// MIDI files from the internet are mixed for a soundcard: every channel near 127, which the GBA's 8-bit mixer cannot add up without clipping, and the result is torn and glitchy.
/// The games' songs sit much lower (they were converted with master volumes of 80 to 110, and their channels at 40 to 80). The numbers here come from the 209 songs of
/// Pokémon Emerald: for each General MIDI program, the volume its channels typically play at (controller 7 times the song's master volume), and the loudest moment of a song.
/// </summary>
public static class MidiVolumeBalance
{
	/// <summary>The typical channel volume (0-127, master volume included) of a program in the games' songs. Programs that no song plays enough to tell use the overall value.</summary>
	private static readonly Dictionary<int, int> typicalVolume = new Dictionary<int, int>
	{
		[0] = 75,
		[1] = 60,
		[2] = 63,
		[3] = 45,
		[4] = 36,
		[5] = 51,
		[7] = 80,
		[8] = 80,
		[10] = 65,
		[13] = 80,
		[14] = 45,
		[17] = 56,
		[19] = 43,
		[21] = 31,
		[24] = 56,
		[29] = 47,
		[33] = 80,
		[35] = 80,
		[36] = 80,
		[38] = 79,
		[45] = 61,
		[46] = 65,
		[47] = 80,
		[48] = 51,
		[53] = 49,
		[56] = 65,
		[58] = 67,
		[60] = 59,
		[73] = 54,
		[74] = 60,
		[75] = 46,
		[80] = 39,
		[81] = 45,
		[82] = 58,
		[83] = 45,
		[84] = 63,
		[85] = 68,
		[86] = 42,
		[87] = 57,
		[88] = 90,
		[90] = 85,
		[92] = 34,
		[126] = 43,
		[127] = 42
	};

	public const int TypicalVolume = 57;

	public const int TypicalDrumVolume = 45;

	/// <summary>The loudest moment of a typical song of the games (see MidiSummary.PeakLoudness), after its master volume.</summary>
	public const double TypicalPeak = 3.0;

	/// <summary>How far a channel is moved toward the games' level: 1 would set every channel to the games' volume whatever the file says, 0 would keep the file's mix. The file's own balance is kept in part.</summary>
	public const double Pull = 0.75;

	public const double MinScale = 0.3;

	public const double MaxScale = 1.6;

	public const int MinMasterVolume = 40;

	public const int MaxMasterVolume = 127;

	public static int VolumeFor(int program, bool drums)
	{
		if (!drums)
		{
			if (!typicalVolume.TryGetValue(program, out var volume))
			{
				return 57;
			}
			return volume;
		}
		return 45;
	}

	/// <summary>The factor for each channel (index 0-15) that brings its volume toward the games' level for its program. Channels without notes get 1.</summary>
	public static double[] ChannelScales(MidiSummary summary)
	{
		double[] scales = Enumerable.Repeat(1.0, 16).ToArray();
		foreach (MidiChannelInfo channel in summary.PlayingChannels)
		{
			double current = Math.Max(1.0, channel.EffectiveVolume);
			double scale = Math.Pow((double)VolumeFor(Math.Max(0, channel.Program), channel.IsDrums) / current, 0.75);
			scales[channel.Channel] = Math.Max(0.3, Math.Min(1.6, scale));
		}
		return scales;
	}

	/// <summary>
	/// The master volume (mid2agb's -V, 0-127) that brings the loudest moment of the shaped file to the games' level, so nothing clips.
	/// 'peak' is the loudness after the channel scales (MidiSummary.Read with the scales).
	/// </summary>
	public static int MasterVolume(double peak)
	{
		if (peak <= 0.0)
		{
			return 90;
		}
		int volume = (int)Math.Round(3.0 / peak * 127.0);
		return Math.Max(40, Math.Min(127, volume));
	}
}
