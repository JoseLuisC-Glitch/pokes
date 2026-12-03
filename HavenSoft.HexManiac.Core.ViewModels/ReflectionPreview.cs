using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>Draws sprites the way the game draws their reflections: upside down, in the colours of the reflection palette.</summary>
public static class ReflectionPreview
{
	/// <summary>The frames of the overworld sheet that are shown for the player: standing facing down, then the two walking frames facing down.</summary>
	public static readonly IReadOnlyList<int> PlayerFrames = new int[3] { 0, 3, 4 };

	/// <summary>The pictures (palette indices, [x, y]) of the frames of a sprite of the overworld sprite table. Frames that can't be read are left out; a sprite that can't be read at all gives an empty list.</summary>
	public static IReadOnlyList<int[,]> ReadFrames(IDataModel model, int spriteIndex, IReadOnlyList<int> frames)
	{
		List<int[,]> result = new List<int[,]>();
		try
		{
			ModelTable list = CharacterSprites.FindOverworldSpriteList(model, spriteIndex);
			if (list == null)
			{
				return result;
			}
			foreach (int frame in frames)
			{
				int[,] pixels = CharacterSprites.ReadOverworldFrame(model, list, frame);
				if (pixels == null)
				{
					if (result.Count != 0)
					{
						break;
					}
				}
				else
				{
					result.Add(pixels);
				}
			}
		}
		catch (Exception)
		{
		}
		return result;
	}

	/// <summary>Turns a picture upside down (the first row becomes the last).</summary>
	public static int[,] FlipVertical(int[,] pixels)
	{
		int width = pixels.GetLength(0);
		int height = pixels.GetLength(1);
		int[,] result = new int[width, height];
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				result[x, y] = pixels[x, height - 1 - y];
			}
		}
		return result;
	}

	/// <summary>The picture of a frame in a palette (null if either is missing).</summary>
	public static IPixelViewModel DrawNormal(int[,] pixels, IReadOnlyList<short> palette)
	{
		if (pixels != null && palette != null)
		{
			return CharacterSprites.Draw(pixels, palette);
		}
		return null;
	}

	/// <summary>The picture of a frame upside down in a palette: what the game draws under the sprite.</summary>
	public static IPixelViewModel DrawReflection(int[,] pixels, IReadOnlyList<short> palette)
	{
		if (pixels != null && palette != null)
		{
			return CharacterSprites.Draw(FlipVertical(pixels), palette);
		}
		return null;
	}

	/// <summary>The colours the game makes from a sprite's palette (as pictures draw them). For a stored palette this returns null: nothing is made.</summary>
	public static IReadOnlyList<short> Filter(ReflectionPaletteKind kind, IReadOnlyList<short> normal)
	{
		if (kind == ReflectionPaletteKind.Bridge)
		{
			return ReflectionFilters.ToDisplay(ReflectionFilters.Bridge());
		}
		if (normal == null)
		{
			return null;
		}
		List<ushort> raw = normal.Select(GbaColor.FromDisplay).ToList();
		return kind switch
		{
			ReflectionPaletteKind.Water => (IReadOnlyList<short>)ReflectionFilters.ToDisplay(ReflectionFilters.Water(raw)), 
			ReflectionPaletteKind.Ice => ReflectionFilters.ToDisplay(ReflectionFilters.Ice(raw)), 
			_ => null, 
		};
	}
}
