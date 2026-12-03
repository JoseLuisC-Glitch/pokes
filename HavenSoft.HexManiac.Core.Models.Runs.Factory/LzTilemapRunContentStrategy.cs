using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models.Runs.Factory;

public class LzTilemapRunContentStrategy : RunStrategy
{
	public TilemapFormat TilemapFormat { get; }

	public LzTilemapRunContentStrategy(TilemapFormat format)
	{
		TilemapFormat = format;
	}

	public override int LengthForNewRun(IDataModel model, int pointerAddress)
	{
		byte[] defaultData = new byte[TilemapFormat.BitsPerPixel * 8];
		return LZRun.Compress(defaultData, 0, defaultData.Length).Count;
	}

	public override bool Matches(IFormattedRun run)
	{
		if (run is LzTilemapRun { Format: { BitsPerPixel: var bitsPerPixel } })
		{
			return bitsPerPixel == TilemapFormat.BitsPerPixel;
		}
		return false;
	}

	public override bool TryAddFormatAtDestination(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex)
	{
		if (new LZRun(owner, destination).DecompressedLength != TilemapFormat.ExpectedUncompressedLength)
		{
			return false;
		}
		LzTilemapRun newRun = new LzTilemapRun(TilemapFormat, owner, destination);
		if (!(token is NoDataChangeDeltaModel))
		{
			owner.ClearFormat(token, newRun.Start + 1, newRun.Length - 1);
			owner.ObserveRunWritten(token, newRun);
		}
		return true;
	}

	public override ErrorInfo TryParseData(IDataModel model, string name, int dataIndex, ref IFormattedRun run)
	{
		ErrorInfo error = SpriteRunContentStrategy.IsValid(TilemapFormat);
		if (error.HasError)
		{
			return error;
		}
		LZRun lzRun = new LZRun(model, dataIndex);
		if (lzRun.DecompressedLength % TilemapFormat.TileWidth != 0)
		{
			return new ErrorInfo($"{lzRun.DecompressedLength} cannot be divided into {TilemapFormat.TileWidth} columns.");
		}
		if (lzRun.Length < 6)
		{
			return new ErrorInfo($"Unable to decompress run at {dataIndex:X6}.");
		}
		LzTilemapRun newRun = new LzTilemapRun(TilemapFormat, model, dataIndex);
		run = newRun;
		return ErrorInfo.NoError;
	}

	public override void UpdateNewRunFromPointerFormat(IDataModel model, ModelDelta token, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex, ref IFormattedRun run)
	{
		LZRun lzRun = new LZRun(model, run.Start);
		if (lzRun.Length >= 0 && lzRun.DecompressedLength == TilemapFormat.ExpectedUncompressedLength)
		{
			LzTilemapRun newRun = new LzTilemapRun(TilemapFormat, model, run.Start, run.PointerSources);
			model.ClearFormat(token, newRun.Start, newRun.Length);
			run = newRun;
		}
	}

	public override IFormattedRun WriteNewRun(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments)
	{
		byte[] defaultData = new byte[TilemapFormat.ExpectedUncompressedLength];
		IReadOnlyList<byte> data = LZRun.Compress(defaultData, 0, defaultData.Length);
		for (int i = 0; i < data.Count; i++)
		{
			token.ChangeData(owner, destination + i, data[i]);
		}
		return new LzTilemapRun(TilemapFormat, owner, destination);
	}
}
