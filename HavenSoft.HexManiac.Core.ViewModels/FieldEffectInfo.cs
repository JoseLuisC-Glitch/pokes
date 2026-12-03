using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>What the game's data says about one field effect (grass rustle, shadows, ripples, dust, sparkles, ...): a sprite template.</summary>
public class FieldEffectInfo
{
	public int Index { get; init; }

	/// <summary>Its name from the list of field effect names, or empty if the ROM has none.</summary>
	public string Name { get; init; } = string.Empty;

	/// <summary>Where the sprite template is stored (null pointer: -1).</summary>
	public int Template { get; init; } = -1;

	public int TileTag { get; init; } = -1;

	public int PaletteTag { get; init; } = -1;

	/// <summary>The size of one frame in pixels, from the template's OAM data (0 if it is not known).</summary>
	public int Width { get; init; }

	public int Height { get; init; }

	public int FrameCount { get; init; }

	/// <summary>The list of frames, or null if the template has none (the game's empty template, or a table without picture formats).</summary>
	public OverworldSpriteListRun List { get; init; }

	public FieldEffectPalette Palette { get; init; }

	public bool HasPicture => List != null;

	/// <summary>The palette tag the way the tables show it: four hex digits, or "none" for FFFF (the game picks the palette in code).</summary>
	public string PaletteTagText
	{
		get
		{
			if (PaletteTag >= 0)
			{
				if (PaletteTag != 65535)
				{
					return PaletteTag.ToString("X4");
				}
				return "none";
			}
			return "?";
		}
	}
}
