namespace HavenSoft.HexManiac.Core.Models.Map;

/// <summary>
/// One animated door: when the player walks through the metatile, the game draws these frames over it.
/// Decomp layout (20 bytes): metatile:2 pad:2 tileset:4 sound:1 size:1 pad:2 tiles:4 palettes:4
/// </summary>
public class DoorEntry
{
	public const int FrameCount = 3;

	public int Index { get; init; }

	public int EntryAddress { get; init; }

	public int Metatile { get; init; }

	public int TilesetAddress { get; init; }

	public int Sound { get; init; }

	public int Size { get; init; }

	public int TilesAddress { get; init; }

	public int PalettesAddress { get; init; }

	public int WidthTiles
	{
		get
		{
			if (Size < 2)
			{
				return 2;
			}
			return 4;
		}
	}

	public int HeightTiles
	{
		get
		{
			if (Size != 0)
			{
				return 4;
			}
			return 2;
		}
	}

	public int TilesPerFrame => WidthTiles * HeightTiles;

	public int TilesLength => TilesPerFrame * 32 * 3;

	public string SizeName => Size switch
	{
		0 => "1x1", 
		1 => "1x2", 
		2 => "2x2 left", 
		3 => "2x2 right", 
		_ => Size.ToString(), 
	};

	public string SoundName => Sound switch
	{
		0 => "normal", 
		1 => "sliding", 
		2 => "arena", 
		_ => Sound.ToString(), 
	};

	public static int WidthTilesFor(int size)
	{
		if (size < 2)
		{
			return 2;
		}
		return 4;
	}

	public static int HeightTilesFor(int size)
	{
		if (size != 0)
		{
			return 4;
		}
		return 2;
	}

	/// <summary>
	/// Where tile number 'index' of a frame (the order the tiles are stored in) is drawn in the door's picture, counted in tiles.
	/// One and two block tall doors store their tiles in rows, two tiles wide (the top block's 4 tiles, then the bottom block's).
	/// A 2x2 door is four blocks of 4 tiles stored top left, bottom left, top right, bottom right (that is the order the game draws them in).
	/// </summary>
	public (int x, int y) TilePosition(int index)
	{
		return TilePositionFor(Size, index);
	}

	public static (int x, int y) TilePositionFor(int size, int index)
	{
		if (size < 2)
		{
			return (x: index % 2, y: index / 2);
		}
		int block = index / 4;
		int within = index % 4;
		return (x: block / 2 * 2 + within % 2, y: block % 2 * 2 + within / 2);
	}

	/// <summary>The storage order of the tile drawn at (x, y) of the door's picture: the inverse of <see cref="M:HavenSoft.HexManiac.Core.Models.Map.DoorEntry.TilePosition(System.Int32)" />.</summary>
	public int TileIndexAt(int x, int y)
	{
		return TileIndexFor(Size, x, y);
	}

	public static int TileIndexFor(int size, int x, int y)
	{
		if (size < 2)
		{
			return y * 2 + x;
		}
		return (x / 2 * 2 + y / 2) * 4 + y % 2 * 2 + x % 2;
	}
}
