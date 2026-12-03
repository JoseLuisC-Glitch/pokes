using System;
using System.Collections.Generic;
using System.Globalization;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// The options of mid2agb (the pokeemerald tool): -L label, -G voicegroup label, -V master volume, -P priority, -R reverb, -E exact gate time, -N no compression, -X 48 clocks/beat.
/// </summary>
public class MidiToAgbOptions
{
	/// <summary>-L: the label of the song. The song header is called this, its tracks are label_1, label_2 and so on.</summary>
	public string Label { get; set; } = "song";

	/// <summary>-G: what follows "voicegroup" in the symbol the song uses for its voicegroup. "_dummy" gives the symbol voicegroup_dummy; "000" gives voicegroup000.</summary>
	public string VoiceGroup { get; set; } = "_dummy";

	/// <summary>-V: the master volume that every volume change of the song is scaled by (0-127).</summary>
	public int MasterVolume { get; set; } = 127;

	/// <summary>-P: the priority of the song.</summary>
	public int Priority { get; set; }

	/// <summary>-R: the reverb amount (0-127), or a negative number to leave reverb off.</summary>
	public int Reverb { get; set; } = -1;

	/// <summary>-X: use 48 clocks per beat instead of 24.</summary>
	public bool DoubleClocks { get; set; }

	/// <summary>-E: keep the exact length of notes (with a gate time parameter) instead of rounding them to the lengths the engine has a command for.</summary>
	public bool ExactGateTime { get; set; }

	/// <summary>Repeated bars become patterns (PATT/PEND). -N turns this off.</summary>
	public bool Compression { get; set; } = true;

	/// <summary>
	/// Not an option of mid2agb. A channel that plays notes without ever choosing a program plays program 0 in MIDI, but in the game a track that has not chosen
	/// an instrument starts on an empty square wave and is silent. When this is on, such a channel gets a "VOICE 0" at its start. Off, the output is mid2agb's.
	/// </summary>
	public bool AddMissingVoice { get; set; }

	/// <summary>
	/// Not options of mid2agb: how the Sound tab shapes a General MIDI file for the game. Channels (0-15) that are left out of the song altogether (their instrument is not in the ROM);
	/// a factor for the volume of each channel (1 = as in the file), applied to every volume change and to the volume a channel starts with;
	/// FoldExpression turns expression (controller 11, which mid2agb ignores) into volume changes, so a part the file plays softly stays soft;
	/// DrumChannelProgram (0-127) makes channel 10 select that slot (the games keep their drum kit in slot 0) whatever drum kit program the file names; -1 leaves the file's programs.
	/// </summary>
	public ISet<int> SkipChannels { get; set; }

	public double[] ChannelVolumeScale { get; set; }

	public bool FoldExpression { get; set; }

	public int DrumChannelProgram { get; set; } = -1;

	public MidiToAgbOptions Clone()
	{
		return (MidiToAgbOptions)MemberwiseClone();
	}

	/// <summary>
	/// Reads options the way the mid2agb command line does: "-E -R50 -G_all_instruments -V080". A value may follow the letter directly or be the next word.
	/// Words that do not start with '-' are not options and are ignored.
	/// </summary>
	public static MidiToAgbOptions Parse(string arguments, MidiToAgbOptions start = null)
	{
		MidiToAgbOptions options = start?.Clone() ?? new MidiToAgbOptions();
		string[] words = (arguments ?? string.Empty).Split(new char[4] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
		int i;
		for (i = 0; i < words.Length; i++)
		{
			string word = words[i];
			if (word.Length != 0 && word[0] == '-' && word.Length >= 2)
			{
				switch (char.ToUpperInvariant(word[1]))
				{
				case 'E':
					options.ExactGateTime = true;
					break;
				case 'G':
					options.VoiceGroup = Argument();
					break;
				case 'L':
					options.Label = Argument();
					break;
				case 'N':
					options.Compression = false;
					break;
				case 'P':
					options.Priority = Number();
					break;
				case 'R':
					options.Reverb = Number();
					break;
				case 'V':
					options.MasterVolume = Number();
					break;
				case 'X':
					options.DoubleClocks = true;
					break;
				default:
					throw new ArgumentException("Unknown option " + word + ".");
				}
			}
			string Argument()
			{
				if (word.Length >= 3)
				{
					return word.Substring(2);
				}
				if (i + 1 < words.Length)
				{
					return words[++i];
				}
				throw new ArgumentException("The option " + word + " needs a value.");
			}
			int Number()
			{
				string text = Argument();
				int end = 0;
				if (end < text.Length && (text[end] == '-' || text[end] == '+'))
				{
					end++;
				}
				for (; end < text.Length && char.IsDigit(text[end]); end++)
				{
				}
				if (end == 0 || !int.TryParse(text.Substring(0, end), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
				{
					throw new ArgumentException($"The option {word} needs a number, not '{text}'.");
				}
				return value;
			}
		}
		return options;
	}
}
