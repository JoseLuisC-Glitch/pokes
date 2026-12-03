using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>
/// The animation is described by tables of its own, one row per species: the unedited games. HexManiac's default metadata of Pokemon Emerald names them
/// graphics.pokemon.sprites.front (sprite sheet), graphics.pokemon.palettes.normal (palette), graphics.pokemon.animations.front (movement id, starts at species 1),
/// graphics.pokemon.animations.frames (frame commands) and graphics.pokemon.animations.delay (starts at species 1; optional, no delay without it).
/// </summary>
public sealed class SeparateTablesLayout : PokemonAnimationLayout
{
	public const string DelayTableName = "graphics.pokemon.animations.delay";

	public const string AnimIdTableName = "graphics.pokemon.animations.front";

	public const string FramesTableName = "graphics.pokemon.animations.frames";

	/// <summary>
	/// The species whose sprite the Emerald games never start the second picture of (HasTwoFramesAnimation): Unown shows letters and Spinda spots,
	/// Castform and Deoxys use their sheets for their forms. Their frame lists are not what the game plays.
	/// The numbers are the species numbers of the games (include/constants/species.h of pokeemerald): the code of the game compares with these constants.
	/// </summary>
	public static readonly IReadOnlyList<int> SingleFrameSpeciesOfEmerald = new int[4] { 201, 308, 385, 410 };

	private readonly ITableRun pictures;

	private readonly ITableRun palettes;

	private readonly ITableRun ids;

	private readonly ITableRun frames;

	private readonly ITableRun delays;

	private readonly string pictureField;

	private readonly string paletteField;

	private readonly string idField;

	private readonly string framesField;

	private readonly string delayField;

	private readonly bool singleFrameSpecies;

	/// <summary>The name of the field of the front sprite table that leads to the sheet. The preview is shown under it.</summary>
	public string PictureFieldName => pictureField;

	private SeparateTablesLayout(IDataModel model, ITableRun pictures, ITableRun palettes, ITableRun ids, ITableRun frames, ITableRun delays)
	{
		this.pictures = pictures;
		this.palettes = palettes;
		this.ids = ids;
		this.frames = frames;
		this.delays = delays;
		pictureField = PokemonAnimationLayout.FieldNamed(pictures, "sprite", PokemonAnimationLayout.IsPointer);
		paletteField = PokemonAnimationLayout.FieldNamed(palettes, "palette", PokemonAnimationLayout.IsPointer);
		idField = PokemonAnimationLayout.FieldNamed(ids, "index", PokemonAnimationLayout.IsNumber);
		framesField = PokemonAnimationLayout.FieldNamed(frames, "data", PokemonAnimationLayout.IsPointer);
		delayField = PokemonAnimationLayout.FieldNamed(delays, "delay", PokemonAnimationLayout.IsNumber);
		singleFrameSpecies = (model.GetGameCode() ?? string.Empty).StartsWith("BPE", StringComparison.Ordinal);
	}

	public static SeparateTablesLayout TryCreate(IDataModel model)
	{
		ITableRun pictures = model.GetTable("graphics.pokemon.sprites.front");
		ITableRun palettes = model.GetTable("graphics.pokemon.palettes.normal");
		ITableRun ids = model.GetTable("graphics.pokemon.animations.front");
		ITableRun frames = model.GetTable("graphics.pokemon.animations.frames");
		if (pictures == null || palettes == null || ids == null || frames == null)
		{
			return null;
		}
		ITableRun delays = model.GetTable("graphics.pokemon.animations.delay");
		SeparateTablesLayout layout = new SeparateTablesLayout(model, pictures, palettes, ids, frames, delays);
		if (layout.pictureField == null || layout.paletteField == null || layout.idField == null || layout.framesField == null)
		{
			return null;
		}
		if (delays != null && layout.delayField == null)
		{
			layout = new SeparateTablesLayout(model, pictures, palettes, ids, frames, null);
		}
		return layout;
	}

	/// <summary>True for the front sprite table of this layout: the table whose rows the preview is attached to.</summary>
	public bool IsPictureTable(ITableRun table)
	{
		if (table != pictures)
		{
			if (table != null && pictures != null)
			{
				return table.Start == pictures.Start;
			}
			return false;
		}
		return true;
	}

	public override bool TryReadInputs(IDataModel model, int species, out PokemonAnimationInputs inputs)
	{
		inputs = default;
		int idRow = PokemonAnimationLayout.RowOfSpecies(ids, species);
		int framesRow = PokemonAnimationLayout.RowOfSpecies(frames, species);
		if (idRow < 0 || idRow >= ids.ElementCount || framesRow < 0 || framesRow >= frames.ElementCount)
		{
			return false;
		}
		int delay = 0;
		int delayRow = ((delays == null) ? (-1) : PokemonAnimationLayout.RowOfSpecies(delays, species));
		if (delayRow >= 0 && delayRow < delays.ElementCount)
		{
			delay = Math.Max(0, PokemonAnimationLayout.ReadNumber(model, delays, delayRow, delayField));
		}
		int framesAddress = PokemonAnimationLayout.FieldAddress(frames, framesRow, framesField);
		inputs = new PokemonAnimationInputs(PokemonAnimationLayout.ReadNumber(model, ids, idRow, idField), delay, (framesAddress < 0) ? (-1) : model.ReadPointer(framesAddress));
		return true;
	}

	public override PokemonAnimationSource Read(IDataModel model, int species, IReadOnlyList<short> hmaPaletteOverride)
	{
		if (!TryReadInputs(model, species, out var inputs))
		{
			return null;
		}
		int pictureRow = PokemonAnimationLayout.RowOfSpecies(pictures, species);
		int paletteRow = PokemonAnimationLayout.RowOfSpecies(palettes, species);
		if (pictureRow < 0 || pictureRow >= pictures.ElementCount || paletteRow < 0 || paletteRow >= palettes.ElementCount)
		{
			return null;
		}
		byte[][] images = PokemonAnimationLayout.ReadPictures(model, pictures, pictureRow, pictureField);
		if (images == null)
		{
			return null;
		}
		IReadOnlyList<short> palette = hmaPaletteOverride ?? PokemonAnimationLayout.ReadPalette(model, palettes, paletteRow, paletteField);
		if (palette == null || palette.Count < 16)
		{
			return null;
		}
		return new PokemonAnimationSource
		{
			Images = images,
			Palette = PokemonAnimationSource.ToGbaPalette(palette),
			AnimId = inputs.AnimId,
			Delay = inputs.Delay,
			Frames = (StartsSecondPicture(species) ? PokemonAnimationSource.ReadFrameCommands(model, inputs.FramesAddress) : null)
		};
	}

	/// <summary>False for the species the game never shows the second picture of.</summary>
	public bool StartsSecondPicture(int species)
	{
		if (singleFrameSpecies)
		{
			return !SingleFrameSpeciesOfEmerald.Contains(species);
		}
		return true;
	}

	public override int FrontPictureAddress(IDataModel model, int species)
	{
		return PokemonAnimationLayout.FieldAddress(pictures, PokemonAnimationLayout.RowOfSpecies(pictures, species), pictureField);
	}

	public override int FramesFieldAddress(IDataModel model, int species)
	{
		return PokemonAnimationLayout.FieldAddress(frames, PokemonAnimationLayout.RowOfSpecies(frames, species), framesField);
	}
}
