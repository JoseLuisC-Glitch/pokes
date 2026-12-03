namespace HavenSoft.HexManiac.Core;

/// <summary>Describes the one ROM image a patch was made for: how long it is, what its game code is, and its SHA-1.</summary>
public class VanillaRomSpec
{
	public string Name { get; init; }

	public int Length { get; init; }

	public string GameCode { get; init; }

	/// <summary>Lowercase hex, 40 characters.</summary>
	public string Sha1 { get; init; }

	/// <summary>
	/// CRC32 of the whole file, or 0 if it is not known. Together with the length and the game code this recognises the ROM in a few
	/// milliseconds (the SHA-1 takes a tenth of a second), which matters for a menu item that is asked about every tab each time the tab changes.
	/// </summary>
	public uint Crc32 { get; init; }

	/// <summary>Pokemon Emerald, USA/Europe, v1.0. The only English Emerald release that exists.</summary>
	public static VanillaRomSpec EmeraldUsV10 { get; } = new VanillaRomSpec
	{
		Name = "Pokemon Emerald (USA, Europe)",
		Length = 16777216,
		GameCode = "BPEE",
		Sha1 = "f3ae088181bf583e55daf962a92bb46f4f1d07b7",
		Crc32 = 521931003u
	};
}
