using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class SortablePokemon : ViewModelCore, IPixelViewModel, INotifyPropertyChanged
{
	private readonly IList<string> filterTerms;

	private readonly List<int> extraIndices;

	private double spriteScale;

	private bool isFilteredOut;

	private bool selected;

	public int CanonicalIndex { get; }

	/// <summary>Expansion dex only: the national dex number this element stands for.</summary>
	public int DexNumber { get; set; }

	public IReadOnlyList<int> ExtraIndices => extraIndices;

	public short Transparent => -1;

	public int PixelWidth { get; }

	public int PixelHeight { get; }

	public short[] PixelData { get; }

	public double SpriteScale
	{
		get
		{
			return spriteScale;
		}
		set
		{
			Set(ref spriteScale, value, "SpriteScale");
		}
	}

	public string Name { get; }

	public bool IsFilteredOut
	{
		get
		{
			return isFilteredOut;
		}
		set
		{
			TryUpdate(ref isFilteredOut, value, "IsFilteredOut");
		}
	}

	public bool Selected
	{
		get
		{
			return selected;
		}
		set
		{
			TryUpdate(ref selected, value, "Selected");
		}
	}

	public SortablePokemon(IDataModel model, int index)
	{
		int[,] sprite;
		IReadOnlyList<short> palette;
		if (model.GetTable("graphics.pokemon.sprites.front") == null)
		{
			(sprite, palette) = ReadExpansionPicture(model, index);
		}
		else
		{
			ModelTable sprites = new ModelTable(model, model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "graphics.pokemon.sprites.front"));
			ModelTable palettes = new ModelTable(model, model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "graphics.pokemon.palettes.normal"));
			sprite = sprites[index].GetSprite(sprites[index].GetFieldName(0));
			palette = palettes[index].GetPalette(palettes[index].GetFieldName(0));
		}
		if (palette == null)
		{
			palette = TileViewModel.CreateDefaultPalette(16);
		}
		extraIndices = new List<int>();
		CanonicalIndex = index;
		PixelWidth = sprite?.GetLength(0) ?? 64;
		PixelHeight = sprite?.GetLength(1) ?? 64;
		PixelData = ((sprite != null) ? SpriteTool.Render(sprite, palette, 0, 0) : new short[4096]);
		SpriteScale = 1.0;
		filterTerms = GenerateFilterTerms(model, index);
		Name = filterTerms.FirstOrDefault();
	}

	/// <summary>The expansion keeps the picture in the species table ('frontPic' / 'palette'); its first 64x64 frame is the one shown.</summary>
	private static (int[,] sprite, IReadOnlyList<short> palette) ReadExpansionPicture(IDataModel model, int index)
	{
		try
		{
			ModelTable stats = model.GetTableModel("data.pokemon.stats");
			if (index <= 0 || stats == null || index >= stats.Count || !stats[index].HasField("frontPic") || !stats[index].HasField("palette"))
			{
				return (sprite: null, palette: null);
			}
			IntroImage image = IntroPictureSources.ReadCompressed(model.RawData, stats[index].GetAddress("frontPic"), stats[index].GetAddress("palette"));
			if (image == null)
			{
				return (sprite: null, palette: null);
			}
			return (sprite: image.Pixels(), palette: image.DisplayPalette());
		}
		catch (Exception)
		{
			return (sprite: null, palette: null);
		}
	}

	public void AddSource(int canonicalIndex)
	{
		extraIndices.Add(canonicalIndex);
	}

	public void MatchToFilter(string filter)
	{
		IsFilteredOut = false;
		if (filter == string.Empty)
		{
			return;
		}
		foreach (string filterTerm in filterTerms)
		{
			if (filterTerm.MatchesPartial(filter))
			{
				return;
			}
		}
		IsFilteredOut = true;
	}

	private static IList<string> GenerateFilterTerms(IDataModel model, int pokemonIndex)
	{
		List<string> terms = new List<string>();
		string nameTable = HardcodeTablesModel.GetSpeciesNameTable(model);
		ModelTable names = model.GetTableModel(nameTable);
		string name = string.Empty;
		if (names != null && pokemonIndex < names.Count)
		{
			string field = ((nameTable == "data.pokemon.names") ? names[pokemonIndex].GetFieldName(0) : "name");
			if (names[pokemonIndex].HasField(field))
			{
				name = names[pokemonIndex].GetStringValue(field);
			}
		}
		terms.Add(name);
		ITableRun statsTable = ReorderDex.GetTable(model, "data.pokemon.stats");
		if (statsTable != null && pokemonIndex < statsTable.ElementCount)
		{
			ModelTable stats = new ModelTable(model, statsTable.Start);
			terms.Add(stats[pokemonIndex].GetEnumValue("type1"));
			terms.Add(stats[pokemonIndex].GetEnumValue("type2"));
		}
		return terms;
	}
}
