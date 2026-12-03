using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The field effects of a game: the objects that grass, water, sand, dust and shadows are made of, found in a table of sprite templates
/// (<c>graphics.overworld.fieldeffects</c>, in unedited games and older tomls <c>graphics.overworld.sprites2</c>).
/// A sprite template is { tileTag, paletteTag, oam, anims, images, affineAnims, callback }: this class reads the parts a picture needs
/// and resolves the palette through the tag the way the game does (the general field effect palettes, the palettes of the effect's own, or an overworld object's).
/// </summary>
public static class FieldEffects
{
	public const string FriendlyName = "Field Effects";

	public const string TableName = "graphics.overworld.fieldeffects";

	public const string LegacyTableName = "graphics.overworld.sprites2";

	public const string NameListName = "fieldeffectobjects";

	public const string GeneralPalettesTable = "graphics.overworld.palettes2";

	/// <summary>The palette tag that means "no palette": the effect is drawn with the palette of the object it belongs to.</summary>
	public const int NoTag = 65535;

	private const int TemplateLength = 24;

	private const int OamOffset = 4;

	private const int ImagesOffset = 12;

	/// <summary>The names of the 37 field effect objects of pokeemerald (FLDEFFOBJ_SHADOW_S ...), in order.</summary>
	private static readonly string[] VanillaEmeraldNames = new string[37]
	{
		"SHADOW_S", "SHADOW_M", "SHADOW_L", "SHADOW_XL", "TALL_GRASS", "RIPPLE", "ASH", "SURF_BLOB", "ARROW", "GROUND_IMPACT_DUST",
		"JUMP_TALL_GRASS", "SAND_FOOTPRINTS", "JUMP_BIG_SPLASH", "SPLASH", "JUMP_SMALL_SPLASH", "LONG_GRASS", "JUMP_LONG_GRASS", "UNUSED_GRASS", "UNUSED_GRASS_2", "UNUSED_SAND",
		"WATER_SURFACING", "REFLECTION_DISTORTION", "SPARKLE", "DEEP_SAND_FOOTPRINTS", "TREE_DISGUISE", "MOUNTAIN_DISGUISE", "BIRD", "BIKE_TIRE_TRACKS", "SAND_DISGUISE", "SAND_PILE",
		"SHORT_GRASS", "HOT_SPRINGS_WATER", "ASH_PUFF", "ASH_LAUNCH", "BUBBLES", "SMALL_SPARKLE", "RAYQUAZA"
	};

