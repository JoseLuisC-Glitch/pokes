using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HexManiac.Core.Models.Runs.Sprites;

public class BlocksetModel
{
	private readonly IDataModel model;

	private readonly int address;

	private readonly int primaryBlocks;

	private readonly int primaryTiles;

	private readonly int primaryPalettes;

	private readonly int attributeOffset;

	public int PrimaryBlocks => primaryBlocks;

	public int BytesPerAttribute { get; }

	public int Start => address;

	public bool IsCompressed => Read(0) == 1;

	public bool IsSecondary => Read(1) == 1;

	public BlocksetModel(IDataModel model, int address)
	{
		this.model = model;
		this.address = address;
		if (model.IsFRLG())
		{
			primaryBlocks = 640;
			primaryTiles = 640;
			primaryPalettes = 7;
			attributeOffset = 20;
			BytesPerAttribute = 4;
		}
		else
		{
			primaryBlocks = 512;
			primaryTiles = 512;
			primaryPalettes = 6;
			attributeOffset = 16;
			BytesPerAttribute = 2;
		}
	}

	private int Read(int offset)
	{
		return model[address + offset];
	}

	private int ReadPointer(int offset)
	{
		return model.ReadPointer(address + offset);
	}

	public int[][,] ReadTiles()
	{
		if (!IsCompressed)
		{
			return ReadUncompressedTiles();
		}
		int start = ReadPointer(4);
		if (start < 0 || start > model.Count)
		{
			return null;
		}
		IFormattedRun existingRun = model.GetNextRun(start);
		if (existingRun is NoInfoRun && existingRun.Start == start)
		{
			LzTilesetRun formatRun = new LzTilesetRun(new TilesetFormat(4, null), model, start);
			bool conflict = false;
			IFormattedRun nextRun = model.GetNextRun(start + 1);
			while (nextRun.Start < formatRun.Start + formatRun.Length)
			{
				if (!(nextRun is PointerRun) && (!(nextRun is PCSRun pcsRun) || !string.IsNullOrEmpty(model.GetAnchorFromAddress(-1, pcsRun.Start))) && (!(nextRun is NoInfoRun) || nextRun.PointerSources.Count >= 3))
				{
					conflict = true;
					break;
				}
				nextRun = model.GetNextRun(nextRun.Start + nextRun.Length);
			}
			if (formatRun.Length > 1 && !conflict)
			{
				model.ClearFormat(new NoTrackChange(), formatRun.Start, formatRun.Length);
				model.ObserveRunWritten(new NoTrackChange(), formatRun);
			}
		}
		else if (existingRun is LzSpriteRun spriteRun && existingRun.Start == start)
		{
			LzTilesetRun formatRun2 = new LzTilesetRun(new TilesetFormat(4, spriteRun.SpriteFormat.PaletteHint), model, start, spriteRun.PointerSources);
			if (formatRun2.Length > 1)
			{
				model.ObserveRunWritten(new NoTrackChange(), formatRun2);
			}
		}
		int[,] fullData = new LzTilesetRun(new TilesetFormat(4, null), model, start).GetPixels(model, 0, 1);
		List<int[,]> list = new List<int[,]>();
		for (int i = 0; i < fullData.GetLength(1) / 8; i++)
		{
			int[,] tile = new int[8, 8];
			for (int x = 0; x < 8; x++)
			{
				for (int y = 0; y < 8; y++)
				{
					tile[x, y] = fullData[x, y + i * 8];
				}
			}
			list.Add(tile);
		}
		return list.ToArray();
	}

	public int WriteTiles(int[][,] tiles, ModelDelta token)
	{
		if (!IsCompressed)
		{
			return WriteUncompressedTiles(tiles, token);
		}
		int start = ReadPointer(4);
		return new LzTilesetRun(new TilesetFormat(4, null), model, start).SetPixels(model, token, tiles).Start;
	}

