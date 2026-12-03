using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels.Images;

/// <summary>
/// What the image editor remembers about the last thing it copied, so that pasting into another image editor tab
/// (same ROM or another one) does not have to guess palette indexes from colors: the Windows clipboard only carries a picture.
/// The clipboard picture stays the source of truth: the remembered indexes are only used while the picture on the clipboard is still the one we copied.
/// </summary>
public class ImageClip
{
	public short[] Colors { get; }

	public int Width { get; }

	/// <summary>For each pixel, the index of the color within its palette page (0 is transparent).</summary>
	public int[] Indexes { get; }

	/// <summary>For each pixel, the colors of the palette page that the index refers to.</summary>
	public IReadOnlyList<short>[] Palettes { get; }

	/// <summary>The editor the clip came from (not used for anything but telling "paste on itself" from "paste somewhere else").</summary>
	public object Owner { get; }

	public int OriginX { get; }

	public int OriginY { get; }

	public ImageClip(short[] colors, int width, int[] indexes, IReadOnlyList<short>[] palettes, object owner = null, int originX = 0, int originY = 0)
	{
		Colors = colors;
		Width = width;
		Indexes = indexes;
		Palettes = palettes;
		Owner = owner;
		OriginX = originX;
		OriginY = originY;
	}

	public bool Matches(short[] colors, int width)
	{
		if (colors == null || Colors == null || width != Width || colors.Length != Colors.Length)
		{
			return false;
		}
		for (int i = 0; i < colors.Length; i++)
		{
			if (colors[i] != Colors[i])
			{
				return false;
			}
		}
		return true;
	}
}
