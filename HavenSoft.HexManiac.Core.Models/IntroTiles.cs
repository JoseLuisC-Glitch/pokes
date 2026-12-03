using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>Reading and writing the tile layout of the GBA: the picture is cut in 8x8 tiles that are stored one after the other, row of tiles after row of tiles.</summary>
public static class IntroTiles
{
	/// <summary>4 bits per pixel, the left pixel in the low nibble.</summary>
	public static byte[] Decode4(byte[] tiles, int tilesWide, int tilesHigh)
	{
		int width = tilesWide * 8;
		byte[] result = new byte[width * tilesHigh * 8];
		for (int ty = 0; ty < tilesHigh; ty++)
		{
			for (int tx = 0; tx < tilesWide; tx++)
			{
				int tile = (ty * tilesWide + tx) * 32;
				for (int y = 0; y < 8; y++)
				{
					for (int x = 0; x < 8; x++)
					{
						byte b = tiles[tile + y * 4 + x / 2];
						result[(ty * 8 + y) * width + tx * 8 + x] = (byte)(((x & 1) == 0) ? (b & 0xF) : (b >> 4));
					}
				}
			}
		}
		return result;
	}

	public static byte[] Encode4(byte[] indexes, int tilesWide, int tilesHigh)
	{
		int width = tilesWide * 8;
		byte[] result = new byte[tilesWide * tilesHigh * 32];
		for (int ty = 0; ty < tilesHigh; ty++)
		{
			for (int tx = 0; tx < tilesWide; tx++)
			{
				int tile = (ty * tilesWide + tx) * 32;
				for (int y = 0; y < 8; y++)
				{
					for (int x = 0; x < 8; x += 2)
					{
						int left = indexes[(ty * 8 + y) * width + tx * 8 + x] & 0xF;
						int right = indexes[(ty * 8 + y) * width + tx * 8 + x + 1] & 0xF;
						result[tile + y * 4 + x / 2] = (byte)(left | (right << 4));
					}
				}
			}
		}
		return result;
	}

	/// <summary>8 bits per pixel.</summary>
	public static byte[] Decode8(byte[] tiles, int tilesWide, int tilesHigh)
	{
		int width = tilesWide * 8;
		byte[] result = new byte[width * tilesHigh * 8];
		for (int ty = 0; ty < tilesHigh; ty++)
		{
			for (int tx = 0; tx < tilesWide; tx++)
			{
				int tile = (ty * tilesWide + tx) * 64;
				for (int y = 0; y < 8; y++)
				{
					for (int x = 0; x < 8; x++)
					{
						result[(ty * 8 + y) * width + tx * 8 + x] = tiles[tile + y * 8 + x];
					}
				}
			}
		}
		return result;
	}

	public static byte[] Encode8(byte[] indexes, int tilesWide, int tilesHigh)
	{
		int width = tilesWide * 8;
		byte[] result = new byte[tilesWide * tilesHigh * 64];
		for (int ty = 0; ty < tilesHigh; ty++)
		{
			for (int tx = 0; tx < tilesWide; tx++)
			{
				int tile = (ty * tilesWide + tx) * 64;
				for (int y = 0; y < 8; y++)
				{
					for (int x = 0; x < 8; x++)
					{
						result[tile + y * 8 + x] = indexes[(ty * 8 + y) * width + tx * 8 + x];
					}
				}
			}
		}
		return result;
	}

	public static ushort[] ReadPalette(byte[] data, int start, int colors)
	{
		ushort[] result = new ushort[colors];
		for (int i = 0; i < colors; i++)
		{
			result[i] = (ushort)IntroThumb.Half(data, start + i * 2);
		}
		return result;
	}

	public static byte[] WritePalette(IReadOnlyList<ushort> palette, int colors)
	{
		byte[] result = new byte[colors * 2];
		for (int i = 0; i < colors && i < palette.Count; i++)
		{
			result[i * 2] = (byte)palette[i];
			result[i * 2 + 1] = (byte)(palette[i] >> 8);
		}
		return result;
	}
}
