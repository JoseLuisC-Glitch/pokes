using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels.Images;

public static class ImagePasteMapper
{
	/// <summary>
	/// Works out which palette index each pixel of a picture should get in the destination.
	/// Order of preference per pixel:
	///  1. transparent source pixels (index 0) stay transparent.
	///  2. if the source index is known and the destination palette shows the same color at that index, keep the index (identical palettes paste index for index).
	///  3. an index whose color is exactly the pixel's color (index 0, the transparent color, is only used if nothing else matches).
	///  4. the closest color (by distance in 5-bit RGB), never the transparent index.
	/// </summary>
	/// <param name="targetPalette">Gives the colors of the palette page that the destination pixel (x, y) in the picture will be drawn with.</param>
	public static ImagePasteResult Map(short[] colors, int width, ImageClip source, Func<int, int, IReadOnlyList<short>> targetPalette)
	{
		int height = colors.Length / width;
		ImagePasteResult result = new ImagePasteResult(width, height);
		HashSet<(int, short)> remappedColors = new HashSet<(int, short)>();
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				int i = y * width + x;
				short color = colors[i];
				IReadOnlyList<short> palette = targetPalette(x, y);
				int sourceIndex = ((source != null && source.Indexes != null && i < source.Indexes.Length) ? source.Indexes[i] : (-1));
				if (sourceIndex == 0)
				{
					result.Indexes[x, y] = 0;
					result.TransparentPixels++;
					result.DirectPixels++;
					continue;
				}
				if (sourceIndex > 0 && sourceIndex < palette.Count && palette[sourceIndex] == color)
				{
					result.Indexes[x, y] = sourceIndex;
					result.DirectPixels++;
					continue;
				}
				int exact = -1;
				for (int j = 1; j < palette.Count; j++)
				{
					if (exact >= 0)
					{
						break;
					}
					if (palette[j] == color)
					{
						exact = j;
					}
				}
				if (exact < 0 && palette.Count > 0 && palette[0] == color)
				{
					exact = 0;
				}
				if (exact >= 0)
				{
					result.Indexes[x, y] = exact;
					if (exact == 0)
					{
						result.TransparentPixels++;
					}
					if (sourceIndex < 0 || sourceIndex == exact)
					{
						result.DirectPixels++;
					}
					else
					{
						result.MatchedPixels++;
					}
				}
				else
				{
					result.Indexes[x, y] = Closest(palette, color);
					result.RemappedPixels++;
					remappedColors.Add((palette.Count, color));
				}
			}
		}
		result.RemappedColors = remappedColors.Count;
		return result;
	}

	/// <summary>Index of the closest color; the transparent index 0 is only chosen if it is the only choice.</summary>
	public static int Closest(IReadOnlyList<short> palette, short color)
	{
		int best = 0;
		int bestDistance = int.MaxValue;
		for (int j = 1; j < palette.Count; j++)
		{
			int distance = Distance(palette[j], color);
			if (distance < bestDistance)
			{
				int num = j;
				int num2 = distance;
				best = num;
				bestDistance = num2;
			}
		}
		return best;
	}

	public static int Distance(short a, short b)
	{
		int num = ((a >> 10) & 0x1F) - ((b >> 10) & 0x1F);
		int dg = ((a >> 5) & 0x1F) - ((b >> 5) & 0x1F);
		int db = (a & 0x1F) - (b & 0x1F);
		return num * num + dg * dg + db * db;
	}
}
