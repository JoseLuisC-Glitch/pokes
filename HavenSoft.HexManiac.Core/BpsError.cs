namespace HavenSoft.HexManiac.Core;

public enum BpsError
{
	None,
	/// <summary>The data does not start with the "BPS1" header, or is far too short to be a patch.</summary>
	NotBps,
	/// <summary>The patch file itself is damaged (its own CRC32 does not match, or an action is cut off / out of range).</summary>
	CorruptPatch,
	/// <summary>The input is not the file the patch was made for (different length).</summary>
	WrongSourceSize,
	/// <summary>The input is not the file the patch was made for (same length, different content).</summary>
	WrongSourceCrc,
	/// <summary>The patch ran, but the result is not what the patch author produced (should never happen with an intact patch).</summary>
	WrongTargetCrc
}
