namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public struct TilesetFormat
{
	public int BitsPerPixel { get; }

	public int Tiles { get; }

	public int MaxTiles { get; }

	public string PaletteHint { get; }

	public bool AllowLengthErrors { get; }

	public TilesetFormat(int bitsPerPixel, string paletteHint, bool allowLengthErrors = false)
	{
		bool flag = allowLengthErrors;
		BitsPerPixel = bitsPerPixel;
		Tiles = -1;
		MaxTiles = -1;
		PaletteHint = paletteHint;
		AllowLengthErrors = flag;
	}

	public TilesetFormat(int bitsPerPixel, int tiles, int maxTiles, string paletteHint, bool allowLengthErrors = false)
		: this(bitsPerPixel, paletteHint, allowLengthErrors)
	{
		Tiles = tiles;
		MaxTiles = maxTiles;
	}
}
