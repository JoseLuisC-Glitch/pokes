using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>The colours the game makes by itself (pokeemerald-expansion, field_effect_helpers.c: ApplyPondFilter, ApplyIceFilter and the high bridge fill). The channels are the GBA's: 0 to 31.</summary>
public static class ReflectionFilters
{
	/// <summary>The flat colour the game fills the reflection palette with under a high bridge.</summary>
	public const ushort HighBridgeColor = 21961;

	/// <summary>Water and puddles: colour 0 stays, every other colour gets 10 more blue.</summary>
	public static ushort[] Water(IReadOnlyList<ushort> palette)
	{
		return Apply(palette, (int r, int g, int b) => (r: r, g: g, b: Math.Min(31, b + 10)));
	}

	/// <summary>Ice: colour 0 stays, every other colour loses 5 red and gets 3 more green and 16 more blue.</summary>
	public static ushort[] Ice(IReadOnlyList<ushort> palette)
	{
		return Apply(palette, (int r, int g, int b) => (r: Math.Max(0, r - 5), g: Math.Min(31, g + 3), b: Math.Min(31, b + 16)));
	}

	/// <summary>Under a high bridge: all 16 colours are the same.</summary>
	public static ushort[] Bridge()
	{
		return Enumerable.Repeat((ushort)21961, 16).ToArray();
	}

	private static ushort[] Apply(IReadOnlyList<ushort> palette, Func<int, int, int, (int r, int g, int b)> filter)
	{
		ushort[] result = new ushort[palette.Count];
		for (int i = 0; i < result.Length; i++)
		{
			if (i == 0)
			{
				result[i] = palette[i];
				continue;
			}
			var (r, g, b) = GbaColor.Unpack(palette[i]);
			var (nr, ng, nb) = filter(r, g, b);
			result[i] = GbaColor.Pack(nr, ng, nb);
		}
		return result;
	}

	/// <summary>The same filter for a palette in the order a picture draws it (see <see cref="M:HavenSoft.HexManiac.Core.Models.GbaColor.ToDisplay(System.UInt16)" />).</summary>
	public static short[] ToDisplay(IReadOnlyList<ushort> palette)
	{
		return palette.Select(GbaColor.ToDisplay).ToArray();
	}

	public static ushort[] FromDisplay(IReadOnlyList<short> palette)
	{
		return palette.Select(GbaColor.FromDisplay).ToArray();
	}
}
