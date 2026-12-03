using System;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Colours the way the GBA stores them (0bbbbbgggggrrrrr, five bits per channel) and the way HexManiac draws them
/// (the same bits with red and blue swapped, like a palette in the image editor).
/// Everything the character customization stores in the ROM is a GBA colour: only the previews use the drawing order.
/// </summary>
public static class GbaColor
{
	public const int MaxChannel = 31;

	public static ushort Pack(int red, int green, int blue)
	{
		red = Math.Max(0, Math.Min(31, red));
		green = Math.Max(0, Math.Min(31, green));
		blue = Math.Max(0, Math.Min(31, blue));
		return (ushort)(red | (green << 5) | (blue << 10));
	}

	public static (int red, int green, int blue) Unpack(ushort color)
	{
		return (red: color & 0x1F, green: (color >> 5) & 0x1F, blue: (color >> 10) & 0x1F);
	}

	/// <summary>The colour as HexManiac's palettes and pictures hold it.</summary>
	public static short ToDisplay(ushort color)
	{
		var (red, green, blue) = Unpack(color);
		return UncompressedPaletteColor.Pack(red, green, blue);
	}

	/// <summary>The colour as the GBA stores it, from a colour of a HexManiac palette.</summary>
	public static ushort FromDisplay(short color)
	{
		var (red, green, blue) = UncompressedPaletteColor.ToRGB(color);
		return Pack(red, green, blue);
	}

	/// <summary>"red:green:blue", each 0 to 31: exactly what the GBA can show, no hidden extra precision.</summary>
	public static string Describe(ushort color)
	{
		var (red, green, blue) = Unpack(color);
		return $"{red}:{green}:{blue}";
	}

	/// <summary>
	/// A starting point for the shadow and the highlight of a colour: the shadow is the colour made darker, the highlight lighter, both kept in whole GBA steps.
	/// </summary>
	public static (ushort shadow, ushort highlight) DeriveShades(ushort main)
	{
		var (red, green, blue) = Unpack(main);
		return (shadow: Pack(Darker(red), Darker(green), Darker(blue)), highlight: Pack(Lighter(red), Lighter(green), Lighter(blue)));
		static int Darker(int channel)
		{
			return (int)Math.Round((double)channel * 0.74);
		}
		static int Lighter(int channel)
		{
			return (int)Math.Round((double)channel + (double)(31 - channel) * 0.45);
		}
	}

	/// <summary>
	/// The same starting point for the secondary colour (the red parts), made the way the ROM's own rows were made: the shadow is 68% red, 70% green and 72% blue of the main colour,
	/// and the highlight is the main colour itself (the sprites only have two shades of red, so there is nothing lighter to show).
	/// </summary>
	public static (ushort shadow, ushort highlight) DeriveSecondaryShades(ushort main)
	{
		var (red, green, blue) = Unpack(main);
		return (shadow: Pack((int)Math.Round((double)red * 0.68), (int)Math.Round((double)green * 0.7), (int)Math.Round((double)blue * 0.72)), highlight: main);
	}
}
