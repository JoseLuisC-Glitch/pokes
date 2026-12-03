using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public class LzTilemapRun : LZRun, ITilemapRun, ISpriteRun, IPagedRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	private int arrayTilesetAddress;

	private int lastFormatRequested = int.MaxValue;

	SpriteFormat ISpriteRun.SpriteFormat
	{
		get
		{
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
			return new SpriteFormat(Format.BitsPerPixel, Format.TileWidth, Format.TileHeight, hint);
		}
	}

	public int Pages => 1;

	public TilemapFormat Format { get; }

	/// <summary>
	/// Only allow import if our tileset is actually a tileset
	/// </summary>
	public bool SupportsImport
	{
		get
		{
			int tilesetAddress = Model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, Format.MatchingTileset);
			ISpriteRun tileset = Model.GetNextRun(tilesetAddress) as ISpriteRun;
			if (tileset == null)
			{
				if (arrayTilesetAddress == 0)
				{
					FindMatchingTileset(Model);
				}
				tileset = Model.GetNextRun(arrayTilesetAddress) as ISpriteRun;
			}
			return tileset != null;
		}
	}

	public bool SupportsEdit => SupportsImport;

	public int BytesPerTile { get; private set; }

	public override string FormatString => $"`lzm{Format.BitsPerPixel}x{Format.TileWidth}x{Format.TileHeight}|{Format.MatchingTileset}" + ((Format.TilesetTableMember != null) ? ("|" + Format.TilesetTableMember) : string.Empty) + "`";

	public LzTilemapRun(TilemapFormat format, IDataModel data, int start, SortedSpan<int> sources = null)
		: base(data, start, allowLengthErrors: false, sources)
	{
		Format = format;
		BytesPerTile = 2;
		if (format.TileWidth * format.TileHeight * BytesPerTile > DecompressedLength)
		{
			BytesPerTile = 1;
		}
	}

	public static bool TryParseTilemapFormat(string format, out TilemapFormat tilemapFormat)
	{
		tilemapFormat = default;
		if (!format.StartsWith("`lzm") || !format.EndsWith("`"))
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
		return TryParseGeneralTilemapFormat(format, allowLengthErrors, out tilemapFormat);
	}

	public static bool TryParseGeneralTilemapFormat(string format, bool allowLengthErrors, out TilemapFormat tilemapFormat)
	{
		tilemapFormat = default;
		string hint = null;
		string tableMember = null;
		int pipeIndex = format.IndexOf('|');
		if (pipeIndex != -1)
		{
			hint = format.Substring(pipeIndex + 1);
			format = format.Substring(0, pipeIndex);
			pipeIndex = hint.IndexOf('|');
			if (pipeIndex != -1)
			{
				tableMember = hint.Substring(pipeIndex + 1);
				hint = hint.Substring(0, pipeIndex);
			}
		}
		string[] parts = format.Split('x');
		if (parts.Length != 3)
		{
			return false;
		}
		if (!int.TryParse(parts[0], out var bits))
		{
			return false;
		}
		if (!bits.IsAny(1, 2, 4, 8))
		{
			return false;
		}
		if (!int.TryParse(parts[1], out var width))
		{
			return false;
		}
		if (!int.TryParse(parts[2], out var height))
		{
			return false;
		}
		if (width < 0 || height < 0)
		{
			return false;
		}
		if (width > 100 || height > 100)
		{
			return false;
		}
		tilemapFormat = new TilemapFormat(bits, width, height, hint, tableMember, allowLengthErrors);
		return true;
	}

	public byte[] GetTilemapData()
	{
		return LZRun.Decompress(Model, Start, AllowLengthErrors);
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
		return GetData(GetTilemapData(), tiles, Format, BytesPerTile);
	}

	public int[,] GetPixels(IDataModel model, int page, int tableIndex)
	{
		byte[] mapData = LZRun.Decompress(model, Start, AllowLengthErrors);
		if (mapData == null)
		{
			return null;
		}
		int tilesetAddress = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, Format.MatchingTileset);
		ISpriteRun tileset = model.GetNextRun(tilesetAddress) as ISpriteRun;
		if (tileset == null)
		{
			if (tableIndex != -1)
			{
				int ignore = 0;
				tilesetAddress = FindMatchingTileset(this, Model, tableIndex, ref ignore);
				tileset = model.GetNextRun(tilesetAddress) as ISpriteRun;
			}
			else
			{
				tileset = model.GetNextRun(arrayTilesetAddress) as ISpriteRun;
			}
		}
		if (tileset == null || tileset is ITilemapRun)
		{
			return new int[Format.TileWidth * 8, Format.TileHeight * 8];
		}
		byte[] tiles = tileset.GetData();
		if (tiles == null)
		{
			return null;
		}
		return GetPixels(mapData, tiles, Format, BytesPerTile);
	}

	/// <param name="mapData">The decompressed tilemap data</param>
	/// <param name="tile">The index of the tile, from 0 to tileWidth*tileHeight</param>
	public static (int paletteIndex, bool hFlip, bool vFlip, int tileIndex) ReadTileData(byte[] mapData, int tile, int bytesPerTile)
	{
		if (bytesPerTile == 1)
		{
			return (paletteIndex: 0, hFlip: false, vFlip: false, tileIndex: mapData[tile]);
		}
		int num = mapData.ReadMultiByteValue(tile * 2, 2);
		int tileIndex = num & 0x3FF;
		bool hFlip = ((num >> 10) & 1) == 1;
		bool vFlip = ((num >> 11) & 1) == 1;
		return (paletteIndex: (num >> 12) & 0xF, hFlip: hFlip, vFlip: vFlip, tileIndex: tileIndex);
	}

	public static void WriteTileData(byte[] tileData, int index, int paletteIndex, bool hFlip, bool vFlip, int tileIndex)
	{
		int packedData = 0;
		packedData |= tileIndex;
		if (hFlip)
		{
			packedData |= 0x400;
		}
		if (vFlip)
		{
			packedData |= 0x800;
		}
		packedData |= paletteIndex << 12;
		tileData[index * 2] = (byte)packedData;
		tileData[index * 2 + 1] = (byte)(packedData >> 8);
	}

	public static int[,] GetPixels(byte[] mapData, byte[] tiles, TilemapFormat format, int bytesPerTile)
	{
		int tileSize = format.BitsPerPixel * 8;
		int[,] result = new int[format.TileWidth * 8, format.TileHeight * 8];
		for (int y = 0; y < format.TileHeight; y++)
		{
			int yStart = y * 8;
			for (int x = 0; x < format.TileWidth; x++)
			{
				(int paletteIndex, bool hFlip, bool vFlip, int tileIndex) tuple = ReadTileData(mapData, format.TileWidth * y + x, bytesPerTile);
				int pal = tuple.paletteIndex;
				bool hFlip = tuple.hFlip;
				bool vFlip = tuple.vFlip;
				int item = tuple.tileIndex;
				pal <<= 4;
				int tileStart = item * tileSize;
				int[,] pixels = SpriteRun.GetPixels(tiles, tileStart, 1, 1, format.BitsPerPixel);
				int xStart = x * 8;
				for (int yy = 0; yy < 8; yy++)
				{
					for (int xx = 0; xx < 8; xx++)
					{
						int inX = (hFlip ? (7 - xx) : xx);
						int inY = (vFlip ? (7 - yy) : yy);
						result[xStart + xx, yStart + yy] = pixels[inX, inY] + pal;
					}
				}
			}
		}
		return result;
	}

	public static byte[] GetData(byte[] mapData, byte[] tiles, TilemapFormat format, int bytesPerTile)
	{
		throw new NotImplementedException();
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, int page, int[,] pixels)
	{
		return SetPixels(this, model, token, page, pixels, ref arrayTilesetAddress, ReplaceData);
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, IReadOnlyList<int[,]> tiles)
	{
		throw new NotImplementedException();
	}

	public static ITilemapRun SetPixels(ITilemapRun run, IDataModel model, ModelDelta token, int page, int[,] pixels, ref int arrayTilesetAddress, Func<byte[], ModelDelta, ITilemapRun> replaceData)
	{
		(int[,], int)[,] tileData = Tilize(pixels, run.Format.BitsPerPixel);
		IReadOnlyList<int[,]> tiles = GetUniqueTiles(tileData, run.BytesPerTile == 2);
		int tilesetAddress = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, run.Format.MatchingTileset);
		ISpriteRun tileset = model.GetNextRun(tilesetAddress) as ISpriteRun;
		if (tileset == null)
		{
			FindMatchingTileset(run, model, -1, ref arrayTilesetAddress);
			tileset = model.GetNextRun(arrayTilesetAddress) as ISpriteRun;
		}
		HashSet<int> tilesToKeep = new HashSet<int>((tileset.DecompressedLength / tileset.SpriteFormat.BitsPerPixel / 8).Range());
		foreach (int tile in GetUsedTiles(run).ToHashSet())
		{
			tilesToKeep.Remove(tile);
		}
		foreach (int tile2 in tileset.GetFillerTiles())
		{
			tilesToKeep.Remove(tile2);
		}
		foreach (ITilemapRun tilemap in tileset.FindDependentTilemaps(model).Except(run))
		{
			tilesToKeep.AddRange(GetUsedTiles(tilemap));
		}
		tilesToKeep.Add(0);
		IReadOnlyList<int[,]> previousTiles = Tilize(tileset.GetData(), run.Format.BitsPerPixel);
		int tileWidth = tileData.GetLength(0);
		int tileHeight = tileData.GetLength(1);
		List<int> originalTilemap = GetUsedTiles(run).ToList();
		for (int i = 0; i < originalTilemap.Count; i++)
		{
			int y = i / tileWidth;
			int x = i % tileWidth;
			if (y >= tileHeight || previousTiles.Count <= originalTilemap[i])
			{
				break;
			}
			if (TilesMatch(previousTiles[originalTilemap[i]], tileData[x, y].Item1, flipPossible: false) == TileMatchType.Normal)
			{
				tilesToKeep.Add(originalTilemap[i]);
			}
		}
		tiles = MergeTilesets(previousTiles, tilesToKeep, tiles, run.BytesPerTile == 2);
		tileset.SetPixels(model, token, tiles);
		byte[] mapData = run.GetTilemapData();
		for (int j = 0; j < tileHeight; j++)
		{
			for (int k = 0; k < tileWidth; k++)
			{
				int i2 = j * tileWidth + k;
				var (tile3, paletteIndex) = tileData[k, j];
				var (tileIndex, matchType) = FindMatch(tile3, tiles, run.BytesPerTile == 2);
				if (tileIndex == -1)
				{
					tileIndex = 0;
				}
				if (run.BytesPerTile == 2)
				{
					int mapping = PackMapping(paletteIndex, matchType, tileIndex);
					mapData[i2 * 2] = (byte)mapping;
					mapData[i2 * 2 + 1] = (byte)(mapping >> 8);
				}
				else
				{
					mapData[i2] = (byte)tileIndex;
				}
			}
		}
		return replaceData(mapData, token);
	}

	/// <param name="newRawData">Uncompressed data that we want to compress and insert.</param>
	public ITilemapRun ReplaceData(byte[] newRawData, ModelDelta token)
	{
		byte[] dataBefore = LZRun.Decompress(Model, Start, allowLengthErrors: true);
		if (dataBefore != null && Enumerable.SequenceEqual(dataBefore, newRawData))
		{
			return this;
		}
		IReadOnlyList<byte> newModelData = LZRun.Compress(newRawData, 0, newRawData.Length);
		LzTilemapRun newRun = Model.RelocateForExpansion(token, this, newModelData.Count);
		for (int i = 0; i < newModelData.Count; i++)
		{
			token.ChangeData(Model, newRun.Start + i, newModelData[i]);
		}
		for (int j = newModelData.Count; j < Length; j++)
		{
			token.ChangeData(Model, newRun.Start + j, byte.MaxValue);
		}
		newRun = new LzTilemapRun(Format, Model, newRun.Start, newRun.PointerSources);
		Model.ObserveRunWritten(token, newRun);
		return newRun;
	}

	public static IEnumerable<int> GetUsedTiles(ITilemapRun tilemap)
	{
		byte[] mapData = tilemap.GetTilemapData();
		for (int y = 0; y < tilemap.Format.TileHeight; y++)
		{
			for (int x = 0; x < tilemap.Format.TileWidth; x++)
			{
				yield return mapData.ReadMultiByteValue((tilemap.Format.TileWidth * y + x) * tilemap.BytesPerTile, tilemap.BytesPerTile) & 0x3FF;
			}
		}
	}

	public static int PackMapping(int paletteIndex, TileMatchType matchType, int tileIndex)
	{
		int hFlip = ((matchType == TileMatchType.HFlip || matchType == TileMatchType.BFlip) ? 1 : 0);
		int vFlip = ((matchType == TileMatchType.VFlip || matchType == TileMatchType.BFlip) ? 1 : 0);
		return (paletteIndex << 12) | (vFlip << 11) | (hFlip << 10) | tileIndex;
	}

	public static IReadOnlyList<int[,]> MergeTilesets(IReadOnlyList<int[,]> previous, ISet<int> tilesToKeep, IReadOnlyList<int[,]> newTiles, bool allowFlips)
	{
		for (int i = 0; i < newTiles.Count; i++)
		{
			(int, TileMatchType) match = FindMatch(newTiles[i], previous, allowFlips);
			if (match.Item1 != -1)
			{
				tilesToKeep.Add(match.Item1);
			}
		}
		int newListIndex = 0;
		List<int[,]> mergedList = new List<int[,]>();
		for (int j = 0; j < previous.Count; j++)
		{
			if (tilesToKeep.Contains(j))
			{
				mergedList.Add(previous[j]);
				continue;
			}
			while (newListIndex < newTiles.Count)
			{
				if (FindMatch(newTiles[newListIndex], mergedList, allowFlips).index != -1)
				{
					newListIndex++;
					continue;
				}
				if (FindMatch(newTiles[newListIndex], previous, allowFlips).index == -1)
				{
					break;
				}
				newListIndex++;
			}
			if (newListIndex == newTiles.Count)
			{
				break;
			}
			mergedList.Add(newTiles[newListIndex]);
			newListIndex++;
		}
		for (int k = mergedList.Count; k < previous.Count; k++)
		{
			if (tilesToKeep.Contains(k))
			{
				mergedList.Add(previous[k]);
			}
			else
			{
				mergedList.Add(previous[0]);
			}
		}
		for (; newListIndex < newTiles.Count; newListIndex++)
		{
			if (FindMatch(newTiles[newListIndex], mergedList, allowFlips).index == -1)
			{
				mergedList.Add(newTiles[newListIndex]);
			}
		}
		return mergedList;
	}

	public static IReadOnlyList<int[,]> Tilize(byte[] rawData, int bitsPerPixel)
	{
		List<int[,]> results = new List<int[,]>();
		int tileSize = 8 * bitsPerPixel;
		for (int i = 0; i < rawData.Length; i += tileSize)
		{
			results.Add(SpriteRun.GetPixels(rawData, i, 1, 1, bitsPerPixel));
		}
		return results;
	}

	public static (int[,] pixels, int palette)[,] Tilize(int[,] pixels, int bitsPerPixel)
	{
		int tileWidth = pixels.GetLength(0) / 8;
		int tileHeight = pixels.GetLength(1) / 8;
		int mod = ((bitsPerPixel == 4) ? 16 : 256);
		(int[,], int)[,] result = new (int[,], int)[tileWidth, tileHeight];
		for (int y = 0; y < tileHeight; y++)
		{
			int yStart = y * 8;
			for (int x = 0; x < tileWidth; x++)
			{
				int xStart = x * 8;
				int palette = pixels[xStart, yStart] / mod;
				int[,] tile = new int[8, 8];
				for (int yy = 0; yy < 8; yy++)
				{
					for (int xx = 0; xx < 8; xx++)
					{
						tile[xx, yy] = pixels[xStart + xx, yStart + yy] % mod;
					}
				}
				result[x, y] = (tile, palette);
			}
		}
		return result;
	}

	/// <summary>How many different tiles a tilemap can use: 1024 if its entries are two bytes (10 bits), 256 if they are one byte.</summary>
	public static int TileLimit(bool twoByteEntries)
	{
		if (!twoByteEntries)
		{
			return 256;
		}
		return 1024;
	}

	public static IReadOnlyList<int[,]> GetUniqueTiles((int[,] pixels, int palette)[,] tiles, bool allowFlips)
	{
		int tileLimit = TileLimit(allowFlips);
		int tileWidth = tiles.GetLength(0);
		int tileHeight = tiles.GetLength(1);
		List<int[,]> result = new List<int[,]> { new int[8, 8] };
		for (int y = 0; y < tileHeight; y++)
		{
			for (int x = 0; x < tileWidth; x++)
			{
				if (result.Count == tileLimit)
				{
					break;
				}
				int[,] pixels = tiles[x, y].pixels;
				if (!result.Any((int[,] tile) => TilesMatch(tile, pixels, allowFlips) != TileMatchType.None))
				{
					result.Add(pixels);
				}
			}
		}
		return result;
	}

	public static TileMatchType TilesMatch(int[,] a, int[,] b, bool flipPossible)
	{
		bool normal_possible = true;
		bool hFlip_possible = flipPossible;
		bool vFlip_possible = flipPossible;
		bool bFlip_possible = flipPossible;
		for (int y = 0; y < 8; y++)
		{
			for (int x = 0; x < 8; x++)
			{
				normal_possible &= a[x, y] == b[x, y];
				hFlip_possible &= a[x, y] == b[7 - x, y];
				vFlip_possible &= a[x, y] == b[x, 7 - y];
				bFlip_possible &= a[x, y] == b[7 - x, 7 - y];
			}
			if (!normal_possible && !hFlip_possible && !vFlip_possible && !bFlip_possible)
			{
				return TileMatchType.None;
			}
		}
		if (normal_possible)
		{
			return TileMatchType.Normal;
		}
		if (hFlip_possible)
		{
			return TileMatchType.HFlip;
		}
		if (vFlip_possible)
		{
			return TileMatchType.VFlip;
		}
		if (bFlip_possible)
		{
			return TileMatchType.BFlip;
		}
		return TileMatchType.None;
	}

	/// <summary>
	/// If there is a tile that matches exactly, return that one (TileMatchType.Normal)
	/// Otherwise, return the first tile that matches, or (-1, None) if no tiles match.
	/// </summary>
	public static (int index, TileMatchType matchType) FindMatch(int[,] tile, IReadOnlyList<int[,]> collection, bool allowFlips)
	{
		(int, TileMatchType) bestMatch = (-1, TileMatchType.None);
		for (int i = 0; i < collection.Count; i++)
		{
			TileMatchType match = TilesMatch(tile, collection[i], allowFlips);
			switch (match)
			{
			case TileMatchType.Normal:
				return (index: i, matchType: match);
			case TileMatchType.None:
				continue;
			}
			if (bestMatch.Item1 == -1)
			{
				bestMatch = (i, match);
			}
		}
		return bestMatch;
	}

	public int FindMatchingTileset(IDataModel model)
	{
		return FindMatchingTileset(this, model, -1, ref arrayTilesetAddress);
	}

	public static int FindMatchingTileset(ITilemapRun run, IDataModel model, int arrayIndex, ref int arrayTilesetAddress)
	{
		string hint = run.Format.MatchingTileset;
		IFormattedRun hintRun = ((hint == null) ? model.GetNextRun(run.PointerSources[0]) : model.GetNextRun(model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, hint)));
		if (hintRun is LzTilesetRun)
		{
			arrayTilesetAddress = hintRun.Start;
			return arrayTilesetAddress;
		}
		if (!(hintRun is ITableRun hintTable))
		{
			return hintRun.Start;
		}
		SortedSpan<int> pointerSources = run.PointerSources;
		if (pointerSources == null || pointerSources.Count == 0)
		{
			return -134217728;
		}
		int tilemapPointer = run.PointerSources[0];
		ITableRun tilemapTable = model.GetNextRun(tilemapPointer) as ITableRun;
		for (int i = 1; i < run.PointerSources.Count; i++)
		{
			if (tilemapTable != null)
			{
				break;
			}
			tilemapPointer = run.PointerSources[i];
			tilemapTable = model.GetNextRun(tilemapPointer) as ITableRun;
		}
		if (tilemapTable == null)
		{
			return hintRun.Start;
		}
		int tilemapIndex = (tilemapPointer - tilemapTable.Start) / tilemapTable.ElementLength;
		if (arrayIndex != -1)
		{
			tilemapIndex = arrayIndex;
		}
		int segmentOffset = 0;
		for (int j = 0; j < hintTable.ElementContent.Count; j++)
		{
			if (hintTable.ElementContent[j] is ArrayRunPointerSegment segment && (run.Format.TilesetTableMember == null || segment.Name == run.Format.TilesetTableMember) && LzTilesetRun.TryParseTilesetFormat(segment.InnerFormat, out var _))
			{
				int source = hintTable.Start + hintTable.ElementLength * tilemapIndex + segmentOffset;
				if (model.GetNextRun(model.ReadPointer(source)) is LzTilesetRun tilesetRun)
				{
					arrayTilesetAddress = tilesetRun.Start;
					return arrayTilesetAddress;
				}
			}
			segmentOffset += hintTable.ElementContent[j].Length;
		}
		return hintRun.Start;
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
		return new LzTilemapRun(Format, Model, Start, newPointerSources);
	}

	public ISpriteRun Duplicate(SpriteFormat format)
	{
		return new LzSpriteRun(format, Model, Start, PointerSources);
	}

	ITilemapRun ITilemapRun.Duplicate(TilemapFormat format)
	{
		return Duplicate(format);
	}

	public LzTilemapRun Duplicate(TilemapFormat format)
	{
		return new LzTilemapRun(format, Model, Start, PointerSources);
	}
}
