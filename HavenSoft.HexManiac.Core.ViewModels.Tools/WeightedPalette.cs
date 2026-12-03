using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class WeightedPalette
{
	public int TargetLength { get; }

	public IReadOnlyList<int> Weight { get; }

	public IReadOnlyList<short> Palette { get; }

	public WeightedPalette(IReadOnlyList<short> palette, int targetLength)
		: this(palette, new int[palette.Count], targetLength)
	{
	}

	private WeightedPalette(IReadOnlyList<short> palette, IReadOnlyList<int> weight, int targetLength)
	{
		Palette = palette;
		Weight = weight;
		TargetLength = targetLength;
	}

	public static WeightedPalette Weigh(int[,] sprite, IReadOnlyList<short> palette, int targetLength)
	{
		int[] weight = new int[targetLength];
		foreach (int num in sprite)
		{
			weight[num % targetLength]++;
		}
		return new WeightedPalette(palette, weight, targetLength);
	}

	/// <summary>
	/// Build a set of weighted palettes from a sprite that uses a set fo palettes.
	/// </summary>
	public static IReadOnlyList<WeightedPalette> Weigh(int[,] sprite, IReadOnlyList<short>[] palettes, int bitness, int pageOffset)
	{
		int targetLength = (int)Math.Pow(2.0, bitness);
		int[][] weights = new int[palettes.Length][];
		for (int i = 0; i < palettes.Length; i++)
		{
			weights[i] = new int[targetLength];
		}
		for (int x = 0; x < sprite.GetLength(0); x++)
		{
			for (int y = 0; y < sprite.GetLength(1); y++)
			{
				int index = sprite[x, y] - (pageOffset << 4);
				int paletteIndex = (index >> 4) % palettes.Length;
				if (index >= 0)
				{
					index -= paletteIndex << 4;
					if (index <= weights[paletteIndex].Length)
					{
						weights[paletteIndex][index]++;
					}
				}
			}
		}
		List<WeightedPalette> results = new List<WeightedPalette>();
		for (int j = 0; j < palettes.Length; j++)
		{
			results.Add(new WeightedPalette(palettes[j], weights[j], targetLength));
		}
		return results;
	}

	/// <summary>
	/// Given two sets of n palettes, merge them into a single set of n palettes
	/// </summary>
	public static IReadOnlyList<WeightedPalette> MergeLists(IReadOnlyList<WeightedPalette> set1, IReadOnlyList<WeightedPalette> set2)
	{
		List<WeightedPalette> result = set1.ToList();
		foreach (WeightedPalette palette in set2)
		{
			WeightedPalette bestMerge = result[0].Merge(palette, out var bestCost);
			int bestIndex = 0;
			for (int i = 1; i < result.Count; i++)
			{
				if (bestCost == 0.0)
				{
					break;
				}
				WeightedPalette currentMerge = result[i].Merge(palette, out var currentCost);
				if (!(currentCost >= bestCost))
				{
					bestCost = currentCost;
					bestMerge = currentMerge;
					bestIndex = i;
				}
			}
			result[bestIndex] = bestMerge;
		}
		return result;
	}

	public static ISpriteRun Update(IDataModel model, ModelDelta token, ISpriteRun spriteRun, IReadOnlyList<short>[] originalPalettes, IReadOnlyList<short>[] newPalettes, int initialPaletteOffset)
	{
		for (int i = 0; i < spriteRun.Pages; i++)
		{
			spriteRun = Update(model, token, spriteRun, originalPalettes, newPalettes, initialPaletteOffset, i);
		}
		return spriteRun;
	}

	/// <summary>
	/// Update a sprite to use a new palette
	/// </summary>
	public static ISpriteRun Update(IDataModel model, ModelDelta token, ISpriteRun spriteRun, IReadOnlyList<short>[] originalPalettes, IReadOnlyList<short>[] newPalettes, int initialPaletteOffset, int page)
	{
		int[,] pixels = spriteRun.GetPixels(model, page, -1);
		if (spriteRun is LzTilemapRun)
		{
			short[][] tiles = SpriteTool.Tilize(SpriteTool.Render(pixels, originalPalettes.SelectMany((IReadOnlyList<short> s) => s).ToList(), initialPaletteOffset, page), spriteRun.SpriteFormat.TileWidth * 8);
			int[][,] indexedTiles = new int[tiles.Length][,];
			for (int i = 0; i < indexedTiles.Length; i++)
			{
				indexedTiles[i] = SpriteTool.Index(tiles[i], newPalettes, null, spriteRun.SpriteFormat.BitsPerPixel, initialPaletteOffset, 0);
			}
			pixels = SpriteTool.Detilize(indexedTiles, spriteRun.SpriteFormat.TileWidth);
		}
		else
		{
			IDictionary<int, int> indexMapping = CreatePixelMapping(originalPalettes, newPalettes, initialPaletteOffset);
			for (int x = 0; x < pixels.GetLength(0); x++)
			{
				for (int y = 0; y < pixels.GetLength(1); y++)
				{
					int pixel;
					for (pixel = pixels[x, y]; pixel < initialPaletteOffset << 4; pixel += initialPaletteOffset << 4)
					{
					}
					pixels[x, y] = ((pixel >= indexMapping.Count) ? pixel : indexMapping[pixel]);
				}
			}
		}
		spriteRun = spriteRun.SetPixels(model, token, page, pixels);
		return spriteRun;
	}

	public static IDictionary<int, int> CreatePixelMapping(IReadOnlyList<short>[] originalPalettes, IReadOnlyList<short>[] newPalettes, int initialPaletteOffset)
	{
		Dictionary<int, int> result = new Dictionary<int, int>();
		for (int i = 0; i < originalPalettes.Length; i++)
		{
			int originalPaletteGroup = i + initialPaletteOffset << 4;
			IReadOnlyList<short> originalPalette = originalPalettes[i];
			int newPaletteIndex = TargetPalette(newPalettes, originalPalette);
			IReadOnlyList<short> newPalette = newPalettes[newPaletteIndex];
			int newPaletteGroup = newPaletteIndex + initialPaletteOffset << 4;
			for (int j = 0; j < originalPalette.Count; j++)
			{
				int colorIndex = BestMatch(originalPalette[j], newPalette);
				result[originalPaletteGroup + j] = newPaletteGroup + colorIndex;
			}
		}
		return result;
	}

	public static int TargetPalette(IReadOnlyList<short>[] options, IReadOnlyList<short> oldPalette)
	{
		double bestDistance = double.PositiveInfinity;
		int bestIndex = -1;
		for (int i = 0; i < options.Length; i++)
		{
			double currentDistance = 0.0;
			for (int j = 0; j < oldPalette.Count; j++)
			{
				int index = BestMatch(oldPalette[j], options[i]);
				currentDistance += Distance(options[i][index], oldPalette[j]);
			}
			if (!(bestDistance <= currentDistance))
			{
				bestDistance = currentDistance;
				bestIndex = i;
			}
		}
		return bestIndex;
	}

	/// <summary>
	/// Creates a WeightedPalette from a non-indexed tile
	/// </summary>
	public static WeightedPalette Reduce(short[] rawColors, int targetColors)
	{
		Dictionary<short, ColorMass> allColors = new Dictionary<short, ColorMass>();
		foreach (short color in rawColors)
		{
			if (!allColors.ContainsKey(color))
			{
				allColors[color] = new ColorMass(color, 0);
			}
			allColors[color] = new ColorMass(color, allColors[color].Mass + 1);
		}
		double cost;
		return Reduce(allColors.Values.ToList(), targetColors, out cost);
	}

	/// <summary>
	/// Reduces a number of colors to a target length or shorter, and reports how much force was needed to do it.
	/// </summary>
	public static WeightedPalette Reduce(IList<ColorMass> palette, int targetColors, out double cost)
	{
		cost = 0.0;
		if (palette.Count <= targetColors)
		{
			return new WeightedPalette(palette.Select((ColorMass p) => p.ResultColor).ToList(), palette.Select((ColorMass p) => p.Mass).ToList(), targetColors);
		}
		while (palette.Count > targetColors)
		{
			(int, int) bestPair = CheapestMerge(palette, out var bestCost);
			ColorMass combine1 = palette[bestPair.Item1];
			ColorMass combine2 = palette[bestPair.Item2];
			palette.RemoveAt(bestPair.Item2);
			palette[bestPair.Item1] = combine1 + combine2;
			cost += bestCost;
		}
		List<short> palette2 = palette.Select((ColorMass p) => p.ResultColor).ToList();
		List<int> resultMasses = palette.Select((ColorMass p) => p.Mass).ToList();
		return new WeightedPalette(palette2, resultMasses, targetColors);
	}

	public static (int a, int b) CheapestMerge(IList<ColorMass> palette, out double cost)
	{
		(int, int) bestPair = (0, 1);
		double bestCost = double.PositiveInfinity;
		for (int i = 0; i < palette.Count - 1; i++)
		{
			for (int j = i + 1; j < palette.Count; j++)
			{
				double currentCost = palette[i] * palette[j];
				if (!(currentCost >= bestCost))
				{
					bestCost = currentCost;
					bestPair = (i, j);
				}
			}
		}
		cost = bestCost;
		return bestPair;
	}

	public static (int a, int b) CheapestMerge(IReadOnlyList<WeightedPalette> palettes, WeightedPalette newPalette)
	{
		if (palettes.Count == 1)
		{
			return (a: 0, b: 1);
		}
		(int, int) bestPair = (0, 0);
		double bestCost = double.PositiveInfinity;
		for (int i = 0; i < palettes.Count; i++)
		{
			for (int j = i + 1; j < palettes.Count; j++)
			{
				if (bestCost == 0.0)
				{
					break;
				}
				palettes[i].Merge(palettes[j], out var currentCost);
				if (!(currentCost >= bestCost))
				{
					bestCost = currentCost;
					bestPair = (i, j);
				}
			}
			if (bestCost == 0.0)
			{
				break;
			}
			palettes[i].Merge(newPalette, out var newCost);
			if (!(newCost >= bestCost))
			{
				bestCost = newCost;
				bestPair = (i, palettes.Count);
			}
		}
		return bestPair;
	}

	public static int[,] Index(short[] rawColors, IReadOnlyList<short> palette)
	{
		int[,] result = new int[8, 8];
		for (int i = 0; i < rawColors.Length; i++)
		{
			int x = i % 8;
			int y = i / 8;
			result[x, y] = BestMatch(rawColors[i], palette);
		}
		return result;
	}

	public static double CostToUse(short[] rawColors, IReadOnlyList<short> palette)
	{
		Dictionary<short, ColorMass> allColors = new Dictionary<short, ColorMass>();
		foreach (short color in rawColors)
		{
			if (!allColors.ContainsKey(color))
			{
				allColors[color] = new ColorMass(color, 0);
			}
			allColors[color] = new ColorMass(color, allColors[color].Mass + 1);
		}
		double total = 0.0;
		foreach (short key in allColors.Keys)
		{
			double bestDistance = double.PositiveInfinity;
			for (int j = 0; j < palette.Count; j++)
			{
				double currentDistance = Distance(key, palette[j]);
				if (currentDistance < bestDistance)
				{
					bestDistance = currentDistance;
				}
				if (bestDistance == 0.0)
				{
					break;
				}
			}
			total += bestDistance * (double)allColors[key].Mass;
		}
		return total;
	}

	public static int BestMatch(short input, IReadOnlyList<short> palette)
	{
		int bestIndex = 0;
		double bestDistance = Distance(input, palette[0]);
		for (int i = 1; i < palette.Count; i++)
		{
			if (bestDistance == 0.0)
			{
				return bestIndex;
			}
			double currentDistance = Distance(input, palette[i]);
			if (!(bestDistance <= currentDistance))
			{
				bestIndex = i;
				bestDistance = currentDistance;
			}
		}
		return bestIndex;
	}

	public static double Distance(short a, short b)
	{
		int num = a >> 10;
		int channel2A = (a >> 5) & 0x1F;
		int channel3A = a & 0x1F;
		int channel1B = b >> 10;
		int channel2B = (b >> 5) & 0x1F;
		int channel3B = b & 0x1F;
		int num2 = num - channel1B;
		int diff2 = channel2A - channel2B;
		int diff3 = channel3A - channel3B;
		return Math.Sqrt(num2 * num2 + diff2 * diff2 + diff3 * diff3);
	}

	public WeightedPalette Merge(WeightedPalette other, out double cost)
	{
		List<ColorMass> masses = new List<ColorMass>();
		for (int i = 0; i < Palette.Count; i++)
		{
			masses.Add(new ColorMass(Palette[i], Weight[i]));
		}
		for (int j = 0; j < other.Palette.Count; j++)
		{
			bool perfectMatchFound = false;
			for (int k = 0; k < masses.Count; k++)
			{
				if (masses[k].ResultColor == other.Palette[j])
				{
					perfectMatchFound = true;
					masses[k] = new ColorMass(other.Palette[j], other.Weight[j] + masses[k].Mass);
					break;
				}
			}
			if (!perfectMatchFound)
			{
				masses.Add(new ColorMass(other.Palette[j], other.Weight[j]));
			}
		}
		return Reduce(masses, TargetLength, out cost);
	}
}
