using System;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public class MetatileRun : BaseRun
{
	public static readonly string SharedFormatString = "`ucb`";

	private readonly IDataModel model;

	public bool SupportsImport => false;

	public bool SupportsEdit => false;

	public SpriteFormat SpriteFormat { get; }

	public int Pages => 1;

	public override int Length { get; }

	public override string FormatString => SharedFormatString;

	public MetatileRun(IDataModel model, int start, SortedSpan<int> sources)
		: base(start, sources)
	{
		this.model = model;
		int source = sources[0];
		model.ReadPointer(source - 8);
		model.ReadPointer(source - 4);
		int num = (model.ReadPointer(source + 8) - start) / 16;
		int width = 40;
		int height = (num + width - 1) / width;
		SpriteFormat = new SpriteFormat(8, width * 2, height * 2, null);
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		model.ClearFormatAndData(changeToken, start, length);
	}

	public byte[] GetData()
	{
		int tilesetAddress = model.ReadPointer(PointerSources[0] - 8);
		byte[] tilesetData = ((ITilesetRun)model.GetNextRun(tilesetAddress)).GetData();
		byte[] blockData = new byte[Length];
		Array.Copy(model.RawData, Start, blockData, 0, Length);
		byte[] result = new byte[64 * SpriteFormat.TileWidth * SpriteFormat.TileHeight];
		int lineWidth = SpriteFormat.TileWidth * 64;
		int cellWidth = 64;
		for (int y = 0; y < SpriteFormat.TileHeight / 2; y++)
		{
			for (int x = 0; x < SpriteFormat.TileWidth / 2; x++)
			{
				int blockStart = (y * SpriteFormat.TileWidth / 2 + x) * 16;
				int resultOffset = y * lineWidth * 2 + x * cellWidth * 2;
				byte[] tileBytes = GetTile(tilesetData, blockData, blockStart);
				Array.Copy(result, resultOffset, tileBytes, 0, tileBytes.Length);
				tileBytes = GetTile(tilesetData, blockData, blockStart + 1);
				Array.Copy(result, resultOffset + cellWidth, tileBytes, 0, tileBytes.Length);
				tileBytes = GetTile(tilesetData, blockData, blockStart + 2);
				Array.Copy(result, resultOffset + lineWidth, tileBytes, 0, tileBytes.Length);
				tileBytes = GetTile(tilesetData, blockData, blockStart + 3);
				Array.Copy(result, resultOffset + lineWidth + cellWidth, tileBytes, 0, tileBytes.Length);
				tileBytes = GetTile(tilesetData, blockData, blockStart + 4);
				WriteTile(result, resultOffset, tileBytes);
				tileBytes = GetTile(tilesetData, blockData, blockStart + 5);
				WriteTile(result, resultOffset + cellWidth, tileBytes);
				tileBytes = GetTile(tilesetData, blockData, blockStart + 6);
				WriteTile(result, resultOffset + lineWidth, tileBytes);
				tileBytes = GetTile(tilesetData, blockData, blockStart + 7);
				WriteTile(result, resultOffset + lineWidth + cellWidth, tileBytes);
			}
		}
		model.ReadMultiByteValue(Start, 2);
		return result;
	}

	private byte[] GetTile(byte[] tileset, byte[] mapData, int index)
	{
		(int paletteIndex, bool hFlip, bool vFlip, int tileIndex) tuple = LzTilemapRun.ReadTileData(mapData, index, 32);
		int pal = tuple.paletteIndex;
		bool hFlip = tuple.hFlip;
		bool vFlip = tuple.vFlip;
		int item = tuple.tileIndex;
		byte[] result = new byte[64];
		pal <<= 4;
		int tileStart = item * 32;
		int[,] pixels = SpriteRun.GetPixels(tileset, tileStart, 1, 1, 4);
		for (int yy = 0; yy < 8; yy++)
		{
			for (int xx = 0; xx < 8; xx++)
			{
				int inX = (hFlip ? (7 - xx) : xx);
				int inY = (vFlip ? (7 - yy) : yy);
				result[yy * 8 + xx] = (byte)(pixels[inX, inY] + pal);
			}
		}
		return result;
	}

	private void WriteTile(byte[] result, int resultOffset, byte[] tileData)
	{
		for (int i = 0; i < tileData.Length; i++)
		{
			if (tileData[i] % 16 != 0)
			{
				result[resultOffset + i] = tileData[i];
			}
		}
	}

	public int[,] GetPixels(IDataModel model, int page, int tableIndex)
	{
		throw new NotImplementedException();
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, int page, int[,] pixels)
	{
		throw new NotImplementedException();
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		return new LzUncompressed(index);
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new MetatileRun(model, Start, newPointerSources);
	}
}