	private int[][,] ReadUncompressedTiles()
	{
		List<int[,]> list = new List<int[,]>();
		int start = ReadPointer(4);
		int tileCount = ((!IsSecondary) ? primaryTiles : (1024 - primaryTiles));
		EstimateTileCount(ref tileCount, start);
		for (int i = 0; i < tileCount; i++)
		{
			int[,] tile = new int[8, 8];
			for (int y = 0; y < 8; y++)
			{
				for (int x = 0; x < 4; x++)
				{
					tile[x * 2, y] = model[start + i * 32 + y * 4 + x] & 0xF;
					tile[x * 2 + 1, y] = model[start + i * 32 + y * 4 + x] >> 4;
				}
			}
			list.Add(tile);
		}
		return list.ToArray();
	}

	private int WriteUncompressedTiles(int[][,] tiles, ModelDelta token)
	{
		int start = ReadPointer(4);
		for (int i = 0; i < tiles.Length; i++)
		{
			for (int y = 0; y < 8; y++)
			{
				for (int x = 0; x < 4; x++)
				{
					int low = tiles[i][x * 2, y];
					int high = tiles[i][x * 2 + 1, y];
					token.ChangeData(model, start + i * 32 + y * 4 + x, (byte)((high << 4) | low));
				}
			}
		}
		return start;
	}

	public short[][] ReadPalettes()
	{
		int start = ReadPointer(8);
		if (start < 0 || start >= model.Count)
		{
			return null;
		}
		short[][] data = new short[16][];
		for (int i = 0; i < 16; i++)
		{
			data[i] = new short[16];
			for (int j = 0; j < 16; j++)
			{
				short bgr = (short)model.ReadMultiByteValue(start + i * 32 + j * 2, 2);
				data[i][j] = PaletteRun.FlipColorChannels(bgr);
			}
		}
		return data;
	}

	public void WritePalettes(short[][] palettes, ModelDelta token)
	{
		int start = ReadPointer(8);
		for (int i = 0; i < 16; i++)
		{
			for (int j = 0; j < 16; j++)
			{
				PaletteRun.WriteColor(model, token, start + i * 32 + j * 2, palettes[i][j]);
			}
		}
	}

	public byte[][] ReadBlocks(int maxUsedBlock)
	{
		int blockCount = primaryBlocks;
		int start = ReadPointer(12);
		if (IsSecondary)
		{
			blockCount = 1024 - blockCount;
		}
		int attributeStart = ReadPointer(attributeOffset);
		EstimateBlockCount(ref blockCount, start, attributeStart, maxUsedBlock);
		byte[][] data = new byte[blockCount][];
		for (int i = 0; i < blockCount; i++)
		{
			data[i] = new byte[16];
			for (int j = 0; j < data[i].Length; j++)
			{
				data[i][j] = model[start + i * data[i].Length + j];
			}
		}
		return data;
	}

	/// <summary>
	/// Create a full image of just this one blockset, without using tiles/palettes from another.
	/// </summary>
	public IPixelViewModel RenderBlockset(double scale = 1.0)
	{
		byte[][] blocks = ReadBlocks(PrimaryBlocks);
		byte[][] blockAttributes = ReadBlockAttributes(PrimaryBlocks);
		int[][,] tiles = ReadTiles();
		short[][] palettes = ReadPalettes();
		if (IsSecondary)
		{
			int[][,] fullTiles = new int[PrimaryBlocks + tiles.Length][,];
			for (int i = 0; i < tiles.Length; i++)
			{
				fullTiles[PrimaryBlocks + i] = tiles[i];
			}
			tiles = fullTiles;
		}
		int[][,] tiles2 = tiles;
		IReadOnlyList<short>[] palettes2 = palettes;
		List<IPixelViewModel> renders = BlockmapRun.CalculateBlockRenders(blocks, blockAttributes, tiles2, palettes2).ToList();
		int rowWidth = 8;
		int blockHeight = (renders.Count + rowWidth - 1) / rowWidth;
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(rowWidth * 16, blockHeight * 16)
		{
			SpriteScale = scale
		};
		for (int j = 0; j < renders.Count; j++)
		{
			int x = j % rowWidth;
			int y = j / rowWidth;
			canvas.Draw(renders[j], x * 16, y * 16);
		}
		return canvas;
	}

