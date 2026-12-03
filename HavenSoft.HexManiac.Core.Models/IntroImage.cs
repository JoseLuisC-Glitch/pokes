using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>A picture as palette indexes (one byte each, row after row) plus its palette. Index 0 is see-through.</summary>
public class IntroImage
{
	public int Width { get; }

	public int Height { get; }

	public byte[] Indexes { get; }

	/// <summary>Colours as the GBA stores them (5 bits per channel).</summary>
	public ushort[] Palette { get; }

	/// <summary>The highest palette index that the picture really uses (0 for an empty picture).</summary>
	public int ColorsUsed
	{
		get
		{
			if (Indexes.Length != 0)
			{
				return Indexes.Max() + 1;
			}
			return 0;
		}
	}

	public IntroImage(int width, int height, byte[] indexes, ushort[] palette)
	{
		Width = width;
		Height = height;
		Indexes = indexes;
		Palette = palette;
	}

	/// <summary>The indexes as pixels[x, y], the shape the pictures of the editor are drawn from.</summary>
	public int[,] Pixels()
	{
		int[,] result = new int[Width, Height];
		for (int y = 0; y < Height; y++)
		{
			for (int x = 0; x < Width; x++)
			{
				result[x, y] = Indexes[y * Width + x];
			}
		}
		return result;
	}

	public short[] DisplayPalette()
	{
		return Palette.Select(GbaColor.ToDisplay).ToArray();
	}
}
