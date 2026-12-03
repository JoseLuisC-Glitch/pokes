using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>
/// Where a ROM keeps what the front animation of a species needs: the picture sheet, the palette, the movement id, the delay and the frame commands.
/// There are two layouts:
///
///   <see cref="T:HavenSoft.HexManiac.Core.Models.PokemonAnimations.SpeciesTableLayout" />    pokeemerald-expansion (and CUBE): everything is a field of the pokemon table (frontAnimId, frontAnimDelay, frontAnimFrames, frontPic, palette)
///   <see cref="T:HavenSoft.HexManiac.Core.Models.PokemonAnimations.SeparateTablesLayout" />  the unedited games (vanilla Emerald and its translations): every piece is a table of its own, with one row per species
///                                       (graphics.pokemon.sprites.front, graphics.pokemon.palettes.normal, graphics.pokemon.animations.front/.frames/.delay)
///
/// <see cref="M:HavenSoft.HexManiac.Core.Models.PokemonAnimations.PokemonAnimationLayout.Find(HavenSoft.HexManiac.Core.Models.IDataModel)" /> tells which one a ROM has (or null: no preview). It only looks at the table lists, so it is cheap, but it belongs where the table tool
/// builds a view or the preview builds a picture, never in a per-cell path.
/// </summary>
public abstract class PokemonAnimationLayout
{
	/// <summary>How many pictures the animation uses: the sheet of a front sprite holds two.</summary>
	public const int PicturesPerSheet = 2;

	/// <summary>Which layout the ROM has, or null if its metadata does not describe the animation of a species.</summary>
	public static PokemonAnimationLayout Find(IDataModel model)
	{
		if (model == null)
		{
			return null;
		}
		return (PokemonAnimationLayout)(((object)SpeciesTableLayout.TryCreate(model)) ?? ((object)SeparateTablesLayout.TryCreate(model)));
	}

	/// <summary>Everything but the pictures. False if the species has no animation data in this ROM.</summary>
	public abstract bool TryReadInputs(IDataModel model, int species, out PokemonAnimationInputs inputs);

	/// <summary>The animation of the species, with its pictures and palette. Null if something is missing or not readable.</summary>
	public abstract PokemonAnimationSource Read(IDataModel model, int species, IReadOnlyList<short> hmaPaletteOverride);

	/// <summary>The address of the pointer to the species' front sprite sheet (the table tool's sprite view is found by it, and knows which palette is selected).</summary>
	public abstract int FrontPictureAddress(IDataModel model, int species);

	/// <summary>The address of the frame commands field of the species (what <see cref="P:HavenSoft.HexManiac.Core.Models.PokemonAnimations.PokemonAnimationInputs.FramesAddress" /> is read from), or -1.</summary>
	public abstract int FramesFieldAddress(IDataModel model, int species);

	/// <summary>The address of a field of one table row, or -1 if the table has no such field.</summary>
	public static int FieldAddress(ITableRun table, int row, string field)
	{
		if (table == null || row < 0 || row >= table.ElementCount || field == null)
		{
			return -1;
		}
		int offset = 0;
		foreach (ArrayRunElementSegment segment in table.ElementContent)
		{
			if (segment.Name == field)
			{
				return table.Start + table.ElementLength * row + offset;
			}
			offset += segment.Length;
		}
		return -1;
	}

	/// <summary>
	/// The row of a table that holds a species. Tables that are one shorter than the species list (the movement ids and delays start with species 1)
	/// carry that in their length (data.pokemon.names-1): row 0 is species 1.
	/// </summary>
	public static int RowOfSpecies(ITableRun table, int species)
	{
		int margin = (table as ArrayRun)?.ParentOffset.BeginningMargin ?? 0;
		return species + margin;
	}

	/// <summary>The species a row of such a table belongs to (the opposite of <see cref="M:HavenSoft.HexManiac.Core.Models.PokemonAnimations.PokemonAnimationLayout.RowOfSpecies(HavenSoft.HexManiac.Core.Models.Runs.ITableRun,System.Int32)" />).</summary>
	public static int SpeciesOfRow(ITableRun table, int row)
	{
		int margin = (table as ArrayRun)?.ParentOffset.BeginningMargin ?? 0;
		return row - margin;
	}

