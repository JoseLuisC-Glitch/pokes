using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class Theme : ViewModelCore
{
	private string primaryColor;

	private string backgroundColor;

	private double hueOffset;

	private double accentSaturation;

	private double accentValue;

	private double highlightBrightness;

	private string secondary;

	private string backlight;

	private string error;

	private string text1;

	private string text2;

	private string data1;

	private string data2;

	private string accent;

	private string stream1;

	private string stream2;

	private string editBackground;

	public string PrimaryColor
	{
		get
		{
			return primaryColor;
		}
		set
		{
			if (TryUpdate(ref primaryColor, value, "PrimaryColor"))
			{
				UpdateTheme();
			}
		}
	}

	public string BackgroundColor
	{
		get
		{
			return backgroundColor;
		}
		set
		{
			if (TryUpdate(ref backgroundColor, value, "BackgroundColor"))
			{
				UpdateTheme();
			}
		}
	}

	public double HueOffset
	{
		get
		{
			return hueOffset;
		}
		set
		{
			if (TryUpdate(ref hueOffset, value, "HueOffset"))
			{
				UpdateTheme();
			}
		}
	}

	public double AccentSaturation
	{
		get
		{
			return accentSaturation;
		}
		set
		{
			if (TryUpdate(ref accentSaturation, value, "AccentSaturation"))
			{
				UpdateTheme();
			}
		}
	}

	public double AccentValue
	{
		get
		{
			return accentValue;
		}
		set
		{
			if (TryUpdate(ref accentValue, value, "AccentValue"))
			{
				UpdateTheme();
			}
		}
	}

	public double HighlightBrightness
	{
		get
		{
			return highlightBrightness;
		}
		set
		{
			if (TryUpdate(ref highlightBrightness, value, "HighlightBrightness"))
			{
				UpdateTheme();
			}
		}
	}

	public string Secondary
	{
		get
		{
			return secondary;
		}
		set
		{
			TryUpdate(ref secondary, value, "Secondary");
		}
	}

	public string Backlight
	{
		get
		{
			return backlight;
		}
		set
		{
			TryUpdate(ref backlight, value, "Backlight");
		}
	}

	public string Error
	{
		get
		{
			return error;
		}
		set
		{
			TryUpdate(ref error, value, "Error");
		}
	}

	public string Text1
	{
		get
		{
			return text1;
		}
		set
		{
			TryUpdate(ref text1, value, "Text1");
		}
	}

	public string Text2
	{
		get
		{
			return text2;
		}
		set
		{
			TryUpdate(ref text2, value, "Text2");
		}
	}

	public string Data1
	{
		get
		{
			return data1;
		}
		set
		{
			TryUpdate(ref data1, value, "Data1");
		}
	}

	public string Data2
	{
		get
		{
			return data2;
		}
		set
		{
			TryUpdate(ref data2, value, "Data2");
		}
	}

	public string Accent
	{
		get
		{
			return accent;
		}
		set
		{
			TryUpdate(ref accent, value, "Accent");
		}
	}

	public string Stream1
	{
		get
		{
			return stream1;
		}
		set
		{
			TryUpdate(ref stream1, value, "Stream1");
		}
	}

	public string Stream2
	{
		get
		{
			return stream2;
		}
		set
		{
			TryUpdate(ref stream2, value, "Stream2");
		}
	}

	public string EditBackground
	{
		get
		{
			return editBackground;
		}
		set
		{
			TryUpdate(ref editBackground, value, "EditBackground");
		}
	}

	public string Primary => PrimaryColor;

	public string Background => BackgroundColor;

	public Theme(string[] file)
	{
		Reset();
		bool acceptingEntries = false;
		for (int i = 0; i < file.Length; i++)
		{
			string line = file[i].ToLower();
			if (line.Contains("["))
			{
				acceptingEntries = false;
			}
			if (line.Contains("[theme]"))
			{
				acceptingEntries = true;
			}
			if (acceptingEntries)
			{
				if (line.StartsWith("primarycolor"))
				{
					primaryColor = line.Split("\"".ToCharArray(), StringSplitOptions.RemoveEmptyEntries).Last();
				}
				if (line.StartsWith("backgroundcolor"))
				{
					backgroundColor = line.Split("\"".ToCharArray(), StringSplitOptions.RemoveEmptyEntries).Last();
				}
				if (line.StartsWith("hueoffset"))
				{
					double.TryParse(line.Substring(line.IndexOf('=') + 1).Trim(), out hueOffset);
				}
				if (line.StartsWith("accentsaturation"))
				{
					double.TryParse(line.Substring(line.IndexOf('=') + 1).Trim(), out accentSaturation);
				}
				if (line.StartsWith("accentvalue"))
				{
					double.TryParse(line.Substring(line.IndexOf('=') + 1).Trim(), out accentValue);
				}
				if (line.StartsWith("highlightbrightness"))
				{
					double.TryParse(line.Substring(line.IndexOf('=') + 1).Trim(), out highlightBrightness);
				}
			}
		}
		UpdateTheme();
	}

	public string[] Serialize()
	{
		return new string[7]
		{
			"[Theme]",
			"PrimaryColor = \"" + PrimaryColor + "\"",
			"BackgroundColor = \"" + BackgroundColor + "\"",
			$"HueOffset= {HueOffset}",
			$"AccentSaturation = {AccentSaturation}",
			$"AccentValue = {AccentValue}",
			$"HighlightBrightness = {HighlightBrightness}"
		};
	}

	public void Reset()
	{
		TryUpdate(ref primaryColor, "#DDDDDD", "PrimaryColor");
		TryUpdate(ref backgroundColor, "#222222", "BackgroundColor");
		TryUpdate(ref hueOffset, 0.1, "HueOffset");
		TryUpdate(ref accentSaturation, 0.7, "AccentSaturation");
		TryUpdate(ref accentValue, 0.7, "AccentValue");
		TryUpdate(ref highlightBrightness, 0.6, "HighlightBrightness");
		UpdateTheme();
	}

	public static bool TryConvertColor(string text, out (byte r, byte g, byte b) color)
	{
		text = text.ToUpper();
		if (text.StartsWith("#"))
		{
			text = text.Substring(1);
		}
		try
		{
			if (text.Length == 3)
			{
				text = text.Substring(0, 1) + text.Substring(0, 1) + text.Substring(0, 2) + text.Substring(0, 2) + text.Substring(0, 3) + text.Substring(0, 3);
			}
			if (text.Length == 8)
			{
				text = text.Substring(2);
			}
			if (text.Length == 6)
			{
				byte r = (byte)("0123456789ABCDEF".IndexOf(text[0]) * 16 + "0123456789ABCDEF".IndexOf(text[1]));
				byte g = (byte)("0123456789ABCDEF".IndexOf(text[2]) * 16 + "0123456789ABCDEF".IndexOf(text[3]));
				byte b = (byte)("0123456789ABCDEF".IndexOf(text[4]) * 16 + "0123456789ABCDEF".IndexOf(text[5]));
				color = (r: r, g: g, b: b);
				return true;
			}
			color = default;
			return false;
		}
		catch
		{
			color = default;
			return false;
		}
	}

	private void UpdateTheme()
	{
		if (TryConvertColor(primaryColor, out (byte, byte, byte) uiPrimary) && TryConvertColor(backgroundColor, out (byte, byte, byte) uiBackground))
		{
			(double, double, double) hsbPrimary = ToHSB(uiPrimary.Item1, uiPrimary.Item2, uiPrimary.Item3);
			(double, double, double) hsbBackground = ToHSB(uiBackground.Item1, uiBackground.Item2, uiBackground.Item3);
			(double, double, double) hsbHighlightLight = hsbPrimary;
			(double, double, double) hsbHighlightDark = hsbBackground;
			double brightnessTravel = 0.6 + 0.3 * highlightBrightness;
			hsbHighlightDark.Item2 *= 0.8;
			hsbHighlightDark.Item3 = 1.0 - brightnessTravel;
			if (hsbPrimary.Item3 < hsbBackground.Item3)
			{
				hsbHighlightDark.Item3 = brightnessTravel;
			}
			Backlight = hsbHighlightDark.ToRgb().ToHexString();
			hsbHighlightLight.Item2 = 0.0;
			hsbHighlightLight.Item3 = (hsbBackground.Item3 + hsbPrimary.Item3) / 2.0;
			Secondary = hsbHighlightLight.ToRgb().ToHexString();
			List<(double, double, double)> accent = new List<(double, double, double)>();
			double saturation = accentSaturation * 0.8 + 0.2;
			double accentBrightness = accentValue * 0.6 + 0.4;
			(double, double, double) prototype = ((hueOffset - 0.5) / 12.0, saturation, accentBrightness);
			for (int i = 0; i < 8; i++)
			{
				accent.Add(prototype);
				prototype.Item1 += 0.125;
			}
			Error = accent[0].ToRgb().ToHexString();
			Text1 = accent[1].ToRgb().ToHexString();
			Data1 = accent[2].ToRgb().ToHexString();
			Stream2 = accent[3].ToRgb().ToHexString();
			Data2 = accent[4].ToRgb().ToHexString();
			Accent = accent[5].ToRgb().ToHexString();
			Text2 = accent[6].ToRgb().ToHexString();
			Stream1 = accent[7].ToRgb().ToHexString();
			EditBackground = Splice(hsbHighlightDark, accent[2], 0.1);
			NotifyPropertyChanged("Primary");
			NotifyPropertyChanged("Background");
		}
	}

	public static string Splice((double hue, double sat, double bright) color1, (double hue, double sat, double bright) color2, double ratio)
	{
		double initial = 1.0 - ratio;
		double item = color2.hue;
		double sat = color2.sat * initial + color1.sat * ratio;
		double bright = color1.bright * initial + color2.bright * ratio;
		return (hue: item, sat: sat, bright: bright).ToRgb().ToHexString();
	}

	public static (byte red, byte green, byte blue) FromHSB(double hue, double sat, double bright)
	{
		sat = sat.LimitToRange(0.0, 1.0);
		bright = bright.LimitToRange(0.0, 1.0);
		while (hue < 0.0)
		{
			hue++;
		}
		while (hue >= 1.0)
		{
			hue--;
		}
		double c = bright * sat;
		double hue2;
		for (hue2 = hue * 6.0; hue2 > 2.0; hue2 -= 2.0)
		{
		}
		double x = c * (1.0 - Math.Abs(hue2 - 1.0));
		double m = bright - c;
		double r = 0.0;
		double g = 0.0;
		double b = 0.0;
		if (hue < 1.0 / 6.0)
		{
			double num = x;
			r = c;
			g = num;
			b = 0.0;
		}
		else if (hue < 1.0 / 3.0)
		{
			double num = c;
			r = x;
			g = num;
			b = 0.0;
		}
		else if (hue < 0.5)
		{
			double num = x;
			r = 0.0;
			g = c;
			b = num;
		}
		else if (hue < 2.0 / 3.0)
		{
			double num = c;
			r = 0.0;
			g = x;
			b = num;
		}
		else if (hue < 5.0 / 6.0)
		{
			double num = c;
			r = x;
			g = 0.0;
			b = num;
		}
		else if (hue < 1.0)
		{
			double num = x;
			r = c;
			g = 0.0;
			b = num;
		}
		return (red: (byte)((r + m) * 255.0), green: (byte)((g + m) * 255.0), blue: (byte)((b + m) * 255.0));
	}

	public static (double hue, double sat, double bright) ToHSB(byte red, byte green, byte blue)
	{
		double r = (double)(int)red / 255.0;
		double g = (double)(int)green / 255.0;
		double b = (double)(int)blue / 255.0;
		double[] source = new double[3] { r, g, b };
		double max = source.Max();
		double min = source.Min();
		double delta = max - min;
		double bright = max;
		double sat = ((delta == 0.0) ? 0.0 : (delta / max));
		double hue = 0.0;
		if (delta != 0.0)
		{
			if (max == r)
			{
				hue = (g - b) / delta;
			}
			if (max == g)
			{
				hue = (b - r) / delta + 2.0;
			}
			if (max == b)
			{
				hue = (r - g) / delta + 4.0;
			}
			while (hue > 6.0)
			{
				hue -= 6.0;
			}
			for (; hue < 0.0; hue += 6.0)
			{
			}
			hue /= 6.0;
		}
		return (hue: hue, sat: sat, bright: bright);
	}

	public static (byte red, byte green, byte blue) FromOklab(double lightness, double a, double b)
	{
		double lPrime = lightness + 0.3963377774 * a + 0.2158037573 * b;
		double mPrime = lightness - 0.1055613458 * a - 0.0638541728 * b;
		double sPrime = lightness - 0.0894841775 * a - 1.291485548 * b;
		double l = lPrime * lPrime * lPrime;
		double m = mPrime * mPrime * mPrime;
		double s = sPrime * sPrime * sPrime;
		double rLinear = 4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s;
		double gLinear = -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s;
		double bLinear = -0.0041960863 * l - 0.7034186147 * m + 1.707614701 * s;
		Func<double, double> func = (double c) => ((c <= 0.0031308) ? (12.92 * c) : (1.055 * Math.Pow(c, 5.0 / 12.0) - 0.055)).LimitToRange(0.0, 1.0);
		byte red = (byte)Math.Round(func(rLinear) * 255.0);
		byte green = (byte)Math.Round(func(gLinear) * 255.0);
		byte blue = (byte)Math.Round(func(bLinear) * 255.0);
		return (red: red, green: green, blue: blue);
	}

	public static (double lightness, double a, double b) ToOklab(byte red, byte green, byte blue)
	{
		double r_ = (double)(int)red / 255.0;
		double g_ = (double)(int)green / 255.0;
		double b_ = (double)(int)blue / 255.0;
		Func<double, double> func = (double c) => (!(c <= 0.04045)) ? Math.Pow((c + 0.055) / 1.055, 2.4) : (c / 12.92);
		double rLinear = func(r_);
		double gLinear = func(g_);
		double bLinear = func(b_);
		double lPrime = Math.Cbrt(0.4122214708 * rLinear + 0.5363325363 * gLinear + 0.0514459929 * bLinear);
		double mPrime = Math.Cbrt(0.2119034982 * rLinear + 0.6806995451 * gLinear + 0.1073969566 * bLinear);
		double sPrime = Math.Cbrt(0.0883024619 * rLinear + 0.2817188376 * gLinear + 0.6299787005 * bLinear);
		double item = 0.2104542553 * lPrime + 0.793617785 * mPrime - 0.0040720468 * sPrime;
		double a = 1.9779984951 * lPrime - 2.428592205 * mPrime + 0.4505937099 * sPrime;
		double b = 0.0259040371 * lPrime + 0.7827717662 * mPrime - 0.808675766 * sPrime;
		return (lightness: item, a: a, b: b);
	}
}
