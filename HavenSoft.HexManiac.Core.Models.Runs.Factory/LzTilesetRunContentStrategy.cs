using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models.Runs.Factory;

public class LzTilesetRunContentStrategy : RunStrategy
{
	public TilesetFormat TilesetFormat { get; }

	public LzTilesetRunContentStrategy(TilesetFormat format)
	{
		TilesetFormat = format;
	}

	public override int LengthForNewRun(IDataModel model, int pointerAddress)
	{
		byte[] defaultData = new byte[TilesetFormat.BitsPerPixel * 8];
		return LZRun.Compress(defaultData, 0, defaultData.Length).Count;
	}

	public override bool Matches(IFormattedRun run)
	{
		if (run is LzTilesetRun { TilesetFormat: { BitsPerPixel: var bitsPerPixel } })
		{
			return bitsPerPixel == TilesetFormat.BitsPerPixel;
		}
		return false;
	}

	public override bool TryAddFormatAtDestination(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex)
	{
		LZRun lzRun = new LZRun(owner, destination);
		if (lzRun.Length < 0)
		{
			return false;
		}
		if (lzRun.DecompressedLength % 32 != 0)
		{
			return false;
		}
		LzTilesetRun newRun = new LzTilesetRun(TilesetFormat, owner, destination);
		if (!(token is NoDataChangeDeltaModel))
		{
			owner.ClearFormat(token, newRun.Start + 1, newRun.Length - 1);
			owner.ObserveRunWritten(token, newRun);
		}
		return true;
	}

	public override ErrorInfo TryParseData(IDataModel model, string name, int dataIndex, ref IFormattedRun run)
	{
		ErrorInfo error = SpriteRunContentStrategy.IsValid(TilesetFormat);
		if (error.HasError)
		{
			return error;
		}
		LzTilesetRun lzRun = new LzTilesetRun(TilesetFormat, model, dataIndex);
		if (lzRun.Length == LZRun.DecompressedTooLong)
		{
			return new ErrorInfo("Decompressed more bytes than expected. Add a ! to override this.");
		}
		if (lzRun.Length < 0)
		{
			return new ErrorInfo("Format was specified as a compressed tileset, but no compressed data was recognized.");
		}
		if (lzRun.DecompressedLength % 32 != 0)
		{
			return new ErrorInfo("Format was specified as a compressed tileset, but the compressed data was not the proper length to be a tileset.");
		}
		LzTilesetRun newRun = new LzTilesetRun(TilesetFormat, model, dataIndex);
		run = newRun;
		return ErrorInfo.NoError;
	}

	public override void UpdateNewRunFromPointerFormat(IDataModel model, ModelDelta token, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex, ref IFormattedRun run)
	{
		LZRun lzRun = new LZRun(model, run.Start);
		if (lzRun.Length >= 0 && lzRun.DecompressedLength % 32 == 0)
		{
			LzTilesetRun newRun = new LzTilesetRun(TilesetFormat, model, run.Start, run.PointerSources);
			model.ClearFormat(token, newRun.Start, newRun.Length);
			run = newRun;
		}
	}

	public override IFormattedRun WriteNewRun(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments)
	{
		byte[] defaultData = new byte[TilesetFormat.BitsPerPixel * 8];
		IReadOnlyList<byte> data = LZRun.Compress(defaultData, 0, defaultData.Length);
		for (int i = 0; i < data.Count; i++)
		{
			token.ChangeData(owner, destination + i, data[i]);
		}
		return new LzTilesetRun(TilesetFormat, owner, destination);
	}
}
