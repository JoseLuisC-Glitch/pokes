namespace HavenSoft.HexManiac.Core.Models;

public enum ReflectionPaletteKind
{
	/// <summary>A palette of the overworld palette table that is used (or kept) as a reflection.</summary>
	Stored,
	/// <summary>Not stored anywhere: the game adds blue to the sprite's colours (water, puddles).</summary>
	Water,
	/// <summary>Not stored anywhere: the game tints the sprite's colours (ice).</summary>
	Ice,
	/// <summary>Not stored anywhere: one flat colour (the reflection under a high bridge).</summary>
	Bridge
}
