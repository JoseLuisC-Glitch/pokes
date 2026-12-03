using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>The animation is described by fields of the pokemon table (pokeemerald-expansion, and CUBE).</summary>
public sealed class SpeciesTableLayout : PokemonAnimationLayout
{
	public const string AnimIdField = "frontAnimId";

	public const string DelayField = "frontAnimDelay";

	public const string FramesField = "frontAnimFrames";

	public const string PictureField = "frontPic";

	public const string PaletteField = "palette";

	private readonly ITableRun table;

	private SpeciesTableLayout(ITableRun table)
	{
		this.table = table;
	}

	public static SpeciesTableLayout TryCreate(IDataModel model)
	{
		ITableRun run = model.GetTable("data.pokemon.stats");
		if (run == null)
		{
			return null;
		}
		IReadOnlyList<ArrayRunElementSegment> names = run.ElementContent;
		string[] array = new string[5] { "frontAnimId", "frontAnimDelay", "frontAnimFrames", "frontPic", "palette" };
		foreach (string field in array)
		{
			if (!names.Any((ArrayRunElementSegment segment) => segment.Name == field))
			{
				return null;
			}
		}
		return new SpeciesTableLayout(run);
	}

	public override bool TryReadInputs(IDataModel model, int species, out PokemonAnimationInputs inputs)
	{
		inputs = default;
		if (species < 0 || species >= table.ElementCount)
		{
			return false;
		}
		ModelArrayElement element = new ModelTable(model, table)[species];
		inputs = new PokemonAnimationInputs(element.GetValue("frontAnimId"), element.GetValue("frontAnimDelay"), element.GetAddress("frontAnimFrames"));
		return true;
	}

	public override PokemonAnimationSource Read(IDataModel model, int species, IReadOnlyList<short> hmaPaletteOverride)
	{
		if (species < 0 || species >= table.ElementCount)
		{
			return null;
		}
		ModelArrayElement element = new ModelTable(model, table)[species];
		int[,] pixels = element.GetSprite("frontPic");
		if (pixels == null)
		{
			return null;
		}
		byte[][] images = PokemonAnimationSource.SplitFrames(pixels);
		if (images == null)
		{
			return null;
		}
		IReadOnlyList<short> palette = hmaPaletteOverride ?? element.GetPalette("palette");
		if (palette == null || palette.Count < 16)
		{
			return null;
		}
		return new PokemonAnimationSource
		{
			Images = images,
			Palette = PokemonAnimationSource.ToGbaPalette(palette),
			AnimId = element.GetValue("frontAnimId"),
			Delay = element.GetValue("frontAnimDelay"),
			Frames = PokemonAnimationSource.ReadFrameCommands(model, element.GetAddress("frontAnimFrames"))
		};
	}

	public override int FrontPictureAddress(IDataModel model, int species)
	{
		return PokemonAnimationLayout.FieldAddress(table, species, "frontPic");
	}

	public override int FramesFieldAddress(IDataModel model, int species)
	{
		return PokemonAnimationLayout.FieldAddress(table, species, "frontAnimFrames");
	}
}
