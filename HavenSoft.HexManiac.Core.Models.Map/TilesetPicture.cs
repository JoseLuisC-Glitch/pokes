using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Map;

/// <summary>
/// A tileset as one ordinary picture: all tiles in rows of 16 (the layout of the Animated Tiles tab), 8 pixels per tile, so 128 pixels wide.
/// The picture is a palette picture that carries one of the tileset's palettes. Only the colour NUMBERS of the pixels are the tileset's graphics:
/// importing a picture gives tiles and never touches any palette.
/// </summary>
public static class TilesetPicture
{
	public const int TilesPerRow = 16;

	public const int PictureWidth = 128;

	public static int RowsFor(int tileCount)
	{
		return Math.Max(1, (tileCount + 16 - 1) / 16);
	}

	/// <summary>The colour numbers of all pixels, [x, y]. Tiles beyond 'tileCount' (the end of the last row) and tiles that have no data are blank.</summary>
	public static int[,] ToPixels(byte[] tileData, int tileCount)
	{
		int rows = RowsFor(tileCount);
		int[,] pixels = new int[128, rows * 8];
		for (int tile = 0; tile < tileCount; tile++)
		{
			int num = tile % 16 * 8;
			int num2 = tile / 16 * 8;
			int left = num;
			int top = num2;
			for (int y = 0; y < 8; y++)
			{
				for (int x = 0; x < 4; x++)
				{
					int at = tile * 32 + y * 4 + x;
					if (at < tileData.Length)
					{
						pixels[left + x * 2, top + y] = tileData[at] & 0xF;
						pixels[left + x * 2 + 1, top + y] = tileData[at] >> 4;
					}
				}
			}
		}
		return pixels;
	}

	/// <summary>The colours of a palette (as the palette editor holds them: red in the high bits) as 0xRRGGBB, the way every picture export of the program writes them.</summary>
	public static IReadOnlyList<int> ToRgb(IReadOnlyList<short> palette)
	{
		int[] result = new int[16];
		for (int i = 0; i < result.Length; i++)
		{
			int num = ((i < palette.Count) ? palette[i] : 0);
			int r = (num >> 10) & 0x1F;
			int g = (num >> 5) & 0x1F;
			int b = num & 0x1F;
			result[i] = (r * 255 / 31 << 16) | (g * 255 / 31 << 8) | (b * 255 / 31);
		}
		return result;
	}

	/// <summary>The PNG file of a tileset: its tiles in rows of 16 and one palette.</summary>
	public static byte[] Export(byte[] tileData, int tileCount, IReadOnlyList<short> palette)
	{
		return PlainPng.EncodeIndexed(ToPixels(tileData, tileCount), ToRgb(palette));
	}