	public static bool IsFieldEffectTable(string tableName)
	{
		if (!string.Equals(tableName, "graphics.overworld.fieldeffects", StringComparison.OrdinalIgnoreCase))
		{
			return string.Equals(tableName, "graphics.overworld.sprites2", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	/// <summary>The name the model knows the table by, or null if the game has no such table.</summary>
	public static string FindTableName(IDataModel model)
	{
		if (model == null)
		{
			return null;
		}
		string[] array = new string[2] { "graphics.overworld.fieldeffects", "graphics.overworld.sprites2" };
		foreach (string name in array)
		{
			if (FindTable(model, name) != null)
			{
				return name;
			}
		}
		return null;
	}

	public static ITableRun FindTable(IDataModel model)
	{
		string name = FindTableName(model);
		if (name != null)
		{
			return FindTable(model, name);
		}
		return null;
	}

	public static bool IsSupported(IDataModel model)
	{
		return FindTableName(model) != null;
	}

	/// <summary>The table with this anchor, but only if it really starts there: the 'next run' of a missing anchor is not that table.</summary>
	private static ITableRun FindTable(IDataModel model, string anchor)
	{
		int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, anchor);
		if (address < 0)
		{
			return null;
		}
		if (!(model.GetNextRun(address) is ITableRun run) || run.Start != address)
		{
			return null;
		}
		return run;
	}

	/// <summary>The name of an effect: the table's own names if it has any, otherwise the list of field effect names, otherwise empty.</summary>
	public static string NameOf(IDataModel model, int index)
	{
		string tableName = FindTableName(model);
		if (tableName == null || index < 0)
		{
			return string.Empty;
		}
		IReadOnlyList<string> names = model.GetOptions(tableName);
		if (names != null && index < names.Count && !string.IsNullOrEmpty(names[index]) && names[index] != index.ToString())
		{
			return names[index];
		}
		if (model.TryGetList("fieldeffectobjects", out ValidationList list) && index < list.Count && !string.IsNullOrEmpty(list[index]))
		{
			return list[index];
		}
		if (Count(model) == VanillaEmeraldNames.Length && index < VanillaEmeraldNames.Length)
		{
			return VanillaEmeraldNames[index];
		}
		return string.Empty;
	}

	public static int Count(IDataModel model)
	{
		return FindTable(model)?.ElementCount ?? 0;
	}

	/// <summary>The size in pixels of one frame of an effect, from its template's OAM data: (0, 0) if the game has no such effect or its template has no usable OAM data. Cheap: nothing is drawn.</summary>
	public static (int width, int height) FrameSize(IDataModel model, int index)
	{
		ITableRun table = FindTable(model);
		if (table == null || index < 0 || index >= table.ElementCount)
		{
			return (width: 0, height: 0);
		}
		int template = TemplateAddress(model, table, index);
		if (template < 0 || template + 24 > model.Count)
		{
			return (width: 0, height: 0);
		}
		return ReadOamSize(model, template);
	}

	private static (int width, int height) ReadOamSize(IDataModel model, int template)
	{
		int oam = model.ReadPointer(template + 4);
		if (oam < 0 || oam + 4 > model.Count)
		{
			return (width: 0, height: 0);
		}
		if (!OverworldSpriteListRun.TryGetOamSize(model.ReadMultiByteValue(oam, 2), model.ReadMultiByteValue(oam + 2, 2), out var width, out var height))
		{
			return (width: 0, height: 0);
		}
		return (width: width, height: height);
	}

	/// <summary>Everything the picture and the info box need to know about one field effect. Null if the game has no such effect.</summary>
	public static FieldEffectInfo Describe(IDataModel model, int index)
	{
		ITableRun table = FindTable(model);
		if (table == null || index < 0 || index >= table.ElementCount)
		{
			return null;
		}
		string name = NameOf(model, index);
		int template = TemplateAddress(model, table, index);
		if (template < 0 || template + 24 > model.Count)
		{
			return new FieldEffectInfo
			{
				Index = index,
				Name = name
			};
		}
		int tileTag = model.ReadMultiByteValue(template, 2);
		int paletteTag = model.ReadMultiByteValue(template + 2, 2);
		(int width, int height) tuple = ReadOamSize(model, template);
		int width = tuple.width;
		int height = tuple.height;
		OverworldSpriteListRun list = null;
		int images = model.ReadPointer(template + 12);
		if (images >= 0 && images < model.Count && model.GetNextRun(images) is OverworldSpriteListRun found && found.Start == images)
		{
			list = found;
		}
		int frames = 0;
		if (list != null)
		{
			int pageWidth = list.SpriteFormat.TileWidth * 8;
			int stackHeight = list.SpriteFormat.TileHeight * 8;
			if (width == 0 || height == 0)
			{
				int num = stackHeight;
				width = pageWidth;
				height = num;
			}
			frames = ((list.Pages > 1) ? list.Pages : ((height <= 0 || stackHeight % height != 0) ? 1 : Math.Max(1, stackHeight / height)));
		}
		FieldEffectPalette palette = null;
		if (list != null)
		{
			palette = FindPalette(model, paletteTag, list.PaletteHint);
			if (palette == null)
			{
				palette = PreviewPalette(model, list, paletteTag);
			}
		}
		return new FieldEffectInfo
		{
			Index = index,
			Name = name,
			Template = template,
			TileTag = tileTag,
			PaletteTag = paletteTag,
			Width = width,
			Height = height,
			FrameCount = frames,
			List = list,
			Palette = palette
		};
	}

	private static int TemplateAddress(IDataModel model, ITableRun table, int index)
	{
		int row = table.Start + table.ElementLength * index;
		if (table.ElementLength == 4 && table.ElementContent.Count > 0 && table.ElementContent[0].Type == ElementContentType.Pointer)
		{
			return model.ReadPointer(row);
		}
		return row;
	}

	/// <summary>
	/// The palette the game loads for this tag: the first of the palette tables the list of frames names (its hint), then the usual ones, with an element whose id is the tag.
	/// Returns null for the 'no tag' tag and for a tag nobody lists.
	/// </summary>
	public static FieldEffectPalette FindPalette(IDataModel model, int tag, string hint = null)
	{
		if (tag < 0 || tag == 65535)
		{
			return null;
		}
		foreach (string tableName in PaletteTableNames(model, hint))
		{
			ITableRun table = FindTable(model, tableName);
			if (table == null)
			{
				continue;
			}
			int keyOffset = OffsetOf(table, (ArrayRunElementSegment segment) => segment.Name == "id");
			int pointerOffset = OffsetOf(table, (ArrayRunElementSegment segment) => segment is ArrayRunPointerSegment);
			if (keyOffset < 0 || pointerOffset < 0)
			{
				continue;
			}
			for (int i = 0; i < table.ElementCount; i++)
			{
				int row = table.Start + table.ElementLength * i;
				if (model.ReadMultiByteValue(row + keyOffset, 2) == tag)
				{
					int address = model.ReadPointer(row + pointerOffset);
					if (model.GetNextRun(address) is IPaletteRun run && run.Start == address)
					{
						return new FieldEffectPalette
						{
							Tag = tag,
							TableName = tableName,
							Index = i,
							Address = address,
							Colors = run.GetPalette(model, 0),
							Title = TitleOf(tableName, tag)
						};
					}
				}
			}
		}
		return null;
	}

	/// <summary>An effect without a palette tag is drawn with whatever palette its object has. The pictures use the palette HexManiac picks for them: say which.</summary>
	private static FieldEffectPalette PreviewPalette(IDataModel model, OverworldSpriteListRun list, int tag)
	{
		IPaletteRun run = list.FindRelatedPalettes(model).FirstOrDefault();
		if (run == null)
		{
			return null;
		}
		foreach (int source in run.PointerSources ?? SortedSpan<int>.None)
		{
			if (model.GetNextRun(source) is ITableRun table)
			{
				string tableName = model.GetAnchorFromAddress(-1, table.Start);
				if (!string.IsNullOrEmpty(tableName))
				{
					return new FieldEffectPalette
					{
						Tag = tag,
						TableName = tableName,
						Index = table.ConvertByteOffsetToArrayOffset(source).ElementIndex,
						Address = run.Start,
						Colors = run.GetPalette(model, 0),
						IsPreviewOnly = true,
						Title = TitleOf(tableName, tag)
					};
				}
			}
		}
		return null;
	}

	private static IEnumerable<string> PaletteTableNames(IDataModel model, string hint)
	{
		HashSet<string> seen = new HashSet<string>();
		string[] array;
		if (!string.IsNullOrEmpty(hint))
		{
			string tables = (hint.Contains(':') ? hint.Substring(0, hint.IndexOf(':')) : hint);
			array = tables.Split(',');
			foreach (string name in array)
			{
				if (name.Length > 0 && seen.Add(name))
				{
					yield return name;
				}
			}
		}
		array = new string[2] { "graphics.overworld.palettes2", "graphics.overworld.palettes" };
		foreach (string name2 in array)
		{
			if (seen.Add(name2))
			{
				yield return name2;
			}
		}
	}

	private static int OffsetOf(ITableRun table, Func<ArrayRunElementSegment, bool> choose)
	{
		int offset = 0;
		foreach (ArrayRunElementSegment segment in table.ElementContent)
		{
			if (choose(segment))
			{
				return offset;
			}
			offset += segment.Length;
		}
		return -1;
	}

	private static string TitleOf(string tableName, int tag)
	{
		string tail = tableName.Substring(tableName.LastIndexOf('.') + 1);
		if (tableName == "graphics.overworld.palettes2")
		{
			return "general field effect palette";
		}
		if (tableName == "graphics.overworld.palettes")
		{
			return "overworld object palette";
		}
		return tail + " palette";
	}

	/// <summary>The sixteen colours as a strip of sixteen squares (scale is the size of a square).</summary>
	public static IPixelViewModel CreatePaletteStrip(IReadOnlyList<short> colors, double scale = 12.0)
	{
		short[] data = new short[16];
		for (int i = 0; i < data.Length; i++)
		{
			data[i] = (short)((colors != null && i < colors.Count) ? colors[i] : 0);
		}
		return new ReadonlyPixelViewModel(16, 1, data, -1)
		{
			SpriteScale = scale
		};
	}

	/// <summary>
	/// Every frame of an effect, drawn with the palette the game would use (colour 0 see-through). A sheet with the frames stacked is cut into frames.
	/// An effect without pictures has no frames.
	/// </summary>
	public static IReadOnlyList<IPixelViewModel> RenderFrames(IDataModel model, int index, double scale = 1.0)
	{
		FieldEffectInfo info = Describe(model, index);
		if (info != null)
		{
			return RenderFrames(model, info, scale);
		}
		return new IPixelViewModel[0];
	}

	public static IReadOnlyList<IPixelViewModel> RenderFrames(IDataModel model, FieldEffectInfo info, double scale = 1.0)
	{
		List<IPixelViewModel> frames = new List<IPixelViewModel>();
		OverworldSpriteListRun list = info?.List;
		if (list == null)
		{
			return frames;
		}
		IReadOnlyList<short> colors = info.Palette?.Colors;
		if (colors == null || colors.Count == 0)
		{
			colors = TileViewModel.CreateDefaultPalette(16);
		}
		if (colors.Count == 16)
		{
			colors = SpriteTool.CreatePaletteWithUniqueTransparentColor(colors);
		}
		int frameWidth = list.SpriteFormat.TileWidth * 8;
		int frameHeight = ((info.Height > 0 && info.Width == frameWidth) ? info.Height : (list.SpriteFormat.TileHeight * 8));
		for (int page = 0; page < list.Pages; page++)
		{
			int[,] pixels = list.GetPixels(model, page, -1);
			if (pixels == null)
			{
				continue;
			}
			for (int top = 0; top + frameHeight <= pixels.GetLength(1); top += frameHeight)
			{
				if (frames.Count >= 64)
				{
					break;
				}
				int[,] frame = ((top == 0 && frameHeight == pixels.GetLength(1)) ? pixels : Cut(pixels, top, frameHeight));
				frames.Add(new ReadonlyPixelViewModel(frameWidth, frameHeight, SpriteTool.Render(frame, colors, 0, 0), colors[0])
				{
					SpriteScale = scale
				});
			}
		}
		return frames;
	}

	private static int[,] Cut(int[,] pixels, int top, int height)
	{
		int width = pixels.GetLength(0);
		int[,] result = new int[width, height];
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				result[x, y] = pixels[x, top + y];
			}
		}
		return result;
	}

	/// <summary>The picture a button or a gallery shows for the effect: its first frame. Null if the effect has no picture.</summary>
	public static IPixelViewModel RenderFirstFrame(IDataModel model, int index)
	{
		return RenderFrames(model, index).FirstOrDefault();
	}
}