	/// <summary>The name of the first field of this kind, or null. A field with the preferred name wins, so a table with more than one such field is read at the right one.</summary>
	public static string FieldNamed(ITableRun table, string preferred, Func<ArrayRunElementSegment, bool> isKind)
	{
		if (table == null)
		{
			return null;
		}
		ArrayRunElementSegment named = table.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == preferred && isKind(segment));
		if (named != null)
		{
			return named.Name;
		}
		return table.ElementContent.FirstOrDefault(isKind)?.Name;
	}

	public static bool IsPointer(ArrayRunElementSegment segment)
	{
		if (!(segment is ArrayRunPointerSegment))
		{
			return segment.Type == ElementContentType.Pointer;
		}
		return true;
	}

	public static bool IsNumber(ArrayRunElementSegment segment)
	{
		if (segment.Type == ElementContentType.Integer && segment.Length >= 1 && segment.Length <= 4 && !(segment is ArrayRunTupleSegment))
		{
			return !(segment is ArrayRunCalculatedSegment);
		}
		return false;
	}

	/// <summary>
	/// The pictures of a front sprite: two 64x64 pictures of palette indexes. They are in one sheet 64 wide and 128 tall (a sprite format with 8x16 tiles),
	/// or, when the format is only 8x8 tiles big (the unedited games), they are the first two pages of the sprite.
	/// </summary>
	public static byte[][] ReadPictures(IDataModel model, ITableRun table, int row, string pointerField)
	{
		int pointerAddress = FieldAddress(table, row, pointerField);
		if (pointerAddress < 0)
		{
			return null;
		}
		ISpriteRun run = FindSpriteRun(model, table, pointerField, pointerAddress);
		if (run == null)
		{
			return null;
		}
		List<byte[]> pictures = new List<byte[]>();
		int pages = Math.Max(1, Math.Min(run.Pages, 4));
		for (int page = 0; page < pages; page++)
		{
			if (pictures.Count >= 2)
			{
				break;
			}
			int[,] pixels = run.GetPixels(model, page, row);
			if (pixels == null)
			{
				break;
			}
			byte[][] split = PokemonAnimationSource.SplitFrames(pixels);
			if (split == null)
			{
				break;
			}
			byte[][] array = split;
			foreach (byte[] picture in array)
			{
				if (pictures.Count < 2)
				{
					pictures.Add(picture);
				}
			}
		}
		if (pictures.Count != 0)
		{
			return pictures.ToArray();
		}
		return null;
	}

	private static ISpriteRun FindSpriteRun(IDataModel model, ITableRun table, string pointerField, int pointerAddress)
	{
		int destination = model.ReadPointer(pointerAddress);
		if (destination < 0 || destination >= model.Count)
		{
			return null;
		}
		if (model.GetNextRun(destination) is ISpriteRun existing && existing.Start == destination)
		{
			return existing;
		}
		if (!(table.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == pointerField) is ArrayRunPointerSegment pointerSegment))
		{
			return null;
		}
		IFormattedRun temporary = new NoInfoRun(destination, new SortedSpan<int>(pointerAddress));
		model.FormatRunFactory.GetStrategy(pointerSegment.InnerFormat).TryParseData(model, string.Empty, destination, ref temporary);
		return temporary as ISpriteRun;
	}

	/// <summary>The 16 colours (HexManiac's colour order) a pointer field of a table row leads to, or null.</summary>
	public static IReadOnlyList<short> ReadPalette(IDataModel model, ITableRun table, int row, string pointerField)
	{
		int pointerAddress = FieldAddress(table, row, pointerField);
		if (pointerAddress < 0)
		{
			return null;
		}
		int destination = model.ReadPointer(pointerAddress);
		if (destination < 0 || destination >= model.Count)
		{
			return null;
		}
		IPaletteRun run = model.GetNextRun(destination) as IPaletteRun;
		if (run == null || run.Start != destination)
		{
			if (!(table.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == pointerField) is ArrayRunPointerSegment pointerSegment))
			{
				return null;
			}
			IFormattedRun temporary = new NoInfoRun(destination, new SortedSpan<int>(pointerAddress));
			model.FormatRunFactory.GetStrategy(pointerSegment.InnerFormat).TryParseData(model, string.Empty, destination, ref temporary);
			run = temporary as IPaletteRun;
		}
		return run?.GetPalette(model, 0);
	}

	/// <summary>An unsigned number field of a table row, or -1.</summary>
	public static int ReadNumber(IDataModel model, ITableRun table, int row, string field)
	{
		int address = FieldAddress(table, row, field);
		if (address < 0)
		{
			return -1;
		}
		ArrayRunElementSegment segment = table.ElementContent.First((ArrayRunElementSegment s) => s.Name == field);
		if (address + segment.Length > model.Count)
		{
			return -1;
		}
		return model.ReadMultiByteValue(address, segment.Length);
	}
}
