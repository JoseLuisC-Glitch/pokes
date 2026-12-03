using System;
using System.Collections.Generic;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public class SpriteRun : BaseRun, ISpriteRun, IPagedRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	private readonly int bitsPerPixel;

	private readonly int tileWidth;

	private readonly int tileHeight;

	private int lastFormatRequested = int.MaxValue;

	public IDataModel Model { get; }

	public SpriteFormat SpriteFormat { get; }

	public int Pages => 1;

	public override int Length { get; }

	public override string FormatString { get; }

	public bool SupportsImport => true;

	public bool SupportsEdit => true;

	public int DecompressedLength => Length;

	public SpriteRun(IDataModel model, int start, SpriteFormat format, SortedSpan<int> sources = null)
		: base(start, sources)
	{
		Model = model;
		SpriteFormat = format;
		bitsPerPixel = format.BitsPerPixel;
		tileWidth = format.TileWidth;
		tileHeight = format.TileHeight;
		Length = tileWidth * tileHeight * bitsPerPixel * 8;
		FormatString = $"`ucs{bitsPerPixel}x{tileWidth}x{tileHeight}";
		if (!string.IsNullOrEmpty(format.PaletteHint))
		{
			FormatString = FormatString + "|" + format.PaletteHint;
		}
		FormatString += "`";
	}

	public static bool TryParseSpriteFormat(string pointerFormat, out SpriteFormat spriteFormat)
	{
		spriteFormat = default;
		if (!pointerFormat.StartsWith("`ucs") || !pointerFormat.EndsWith("`"))
		{
			return false;
		}
		return LzSpriteRun.TryParseDimensions(pointerFormat, out spriteFormat);
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		LzUncompressed basicFormat = new LzUncompressed(index);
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
		return new SpriteRun(Model, Start, SpriteFormat, newPointerSources);
	}

	ISpriteRun ISpriteRun.Duplicate(SpriteFormat format)
	{
		return Duplicate(format);
	}

	public SpriteRun Duplicate(SpriteFormat format)
	{
		return new SpriteRun(Model, Start, format, PointerSources);
	}

	public byte[] GetData()
	{
		byte[] data = new byte[SpriteFormat.ExpectedByteLength];
		Array.Copy(Model.RawData, Start, data, 0, data.Length);
		return data;
	}

	public int[,] GetPixels(IDataModel model, int page, int tableIndex)
	{
		int pageSize = 8 * bitsPerPixel * tileWidth * tileHeight;
		return GetPixels(model, Start + page * pageSize, tileWidth, tileHeight, bitsPerPixel);
	}

	/// <summary>
	/// convert from raw values to palette-index values
	/// </summary>
	public static int[,] GetPixels(IReadOnlyList<byte> data, int start, int tileWidth, int tileHeight, int bitsPerPixel)
	{
		int[,] result = new int[8 * tileWidth, 8 * tileHeight];
		for (int y = 0; y < tileHeight; y++)
		{
			int yOffset = y * 8;
			for (int x = 0; x < tileWidth; x++)
			{
				int tileStart = (y * tileWidth + x) * 8 * bitsPerPixel + start;
				int xOffset = x * 8;
				switch (bitsPerPixel)
				{
				case 4:
				{
					for (int l = 0; l < 32; l++)
					{
						int xx3 = l % 4;
						int yy3 = l / 4;
						int raw4 = ((tileStart + l < data.Count) ? data[tileStart + l] : 0);
						result[xOffset + xx3 * 2, yOffset + yy3] = raw4 & 0xF;
						result[xOffset + xx3 * 2 + 1, yOffset + yy3] = raw4 >> 4;
					}
					break;
				}
				case 8:
				{
					for (int j = 0; j < 64; j++)
					{
						int xx = j % 8;
						int yy = j / 8;
						int raw2 = ((tileStart + j < data.Count) ? data[tileStart + j] : 0);
						result[xOffset + xx, yOffset + yy] = raw2;
					}
					break;
				}
				case 2:
				{
					for (int k = 0; k < 16; k++)
					{
						int xx2 = k % 2;
						int yy2 = k / 2;
						xx2 = 1 - xx2;
						int raw3 = ((tileStart + k < data.Count) ? data[tileStart + k] : 0);
						result[xOffset + xx2 * 4, yOffset + yy2] = (raw3 >> 6) & 3;
						result[xOffset + xx2 * 4 + 1, yOffset + yy2] = (raw3 >> 4) & 3;
						result[xOffset + xx2 * 4 + 2, yOffset + yy2] = (raw3 >> 2) & 3;
						result[xOffset + xx2 * 4 + 3, yOffset + yy2] = raw3 & 3;
					}
					break;
				}
				case 1:
				{
					for (int i = 0; i < 8; i++)
					{
						int raw = ((tileStart + i < data.Count) ? data[tileStart + i] : 0);
						result[xOffset, yOffset + i] = raw & 1;
						result[xOffset + 1, yOffset + i] = (raw >> 1) & 1;
						result[xOffset + 2, yOffset + i] = (raw >> 2) & 1;
						result[xOffset + 3, yOffset + i] = (raw >> 3) & 1;
						result[xOffset + 4, yOffset + i] = (raw >> 4) & 1;
						result[xOffset + 5, yOffset + i] = (raw >> 5) & 1;
						result[xOffset + 6, yOffset + i] = (raw >> 6) & 1;
						result[xOffset + 7, yOffset + i] = (raw >> 7) & 1;
					}
					break;
				}
				}
			}
		}
		return result;
	}

	public static void SetPixels(byte[] data, int start, int[,] pixels, int bitsPerPixel)
	{
		int length = pixels.GetLength(0);
		int height = pixels.GetLength(1);
		int tileWidth = length / 8;
		int tileHeight = height / 8;
		switch (bitsPerPixel)
		{
		case 4:
		{
			for (int num3 = 0; num3 < tileHeight; num3++)
			{
				int yOffset4 = num3 * 8;
				for (int num4 = 0; num4 < tileWidth; num4++)
				{
					int xOffset4 = num4 * 8;
					for (int num5 = 0; num5 < 32; num5++)
					{
						if (start >= data.Length)
						{
							break;
						}
						int xx3 = num5 % 4;
						int yy3 = num5 / 4;
						int low = pixels[xOffset4 + xx3 * 2, yOffset4 + yy3] & 0xF;
						int high = pixels[xOffset4 + xx3 * 2 + 1, yOffset4 + yy3] & 0xF;
						data[start] = (byte)((high << 4) | low);
						start++;
					}
				}
			}
			break;
		}
		case 8:
		{
			for (int k = 0; k < tileHeight; k++)
			{
				int yOffset2 = k * 8;
				for (int l = 0; l < tileWidth; l++)
				{
					int xOffset2 = l * 8;
					for (int m = 0; m < 64; m++)
					{
						if (start >= data.Length)
						{
							break;
						}
						int xx = m % 8;
						int yy = m / 8;
						data[start] = (byte)pixels[xOffset2 + xx, yOffset2 + yy];
						start++;
					}
				}
			}
			break;
		}
		case 2:
		{
			for (int n = 0; n < tileHeight; n++)
			{
				int yOffset3 = n * 8;
				for (int num = 0; num < tileWidth; num++)
				{
					int xOffset3 = num * 8;
					for (int num2 = 0; num2 < 16; num2++)
					{
						if (start >= data.Length)
						{
							break;
						}
						int xx2 = num2 % 2;
						int yy2 = num2 / 2;
						xx2 = 1 - xx2;
						int a = pixels[xOffset3 + xx2 * 4, yOffset3 + yy2];
						int b = pixels[xOffset3 + xx2 * 4 + 1, yOffset3 + yy2];
						int c = pixels[xOffset3 + xx2 * 4 + 2, yOffset3 + yy2];
						int d = pixels[xOffset3 + xx2 * 4 + 3, yOffset3 + yy2];
						data[start] = (byte)((a << 6) | (b << 4) | (c << 2) | d);
						start++;
					}
				}
			}
			break;
		}
		case 1:
		{
			for (int y = 0; y < tileHeight; y++)
			{
				int yOffset = y * 8;
				for (int x = 0; x < tileWidth; x++)
				{
					int xOffset = x * 8;
					for (int i = 0; i < 8; i++)
					{
						if (start >= data.Length)
						{
							break;
						}
						byte newValue = 0;
						for (int j = 0; j < 8; j++)
						{
							newValue |= (byte)(pixels[xOffset + j, yOffset + i] << j);
						}
						data[start] = newValue;
						start++;
					}
				}
			}
			break;
		}
		default:
			throw new NotImplementedException();
		}
	}

	public SpriteRun IncreaseHeight(int units, ModelDelta token)
	{
		if (units < 1)
		{
			return this;
		}
		byte[] data = GetData();
		SpriteFormat format = SpriteFormat;
		byte[] newData = new byte[data.Length + units * format.BitsPerPixel * 8 * format.TileWidth];
		Array.Copy(data, newData, data.Length);
		SpriteRun newRun = Model.RelocateForExpansion(token, this, newData.Length);
		token.ChangeData(Model, newRun.Start, newData);
		newRun = newRun.Duplicate(new SpriteFormat(format.BitsPerPixel, format.TileWidth, format.TileHeight + units, format.PaletteHint, format.AllowLengthErrors));
		Model.ObserveRunWritten(token, newRun);
		return newRun;
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, int page, int[,] pixels)
	{
		byte[] data = new byte[pixels.Length * SpriteFormat.BitsPerPixel / 8];
		SetPixels(data, 0, pixels, SpriteFormat.BitsPerPixel);
		for (int i = 0; i < data.Length; i++)
		{
			token.ChangeData(model, Start + i, data[i]);
		}
		return this;
	}

	public ISpriteRun SetPixels(IDataModel model, ModelDelta token, IReadOnlyList<int[,]> tiles)
	{
		return LzTilesetRun.SetPixels(this, model, token, tiles, (int start, SortedSpan<int> sources) => new SpriteRun(model, start, SpriteFormat, sources));
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		while (length > 0)
		{
			if (start == Start + Length - 1)
			{
				builder.Append(model[start].ToHexString());
			}
			else
			{
				if (Start > start || start >= Start + Length)
				{
					break;
				}
				builder.Append(model[start].ToHexString() + " ");
			}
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
}
