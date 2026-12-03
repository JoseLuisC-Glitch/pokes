using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>The pictures that can replace the professor: every Pokémon's front picture, and every trainer's front picture.</summary>
public static class IntroPictureSources
{
	/// <summary>Reads a compressed 64x64 picture of 16 colors and its compressed palette.</summary>
	public static IntroImage ReadCompressed(byte[] data, int spriteAddress, int paletteAddress)
	{
		if (spriteAddress < 0 || spriteAddress >= data.Length || paletteAddress < 0 || paletteAddress >= data.Length)
		{
			return null;
		}
		byte[] tiles = LZRun.Decompress(data, spriteAddress);
		if (tiles == null || tiles.Length < 2048)
		{
			return null;
		}
		if (tiles.Length > 2048)
		{
			tiles = tiles.Take(2048).ToArray();
		}
		byte[] palette = LZRun.Decompress(data, paletteAddress);
		if (palette == null || palette.Length < 32)
		{
			if (paletteAddress + 32 > data.Length)
			{
				return null;
			}
			palette = data.Skip(paletteAddress).Take(32).ToArray();
		}
		return new IntroImage(64, 64, IntroTiles.Decode4(tiles, 8, 8), IntroTiles.ReadPalette(palette, 0, 16));
	}

	private static int PointerAt(byte[] data, int address)
	{
		int value = IntroThumb.Word(data, address);
		if (value < 134217728 || value >= 167772160)
		{
			return -1;
		}
		return value - 134217728;
	}

	public static IReadOnlyList<IntroPictureChoice> Pokemon(IDataModel model)
	{
		List<IntroPictureChoice> result = new List<IntroPictureChoice>();
		try
		{
			IReadOnlyList<string> names = model.GetOptions(HardcodeTablesModel.GetSpeciesNameTable(model)) ?? new List<string>();
			byte[] data = model.RawData;
			ITableRun front = model.GetTable("graphics.pokemon.sprites.front");
			ITableRun palettes = model.GetTable("graphics.pokemon.palettes.normal");
			if (front != null && palettes != null)
			{
				int count = Math.Min(front.ElementCount, palettes.ElementCount);
				for (int i = 1; i < count; i++)
				{
					int index = i;
					result.Add(new IntroPictureChoice(NameOf(names, i), i, () => ReadCompressed(data, PointerAt(data, front.Start + index * front.ElementLength), PointerAt(data, palettes.Start + index * palettes.ElementLength))));
				}
				return result;
			}
			ModelTable stats = model.GetTableModel("data.pokemon.stats");
			if (stats != null && stats.Count > 0 && stats[0].HasField("frontPic") && stats[0].HasField("palette"))
			{
				for (int i2 = 1; i2 < stats.Count; i2++)
				{
					int index2 = i2;
					result.Add(new IntroPictureChoice(NameOf(names, i2), i2, () => ReadCompressed(model.RawData, stats[index2].GetAddress("frontPic"), stats[index2].GetAddress("palette"))));
				}
			}
		}
		catch (Exception)
		{
		}
		return result;
	}

	public static IReadOnlyList<IntroPictureChoice> Trainers(IDataModel model)
	{
		List<IntroPictureChoice> result = new List<IntroPictureChoice>();
		try
		{
			byte[] data = model.RawData;
			IReadOnlyList<string> names = model.GetOptions("graphics.trainers.sprites.front") ?? model.GetOptions("data.trainers.sprites") ?? new List<string>();
			ITableRun table = model.GetTable("graphics.trainers.sprites.front");
			if (table != null)
			{
				int paletteStart = table.Start + table.ElementCount * table.ElementLength;
				for (int i = 0; i < table.ElementCount; i++)
				{
					int index = i;
					result.Add(new IntroPictureChoice(TrainerName(names, i), i, () => ReadCompressed(data, PointerAt(data, table.Start + index * table.ElementLength), PointerAt(data, paletteStart + index * table.ElementLength))));
				}
				return result;
			}
			ModelTable pics = model.GetTableModel("data.trainers.sprites");
			if (pics == null)
			{
				return result;
			}
			for (int i2 = 0; i2 < pics.Count; i2++)
			{
				int index2 = i2;
				result.Add(new IntroPictureChoice(TrainerName(names, i2), i2, () =>
				{
					ModelArrayElement modelArrayElement = pics[index2].GetSubTable("front")?[0];
					return (modelArrayElement != null) ? ReadCompressed(model.RawData, modelArrayElement.GetAddress("sprite"), modelArrayElement.GetAddress("palette")) : null;
				}));
			}
		}
		catch (Exception)
		{
		}
		return result;
	}

	private static string NameOf(IReadOnlyList<string> names, int index)
	{
		if (index >= names.Count || string.IsNullOrWhiteSpace(names[index]))
		{
			return $"Pokémon {index}";
		}
		return names[index].Trim('"').Replace("\\sf", "♀").Replace("\\sm", "♂")
			.Trim();
	}

	private static string TrainerName(IReadOnlyList<string> names, int index)
	{
		if (index >= names.Count || string.IsNullOrWhiteSpace(names[index]))
		{
			return $"Trainer picture {index}";
		}
		return names[index].Trim('"');
	}
}
