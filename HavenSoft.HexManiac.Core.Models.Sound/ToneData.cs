namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// One instrument of a voicegroup: the 12 byte ToneData entry of the m4a engine.
/// { u8 type, u8 key, u8 length, u8 pan/sweep, u32 wave pointer | duty | noise period | voicegroup pointer, u8 attack, u8 decay, u8 sustain, u8 release | u32 key split table }
/// </summary>
public class ToneData
{
	public const int Size = 12;

	public int Address { get; init; }

	public int Type { get; init; }

	public int Key { get; init; }

	public int Length { get; init; }

	public int PanSweep { get; init; }

	/// <summary>Bytes 4-7: the sample (DirectSound, programmable wave), the duty cycle / noise period, or the voicegroup of a key split / drum kit.</summary>
	public int Word1 { get; init; }

	/// <summary>Bytes 8-11: attack, decay, sustain, release - or for a key split the pointer to the key table.</summary>
	public int Word2 { get; init; }

	public ToneKind Kind { get; init; }

	public bool IsValid => Kind != ToneKind.Invalid;

	public int Attack => Word2 & 0xFF;

	public int Decay => (Word2 >> 8) & 0xFF;

	public int Sustain => (Word2 >> 16) & 0xFF;

	public int Release => (Word2 >> 24) & 0xFF;

	/// <summary>Type bit 3: DirectSound samples that play at a fixed rate instead of following the note's pitch.</summary>
	public bool IsFixedFrequency
	{
		get
		{
			if (Kind == ToneKind.DirectSound)
			{
				return (Type & 8) != 0;
			}
			return false;
		}
	}

	/// <summary>The ROM offset the first word points to (meaningful for samples, waves and voicegroups).</summary>
	public int Word1Address => Word1 - 134217728;

	/// <summary>Reads the 12 bytes at an address. Returns null only when they don't fit in the model; check IsValid to see whether they look like an instrument.</summary>
	public static ToneData Read(IDataModel model, int address)
	{
		if (address < 0 || address + 12 > model.Count)
		{
			return null;
		}
		int type = model[address];
		int word1 = model.ReadMultiByteValue(address + 4, 4);
		int word2 = model.ReadMultiByteValue(address + 8, 4);
		return new ToneData
		{
			Address = address,
			Type = type,
			Key = model[address + 1],
			Length = model[address + 2],
			PanSweep = model[address + 3],
			Word1 = word1,
			Word2 = word2,
			Kind = Classify(model, type, word1, word2)
		};
	}

	public static bool TryRead(IDataModel model, int address, out ToneData tone)
	{
		tone = Read(model, address);
		if (tone != null)
		{
			return tone.IsValid;
		}
		return false;
	}

	private static bool IsRomPointer(IDataModel model, int value)
	{
		if (value >= 134217728)
		{
			return value - 134217728 < model.Count;
		}
		return false;
	}

	/// <summary>
	/// Decides whether 12 bytes can be an instrument. The rules follow what the pokeemerald voice_* macros emit
	/// (and what the engine reads), strict enough to tell the end of a voicegroup from the data after it.
	/// </summary>
	public static ToneKind Classify(IDataModel model, int type, int word1, int word2)
	{
		if ((type & 0xC0) == 64)
		{
			if (type != 64 || !IsRomPointer(model, word1) || !IsRomPointer(model, word2))
			{
				return ToneKind.Invalid;
			}
			return ToneKind.Keysplit;
		}
		if ((type & 0xC0) == 128)
		{
			if (type != 128 || !IsRomPointer(model, word1))
			{
				return ToneKind.Invalid;
			}
			return ToneKind.DrumKit;
		}
		if ((type & 0xC0) != 0)
		{
			return ToneKind.Invalid;
		}
		switch (type & 7)
		{
		case 0:
			if (!IsRomPointer(model, word1))
			{
				return ToneKind.Invalid;
			}
			return ToneKind.DirectSound;
		case 1:
			if ((uint)word1 > 255u || type > 15)
			{
				return ToneKind.Invalid;
			}
			return ToneKind.Square1;
		case 2:
			if ((uint)word1 > 255u || type > 15)
			{
				return ToneKind.Invalid;
			}
			return ToneKind.Square2;
		case 3:
			if (!IsRomPointer(model, word1) || type > 15)
			{
				return ToneKind.Invalid;
			}
			return ToneKind.ProgrammableWave;
		case 4:
			if ((uint)word1 > 255u || type > 15)
			{
				return ToneKind.Invalid;
			}
			return ToneKind.Noise;
		default:
			return ToneKind.Invalid;
		}
	}

	public static string KindName(ToneKind kind)
	{
		return kind switch
		{
			ToneKind.DirectSound => "Sample", 
			ToneKind.Square1 => "Square wave 1", 
			ToneKind.Square2 => "Square wave 2", 
			ToneKind.ProgrammableWave => "Programmable wave", 
			ToneKind.Noise => "Noise", 
			ToneKind.Keysplit => "Key split", 
			ToneKind.DrumKit => "Drum kit", 
			_ => "Empty / unknown", 
		};
	}

	public static string FormatSize(int bytes)
	{
		if (bytes < 1024)
		{
			return $"{bytes} B";
		}
		return $"{(double)bytes / 1024.0:0.#} KB";
	}

	/// <summary>A short description for lists: the kind and, for samples, the size and rate.</summary>
	public string Describe(IDataModel model)
	{
		switch (Kind)
		{
		case ToneKind.DirectSound:
		{
			if (!GbaSample.TryRead(model, Word1Address, out GbaSample sample))
			{
				return "Sample (unreadable)";
			}
			return $"Sample {FormatSize(sample.TotalLength)}, {sample.SampleRate:0} Hz, {sample.DurationSeconds:0.##} s{(sample.IsLooped ? ", loops" : "")}{(IsFixedFrequency ? ", fixed pitch" : "")}";
		}
		case ToneKind.Square1:
		case ToneKind.Square2:
		{
			string duty = (new string[4] { "12.5%", "25%", "50%", "75%" })[Word1 & 3];
			return KindName(Kind) + ", " + duty + " duty";
		}
		case ToneKind.Noise:
			if ((Word1 & 1) == 0)
			{
				return "Noise";
			}
			return "Noise (metallic)";
		case ToneKind.Keysplit:
			return "Key split (different instruments across the keyboard)";
		case ToneKind.DrumKit:
			return "Drum kit (a different sound on every key)";
		default:
			return KindName(Kind);
		}
	}
}
