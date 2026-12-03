using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public class TilemapRun : BaseRun, ITilemapRun, ISpriteRun, IPagedRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	private int lastFormatRequested = int.MaxValue;

	private int arrayTilesetAddress;

	public IDataModel Model { get; }

	public TilemapFormat Format { get; }

	public int BytesPerTile => 2;

	public bool SupportsImport
	{
		get
		{
			int tilesetAddress = Model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, Format.MatchingTileset);
			ITilesetRun tileset = Model.GetNextRun(tilesetAddress) as ITilesetRun;
			if (tileset == null)
			{
				if (arrayTilesetAddress == 0)
				{
					FindMatchingTileset(Model);
				}
				tileset = Model.GetNextRun(arrayTilesetAddress) as ITilesetRun;
			}
			return tileset != null;
		}
	}

	public bool SupportsEdit => SupportsImport;

	public SpriteFormat SpriteFormat { get; }

	public int Pages => 1;

	public override int Length => Format.TileWidth * Format.TileHeight * BytesPerTile;

	public int DecompressedLength => Length;

	public override string FormatString
	{
		get
		{
			string start = $"`ucm{Format.BitsPerPixel}x{Format.TileWidth}x{Format.TileHeight}|{Format.MatchingTileset}";
			if (Format.TilesetTableMember != null)
			{
				start = start + "|" + Format.TilesetTableMember;
			}
			return start + "`";
		}
	}

	public TilemapRun(IDataModel model, int start, TilemapFormat format, SortedSpan<int> sources = null)
		: base(start, sources)
	{
		Model = model;
		Format = format;
		string hint = null;
		int address = Model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, Format.MatchingTileset);
		if (address >= 0 && address < Model.Count)
		{
			ISpriteRun tileset = Model.GetNextRun(address) as ISpriteRun;
			if (tileset == null)
			{
				tileset = Model.GetNextRun(arrayTilesetAddress) as ISpriteRun;
			}
			if (tileset != null && !(tileset is LzTilemapRun))
			{
				hint = tileset.SpriteFormat.PaletteHint;
			}
		}
		SpriteFormat = new SpriteFormat(format.BitsPerPixel, format.TileWidth, format.TileHeight, hint);
	}

	public static bool TryParseTilemapFormat(string format, out TilemapFormat tilemapFormat)
	{
		tilemapFormat = default;
		if (!format.StartsWith("`ucm") || !format.EndsWith("`"))
		{
			return false;
		}
		format = format.Substring(4, format.Length - 5);
		return LzTilemapRun.TryParseGeneralTilemapFormat(format, allowLengthErrors: false, out tilemapFormat);
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		while (length > 0)
		{
			builder.Append(model[start].ToString("X2"));
			length--;
			if (length > 0)
			{
				builder.Append(" ");
			}
			start++;
		}
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			changeToken.ChangeData(model, start + i, byte.MaxValue);
		}
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		IDataFormat basicFormat = CreateDataFormatCore(data, index);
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

	private IDataFormat CreateDataFormatCore(IDataModel model, int index)
	{
		int offset = index - Start;
		int segStart = Start + offset - offset % 2;
		return new IntegerHex(segStart, offset % 2, Model.ReadMultiByteValue(segStart, 2), 2);
	}

	public ISpriteRun Duplicate(SpriteFormat newFormat)
	{
		throw new NotImplementedException();
	}

	public int FindMatchingTileset(IDataModel model)
	{
		return LzTilemapRun.FindMatchingTileset(this, model, -1, ref arrayTilesetAddress);
	}

	public byte[] GetTilemapData()
	{
		byte[] data = new byte[Format.ExpectedUncompressedLength];
		Array.Copy(Model.RawData, Start, data, 0, data.Length);
		return data;
	}

	public byte[] GetData()
	{
		int tilesetAddress = Model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, Format.MatchingTileset);
		ISpriteRun tileset = Model.GetNextRun(tilesetAddress) as ISpriteRun;
		if (tileset == null)
		{
			tileset = Model.GetNextRun(arrayTilesetAddress) as ISpriteRun;
		}
		if (tileset == null)
		{
			return new byte[Format.TileWidth * 8 * Format.TileHeight * Format.BitsPerPixel];
		}
		byte[] tiles = tileset.GetData();
		return LzTilemapRun.GetData(GetTilemapData(), tiles, Format, BytesPerTile);
	}

	public int[,] GetPixels(IDataModel model, int page, int tableIndex)
	{
		byte[] mapData = GetTilemapData();
		int tilesetAddress = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, Format.MatchingTileset);
		ISpriteRun tileset = model.GetNextRun(tilesetAddress) as ISpriteRun;
		if (tileset == null)
		{
			tileset = model.GetNextRun(arrayTilesetAddress) as ISpriteRun;
		}
		if (tileset == null)
		{
			return new int[Format.TileWidth * 8, Format.TileHeight * 8];
		}
		byte[] tiles = tileset.GetData();
		return LzTilemapRun.GetPixels(mapData, tiles, Format, BytesPerTile);
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, int page, int[,] pixels)
	{
		return LzTilemapRun.SetPixels(this, model, token, page, pixels, ref arrayTilesetAddress, ReplaceData);
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, IReadOnlyList<int[,]> tiles)
	{
		throw new NotImplementedException();
	}

	/// <param name="newRawData">Uncompressed data that we want to compress and insert.</param>
	public ITilemapRun ReplaceData(byte[] newRawData, ModelDelta token)
	{
		List<byte> newModelData = newRawData.ToList();
		TilemapRun newRun = Model.RelocateForExpansion(token, this, newModelData.Count);
		for (int i = 0; i < newModelData.Count; i++)
		{
			token.ChangeData(Model, newRun.Start + i, newModelData[i]);
		}
		for (int j = newModelData.Count; j < Length; j++)
		{
			token.ChangeData(Model, newRun.Start + j, byte.MaxValue);
		}
		newRun = new TilemapRun(Model, newRun.Start, Format, newRun.PointerSources);
		Model.ObserveRunWritten(token, newRun);
		return newRun;
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new TilemapRun(Model, Start, Format, newPointerSources);
	}

	ITilemapRun ITilemapRun.Duplicate(TilemapFormat format)
	{
		return Duplicate(format);
	}

	public TilemapRun Duplicate(TilemapFormat format)
	{
		return new TilemapRun(Model, Start, format, PointerSources);
	}
}
