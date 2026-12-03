namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public struct SpriteFormat
{
	public int BitsPerPixel { get; }

	public int TileWidth { get; }

	public int TileHeight { get; }

	public int ExpectedByteLength { get; }

	public string PaletteHint { get; }

	public bool AllowLengthErrors { get; }

	public SpriteFormat(int bitsPerPixel, int width, int height, string paletteHint, bool allowLengthErrors = false)
	{
		BitsPerPixel = bitsPerPixel;
		TileWidth = width;
		TileHeight = height;
		PaletteHint = paletteHint ?? string.Empty;
		ExpectedByteLength = 8 * BitsPerPixel * TileWidth * TileHeight;
		AllowLengthErrors = allowLengthErrors;
	}

	public override bool Equals(object? obj)
	{
		if (!(obj is SpriteFormat other))
		{
			return false;
		}
		if (BitsPerPixel == other.BitsPerPixel && TileWidth == other.TileWidth && TileHeight == other.TileHeight && ExpectedByteLength == other.ExpectedByteLength && PaletteHint == other.PaletteHint)
		{
			return AllowLengthErrors == other.AllowLengthErrors;
		}
		return false;
	}
}
