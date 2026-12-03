using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// The instruments a ROM can play a General MIDI file with, one for each of the 128 programs, gathered from every voicegroup of the ROM.
///
/// The voicegroups of the GBA Pokémon games are laid out like General MIDI: slot 0 is the drum kit, slot 1 the piano, 56 the trumpet, 73 the flute...
/// (the songs were written as MIDI files with those programs). Each voicegroup only fills the slots its song uses, and leaves the games' blank instrument
/// in the others; the "All Instruments" patch is a voicegroup that fills every slot. So, with or without that patch, the instrument for a program is found
/// by looking at that slot of every voicegroup: when the ROM has the patch its voicegroup wins, otherwise the definition that most voicegroups agree on
/// (the same sample with the same envelope, which is how a sample is reused from song to song). A program no voicegroup fills is not in the ROM at all.
///
/// The numbers are the ones in the file: a MIDI file stores programs 0-127 while sequencers show them as 1-128 ("1 Acoustic Grand Piano" is program 0),
/// and mid2agb selects slot 0 for program 0. Channel 10 is drums: its program means a drum kit, which is slot 0 in the games.
/// </summary>
public class GeneralMidiBank
{
	public const int Programs = 128;

	public const int DrumSlot = 0;

	private readonly byte[][] tones = new byte[128][];

	private readonly string[] sources = new string[128];

	private readonly int[] votes = new int[128];

	private byte[] drumKit;

	private string drumSource;

	private static readonly string[] programNames = "Acoustic Grand Piano|Bright Acoustic Piano|Electric Grand Piano|Honky-tonk Piano|Electric Piano 1|Electric Piano 2|Harpsichord|Clavinet|Celesta|Glockenspiel|Music Box|Vibraphone|Marimba|Xylophone|Tubular Bells|Dulcimer|Drawbar Organ|Percussive Organ|Rock Organ|Church Organ|Reed Organ|Accordion|Harmonica|Tango Accordion|Acoustic Guitar (nylon)|Acoustic Guitar (steel)|Electric Guitar (jazz)|Electric Guitar (clean)|Electric Guitar (muted)|Overdriven Guitar|Distortion Guitar|Guitar Harmonics|Acoustic Bass|Electric Bass (finger)|Electric Bass (pick)|Fretless Bass|Slap Bass 1|Slap Bass 2|Synth Bass 1|Synth Bass 2|Violin|Viola|Cello|Contrabass|Tremolo Strings|Pizzicato Strings|Orchestral Harp|Timpani|String Ensemble 1|String Ensemble 2|Synth Strings 1|Synth Strings 2|Choir Aahs|Voice Oohs|Synth Voice|Orchestra Hit|Trumpet|Trombone|Tuba|Muted Trumpet|French Horn|Brass Section|Synth Brass 1|Synth Brass 2|Soprano Sax|Alto Sax|Tenor Sax|Baritone Sax|Oboe|English Horn|Bassoon|Clarinet|Piccolo|Flute|Recorder|Pan Flute|Blown Bottle|Shakuhachi|Whistle|Ocarina|Lead 1 (square)|Lead 2 (sawtooth)|Lead 3 (calliope)|Lead 4 (chiff)|Lead 5 (charang)|Lead 6 (voice)|Lead 7 (fifths)|Lead 8 (bass + lead)|Pad 1 (new age)|Pad 2 (warm)|Pad 3 (polysynth)|Pad 4 (choir)|Pad 5 (bowed)|Pad 6 (metallic)|Pad 7 (halo)|Pad 8 (sweep)|FX 1 (rain)|FX 2 (soundtrack)|FX 3 (crystal)|FX 4 (atmosphere)|FX 5 (brightness)|FX 6 (goblins)|FX 7 (echoes)|FX 8 (sci-fi)|Sitar|Banjo|Shamisen|Koto|Kalimba|Bag pipe|Fiddle|Shanai|Tinkle Bell|Agogo|Steel Drums|Woodblock|Taiko Drum|Melodic Tom|Synth Drum|Reverse Cymbal|Guitar Fret Noise|Breath Noise|Seashore|Bird Tweet|Telephone Ring|Helicopter|Applause|Gunshot".Split('|');

	/// <summary>Where the instruments came from: the All Instruments voicegroup, or the voicegroups of the ROM.</summary>
	public bool FromAllInstruments { get; private set; }

	/// <summary>How many voicegroups were looked at.</summary>
	public int VoicegroupsScanned { get; private set; }

