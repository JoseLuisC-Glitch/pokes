using System;
using System.Collections.Generic;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public class TilesetRun : BaseRun, ITilesetRun, ISpriteRun, IPagedRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	private readonly IDataModel model;

	public TilesetFormat TilesetFormat { get; }

	public SpriteFormat SpriteFormat
	{
		get
		{
			int width = (int)Math.Ceiling(Math.Sqrt(TilesetFormat.Tiles));
			int height = (int)Math.Ceiling((double)TilesetFormat.Tiles / (double)width);
			return new SpriteFormat(TilesetFormat.BitsPerPixel, width, height, TilesetFormat.PaletteHint);
		}
	}

	public int Pages => 1;

	public bool SupportsImport => false;

	public bool SupportsEdit => true;

	public override int Length => TilesetFormat.Tiles * TilesetFormat.BitsPerPixel * 8;

	public int DecompressedLength => Length;

	public override string FormatString
	{
		get
		{
			string format = $"`uct{TilesetFormat.BitsPerPixel}x{TilesetFormat.Tiles}";
			if (TilesetFormat.MaxTiles != -1)
			{
				format += $"x{TilesetFormat.MaxTiles}";
			}
			string hint = TilesetFormat.PaletteHint;
			format += (string.IsNullOrEmpty(hint) ? string.Empty : ("|" + hint));
			return format + "`";
		}
	}

	public TilesetRun(TilesetFormat tilesetFormat, IDataModel model, int start, SortedSpan<int> sources = null)
		: base(start, sources)
	{
		if (tilesetFormat.Tiles == -1)
		{
			IFormattedRun nextRun = model.GetNextAnchor(start + 1);
			if (nextRun.Start <= start)
			{
				nextRun = model.GetNextAnchor(nextRun.Start + nextRun.Length);
			}
			int tiles = (nextRun.Start - start) / (8 * tilesetFormat.BitsPerPixel);
			tilesetFormat = new TilesetFormat(tilesetFormat.BitsPerPixel, tiles, -1, tilesetFormat.PaletteHint);
		}
		TilesetFormat = tilesetFormat;
		this.model = model;
	}

	public static bool TryParseTilesetFormat(string format, out TilesetFormat tilesetFormat)
	{
		tilesetFormat = default;
		if (!format.StartsWith("`uct") || !format.EndsWith("`"))
		{
			return false;
		}
		format = format.Substring(4, format.Length - 5);
		string[] hintsplit = format.Split("|");
		if (hintsplit.Length > 2)
		{
			return false;
		}
		format = hintsplit[0];
		string hint = string.Empty;
		if (hintsplit.Length == 2)
		{
			hint = hintsplit[1];
		}
		string[] split = format.Split("x");
		if (split.Length < 2 || split.Length > 3)
		{
			return false;
		}
		if (!int.TryParse(split[0], out var bits) || !int.TryParse(split[1], out var tiles))
		{
			return false;
		}
		if (!bits.IsAny(1, 2, 4, 8))
		{
			return false;
		}
		if (tiles < 0 || tiles > 2048)
		{
			return false;
		}
		int maxTiles = -1;
		if (split.Length == 3 && !int.TryParse(split[2], out maxTiles))
		{
			return false;
		}
		tilesetFormat = new TilesetFormat(bits, tiles, maxTiles, hint);
		return true;
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		while (length > 0)
		{
			builder.Append(model[start].ToHexString() + " ");
			start++;
			length--;
		}
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			changeToken.ChangeData(model, start + i, 0);
		}
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		return new LzUncompressed(index);
	}

	public ISpriteRun Duplicate(SpriteFormat newFormat)
	{
		return new SpriteRun(model, Start, newFormat, PointerSources);
	}

	public byte[] GetData()
	{
		int tileWidth = SpriteFormat.TileWidth;
		int tileHeight = SpriteFormat.TileHeight;
		int width = tileWidth;
		int height = tileHeight;
		byte[] data = new byte[width * height * SpriteFormat.BitsPerPixel * 8];
		Array.Copy(model.RawData, Start, data, 0, Length);
		return data;
	}

	public int[,] GetPixels(IDataModel model, int page, int tableIndex)
	{
		int tileWidth = SpriteFormat.TileWidth;
		int tileHeight = SpriteFormat.TileHeight;
		int width = tileWidth;
		int height = tileHeight;
		byte[] data = new byte[Length];
		Array.Copy(model.RawData, Start, data, 0, Length);
		return SpriteRun.GetPixels(data, 0, width, height, TilesetFormat.BitsPerPixel);
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, int page, int[,] pixels)
	{
		byte[] data = new byte[Length];
		SpriteRun.SetPixels(data, 0, pixels, TilesetFormat.BitsPerPixel);
		for (int i = 0; i < Length; i++)
		{
			token.ChangeData(model, Start + i, data[i]);
		}
		return this;
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, IReadOnlyList<int[,]> tiles)
	{
		return LzTilesetRun.SetPixels(this, model, token, tiles, (int start, SortedSpan<int> sources) => new TilesetRun(TilesetFormat, model, start, sources));
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new TilesetRun(TilesetFormat, model, Start, newPointerSources);
	}
}
