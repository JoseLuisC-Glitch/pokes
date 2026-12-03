using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Map;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HexManiac.Core.Models.Runs.Sprites;

public class BlockmapRun : BaseRun, IUpdateFromParentRun, IFormattedRun, ISearchTreePayload, IAppendToBuilderRun
{
	private readonly IDataModel model;

	private int lastFormatRequested = int.MaxValue;

	private int backupX;

	private int backupY;

	private int[,] backupContent;

	private static int TotalTiles => 1024;

	private static int TotalPalettes => 13;

	public int BlockWidth { get; }

	public int BlockHeight { get; }

	public int PrimaryBlocks { get; }

	public int PrimaryTiles { get; }

	public int PrimaryPalettes { get; }

	public override int Length => BlockWidth * BlockHeight * 2;

	public static string SharedFormatString => "`blm`";

	public override string FormatString => SharedFormatString;

	public string RepointContentShortName => "Blocks";

	public BlockmapRun(IDataModel model, int start, SortedSpan<int> sources, int width = -1, int height = -1)
		: base(start, sources)
	{
		this.model = model;
		if (sources != null && sources.Count > 0)
		{
			int layoutStart = sources[0] - 12;
			if (width == -1)
			{
				width = model.ReadValue(layoutStart);
			}
			if (height == -1)
			{
				height = model.ReadValue(layoutStart + 4);
			}
		}
		int num = width;
		int num2 = height;
		BlockWidth = num;
		BlockHeight = num2;
		string code = model.GetGameCode();
		if (code.Contains("BPR") || code.Contains("BPG"))
		{
			PrimaryBlocks = 640;
			PrimaryTiles = 640;
			PrimaryPalettes = 7;
		}
		else
		{
			PrimaryBlocks = 512;
			PrimaryTiles = 512;
			PrimaryPalettes = 6;
		}
	}

	public static short[][] ReadPalettes(BlocksetModel blockModel1, BlocksetModel blockModel2, int primaryPalettes)
	{
		short[][] primary = blockModel1.ReadPalettes();
		short[][] secondary = blockModel2.ReadPalettes();
		if (primary == null || secondary == null)
		{
			return null;
		}
		short[][] result = new short[TotalPalettes][];
		for (int i = 0; i < primaryPalettes; i++)
		{
			result[i] = primary[i];
		}
		for (int j = primaryPalettes; j < TotalPalettes; j++)
		{
			result[j] = secondary[j];
		}
		return result;
	}

	public static void WritePalettes(ModelDelta token, BlocksetModel blockModel1, BlocksetModel blockModel2, int primaryPalettes, short[][] palettes)
	{
		List<short[]> primary = new List<short[]>();
		List<short[]> secondary = new List<short[]>();
		for (int i = 0; i < primaryPalettes; i++)
		{
			secondary.Add(new short[16]);
			primary.Add(palettes[i]);
		}
		for (int j = primaryPalettes; j < TotalPalettes; j++)
		{
			secondary.Add(palettes[j]);
		}
		blockModel1.WritePalettes(primary.ToArray(), token);
		blockModel2.WritePalettes(secondary.ToArray(), token);
	}

	public static int[][,] ReadTiles(BlocksetModel blockModel1, BlocksetModel blockModel2, int primaryTiles)
	{
		int[][,] primary = blockModel1.ReadTiles();
		int[][,] secondary = blockModel2.ReadTiles();
		if (primary == null || secondary == null)
		{
			return null;
		}
		int[][,] result = new int[TotalTiles][,];
		for (int i = 0; i < primaryTiles && i < primary.Length; i++)
		{
			result[i] = primary[i];
		}
		for (int j = primaryTiles; j < TotalTiles && j < secondary.Length + primaryTiles; j++)
		{
			result[j] = secondary[j - primaryTiles];
		}
		return result;
	}