	public void WriteBlocks(byte[][] blocks, Func<ModelDelta> tokenFactory)
	{
		int start = ReadPointer(12);
		for (int i = 0; i < blocks.Length; i++)
		{
			int s = start + i * blocks[i].Length;
			for (int j = 0; j < blocks[i].Length; j++)
			{
				if (model[s + j] != blocks[i][j])
				{
					tokenFactory().ChangeData(model, s + j, blocks[i][j]);
				}
			}
		}
	}

	public byte[][] ReadBlockAttributes(int maxUsedBlock)
	{
		int blockCount = primaryBlocks;
		int start = ReadPointer(12);
		if (IsSecondary)
		{
			blockCount = 1024 - blockCount;
		}
		int attributeStart = ReadPointer(attributeOffset);
		EstimateBlockCount(ref blockCount, start, attributeStart, maxUsedBlock);
		if (!start.InRange(0, model.Count) || !attributeStart.InRange(0, model.Count))
		{
			return new byte[0][];
		}
		byte[][] data = new byte[blockCount][];
		for (int i = 0; i < blockCount; i++)
		{
			data[i] = new byte[BytesPerAttribute];
			for (int j = 0; j < data[i].Length; j++)
			{
				data[i][j] = model[attributeStart + i * data[i].Length + j];
			}
		}
		return data;
	}

	/// <summary>The metatile behavior of one block of this blockset (numbered inside the blockset, so the first block of a secondary blockset is 0), or -1 if the block has no readable attribute.</summary>
	public int ReadBlockBehavior(int blockIndex)
	{
		int blockCount = primaryBlocks;
		int start = ReadPointer(12);
		if (IsSecondary)
		{
			blockCount = 1024 - blockCount;
		}
		int attributeStart = ReadPointer(attributeOffset);
		if (!start.InRange(0, model.Count) || !attributeStart.InRange(0, model.Count))
		{
			return -1;
		}
		EstimateBlockCount(model, ref blockCount, start, attributeStart);
		if (blockIndex < 0 || blockIndex >= blockCount)
		{
			return -1;
		}
		byte[] attribute = new byte[BytesPerAttribute];
		int attributeAddress = attributeStart + blockIndex * attribute.Length;
		if (attributeAddress + attribute.Length > model.Count)
		{
			return -1;
		}
		for (int i = 0; i < attribute.Length; i++)
		{
			attribute[i] = model[attributeAddress + i];
		}
		return TileAttribute.Create(attribute).Behavior;
	}

	public void WriteBlockAttributes(byte[][] attributes, Func<ModelDelta> tokenFactory)
	{
		int attributeStart = ReadPointer(attributeOffset);
		for (int i = 0; i < attributes.Length; i++)
		{
			int s = attributeStart + i * attributes[i].Length;
			for (int j = 0; j < attributes[i].Length; j++)
			{
				if (model[s + j] != attributes[i][j])
				{
					tokenFactory().ChangeData(model, s + j, attributes[i][j]);
				}
			}
		}
	}

	public static IPixelViewModel RenderBlock(int i, byte[][] blocks, byte[][] blockAttributes, int[][,] tiles, IReadOnlyList<short>[] palettes)
	{
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(16, 16);
		byte[] block = blocks[i];
		IPixelViewModel tile = Read(block, 0, tiles, palettes);
		canvas.Draw(tile, 0, 0);
		tile = Read(block, 1, tiles, palettes);
		canvas.Draw(tile, 8, 0);
		tile = Read(block, 2, tiles, palettes);
		canvas.Draw(tile, 0, 8);
		tile = Read(block, 3, tiles, palettes);
		canvas.Draw(tile, 8, 8);
		tile = Read(block, 4, tiles, palettes);
		canvas.Draw(tile, 0, 0);
		tile = Read(block, 5, tiles, palettes);
		canvas.Draw(tile, 8, 0);
		tile = Read(block, 6, tiles, palettes);
		canvas.Draw(tile, 0, 8);
		tile = Read(block, 7, tiles, palettes);
		canvas.Draw(tile, 8, 8);
		if (blockAttributes != null && blockAttributes.Length > i)
		{
			TileAttribute t = TileAttribute.Create(blockAttributes[i]);
			if (t != null && t.Layer == 3 && blocks.Length > i + 1)
			{
				byte[] block2 = blocks[i + 1];
				tile = Read(block2, 8, tiles, palettes);
				canvas.Draw(tile, 0, 0);
				tile = Read(block2, 9, tiles, palettes);
				canvas.Draw(tile, 8, 0);
				tile = Read(block2, 10, tiles, palettes);
				canvas.Draw(tile, 0, 8);
				tile = Read(block2, 11, tiles, palettes);
				canvas.Draw(tile, 8, 8);
			}
		}
		return canvas;
	}

