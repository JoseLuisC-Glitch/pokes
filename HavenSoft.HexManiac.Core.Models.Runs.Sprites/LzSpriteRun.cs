using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public class LzSpriteRun : PagedLZRun, ISpriteRun, IPagedRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	private int lastFormatRequested = int.MaxValue;

	public SpriteFormat SpriteFormat { get; }

	public override string FormatString { get; }

	public override int Pages => LZRun.ReadDecompressedLength(Model, Start) / SpriteFormat.ExpectedByteLength;

	public bool SupportsImport => true;

	public bool SupportsEdit => true;

	protected override int UncompressedPageLength => SpriteFormat.ExpectedByteLength;

	public LzSpriteRun(SpriteFormat spriteFormat, IDataModel data, int start, SortedSpan<int> sources = null)
		: base(data, start, spriteFormat.AllowLengthErrors, sources)
	{
		SpriteFormat = spriteFormat;
		if (!IsValidDecompressedLength(DecompressedLength))
		{
			InvalidateLength();
		}
		string hintContent = string.Empty;
		if (!string.IsNullOrEmpty(spriteFormat.PaletteHint))
		{
			hintContent = hintContent + "|" + spriteFormat.PaletteHint;
		}
		FormatString = $"`lzs{spriteFormat.BitsPerPixel}x{spriteFormat.TileWidth}x{spriteFormat.TileHeight}{hintContent}`";
	}

	protected override bool IsValidDecompressedLength(int decompressedLength)
	{
		return SpriteFormat.ExpectedByteLength <= decompressedLength;
	}

	public static bool TryParseSpriteFormat(string pointerFormat, out SpriteFormat spriteFormat)
	{
		spriteFormat = default;
		if (!pointerFormat.StartsWith("`lzs") || !pointerFormat.EndsWith("`"))
		{
			return false;
		}
		return TryParseDimensions(pointerFormat, out spriteFormat);
	}

	public static bool TryParseDimensions(string format, out SpriteFormat spriteFormat)
	{
		spriteFormat = default;
		string[] hintSplit = format.Substring(4, format.Length - 5).Split('|');
		string[] dimensionsAsText = hintSplit[0].Split('x');
		if (dimensionsAsText.Length != 3)
		{
			return false;
		}
		bool allowLengthErrors = dimensionsAsText[2].EndsWith("!");
		if (allowLengthErrors)
		{
			dimensionsAsText[2] = dimensionsAsText[2].Substring(0, dimensionsAsText[2].Length - 1);
		}
		if (!int.TryParse(dimensionsAsText[0], out var bitsPerPixel))
		{
			return false;
		}
		if (!bitsPerPixel.IsAny(1, 2, 4, 8))
		{
			return false;
		}
		if (!int.TryParse(dimensionsAsText[1], out var width))
		{
			return false;
		}
		if (!int.TryParse(dimensionsAsText[2], out var height))
		{
			return false;
		}
		if (width < 1 || height < 1)
		{
			return false;
		}
		if (width > 100 || height > 1024)
		{
			return false;
		}
		string hint = ((hintSplit.Length == 2) ? hintSplit[1] : null);
		spriteFormat = new SpriteFormat(bitsPerPixel, width, height, hint, allowLengthErrors);
		return true;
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
		return new LzSpriteRun(SpriteFormat, Model, Start, newPointerSources);
	}

	public ISpriteRun Duplicate(SpriteFormat format)
	{
		return new LzSpriteRun(format, Model, Start, PointerSources);
	}

	public byte[] GetData()
	{
		return LZRun.Decompress(Model, Start, SpriteFormat.AllowLengthErrors);
	}

	public int[,] GetPixels(IDataModel model, int page, int tableIndex)
	{
		byte[] data = LZRun.Decompress(model, Start, AllowLengthErrors);
		if (data == null)
		{
			return null;
		}
		return SpriteRun.GetPixels(data, SpriteFormat.ExpectedByteLength * page, SpriteFormat.TileWidth, SpriteFormat.TileHeight, SpriteFormat.BitsPerPixel);
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, int page, int[,] pixels)
	{
		byte[] data = LZRun.Decompress(model, Start, allowLengthErrors: true);
		page %= Pages;
		int pageLength = SpriteFormat.TileWidth * SpriteFormat.TileHeight * 8 * SpriteFormat.BitsPerPixel;
		if (SpriteFormat.BitsPerPixel == 4 && pixels[0, 0] >= 16)
		{
			int num = pixels.GetLength(0);
			int num2 = pixels.GetLength(1);
			int width = num;
			int height = num2;
			for (int x = 0; x < width; x++)
			{
				for (int y = 0; y < height; y++)
				{
					pixels[x, y] &= 15;
				}
			}
		}
		byte[] dataBefore = (byte[])data.Clone();
		SpriteRun.SetPixels(data, page * pageLength, pixels, SpriteFormat.BitsPerPixel);
		if (Enumerable.SequenceEqual(data, dataBefore))
		{
			return this;
		}
		IReadOnlyList<byte> newModelData = LZRun.Compress(data, 0, data.Length);
		ISpriteRun newRun = model.RelocateForExpansion(token, this, newModelData.Count);
		for (int i = 0; i < newModelData.Count; i++)
		{
			token.ChangeData(model, newRun.Start + i, newModelData[i]);
		}
		for (int j = newModelData.Count; j < Length; j++)
		{
			token.ChangeData(model, newRun.Start + j, byte.MaxValue);
		}
		newRun = new LzSpriteRun(SpriteFormat, model, newRun.Start, newRun.PointerSources);
		model.ObserveRunWritten(token, newRun);
		return newRun;
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, IReadOnlyList<int[,]> tiles)
	{
		return LzTilesetRun.SetPixels(this, model, token, tiles, (int start, SortedSpan<int> sources) => new LzSpriteRun(SpriteFormat, model, start, sources));
	}

	public LzSpriteRun IncreaseHeight(int tiles, ModelDelta token)
	{
		byte[] longerData = LZRun.Decompress(Model, Start).Concat(new byte[SpriteFormat.ExpectedByteLength / SpriteFormat.TileHeight * tiles]).ToArray();
		IReadOnlyList<byte> newModelData = LZRun.Compress(longerData, 0, longerData.Length);
		LzSpriteRun newRun = Model.RelocateForExpansion(token, this, newModelData.Count);
		for (int i = 0; i < newModelData.Count; i++)
		{
			token.ChangeData(Model, newRun.Start + i, newModelData[i]);
		}
		for (int j = newModelData.Count; j < Length; j++)
		{
			token.ChangeData(Model, newRun.Start + j, byte.MaxValue);
		}
		newRun = new LzSpriteRun(new SpriteFormat(SpriteFormat.BitsPerPixel, SpriteFormat.TileWidth, SpriteFormat.TileHeight + tiles, SpriteFormat.PaletteHint, SpriteFormat.AllowLengthErrors), Model, newRun.Start, newRun.PointerSources);
		Model.ObserveRunWritten(token, newRun);
		return newRun;
	}
}