	public static List<int> WriteTiles(ModelDelta token, BlocksetModel blockModel1, BlocksetModel blockModel2, int primaryTiles, int[][,] tiles)
	{
		List<int[,]> primary = new List<int[,]>();
		List<int[,]> secondary = new List<int[,]>();
		for (int i = 0; i < primaryTiles; i++)
		{
			primary.Add(tiles[i]);
		}
		for (int j = primaryTiles; j < tiles.Length; j++)
		{
			secondary.Add(tiles[j]);
		}
		int a = blockModel1.WriteTiles(primary.ToArray(), token);
		int b = blockModel2.WriteTiles(secondary.ToArray(), token);
		return new List<int> { a, b };
	}

	public static byte[][] ReadBlocks(int maxUsedPrimary, int maxUsedSecondary, BlocksetModel blockModel1, BlocksetModel blockModel2)
	{
		byte[][] primary = blockModel1.ReadBlocks(maxUsedPrimary);
		byte[][] secondary = blockModel2.ReadBlocks(maxUsedSecondary);
		List<byte[]> result = new List<byte[]>();
		for (int i = 0; i < primary.Length; i++)
		{
			result.Add(primary[i]);
		}
		while (result.Count < blockModel1.PrimaryBlocks)
		{
			result.Add(new byte[16]);
		}
		for (int j = 0; j < secondary.Length; j++)
		{
			result.Add(secondary[j]);
		}
		return result.ToArray();
	}

	/// <summary>
	/// Every block of a map's two blocksets in the game's own numbering: block 0..PrimaryBlocks-1 come from the primary blockset (padded with
	/// empty blocks if it is shorter), and block PrimaryBlocks and up are the secondary blockset's blocks 0, 1, 2...
	/// (Passing the primary block count as the 'highest block in use' instead would read one block too many and shift every secondary block by one.)
	/// </summary>
	public static byte[][] ReadAllBlocks(BlocksetModel primary, BlocksetModel secondary)
	{
		return ReadBlocks(-1, -1, primary, secondary);
	}

	/// <summary>The attributes (behavior and layer data) of every block, numbered the same way as <see cref="M:HexManiac.Core.Models.Runs.Sprites.BlockmapRun.ReadAllBlocks(HexManiac.Core.Models.Runs.Sprites.BlocksetModel,HexManiac.Core.Models.Runs.Sprites.BlocksetModel)" />.</summary>
	public static byte[][] ReadAllBlockAttributes(BlocksetModel primary, BlocksetModel secondary)
	{
		return ReadBlockAttributes(-1, -1, primary, secondary);
	}

	/// <summary>Writes the blocks 0 to maxUsed (inclusive) of each blockset, the same range <see cref="M:HexManiac.Core.Models.Runs.Sprites.BlockmapRun.ReadBlocks(System.Int32,System.Int32,HexManiac.Core.Models.Runs.Sprites.BlocksetModel,HexManiac.Core.Models.Runs.Sprites.BlocksetModel)" /> reads: 'maxUsed' is the highest block number in use, not a count.</summary>
	public static void WriteBlocks(Func<ModelDelta> tokenFactory, int maxUsedPrimary, int maxUsedSecondary, BlocksetModel blockModel1, BlocksetModel blockModel2, byte[][] blocks)
	{
		List<byte[]> primary = new List<byte[]>();
		List<byte[]> secondary = new List<byte[]>();
		for (int i = 0; i < blockModel1.PrimaryBlocks; i++)
		{
			primary.Add(blocks[i]);
		}
		for (int j = 0; j < blocks.Length - blockModel1.PrimaryBlocks; j++)
		{
			secondary.Add(blocks[j + blockModel1.PrimaryBlocks]);
		}
		blockModel1.WriteBlocks(primary.Take(maxUsedPrimary + 1).ToArray(), tokenFactory);
		blockModel2.WriteBlocks(secondary.Take(maxUsedSecondary + 1).ToArray(), tokenFactory);
	}