	private void EstimateBlockCount(ref int blockCount, int blockStart, int attributeStart, int maxUsedBlock)
	{
		EstimateBlockCount(model, ref blockCount, blockStart, attributeStart);
		blockCount = Math.Max(blockCount, maxUsedBlock + 1);
	}

	public static void EstimateBlockCount(IDataModel model, ref int blockCount, int blockStart, int attributeStart)
	{
		int blockLength = 16;
		int attributeLength = (model.IsFRLG() ? 4 : 2);
		int limit = ((attributeStart > blockStart) ? attributeStart : (blockStart + blockCount * blockLength));
		IFormattedRun run = model.GetNextRun(blockStart + 1);
		while (run.Start < limit && (run is NoInfoRun || run is PointerRun))
		{
			run = model.GetNextRun(run.Start + run.Length);
		}
		blockCount = Math.Min(blockCount, (run.Start - blockStart) / blockLength);
		if (attributeStart >= 0 && attributeStart < blockStart)
		{
			blockCount = Math.Min(blockCount, (blockStart - attributeStart) / attributeLength);
		}
		if (blockCount < 1)
		{
			blockCount = 1;
		}
	}

	private void EstimateTileCount(ref int tileCount, int tileStart)
	{
		EstimateTileCount(model, ref tileCount, tileStart);
	}

	public static void EstimateTileCount(IDataModel model, ref int tileCount, int tileStart)
	{
		int tileLength = 32;
		IFormattedRun run = model.GetNextRun(tileStart + 1);
		while (run.Start < tileStart + tileCount * tileLength && (run is PointerRun || (run is NoInfoRun && (run.Start - tileStart) % 32 != 0)))
		{
			run = model.GetNextRun(run.Start + run.Length);
		}
		tileCount = Math.Min(tileCount, (run.Start - tileStart) / tileLength);
		if (tileCount < 1)
		{
			tileCount = 1;
		}
	}

	public static IPixelViewModel Read(byte[] block, int index, int[][,] tiles, IReadOnlyList<short>[] palettes)
	{
		var (pal, hFlip, vFlip, tile) = LzTilemapRun.ReadTileData(block, index % 8, 2);
		if (pal >= palettes.Length)
		{
			return new ReadonlyPixelViewModel(8, 8, new short[64], -1);
		}
		if (tiles.Length < tile)
		{
			return new ReadonlyPixelViewModel(new SpriteFormat(4, 1, 1, null), new short[64], -1);
		}
		short[] tileData = new short[64];
		for (int yy = 0; yy < 8; yy++)
		{
			for (int xx = 0; xx < 8; xx++)
			{
				int inX = (hFlip ? (7 - xx) : xx);
				int inY = (vFlip ? (7 - yy) : yy);
				if (tiles.Length <= tile || tiles[tile] == null || palettes.Length <= pal || palettes[pal] == null)
				{
					tileData[yy * 8 + xx] = 0;
				}
				else
				{
					tileData[yy * 8 + xx] = palettes[pal][tiles[tile][inX, inY]];
				}
			}
		}
		return new ReadonlyPixelViewModel(8, 8, tileData, (short)((index < 4) ? (-1) : palettes[pal][0]));
	}
}