	/// <summary>The drum kit for channel 10 (the games keep it in slot 0 of their voicegroups), or null.</summary>
	public byte[] DrumKit => drumKit;

	public bool HasDrumKit => drumKit != null;

	/// <summary>The name of the voicegroup the drum kit was taken from, or null.</summary>
	public string DrumSource => drumSource;

	public int Count => tones.Count((byte[] tone) => tone != null);

	public IEnumerable<int> MissingPrograms => from program in Enumerable.Range(0, 128)
		where tones[program] == null
		select program;

	/// <summary>The 12 bytes of the instrument for a program, or null when no voicegroup of the ROM has one.</summary>
	public byte[] Tone(int program)
	{
		if (program < 0 || program >= 128)
		{
			return null;
		}
		return tones[program];
	}

	public bool Has(int program)
	{
		return Tone(program) != null;
	}

	/// <summary>The name of the voicegroup the instrument of a program was taken from, or null.</summary>
	public string Source(int program)
	{
		if (program < 0 || program >= 128)
		{
			return null;
		}
		return sources[program];
	}

	/// <summary>How many voicegroups define the chosen instrument of a program.</summary>
	public int Votes(int program)
	{
		if (program < 0 || program >= 128)
		{
			return 0;
		}
		return votes[program];
	}

	/// <summary>"1 Acoustic Grand Piano" for program 0: the number sequencers show (1-128) and the General MIDI name.</summary>
	public static string ProgramName(int program)
	{
		if (program < 0 || program >= 128)
		{
			return program.ToString();
		}
		return $"{program + 1} {programNames[program]}";
	}

	/// <summary>Looks at every voicegroup and keeps the best instrument of each slot.</summary>
	public static GeneralMidiBank Build(IDataModel model, IEnumerable<VoicegroupInfo> voicegroups, AllInstrumentsStatus allInstruments = null)
	{
		GeneralMidiBank bank = new GeneralMidiBank();
		byte[] filler = VoicegroupCatalog.FillerTone();
		Dictionary<int, Dictionary<string, (byte[], int, string, ToneKind)>> candidates = new Dictionary<int, Dictionary<string, (byte[], int, string, ToneKind)>>();
		Dictionary<string, (byte[], int, string, ToneKind)> drumCandidates = new Dictionary<string, (byte[], int, string, ToneKind)>();
		List<VoicegroupInfo> list = (voicegroups ?? Enumerable.Empty<VoicegroupInfo>()).Where((VoicegroupInfo voicegroupInfo) => voicegroupInfo != null && !voicegroupInfo.IsCustom && voicegroupInfo.Address >= 0).ToList();
		bank.VoicegroupsScanned = list.Count;
		if (allInstruments != null && allInstruments.IsApplied && allInstruments.Address >= 0)
		{
			bank.FromAllInstruments = true;
			string source = ((allInstruments.AnchorName != null) ? "all_instruments" : $"the voicegroup at {allInstruments.Address:X6}");
			int count = Math.Min(128, allInstruments.InstrumentCount);
			for (int slot = 0; slot < count; slot++)
			{
				int address = allInstruments.Address + slot * 12;
				byte[] bytes = Read(model, address);
				if (bytes == null || IsFiller(bytes, filler) || !ToneData.TryRead(model, address, out ToneData tone))
				{
					continue;
				}
				if (tone.Kind == ToneKind.DrumKit)
				{
					if (bank.drumKit == null)
					{
						bank.drumKit = bytes;
						bank.drumSource = source;
					}
				}
				else
				{
					bank.tones[slot] = bytes;
					bank.sources[slot] = source;
					bank.votes[slot] = 1;
				}
			}
		}
		foreach (VoicegroupInfo info in list)
		{
			int entries = Math.Min(128, Math.Max(info.EntryCount, info.CopyCount));
			for (int slot2 = 0; slot2 < entries; slot2++)
			{
				int address2 = info.Address + slot2 * 12;
				byte[] bytes2 = Read(model, address2);
				if (bytes2 == null || IsFiller(bytes2, filler) || !ToneData.TryRead(model, address2, out ToneData tone2))
				{
					continue;
				}
				string key = BitConverter.ToString(bytes2);
				if (tone2.Kind == ToneKind.DrumKit)
				{
					if (!bank.FromAllInstruments || bank.drumKit == null)
					{
						if (drumCandidates.TryGetValue(key, out var known))
						{
							drumCandidates[key] = (known.Item1, known.Item2 + ((slot2 == 0) ? 1 : 0), known.Item3 ?? info.Name, known.Item4);
						}
						else
						{
							drumCandidates[key] = (bytes2, (slot2 == 0) ? 1 : 0, info.Name, tone2.Kind);
						}
					}
				}
				else if (bank.tones[slot2] == null || !bank.FromAllInstruments)
				{
					if (!candidates.TryGetValue(slot2, out var bySlot))
					{
						bySlot = (candidates[slot2] = new Dictionary<string, (byte[], int, string, ToneKind)>());
					}
					if (bySlot.TryGetValue(key, out var existing))
					{
						bySlot[key] = (existing.Item1, existing.Item2 + 1, existing.Item3 ?? info.Name, existing.Item4);
					}
					else
					{
						bySlot[key] = (bytes2, 1, info.Name, tone2.Kind);
					}
				}
			}
		}
		foreach (var (slot3, bySlot2) in candidates)
		{
			if (bank.tones[slot3] == null)
			{
				(byte[], int, string, ToneKind) best = Best(bySlot2.Values);
				bank.tones[slot3] = best.Item1;
				bank.sources[slot3] = best.Item3;
				bank.votes[slot3] = best.Item2;
			}
		}
		if (bank.drumKit == null && drumCandidates.Count > 0)
		{
			(bank.drumKit, _, bank.drumSource, _) = Best(drumCandidates.Values);
		}
		if (bank.tones[0] == null && bank.tones[1] != null)
		{
			bank.tones[0] = bank.tones[1];
			bank.sources[0] = bank.sources[1];
			bank.votes[0] = bank.votes[1];
		}
		return bank;
	}