	public static byte[][] ReadBlockAttributes(int maxUsedPrimary, int maxUsedSecondary, BlocksetModel blockModel1, BlocksetModel blockModel2)
	{
		byte[][] primary = blockModel1.ReadBlockAttributes(maxUsedPrimary);
		byte[][] secondary = blockModel2.ReadBlockAttributes(maxUsedSecondary);
		List<byte[]> result = new List<byte[]>();
		for (int i = 0; i < primary.Length; i++)
		{
			result.Add(primary[i]);
		}
		while (result.Count < blockModel1.PrimaryBlocks)
		{
			result.Add(new byte[blockModel1.BytesPerAttribute]);
		}
		for (int j = 0; j < secondary.Length; j++)
		{
			result.Add(secondary[j]);
		}
		return result.ToArray();
	}

	/// <summary>Writes the attributes of blocks 0 to maxUsed (inclusive) of each blockset; 'maxUsed' is the highest block number in use, not a count.</summary>
	public static void WriteBlockAttributes(Func<ModelDelta> tokenFactory, int maxUsedPrimary, int maxUsedSecondary, BlocksetModel blockModel1, BlocksetModel blockModel2, byte[][] blockAttributes)
	{
		List<byte[]> primary = new List<byte[]>();
		List<byte[]> secondary = new List<byte[]>();
		for (int i = 0; i < blockModel1.PrimaryBlocks; i++)
		{
			primary.Add(blockAttributes[i]);
		}
		for (int j = 0; j < blockAttributes.Length - blockModel1.PrimaryBlocks; j++)
		{
			secondary.Add(blockAttributes[j + blockModel1.PrimaryBlocks]);
		}
		blockModel1.WriteBlockAttributes(primary.Take(maxUsedPrimary + 1).ToArray(), tokenFactory);
		blockModel2.WriteBlockAttributes(secondary.Take(maxUsedSecondary + 1).ToArray(), tokenFactory);
	}

	public static IEnumerable<IPixelViewModel> CalculateBlockRenders(byte[][] blocks, byte[][] blockAttributes, int[][,] tiles, IReadOnlyList<short>[] palettes)
	{
		palettes = palettes.Select(SpriteTool.CreatePaletteWithUniqueTransparentColor).ToArray();
		for (int i = 0; i < blocks.Length; i++)
		{
			yield return BlocksetModel.RenderBlock(i, blocks, blockAttributes, tiles, palettes);
		}
	}

