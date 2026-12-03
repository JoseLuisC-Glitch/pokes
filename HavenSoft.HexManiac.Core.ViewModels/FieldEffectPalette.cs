using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// A palette of the overworld that a field effect is drawn with, and where to find it in the data.
/// </summary>
public class FieldEffectPalette
{
	/// <summary>The tag the field effect asks for (the palette lists find their palettes by this number).</summary>
	public int Tag { get; init; }

	/// <summary>The table that lists the palette, for example graphics.overworld.palettes2.</summary>
	public string TableName { get; init; }

	/// <summary>The element of that table.</summary>
	public int Index { get; init; }

	/// <summary>Where the sixteen colours are stored.</summary>
	public int Address { get; init; }

	public IReadOnlyList<short> Colors { get; init; }

	/// <summary>True if the effect does not name this palette (tag FFFF): it is only the one the pictures are drawn with here.</summary>
	public bool IsPreviewOnly { get; init; }

	/// <summary>A name for people: "general field effect palette", "cavedust palette", "overworld object palette".</summary>
	public string Title { get; init; }

	/// <summary>What to type in the Goto box to see the palette's entry: <c>graphics.overworld.palettes2/1</c>.</summary>
	public string GotoDestination => $"{TableName}/{Index}";
}
