using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// Constants from MPlayDef.s (the m4a/"Sappy" sequence command names used by mid2agb .s files).
/// </summary>
public static class MPlayDef
{
	public static readonly int[] ClockTable = new int[49]
	{
		0, 1, 2, 3, 4, 5, 6, 7, 8, 9,
		10, 11, 12, 13, 14, 15, 16, 17, 18, 19,
		20, 21, 22, 23, 24, 28, 30, 32, 36, 40,
		42, 44, 48, 52, 54, 56, 60, 64, 66, 68,
		72, 76, 78, 80, 84, 88, 90, 92, 96
	};

	private static readonly string[] noteNames = new string[12]
	{
		"Cn", "Cs", "Dn", "Ds", "En", "Fn", "Fs", "Gn", "Gs", "An",
		"As", "Bn"
	};

	private static readonly string[] octaveNames = new string[11]
	{
		"M2", "M1", "0", "1", "2", "3", "4", "5", "6", "7",
		"8"
	};

	public static readonly IReadOnlyDictionary<string, int> Symbols = Build();

	public static string NoteName(int note)
	{
		if (note < 0 || note > 127)
		{
			return note.ToString();
		}
		int octave = note / 12;
		if (octave >= octaveNames.Length)
		{
			return note.ToString();
		}
		return noteNames[note % 12] + octaveNames[octave];
	}

	public static string WaitName(int clockIndex)
	{
		if (clockIndex < 0 || clockIndex >= ClockTable.Length)
		{
			return null;
		}
		return $"W{ClockTable[clockIndex]:D2}";
	}

	public static string NoteLengthName(int clockIndex)
	{
		if (clockIndex != 0)
		{
			if (clockIndex <= 0 || clockIndex >= ClockTable.Length)
			{
				return null;
			}
			return $"N{ClockTable[clockIndex]:D2}";
		}
		return "TIE";
	}

	private static Dictionary<string, int> Build()
	{
		Dictionary<string, int> d = new Dictionary<string, int>();
		for (int i = 0; i < ClockTable.Length; i++)
		{
			d[$"W{ClockTable[i]:D2}"] = 128 + i;
		}
		d["FINE"] = 177;
		d["GOTO"] = 178;
		d["PATT"] = 179;
		d["PEND"] = 180;
		d["REPT"] = 181;
		d["MEMACC"] = 185;
		d["PRIO"] = 186;
		d["TEMPO"] = 187;
		d["KEYSH"] = 188;
		d["VOICE"] = 189;
		d["VOL"] = 190;
		d["PAN"] = 191;
		d["BEND"] = 192;
		d["BENDR"] = 193;
		d["LFOS"] = 194;
		d["LFODL"] = 195;
		d["MOD"] = 196;
		d["MODT"] = 197;
		d["TUNE"] = 200;
		d["XCMD"] = 205;
		d["xIECV"] = 8;
		d["xIECL"] = 9;
		d["EOT"] = 206;
		d["TIE"] = 207;
		for (int j = 1; j < ClockTable.Length; j++)
		{
			d[$"N{ClockTable[j]:D2}"] = 207 + j;
		}
		d["mxv"] = 127;
		d["c_v"] = 64;
		for (int note = 0; note < 128; note++)
		{
			string name = NoteName(note);
			if (!d.ContainsKey(name))
			{
				d[name] = note;
			}
		}
		for (int v = 0; v < 128; v++)
		{
			d[$"v{v:D3}"] = v;
		}
		d["gtp1"] = 1;
		d["gtp2"] = 2;
		d["gtp3"] = 3;
		d["mod_vib"] = 0;
		d["mod_tre"] = 1;
		d["mod_pan"] = 2;
		string[] mem = new string[18]
		{
			"mem_set", "mem_add", "mem_sub", "mem_mem_set", "mem_mem_add", "mem_mem_sub", "mem_beq", "mem_bne", "mem_bhi", "mem_bhs",
			"mem_bls", "mem_blo", "mem_mem_beq", "mem_mem_bne", "mem_mem_bhi", "mem_mem_bhs", "mem_mem_bls", "mem_mem_blo"
		};
		for (int k = 0; k < mem.Length; k++)
		{
			d[mem[k]] = k;
		}
		d["reverb_set"] = 128;
		d["PAM"] = 191;
		return d;
	}
}