	public static CanvasPixelViewModel RenderMap(IReadOnlyList<byte> model, int start, int width, int height, IReadOnlyList<IPixelViewModel> blocks)
	{
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(width * 16, height * 16);
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				int value = model.ReadMultiByteValue(start + (y * width + x) * 2, 2) & 0x3FF;
				if (blocks.Count > value)
				{
					canvas.Draw(blocks[value], x * 16, y * 16);
				}
			}
		}
		return canvas;
	}

	public static int GetMaxUsedBlock(IReadOnlyList<byte> model, int start, int width, int height, int maxCheck)
	{
		if (start < 0)
		{
			return 0;
		}
		return (from i in (width * height).Range((int i) => ((start + i * 2 < model.Count - 2) ? model.ReadMultiByteValue(start + i * 2, 2) : 0) & 0x3FF)
			where maxCheck > i
			select i).Aggregate(0, Math.Max);
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		IDataFormat basicFormat = ((index % 2 != 0) ? new IntegerHex(index - 1, 1, data.ReadMultiByteValue(index - 1, 2), 2) : new IntegerHex(index, 0, data.ReadMultiByteValue(index, 2), 2));
		if (!CreateForLeftEdge)
		{
			return basicFormat;
		}
		if (lastFormatRequested < index)
		{
			lastFormatRequested = index;
			return basicFormat;
		}
		IPixelViewModel sprite = data.CurrentCacheScope.GetImage(this);
		if (sprite == null)
		{
			return basicFormat;
		}
		int availableRows = (Length - (index - Start)) / ExpectedDisplayWidth;
		lastFormatRequested = index;
		return new SpriteDecorator(basicFormat, sprite, ExpectedDisplayWidth, availableRows);
	}

	public void StoreContentBackupForSizeChange()
	{
		backupContent = new int[BlockWidth, BlockHeight];
		for (int y = 0; y < BlockHeight; y++)
		{
			for (int x = 0; x < BlockWidth; x++)
			{
				backupContent[x, y] = model.ReadMultiByteValue(Start + (y * BlockWidth + x) * 2, 2);
			}
		}
		backupX = (backupY = 0);
	}

	public BlockmapRun TryChangeSize(Func<ModelDelta> tokenFactory, MapDirection direction, int amount, int borderWidth, int borderHeight)
	{
		if (amount == 0)
		{
			return null;
		}
		int leftAmount = 0;
		int upAmount = 0;
		int rightAmount = 0;
		int downAmount = 0;
		if (direction == MapDirection.Left)
		{
			leftAmount = amount;
		}
		if (direction == MapDirection.Right)
		{
			rightAmount = amount;
		}
		if (direction == MapDirection.Up)
		{
			upAmount = amount;
		}
		if (direction == MapDirection.Down)
		{
			downAmount = amount;
		}
		BlockmapRun result = TryChangeSize(tokenFactory, leftAmount, upAmount, rightAmount, downAmount, borderWidth, borderHeight);
		if (result == this)
		{
			return null;
		}
		return result;
	}

	private BlockmapRun TryChangeSize(Func<ModelDelta> tokenFactory, int leftAmount, int upAmount, int rightAmount, int downAmount, int borderWidth, int borderHeight)
	{
		if (backupContent == null)
		{
			StoreContentBackupForSizeChange();
		}
		int num = BlockWidth + leftAmount + rightAmount;
		int num2 = BlockHeight + upAmount + downAmount;
		int newWidth = num;
		int newHeight = num2;
		backupX -= leftAmount;
		backupY -= upAmount;
		if (newWidth * newHeight > BlockWidth * BlockHeight && !BlockMapViewModel.IsMapWithinSizeLimit(newWidth, newHeight))
		{
			return this;
		}
		if (new int[4] { leftAmount, upAmount, rightAmount, downAmount }.Aggregate(Math.Min) < 0 && (newWidth < 4 || newHeight < 4))
		{
			return this;
		}
		int[,] data = new int[BlockWidth, BlockHeight];
		for (int y = 0; y < BlockHeight; y++)
		{
			for (int x = 0; x < BlockWidth; x++)
			{
				data[x, y] = model.ReadMultiByteValue(Start + (y * BlockWidth + x) * 2, 2);
			}
		}
		int[,] newData = new int[newWidth, newHeight];
		for (int i = 0; i < BlockHeight; i++)
		{
			if (i + upAmount < 0 || i + upAmount >= newHeight)
			{
				continue;
			}
			for (int j = 0; j < BlockWidth; j++)
			{
				if (j + leftAmount >= 0 && j + leftAmount < newWidth)
				{
					newData[j + leftAmount, i + upAmount] = data[j, i];
				}
			}
		}
		num = backupContent.GetLength(0);
		int length = backupContent.GetLength(1);
		int bWidth = num;
		int bHeight = length;
		for (int y2 = upAmount - 1; y2 >= 0; y2--)
		{
			for (int k = 0; k < newWidth; k++)
			{
				if ((k + backupX).InRange(0, bWidth) && (y2 + backupY).InRange(0, bHeight))
				{
					newData[k, y2] = backupContent[k + backupX, y2 + backupY];
				}
				else if (y2 + borderHeight < newHeight)
				{
					newData[k, y2] = newData[k, y2 + borderHeight];
				}
				else
				{
					newData[k, y2] = newData[k, y2 + 1];
				}
			}
		}
		if (upAmount == 0)
		{
			for (int l = BlockHeight; l < newHeight; l++)
			{
				for (int m = 0; m < newWidth; m++)
				{
					if ((m + backupX).InRange(0, bWidth) && (l + backupY).InRange(0, bHeight))
					{
						newData[m, l] = backupContent[m + backupX, l + backupY];
					}
					else if (l - borderHeight >= 0)
					{
						newData[m, l] = newData[m, l - borderHeight];
					}
					else
					{
						newData[m, l] = newData[m, l - 1];
					}
				}
			}
		}
		for (int x2 = leftAmount - 1; x2 >= 0; x2--)
		{
			for (int n = 0; n < newHeight; n++)
			{
				if ((x2 + backupX).InRange(0, bWidth) && (n + backupY).InRange(0, bHeight))
				{
					newData[x2, n] = backupContent[x2 + backupX, n + backupY];
				}
				else if (x2 + borderWidth < newWidth)
				{
					newData[x2, n] = newData[x2 + borderWidth, n];
				}
				else
				{
					newData[x2, n] = newData[x2 + 1, n];
				}
			}
		}
		if (leftAmount == 0)
		{
			for (int num3 = BlockWidth; num3 < newWidth; num3++)
			{
				for (int num4 = 0; num4 < newHeight; num4++)
				{
					if ((num3 + backupX).InRange(0, bWidth) && (num4 + backupY).InRange(0, bHeight))
					{
						newData[num3, num4] = backupContent[num3 + backupX, num4 + backupY];
					}
					else if (num3 - borderWidth >= 0)
					{
						newData[num3, num4] = newData[num3 - borderWidth, num4];
					}
					else
					{
						newData[num3, num4] = newData[num3 - 1, num4];
					}
				}
			}
		}
		ModelDelta token = tokenFactory();
		BlockmapRun run = model.RelocateForExpansion(token, this, newData.Length * 2);
		for (int num5 = 0; num5 < newHeight; num5++)
		{
			for (int num6 = 0; num6 < newWidth; num6++)
			{
				model.WriteMultiByteValue(run.Start + (num5 * newWidth + num6) * 2, 2, token, newData[num6, num5]);
			}
		}
		for (int num7 = newHeight * newWidth; num7 < BlockWidth * BlockHeight; num7++)
		{
			model.WriteMultiByteValue(run.Start + num7 * 2, 2, token, -1);
		}
		for (int num8 = 0; num8 < PointerSources.Count; num8++)
		{
			int layoutStart = PointerSources[num8] - 12;
			if (layoutStart >= 0 && (num8 <= 0 || (model.ReadValue(layoutStart) == BlockWidth && model.ReadValue(layoutStart + 4) == BlockHeight)))
			{
				model.WriteValue(token, layoutStart, newWidth);
				model.WriteValue(token, layoutStart + 4, newHeight);
			}
		}
		BlockmapRun newRun = new BlockmapRun(model, run.Start, run.PointerSources, newWidth, newHeight)
		{
			backupContent = backupContent,
			backupX = backupX,
			backupY = backupY
		};
		model.ObserveRunWritten(token, newRun);
		return newRun;
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new BlockmapRun(model, Start, newPointerSources, BlockWidth, BlockHeight);
	}

	public IUpdateFromParentRun UpdateFromParent(ModelDelta token, int parentSegmentChange, int pointerSource)
	{
		int width = model.ReadValue(pointerSource - 12);
		int num = model.ReadValue(pointerSource - 8);
		int dx = width - BlockWidth;
		int dy = num - BlockHeight;
		if (dx == 0 && dy == 0)
		{
			return this;
		}
		ModelArrayElement layout = new ModelArrayElement(model, pointerSource - 12, 0, () => token, null);
		int borderWidth = (layout.HasField("borderwidth") ? layout.GetValue("borderwidth") : 2);
		int borderHeight = (layout.HasField("borderheight") ? layout.GetValue("borderheight") : 2);
		return TryChangeSize(() => token, 0, 0, dx, dy, borderWidth, borderHeight);
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		for (int i = 0; i < length; i += 2)
		{
			builder.Append(model.ReadMultiByteValue(start + i, 2).ToString("X4"));
			if (i < length)
			{
				builder.Append(" ");
			}
		}
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i += 2)
		{
			model.WriteMultiByteValue(start + i, 2, changeToken, 0);
		}
	}
}
