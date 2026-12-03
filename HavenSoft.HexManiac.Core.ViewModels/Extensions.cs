using System.Globalization;

namespace HavenSoft.HexManiac.Core.ViewModels;

public static class Extensions
{
	public static string ToHexString(this (byte red, byte green, byte blue) rgb)
	{
		var (red, green, blue) = rgb;
		return $"#{red:X2}{green:X2}{blue:X2}";
	}

	public static bool TryParseHex(this string hex, out int result)
	{
		hex = hex.Trim();
		if (hex.StartsWith("0x"))
		{
			hex = hex.Substring(2);
		}
		return int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out result);
	}

	public static (byte, byte, byte) ToRgb(this (double hue, double sat, double bright) hsb)
	{
		return Theme.FromHSB(hsb.hue, hsb.sat, hsb.bright);
	}

	public static (double hue, double sat, double bright) Adjust(this (double hue, double sat, double bright) hsb, double h, double s, double b)
	{
		double item = hsb.hue + h;
		double sat = (hsb.sat + s).LimitToRange(0.0, 1.0);
		double bright = (hsb.bright + b).LimitToRange(0.0, 1.0);
		return (hue: item, sat: sat, bright: bright);
	}
}
