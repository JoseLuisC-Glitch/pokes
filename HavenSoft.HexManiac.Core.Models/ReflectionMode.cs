namespace HavenSoft.HexManiac.Core.Models;

/// <summary>How the game gets the colours of a reflection (the picture of a sprite in water, ice and on a high bridge).</summary>
public enum ReflectionMode
{
	/// <summary>The game loads palettes that are stored in the ROM (the unedited Emerald, FireRed, Ruby... do this).</summary>
	Stored,
	/// <summary>The game works the colours out from the sprite's own palette while it runs (pokeemerald-expansion 1.17 does this): the stored reflection palettes are not read.</summary>
	Computed
}
