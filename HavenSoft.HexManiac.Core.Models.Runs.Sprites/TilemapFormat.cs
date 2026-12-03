namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public struct TilemapFormat
{
	public int BitsPerPixel { get; }

	public int TileWidth { get; }

	public int TileHeight { get; }

	public int ExpectedUncompressedLength => TileWidth * TileHeight * 2;

	public string MatchingTileset { get; }

	public string TilesetTableMember { get; }

	public bool AllowLengthErrors { get; }

	public TilemapFormat(int bits, int width, int height, string tileset, string tilesetTableMember = null, bool allowLengthErrors = false)
	{
		BitsPerPixel = bits;
		TileWidth = width;
		TileHeight = height;
		MatchingTileset = tileset ?? string.Empty;
		TilesetTableMember = tilesetTableMember;
		AllowLengthErrors = allowLengthErrors;
	}
}
