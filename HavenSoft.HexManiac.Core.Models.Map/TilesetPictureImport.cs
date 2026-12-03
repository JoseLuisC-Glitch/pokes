using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Map;

/// <summary>What reading a tileset picture gave: the new tile data (4 bits per pixel, 32 bytes per tile) and what is different from the tileset as it is now.</summary>
public class TilesetPictureImport
{
	/// <summary>The tiles to store: 32 bytes each, no palette in it.</summary>
	public byte[] TileData { get; init; }

	public int TileCount { get; init; }

	/// <summary>How many tiles the tileset has now.</summary>
	public int PreviousTileCount { get; init; }

	/// <summary>The numbers of the tiles that are not the same as before (new tiles that are not blank count too), in order.</summary>
	public IReadOnlyList<int> ChangedTiles { get; init; }

	/// <summary>True if the picture was a full colour picture whose pixels were matched to the colours of the tileset's palette.</summary>
	public bool ColorsMatched { get; init; }

	/// <summary>True if the picture was a palette picture whose own colours are not the colours of the tileset's palette (the colour numbers were used, the colours were not).</summary>
	public bool PaletteDiffers { get; init; }

	/// <summary>Pixels of a full colour picture that were see-through and became colour 0, the transparent colour of the game.</summary>
	public int TransparentPixels { get; init; }

	public bool IsSameAsBefore
	{
		get
		{
			if (ChangedTiles.Count == 0)
			{
				return TileCount == PreviousTileCount;
			}
			return false;
		}
	}
}
