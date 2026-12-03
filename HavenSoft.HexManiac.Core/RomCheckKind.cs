namespace HavenSoft.HexManiac.Core;

public enum RomCheckKind
{
	/// <summary>Exactly the expected ROM.</summary>
	Vanilla,
	/// <summary>Not a GBA ROM at all (too small to hold a header).</summary>
	NotARom,
	/// <summary>A different game, or a different language/region of the same game.</summary>
	WrongGame,
	/// <summary>Right game, but the file does not have the length of the original ROM (expanded, trimmed or with a copier header).</summary>
	WrongSize,
	/// <summary>Right game and length, but the content is not the original (hacked, edited, or a different dump).</summary>
	Modified,
	/// <summary>The ROM is exactly the result of the patch: it already is CUBE.</summary>
	AlreadyPatched
}
