using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class ColorMass
{
	private readonly Dictionary<short, int> originalColors = new Dictionary<short, int>();

	public double R { get; private set; }

	public double G { get; private set; }

	public double B { get; private set; }

	public int Mass { get; private set; }

	public IReadOnlyDictionary<short, int> OriginalColors => originalColors;

	public short ResultColor => CombineRGB((int)R, (int)G, (int)B);

	private ColorMass()
	{
	}

	public ColorMass(short color, int count)
	{
		originalColors[color] = count;
		(int, int, int) tuple = SplitRGB(color);
		double num = tuple.Item1;
		double num2 = tuple.Item2;
		double num3 = tuple.Item3;
		double num4 = (R = num);
		num4 = (G = num2);
		num4 = (B = num3);
		Mass = count;
	}

	/// <summary>
	/// Returns a new color mass that accounts for the positions/masses of the original two.
	/// </summary>
	public static ColorMass operator +(ColorMass a, ColorMass b)
	{
		if (a.Mass == 0)
		{
			return b;
		}
		if (b.Mass == 0)
		{
			return a;
		}
		int mass = a.Mass + b.Mass;
		ColorMass result = new ColorMass
		{
			Mass = mass,
			R = (a.R * (double)a.Mass + b.R * (double)b.Mass) / (double)mass,
			G = (a.G * (double)a.Mass + b.G * (double)b.Mass) / (double)mass,
			B = (a.B * (double)a.Mass + b.B * (double)b.Mass) / (double)mass
		};
		foreach (short key in a.originalColors.Keys)
		{
			result.originalColors[key] = a.originalColors[key];
		}
		foreach (short key2 in b.originalColors.Keys)
		{
			if (result.originalColors.ContainsKey(key2))
			{
				result.originalColors[key2] += b.originalColors[key2];
			}
			else
			{
				result.originalColors[key2] = b.originalColors[key2];
			}
		}
		return result;
	}

	/// <summary>
	/// Returns an inverse gravity factor, accounting for the distance/mass between the two color masses.
	/// Smaller numbers mean that it's a smaller change to merge the two. Larger numbers mean merging them should be avoided.
	/// </summary>
	public static double operator *(ColorMass a, ColorMass b)
	{
		if (a.Mass == 0 || b.Mass == 0)
		{
			return 0.0;
		}
		double num = a.R - b.R;
		double dG = a.G - b.G;
		double dB = a.B - b.B;
		double distanceSquared = num * num + dG * dG + dB * dB;
		if (distanceSquared == 0.0)
		{
			return 0.0;
		}
		return (double)(a.Mass * b.Mass) * distanceSquared;
	}

	public static (int, int, int) SplitRGB(short color)
	{
		return (color >> 10, (color >> 5) & 0x1F, color & 0x1F);
	}

	public static short CombineRGB(int r, int g, int b)
	{
		return (short)((r << 10) | (g << 5) | b);
	}

	public override string ToString()
	{
		return $"{Mass}, {R}:{G}:{B}";
	}
}
