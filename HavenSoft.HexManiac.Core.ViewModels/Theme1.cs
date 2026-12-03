using System;
using System.Linq;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class Theme1 : ViewModelCore
{
	private string primaryColor;

	private string backgroundColor;

	private double hueOffset;

	private double accentSaturation;

	private double accentValue;

	private static (double[] x1, double[] x2, double[] y1, double[] y2) matrix;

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

	public string Primary => PrimaryColor;

	public string Background => BackgroundColor;

	public Theme1(string[] file)
	{
		ResetDark();
		bool acceptingEntries = false;
		for (int i = 0; i < file.Length; i++)
		{
			string line = file[i].ToLower();
			if (line.Contains('['))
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
			}
		}
		UpdateTheme();
	}

	public string[] Serialize()
	{
		return new string[6]
		{
			"[Theme]",
			"PrimaryColor = \"" + PrimaryColor + "\"",
			"BackgroundColor = \"" + BackgroundColor + "\"",
			$"HueOffset= {HueOffset}",
			$"AccentSaturation = {AccentSaturation}",
			$"AccentValue = {AccentValue}"
		};
	}

	public void ResetDark()
	{
		TryUpdate(ref primaryColor, "#DDDDDD", "PrimaryColor");
		TryUpdate(ref backgroundColor, "#222222", "BackgroundColor");
		ResetCore();
	}

	public void ResetSolarizedDark()
	{
		TryUpdate(ref primaryColor, "#839496", "PrimaryColor");
		TryUpdate(ref backgroundColor, "#002b36", "BackgroundColor");
		ResetCore();
	}

	public void ResetLight()
	{
		TryUpdate(ref primaryColor, "#222222", "PrimaryColor");
		TryUpdate(ref backgroundColor, "#DDDDDD", "BackgroundColor");
		ResetCore();
	}

	public void ResetSolarizedLight()
	{
		TryUpdate(ref primaryColor, "#657b83", "PrimaryColor");
		TryUpdate(ref backgroundColor, "#fdf6e3", "BackgroundColor");
		ResetCore();
	}

	private void ResetCore()
	{
		TryUpdate(ref hueOffset, 0.5, "HueOffset");
		TryUpdate(ref accentSaturation, 0.5, "AccentSaturation");
		TryUpdate(ref accentValue, 0.5, "AccentValue");
		UpdateTheme();
	}

	public static bool TryConvertColor(string text, out (byte r, byte g, byte b) color)
	{
		text = text.ToUpper();
		if (text.StartsWith("#"))
		{
			string text2 = text;
			text = text2.Substring(1, text2.Length - 1);
		}
		try
		{
			if (text.Length == 3)
			{
				text = text.Substring(0, 1) + text.Substring(0, 1) + text.Substring(1, 1) + text.Substring(1, 1) + text.Substring(2, 1) + text.Substring(2, 1);
			}
			if (text.Length == 8)
			{
				string text2 = text;
				text = text2.Substring(2, text2.Length - 2);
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

	private static (double[] x1, double[] x2, double[] y1, double[] y2) CalculateMatrix()
	{
		TryConvertColor("fdf6e3", out (byte, byte, byte) lightBackground);
		TryConvertColor("eee8d5", out (byte, byte, byte) lightBacklight);
		TryConvertColor("93a1a1", out (byte, byte, byte) lightSecondary);
		TryConvertColor("657b83", out (byte, byte, byte) lightPrimary);
		TryConvertColor("002b36", out (byte, byte, byte) darkBackground);
		TryConvertColor("073642", out (byte, byte, byte) darkBacklight);
		TryConvertColor("586e75", out (byte, byte, byte) darkSecondary);
		TryConvertColor("839496", out (byte, byte, byte) darkPrimary);
		(double, double, double, double) matrixR = Solve(new byte[2] { darkBackground.Item1, lightBackground.Item1 }, new byte[2] { darkPrimary.Item1, lightPrimary.Item1 }, new byte[2] { darkBacklight.Item1, lightBacklight.Item1 }, new byte[2] { darkSecondary.Item1, lightSecondary.Item1 });
		(double, double, double, double) matrixG = Solve(new byte[2] { darkBackground.Item2, lightBackground.Item2 }, new byte[2] { darkPrimary.Item2, lightPrimary.Item2 }, new byte[2] { darkBacklight.Item2, lightBacklight.Item2 }, new byte[2] { darkSecondary.Item2, lightSecondary.Item2 });
		(double, double, double, double) matrixB = Solve(new byte[2] { darkBackground.Item3, lightBackground.Item3 }, new byte[2] { darkPrimary.Item3, lightPrimary.Item3 }, new byte[2] { darkBacklight.Item3, lightBacklight.Item3 }, new byte[2] { darkSecondary.Item3, lightSecondary.Item3 });
		double[] x1 = new double[3] { matrixR.Item1, matrixG.Item1, matrixB.Item1 };
		double[] x2 = new double[3] { matrixR.Item2, matrixG.Item2, matrixB.Item2 };
		double[] y1 = new double[3] { matrixR.Item3, matrixG.Item3, matrixB.Item3 };
		double[] y2 = new double[3] { matrixR.Item4, matrixG.Item4, matrixB.Item4 };
		return (x1: x1, x2: x2, y1: y1, y2: y2);
	}

	private static (double x1, double x2, double y1, double y2) Solve(byte[] background, byte[] foreground, byte[] highlight, byte[] secondary)
	{
		int dark = 0;
		int light = 1;
		double item = (double)(foreground[dark] * highlight[light] - highlight[dark] * foreground[light]) / (double)(foreground[dark] * background[light] - background[dark] * foreground[light]);
		double x2 = (double)(foreground[dark] * secondary[light] - secondary[dark] * foreground[light]) / (double)(foreground[dark] * background[light] - background[dark] * foreground[light]);
		double y1 = (double)(background[dark] * highlight[light] - highlight[dark] * background[light]) / (double)(background[dark] * foreground[light] - foreground[dark] * background[light]);
		double y2 = (double)(background[dark] * secondary[light] - secondary[dark] * background[light]) / (double)(background[dark] * foreground[light] - foreground[dark] * background[light]);
		return (x1: item, x2: x2, y1: y1, y2: y2);
	}

	public static (byte highlight, byte secondary) CalculateDependentColors(byte background, byte foreground, (double x1, double x2, double y1, double y2) matrix)
	{
		double a = (double)(int)background * matrix.x1 + (double)(int)foreground * matrix.y1;
		return new ValueTuple<byte, byte>(item2: (byte)Math.Round((double)(int)background * matrix.x2 + (double)(int)foreground * matrix.y2).LimitToRange(0.0, 255.0), item1: (byte)Math.Round(a).LimitToRange(0.0, 255.0));
	}

	public static (string highlight, string secondary) CalculateDependentColors((byte r, byte g, byte b) background, (byte r, byte g, byte b) foreground)
	{
		int r = 0;
		int g = 1;
		int b = 2;
		(byte, byte) resultR = CalculateDependentColors(background.r, foreground.r, (x1: matrix.x1[r], x2: matrix.x2[r], y1: matrix.y1[r], y2: matrix.y2[r]));
		(byte, byte) resultG = CalculateDependentColors(background.g, foreground.g, (x1: matrix.x1[g], x2: matrix.x2[g], y1: matrix.y1[g], y2: matrix.y2[g]));
		(byte, byte) resultB = CalculateDependentColors(background.b, foreground.b, (x1: matrix.x1[b], x2: matrix.x2[b], y1: matrix.y1[b], y2: matrix.y2[b]));
		string item = "#" + resultR.Item1.ToString("X2") + resultG.Item1.ToString("X2") + resultB.Item1.ToString("X2");
		string secondary = "#" + resultR.Item2.ToString("X2") + resultG.Item2.ToString("X2") + resultB.Item2.ToString("X2");
		return (highlight: item, secondary: secondary);
	}

	static Theme1()
	{
		matrix = CalculateMatrix();
	}

	private void UpdateTheme()
	{
		if (TryConvertColor(primaryColor, out (byte, byte, byte) uiPrimary) && TryConvertColor(backgroundColor, out (byte, byte, byte) uiBackground))
		{
			(string, string) colors = CalculateDependentColors(uiBackground, uiPrimary);
			Backlight = colors.Item1;
			Secondary = colors.Item2;
			Error = ToHSB("#dc322f").Adjust((hueOffset - 0.5) / 12.0, (accentSaturation - 0.5) * 0.6, (accentValue - 0.5) * 0.6).ToRgb().ToHexString();
			Text1 = ToHSB("#cb4b16").Adjust((hueOffset - 0.5) / 12.0, (accentSaturation - 0.5) * 0.6, (accentValue - 0.5) * 0.6).ToRgb().ToHexString();
			Data1 = ToHSB("#b58900").Adjust((hueOffset - 0.5) / 12.0, (accentSaturation - 0.5) * 0.6, (accentValue - 0.5) * 0.6).ToRgb().ToHexString();
			Stream2 = ToHSB("#859900").Adjust((hueOffset - 0.5) / 12.0, (accentSaturation - 0.5) * 0.6, (accentValue - 0.5) * 0.6).ToRgb().ToHexString();
			Data2 = ToHSB("#2aa198").Adjust((hueOffset - 0.5) / 12.0, (accentSaturation - 0.5) * 0.6, (accentValue - 0.5) * 0.6).ToRgb().ToHexString();
			Accent = ToHSB("#268bd2").Adjust((hueOffset - 0.5) / 12.0, (accentSaturation - 0.5) * 0.6, (accentValue - 0.5) * 0.6).ToRgb().ToHexString();
			Text2 = ToHSB("#6c71c4").Adjust((hueOffset - 0.5) / 12.0, (accentSaturation - 0.5) * 0.6, (accentValue - 0.5) * 0.6).ToRgb().ToHexString();
			Stream1 = ToHSB("#d33682").Adjust((hueOffset - 0.5) / 12.0, (accentSaturation - 0.5) * 0.6, (accentValue - 0.5) * 0.6).ToRgb().ToHexString();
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

	public static (double hue, double sat, double bright) ToHSB(string content)
	{
		TryConvertColor(content, out (byte, byte, byte) rgb);
		return ToHSB(rgb.Item1, rgb.Item2, rgb.Item3);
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
}