	/// <summary>
	/// Reads a picture file as the new tiles of a tileset.
	/// Nothing here knows about palettes of the ROM except the one that is passed in to match colours with, and nothing is written anywhere.
	/// </summary>
	/// <param name="file">The bytes of the PNG file.</param>
	/// <param name="palette">The palette the export puts in its pictures: the colours a full colour picture is matched with.</param>
	/// <param name="currentTiles">The tile data now (32 bytes per tile). A pixel of a full colour picture keeps its colour number when its colour did not change.</param>
	/// <param name="currentTileCount">How many tiles the tileset has now.</param>
	/// <param name="maxTiles">The most tiles this kind of tileset can have (512 for a tileset of Emerald).</param>
	/// <param name="canGrow">False for a tileset whose number of tiles is not known for sure (tiles stored without compression): the picture then has to have the size of the tileset's own picture and nothing in the tiles past its end.</param>
	public static bool TryRead(byte[] file, IReadOnlyList<short> palette, byte[] currentTiles, int currentTileCount, int maxTiles, out TilesetPictureImport result, out string error, bool canGrow = true)
	{
		result = null;
		if (!PlainPng.TryReadHeader(file, out PngHeader header, out error))
		{
			error += " The tileset was left as it is.";
			return false;
		}
		int currentRows = RowsFor(currentTileCount);
		int maxRows = Math.Max(maxTiles / 16, currentRows);
		string rightSize = $"{128} x {currentRows * 8} pixels";
		if (header.Width != 128)
		{
			error = $"The picture is {header.Width} x {header.Height} pixels, but a tileset picture has to be exactly {128} pixels wide (16 tiles of 8 pixels in every row). The picture of this tileset is {rightSize}: export the tileset as a picture to get one with the right size.{" The tileset was left as it is."}";
			return false;
		}
		if (header.Height % 8 != 0)
		{
			error = $"The picture is {header.Width} x {header.Height} pixels, but its height has to be a multiple of 8 (a row of tiles is 8 pixels high). The picture of this tileset is {rightSize}.{" The tileset was left as it is."}";
			return false;
		}
		int rows = header.Height / 8;
		if (!canGrow && rows != currentRows)
		{
			error = $"The picture has {rows} rows of tiles, but the tiles of this tileset are stored without compression, so it can't change size: its picture has to be exactly {rightSize} ({currentTileCount} tiles).{" The tileset was left as it is."}";
			return false;
		}
		if (rows > maxRows)
		{
			error = $"The picture has {rows} rows of tiles ({rows * 16} tiles), but this tileset can only have {maxRows * 16} tiles ({maxRows} rows, {128} x {maxRows * 8} pixels).{" The tileset was left as it is."}";
			return false;
		}
		if (rows < currentRows)
		{
			error = $"The picture has only {rows} rows of tiles ({rows * 16} tiles), but this tileset has {currentTileCount} tiles ({currentRows} rows, {rightSize}). Importing it would delete tiles that blocks may still draw. Export the tileset as a picture to get one with the right size.{" The tileset was left as it is."}";
			return false;
		}
		if (!PlainPng.TryDecode(file, out PngPicture picture, out error))
		{
			error += " The tileset was left as it is.";
			return false;
		}
		IReadOnlyList<int> romColors = ToRgb(palette);
		int[,] indexes = new int[128, rows * 8];
		int transparent = 0;
		bool differs = false;
		if (picture.IsIndexed)
		{
			for (int y = 0; y < picture.Height; y++)
			{
				for (int x = 0; x < picture.Width; x++)
				{
					int index = picture.Indexes[x, y];
					if (index > 15)
					{
						error = $"The picture uses colour number {index} (in tile {y / 8 * 16 + x / 8}), but a tileset only has 16 colours, numbered 0 to 15. Reduce the picture to 16 colours, or save it as a normal full colour picture: then its colours are matched with the tileset's palette.{" The tileset was left as it is."}";
						return false;
					}
					indexes[x, y] = index;
				}
			}
			for (int i = 0; i < Math.Min(16, picture.Palette.Count); i++)
			{
				if (Quantize(picture.Palette[i]) != Quantize(romColors[i]))
				{
					differs = true;
				}
			}
		}
		else
		{
			Dictionary<int, int> cache = new Dictionary<int, int>();
			for (int j = 0; j < picture.Height; j++)
			{
				for (int k = 0; k < picture.Width; k++)
				{
					int at = (j * picture.Width + k) * 4;
					if (picture.Rgba[at + 3] < 128)
					{
						transparent++;
						indexes[k, j] = 0;
						continue;
					}
					int rgb = (picture.Rgba[at] << 16) | (picture.Rgba[at + 1] << 8) | picture.Rgba[at + 2];
					int existing = ExistingIndex(currentTiles, currentTileCount, k, j);
					if (existing >= 0 && Quantize(romColors[existing]) == Quantize(rgb))
					{
						indexes[k, j] = existing;
						continue;
					}
					if (!cache.TryGetValue(rgb, out var nearest))
					{
						nearest = (cache[rgb] = Nearest(romColors, rgb));
					}
					indexes[k, j] = nearest;
				}
			}
		}
		byte[] all = new byte[rows * 16 * 32];
		int lastUsed = -1;
		for (int tile = 0; tile < rows * 16; tile++)
		{
			int num2 = tile % 16 * 8;
			int num3 = tile / 16 * 8;
			int left = num2;
			int top = num3;
			for (int l = 0; l < 8; l++)
			{
				for (int m = 0; m < 4; m++)
				{
					if ((all[tile * 32 + l * 4 + m] = (byte)(indexes[left + m * 2, top + l] | (indexes[left + m * 2 + 1, top + l] << 4))) != 0)
					{
						lastUsed = tile;
					}
				}
			}
		}
		if (!canGrow && lastUsed + 1 > currentTileCount)
		{
			error = $"The picture has something in tile {lastUsed}, but this tileset only has {currentTileCount} tiles and can't get more (its tiles are stored without compression).{" The tileset was left as it is."}";
			return false;
		}
		int count = Math.Max(currentTileCount, lastUsed + 1);
		byte[] data = new byte[count * 32];
		Array.Copy(all, data, data.Length);
		List<int> changed = new List<int>();
		for (int n = 0; n < count; n++)
		{
			if (n >= currentTileCount)
			{
				changed.Add(n);
				continue;
			}
			for (int num4 = 0; num4 < 32; num4++)
			{
				if (((n * 32 + num4 < (currentTiles?.Length ?? 0)) ? currentTiles[n * 32 + num4] : 0) != data[n * 32 + num4])
				{
					changed.Add(n);
					break;
				}
			}
		}
		result = new TilesetPictureImport
		{
			TileData = data,
			TileCount = count,
			PreviousTileCount = currentTileCount,
			ChangedTiles = changed,
			ColorsMatched = !picture.IsIndexed,
			PaletteDiffers = differs,
			TransparentPixels = transparent
		};
		return true;
	}

	/// <summary>The colour number the pixel has in the tile data now, or -1 if the tile is not in it.</summary>
	private static int ExistingIndex(byte[] tiles, int tileCount, int x, int y)
	{
		int tile = y / 8 * 16 + x / 8;
		if (tiles == null || tile >= tileCount)
		{
			return -1;
		}
		int at = tile * 32 + y % 8 * 4 + x % 8 / 2;
		if (at >= tiles.Length)
		{
			return -1;
		}
		if (x % 2 != 0)
		{
			return tiles[at] >> 4;
		}
		return tiles[at] & 0xF;
	}

	/// <summary>The colour in 5 bits per channel, which is all the GBA can show.</summary>
	private static int Quantize(int rgb)
	{
		int num = (rgb >> 16) & 0xFF;
		int g = (rgb >> 8) & 0xFF;
		int b = rgb & 0xFF;
		return ((num * 31 + 127) / 255 << 10) | ((g * 31 + 127) / 255 << 5) | ((b * 31 + 127) / 255);
	}

	/// <summary>The palette entry that looks most like the colour. Colours that are equally close: the lowest number.</summary>
	private static int Nearest(IReadOnlyList<int> colors, int rgb)
	{
		int best = 0;
		int bestDistance = int.MaxValue;
		for (int i = 0; i < colors.Count; i++)
		{
			int num = ((colors[i] >> 16) & 0xFF) - ((rgb >> 16) & 0xFF);
			int dg = ((colors[i] >> 8) & 0xFF) - ((rgb >> 8) & 0xFF);
			int db = (colors[i] & 0xFF) - (rgb & 0xFF);
			int distance = num * num + dg * dg + db * db;
			if (distance < bestDistance)
			{
				int num2 = i;
				int num3 = distance;
				best = num2;
				bestDistance = num3;
			}
		}
		return best;
	}
}
