using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class SpriteDecorator : IDataFormatDecorator, IDataFormat, IEquatable<IDataFormat>
{
	public IDataFormat OriginalFormat { get; }

	public IPixelViewModel Pixels { get; }

	public int CellWidth { get; }

	public int CellHeight { get; }

	public SpriteDecorator(IDataFormat inner, IPixelViewModel pixels, int cellWidth = 1, int cellHeight = 1)
	{
		OriginalFormat = inner;
		Pixels = pixels ?? new ReadonlyPixelViewModel(new SpriteFormat(4, cellWidth, cellHeight, string.Empty), new short[0], -1);
		CellWidth = cellWidth;
		CellHeight = cellHeight;
	}

	public static IPixelViewModel BuildSprite(IDataModel model, BlockmapRun run)
	{
		if (!IDataModelExtensions.EditorReleased)
		{
			return null;
		}
		if (run.PointerSources.IsNullOrEmpty())
		{
			return null;
		}
		int primarySource = run.PointerSources[0];
		int num = model.ReadPointer(primarySource + 4);
		int num2 = model.ReadPointer(primarySource + 8);
		int address1 = num;
		int address2 = num2;
		if (address1 < 0 || address2 < 0)
		{
			return null;
		}
		BlocksetModel blocks1 = new BlocksetModel(model, model.ReadPointer(primarySource + 4));
		BlocksetModel blocks2 = new BlocksetModel(model, model.ReadPointer(primarySource + 8));
		int maxUsedBlock = BlockmapRun.GetMaxUsedBlock(model, run.Start, run.BlockWidth, run.BlockHeight, run.PrimaryBlocks);
		int secondaryMax = BlockmapRun.GetMaxUsedBlock(model, run.Start, run.BlockWidth, run.BlockHeight, 1024) - run.PrimaryBlocks;
		byte[][] blocks3 = BlockmapRun.ReadBlocks(maxUsedBlock, secondaryMax, blocks1, blocks2);
		byte[][] blockAttributes = BlockmapRun.ReadBlockAttributes(maxUsedBlock, secondaryMax, blocks1, blocks2);
		int[][,] tiles = BlockmapRun.ReadTiles(blocks1, blocks2, run.PrimaryTiles);
		short[][] pals = BlockmapRun.ReadPalettes(blocks1, blocks2, run.PrimaryPalettes);
		if (tiles == null || pals == null)
		{
			return null;
		}
		IReadOnlyList<short>[] palettes = pals;
		List<IPixelViewModel> renders = BlockmapRun.CalculateBlockRenders(blocks3, blockAttributes, tiles, palettes).ToList();
		return BlockmapRun.RenderMap(model, run.Start, run.BlockWidth, run.BlockHeight, renders);
	}

	public static ReadonlyPixelViewModel BuildSprite(IDataModel model, ISpriteRun sprite, bool useTransparency = false, double scale = 1.0)
	{
		if (sprite == null)
		{
			return null;
		}
		if (sprite is ITilemapRun tilemap)
		{
			tilemap.FindMatchingTileset(model);
		}
		IPaletteRun paletteRun = sprite.FindRelatedPalettes(model).FirstOrDefault();
		return BuildSprite(model, sprite, paletteRun, useTransparency, scale);
	}

	public static ReadonlyPixelViewModel BuildSprite(IDataModel model, ISpriteRun sprite, int tableElementAddress, bool useTransparency = false, double scale = 1.0)
	{
		if (sprite == null)
		{
			return null;
		}
		if (sprite is ITilemapRun tilemap)
		{
			tilemap.FindMatchingTileset(model);
		}
		IPaletteRun paletteRun = sprite.FindRelatedPalettes(model, tableElementAddress).FirstOrDefault();
		return BuildSprite(model, sprite, paletteRun, useTransparency, scale);
	}

	public static ReadonlyPixelViewModel BuildSprite(IDataModel model, ISpriteRun sprite, IPaletteRun paletteRun, bool useTransparency = false, double scale = 1.0)
	{
		int[,] pixels = sprite.GetPixels(model, 0, -1);
		if (pixels == null)
		{
			return null;
		}
		IReadOnlyList<short> colors = paletteRun?.AllColors(model) ?? TileViewModel.CreateDefaultPalette((int)Math.Pow(2.0, sprite.SpriteFormat.BitsPerPixel));
		if ((colors.Count == 16) & useTransparency)
		{
			colors = SpriteTool.CreatePaletteWithUniqueTransparentColor(colors);
		}
		short[] imageData = SpriteTool.Render(pixels, colors, paletteRun?.PaletteFormat.InitialBlankPages ?? 0, 0);
		return new ReadonlyPixelViewModel(sprite.SpriteFormat, imageData, (short)(useTransparency ? colors[0] : (-1)))
		{
			SpriteScale = scale
		};
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is SpriteDecorator sprite))
		{
			return false;
		}
		if (sprite.OriginalFormat.Equals(OriginalFormat) && sprite.CellWidth == CellWidth)
		{
			return sprite.CellHeight == CellHeight;
		}
		return false;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
