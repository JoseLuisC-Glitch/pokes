using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace HavenSoft.HexManiac.Core;

public static class EmeraldRomCheck
{
	private const int GameCodeStart = 172;

	private const int MinimumLength = 192;

	private const int CopierHeaderLength = 512;

	public static string ComputeSha1(byte[] data)
	{
		using SHA1 sha = SHA1.Create();
		byte[] array = sha.ComputeHash(data);
		StringBuilder text = new StringBuilder(array.Length * 2);
		byte[] array2 = array;
		foreach (byte b in array2)
		{
			text.Append(b.ToString("x2"));
		}
		return text.ToString();
	}

	public static string ReadGameCode(byte[] rom)
	{
		if (rom == null || rom.Length < 192)
		{
			return string.Empty;
		}
		char[] code = new char[4];
		for (int i = 0; i < 4; i++)
		{
			byte b = rom[172 + i];
			code[i] = (char)((b >= 32 && b < 127) ? b : 63);
		}
		return new string(code);
	}

	/// <param name="rom">The file contents to inspect.</param>
	/// <param name="spec">The ROM that is acceptable as input.</param>
	/// <param name="patched">If known (from the patch footer), the length and CRC32 of the ROM the patch produces. Used to say "this already is CUBE".</param>
	public static RomCheckResult Check(byte[] rom, VanillaRomSpec spec, BpsInfo patched = null)
	{
		if (rom == null || rom.Length < 192)
		{
			return new RomCheckResult(RomCheckKind.NotARom, "This file is too small to be a GBA ROM.");
		}
		string code = ReadGameCode(rom);
		if (code != spec.GameCode)
		{
			return new RomCheckResult(RomCheckKind.WrongGame, DescribeWrongGame(code, spec));
		}
		if (patched != null && rom.Length == patched.TargetSize && Patcher.CalcCRC32(rom) == (int)patched.TargetCrc32)
		{
			return new RomCheckResult(RomCheckKind.AlreadyPatched, "This ROM already is CUBE (it is identical to the ROM this patch builds), so there is nothing to apply.");
		}
		if (rom.Length != spec.Length)
		{
			string why;
			if (patched != null && rom.Length == patched.TargetSize)
			{
				why = "It is " + Megabytes(rom.Length) + " like CUBE, so it is probably already CUBE, or a ROM built on top of it.";
			}
			else if (rom.Length > spec.Length && rom.Length != spec.Length + 512)
			{
				why = "It is bigger than the original (" + Megabytes(spec.Length) + "), so it has been expanded - maybe it already is CUBE or another hack.";
			}
			else
			{
				why = ((rom.Length != spec.Length + 512) ? $"It is {rom.Length:N0} bytes long, the original is {spec.Length:N0} bytes." : "It is 512 bytes longer than the original ROM, which looks like a copier header. Remove the header first.");
			}
			return new RomCheckResult(RomCheckKind.WrongSize, $"This is a {code} ROM, but not an unmodified {spec.Name}." + Environment.NewLine + why + Environment.NewLine + "CUBE can only be applied to an original, unmodified ROM.");
		}
		string sha1 = ComputeSha1(rom);
		if (!string.Equals(sha1, spec.Sha1, StringComparison.OrdinalIgnoreCase))
		{
			return new RomCheckResult(RomCheckKind.Modified, "This ROM has the right game code and length, but it is not the original " + spec.Name + ": it has been modified, or it is a different dump." + Environment.NewLine + $"Its SHA-1 is {sha1}, the original's is {spec.Sha1}." + Environment.NewLine + "If you edited it in HexManiac, use a fresh copy of the original ROM.");
		}
		return new RomCheckResult(RomCheckKind.Vanilla, null);
	}

	private static string DescribeWrongGame(string code, VanillaRomSpec spec)
	{
		string what = code switch
		{
			"BPRE" => "Pokemon FireRed (USA)", 
			"BPGE" => "Pokemon LeafGreen (USA)", 
			"AXVE" => "Pokemon Ruby (USA)", 
			"AXPE" => "Pokemon Sapphire (USA)", 
			_ => null, 
		};
		if (what == null)
		{
			if (code.Length == 4 && code.StartsWith(spec.GameCode.Substring(0, 3), StringComparison.Ordinal))
			{
				return $"This looks like a different language or region of Pokemon Emerald (game code {code}). CUBE needs {spec.Name} (game code {spec.GameCode}).";
			}
			if (!string.IsNullOrEmpty(code))
			{
				return $"This is not {spec.Name}: its game code is {code}, not {spec.GameCode}.";
			}
			return $"This is not a GBA ROM. CUBE needs {spec.Name} (game code {spec.GameCode}).";
		}
		return $"This is {what} (game code {code}), not {spec.Name} (game code {spec.GameCode}).";
	}

	private static string Megabytes(long length)
	{
		if (length < 1048576)
		{
			return $"{length:N0} bytes";
		}
		return ((double)length / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture) + " MB";
	}
}
