using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public class LzTilesetRun : LZRun, ITilesetRun, ISpriteRun, IPagedRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	private int lastFormatRequested = int.MaxValue;

	SpriteFormat ISpriteRun.SpriteFormat => new SpriteFormat(TilesetFormat.BitsPerPixel, Width, Height, TilesetFormat.PaletteHint);

	public TilesetFormat TilesetFormat { get; }

	public int Pages => 1;

	public int Width { get; }

	public int Height { get; }

	public bool SupportsImport => false;

	public bool SupportsEdit => true;

	public override string FormatString
	{
		get
		{
			string format = $"`lzt{TilesetFormat.BitsPerPixel}";
			if (TilesetFormat.MaxTiles != -1)
			{
				format = format + "x" + TilesetFormat.MaxTiles;
			}
			string hint = TilesetFormat.PaletteHint;
			if (!string.IsNullOrEmpty(hint))
			{
				format = format + "|" + hint;
			}
			return format + "`";
		}
	}

	public LzTilesetRun(TilesetFormat format, IDataModel data, int start, SortedSpan<int> sources = null)
		: base(data, start, format.AllowLengthErrors, sources)
	{
		TilesetFormat = format;
		int tileSize = format.BitsPerPixel * 8;
		int tileCount = LZRun.ReadDecompressedLength(data, start) / tileSize;
		double roughSize = Math.Sqrt(tileCount);
		Width = (int)Math.Ceiling(roughSize);
		Height = (int)roughSize;
		if (Width * Height < tileCount)
		{
			Height++;
		}
	}

	public static bool TryParseTilesetFormat(string format, out TilesetFormat tilesetFormat)
	{
		tilesetFormat = default;
		if (!format.StartsWith("`lzt") || !format.EndsWith("`"))
		{
			return false;
		}
		format = format.Substring(4, format.Length - 5);
		bool allowLengthErrors = false;
		if (format.EndsWith("!"))
		{
			format = format.Substring(0, format.Length - 1);
			allowLengthErrors = true;
		}
		string hint = null;
		int pipeIndex = format.IndexOf('|');
		if (pipeIndex != -1)
		{
			hint = format.Substring(pipeIndex + 1);
			format = format.Substring(0, pipeIndex);
		}
		int maxTiles = -1;
		if (format.Contains("x"))
		{
			string[] parts = format.Split("x");
			format = parts[0];
			if (parts.Length > 2)
			{
				return false;
			}
			if (!int.TryParse(parts[1], out maxTiles))
			{
				return false;
			}
		}
		if (!int.TryParse(format, out var bits))
		{
			return false;
		}
		if (!bits.IsAny(1, 2, 4, 8))
		{
			return false;
		}
		tilesetFormat = new TilesetFormat(bits, -1, maxTiles, hint, allowLengthErrors);
		return true;
	}

	public byte[] GetData()
	{
		return LZRun.Decompress(Model, Start, AllowLengthErrors);
	}

	int[,] ISpriteRun.GetPixels(IDataModel model, int page, int tableIndex)
	{
		return GetPixels(model, page);
	}

	public int[,] GetPixels(IDataModel model, int page)
	{
		byte[] data = LZRun.Decompress(model, Start);
		if (data == null)
		{
			return null;
		}
		return SpriteRun.GetPixels(data, 0, Width, Height, TilesetFormat.BitsPerPixel);
	}

	public int[,] GetPixels(IDataModel model, int page, int preferredTileWidth)
	{
		byte[] data = LZRun.Decompress(model, Start, allowLengthErrors: true);
		int tileSize = TilesetFormat.BitsPerPixel * 8;
		int tileCount = 0;
		if (data != null)
		{
			tileCount = data.Length / tileSize;
		}
		int preferredTileHeight = (int)Math.Ceiling((double)tileCount / (double)preferredTileWidth);
		return SpriteRun.GetPixels(data, 0, preferredTileWidth, preferredTileHeight, TilesetFormat.BitsPerPixel);
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, int page, int[,] pixels)
	{
		byte[] data = LZRun.Decompress(model, Start);
		for (int x = 0; x < pixels.GetLength(0); x++)
		{
			for (int y = 0; y < pixels.GetLength(1); y++)
			{
				pixels[x, y] %= (int)Math.Pow(2.0, TilesetFormat.BitsPerPixel);
			}
		}
		byte[] dataBefore = (byte[])data.Clone();
		SpriteRun.SetPixels(data, 0, pixels, TilesetFormat.BitsPerPixel);
		if (Enumerable.SequenceEqual(data, dataBefore))
		{
			return this;
		}
		IReadOnlyList<byte> newModelData = LZRun.Compress(data, 0, data.Length);
		LzTilesetRun newRun = model.RelocateForExpansion(token, this, newModelData.Count);
		for (int i = 0; i < newModelData.Count; i++)
		{
			token.ChangeData(model, newRun.Start + i, newModelData[i]);
		}
		for (int j = newModelData.Count; j < Length; j++)
		{
			token.ChangeData(model, newRun.Start + j, byte.MaxValue);
		}
		newRun = new LzTilesetRun(TilesetFormat, model, newRun.Start, newRun.PointerSources);
		model.ObserveRunWritten(token, newRun);
		return newRun;
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		IDataFormat basicFormat = base.CreateDataFormat(data, index);
		if (!CreateForLeftEdge || data.SpartanMode)
		{
			return basicFormat;
		}
		if (lastFormatRequested < index)
		{
			lastFormatRequested = index;
			return basicFormat;
		}
		IPixelViewModel sprite = data.CurrentCacheScope.GetImage(this);
		int availableRows = (Length - (index - Start)) / ExpectedDisplayWidth;
		lastFormatRequested = index;
		return new SpriteDecorator(basicFormat, sprite, ExpectedDisplayWidth, availableRows);
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new LzTilesetRun(TilesetFormat, Model, Start, newPointerSources);
	}

	public ISpriteRun Duplicate(SpriteFormat format)
	{
		return new LzTilesetRun(new TilesetFormat(format.BitsPerPixel, TilesetFormat.Tiles, TilesetFormat.MaxTiles, format.PaletteHint), Model, Start, PointerSources);
	}

	ISpriteRun ISpriteRun.SetPixels(IDataModel model, ModelDelta token, IReadOnlyList<int[,]> tiles)
	{
		return SetPixels(model, token, tiles);
	}

	public LzTilesetRun SetPixels(IDataModel model, ModelDelta token, IReadOnlyList<int[,]> tiles)
	{
		return SetPixels(this, model, token, tiles, (int start, SortedSpan<int> sources) => new LzTilesetRun(TilesetFormat, model, start, sources));
	}

	public static T SetPixels<T>(T run, IDataModel model, ModelDelta token, IReadOnlyList<int[,]> tiles, Func<int, SortedSpan<int>, T> construct) where T : ISpriteRun
	{
		int bpp = run.SpriteFormat.BitsPerPixel;
		int tileSize = 8 * bpp;
		byte[] data = new byte[tiles.Count * tileSize];
		for (int i = 0; i < tiles.Count; i++)
		{
			SpriteRun.SetPixels(data, i * tileSize, tiles[i], bpp);
		}
		if (run is LZRun)
		{
			byte[] dataBefore = LZRun.Decompress(model, run.Start, allowLengthErrors: true);
			if (dataBefore != null && Enumerable.SequenceEqual(dataBefore, data))
			{
				return run;
			}
		}
		IReadOnlyList<byte> readOnlyList2;
		if (!(run is LZRun))
		{
			IReadOnlyList<byte> readOnlyList = data;
			readOnlyList2 = readOnlyList;
		}
		else
		{
			readOnlyList2 = LZRun.Compress(data, 0, data.Length);
		}
		IReadOnlyList<byte> newModelData = readOnlyList2;
		T newRun = model.RelocateForExpansion(token, run, newModelData.Count);
		for (int j = 0; j < newModelData.Count; j++)
		{
			token.ChangeData(model, newRun.Start + j, newModelData[j]);
		}
		for (int k = newModelData.Count; k < run.Length; k++)
		{
			token.ChangeData(model, newRun.Start + k, byte.MaxValue);
		}
		newRun = construct(newRun.Start, newRun.PointerSources);
		model.ObserveRunWritten(token, newRun);
		return newRun;
	}
}