	/// <summary>The definition most voicegroups share; among equals a key split (an instrument sampled at several pitches) over a single sample, then the first by name (the game's own, before anything added later).</summary>
	private static (byte[] bytes, int count, string source, ToneKind kind) Best(IEnumerable<(byte[] bytes, int count, string source, ToneKind kind)> candidates)
	{
		return (from candidate in candidates
			orderby candidate.count descending, (candidate.kind != ToneKind.Keysplit && candidate.kind != ToneKind.DrumKit) ? ((candidate.kind == ToneKind.DirectSound) ? 1 : 0) : 2 descending, candidate.source ?? "~"
			select candidate).First();
	}

	private static byte[] Read(IDataModel model, int address)
	{
		if (address < 0 || address + 12 > model.Count)
		{
			return null;
		}
		byte[] bytes = new byte[12];
		for (int i = 0; i < bytes.Length; i++)
		{
			bytes[i] = model[address + i];
		}
		return bytes;
	}

	private static bool IsFiller(byte[] bytes, byte[] filler)
	{
		for (int i = 0; i < filler.Length; i++)
		{
			if (bytes[i] != filler[i])
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// The slot the drum kit takes in a voicegroup made for these programs: slot 0, as in the games, unless a melodic channel plays program 0 (a piano in General MIDI), then the last slot.
	/// </summary>
	public static int DrumSlotFor(IEnumerable<int> programs)
	{
		if (!programs.Contains(0))
		{
			return 0;
		}
		return 127;
	}

	/// <summary>
	/// The 128 instruments of a new voicegroup for a song that plays these programs (and the drum kit in 'drumSlot' when it has drums; -1 for none): every other slot is the blank instrument.
	/// 'missing' gets the programs the ROM has no instrument for.
	/// </summary>
	public byte[] BuildVoicegroup(IEnumerable<int> programs, int drumSlot, List<int> missing = null)
	{
		byte[] bytes = new byte[1536];
		byte[] filler = VoicegroupCatalog.FillerTone();
		for (int slot = 0; slot < 128; slot++)
		{
			Array.Copy(filler, 0, bytes, slot * 12, filler.Length);
		}
		foreach (int program in from result in programs.Distinct()
			orderby result
			select result)
		{
			if (program >= 0 && program < 128 && program != drumSlot)
			{
				byte[] tone = tones[program];
				if (tone == null)
				{
					missing?.Add(program);
				}
				else
				{
					Array.Copy(tone, 0, bytes, program * 12, tone.Length);
				}
			}
		}
		if (drumSlot >= 0 && drumSlot < 128)
		{
			if (drumKit != null)
			{
				Array.Copy(drumKit, 0, bytes, drumSlot * 12, drumKit.Length);
			}
			else
			{
				missing?.Add(drumSlot);
			}
		}
		return bytes;
	}
}
