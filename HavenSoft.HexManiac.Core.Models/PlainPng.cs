using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// A small PNG reader and writer that does not need any windowing code, so the same code runs in the app and in the tests.
/// The reader understands every PNG a picture program can save (all colour types and bit depths, interlaced or not, any scanline filter, several data chunks)
/// and refuses damaged files with a sentence that can be shown to the user. The writer makes a palette picture (4 bits per pixel for 16 colours or fewer).
/// </summary>
public static class PlainPng
{
	private record Chunk(string Type, int Start, int Length);

	private record Pass(int X, int Y, int StepX, int StepY, int Width, int Height);

	private static readonly byte[] Signature = new byte[8] { 137, 80, 78, 71, 13, 10, 26, 10 };

	private static readonly (int x, int y, int stepX, int stepY)[] Adam7 = new (int, int, int, int)[7]
	{
		(0, 0, 8, 8),
		(4, 0, 8, 8),
		(0, 4, 4, 8),
		(2, 0, 4, 4),
		(0, 2, 2, 4),
		(1, 0, 2, 2),
		(0, 1, 1, 2)
	};

	private static uint[] crcTable;

	public static bool HasPngSignature(byte[] file)
	{
		if (file == null || file.Length < Signature.Length)
		{
			return false;
		}
		for (int i = 0; i < Signature.Length; i++)
		{
			if (file[i] != Signature[i])
			{
				return false;
			}
		}
		return true;
	}

	public static bool TryReadHeader(byte[] file, out PngHeader header, out string error)
	{
		header = null;
		if (TryReadChunks(file, out List<Chunk> chunks, out error))
		{
			return TryParseHeader(file, chunks, out header, out error);
		}
		return false;
	}

	/// <summary>
	/// Reads the whole picture. A picture with more than <paramref name="maxPixels" /> pixels is refused (before it is unpacked).
	/// </summary>
	public static bool TryDecode(byte[] file, out PngPicture picture, out string error, int maxPixels = 16777216)
	{
		picture = null;
		if (!TryReadChunks(file, out List<Chunk> chunks, out error))
		{
			return false;
		}
		if (!TryParseHeader(file, chunks, out PngHeader header, out error))
		{
			return false;
		}
		if ((long)header.Width * (long)header.Height > maxPixels)
		{
			error = $"The picture is too big ({header.Width} x {header.Height} pixels).";
			return false;
		}
		byte[] paletteChunk = null;
		byte[] transparency = null;
		MemoryStream data = new MemoryStream();
		foreach (Chunk chunk in chunks)
		{
			if (chunk.Type == "PLTE" && paletteChunk == null)
			{
				paletteChunk = Slice(file, chunk);
			}
			else if (chunk.Type == "tRNS" && transparency == null)
			{
				transparency = Slice(file, chunk);
			}
			else if (chunk.Type == "IDAT")
			{
				data.Write(file, chunk.Start, chunk.Length);
			}
		}
		if (data.Length == 0L)
		{
			error = "The PNG file has no picture in it.";
			return false;
		}
		IReadOnlyList<int> palette = null;
		if (header.ColorType == PngColorType.Indexed)
		{
			if (paletteChunk == null || paletteChunk.Length == 0 || paletteChunk.Length % 3 != 0 || paletteChunk.Length > 768)
			{
				error = "The PNG file says it uses a palette, but the palette is missing or damaged.";
				return false;
			}
			List<int> colors = new List<int>();
			for (int i = 0; i < paletteChunk.Length; i += 3)
			{
				colors.Add((paletteChunk[i] << 16) | (paletteChunk[i + 1] << 8) | paletteChunk[i + 2]);
			}
			palette = colors;
		}
		int bitsPerPixel = Channels(header.ColorType) * header.BitDepth;
		int bytesPerPixel = Math.Max(1, bitsPerPixel / 8);
		List<Pass> passes = Passes(header.Width, header.Height, header.Interlaced);
		long expected = 0L;
		foreach (Pass pass in passes)
		{
			expected += (long)pass.Height * (long)(1 + (pass.Width * bitsPerPixel + 7) / 8);
		}
		if (expected > 1073741823)
		{
			error = "The picture is too big.";
			return false;
		}
		byte[] raw = new byte[expected];
		try
		{
			data.Position = 0L;
			using ZLibStream inflate = new ZLibStream(data, CompressionMode.Decompress);
			int read;
			int count;
			for (read = 0; read < raw.Length; read += count)
			{
				count = inflate.Read(raw, read, raw.Length - read);
				if (count <= 0)
				{
					break;
				}
			}
			if (read < raw.Length)
			{
				error = "The picture inside the PNG file is damaged (it is shorter than its size says).";
				return false;
			}
		}
		catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is NotSupportedException)
		{
			error = "The picture inside the PNG file is damaged and can't be unpacked.";
			return false;
		}
		bool indexed = header.ColorType == PngColorType.Indexed;
		int[,] indexes = (indexed ? new int[header.Width, header.Height] : null);
		byte[] rgba = (indexed ? null : new byte[header.Width * header.Height * 4]);
		int position = 0;
		foreach (Pass pass2 in passes)
		{
			int rowBytes = (pass2.Width * bitsPerPixel + 7) / 8;
			byte[] previous = new byte[rowBytes];
			byte[] current = new byte[rowBytes];
			for (int py = 0; py < pass2.Height; py++)
			{
				byte filter = raw[position];
				Array.Copy(raw, position + 1, current, 0, rowBytes);
				position += 1 + rowBytes;
				if (!TryUnfilter(filter, current, previous, bytesPerPixel))
				{
					error = $"The picture inside the PNG file is damaged (unknown line filter {filter}).";
					return false;
				}
				int y = pass2.Y + py * pass2.StepY;
				for (int px = 0; px < pass2.Width; px++)
				{
					int x = pass2.X + px * pass2.StepX;
					if (indexed)
					{
						int index = Sample(current, px, 0, 1, header.BitDepth);
						if (index >= palette.Count)
						{
							error = $"The PNG file uses colour number {index}, but its palette only has {palette.Count} colours.";
							return false;
						}
						indexes[x, y] = index;
					}
					else
					{
						WritePixel(rgba, (y * header.Width + x) * 4, current, px, header, transparency);
					}
				}
				byte[] array = previous;
				previous = current;
				current = array;
			}
		}
		picture = new PngPicture
		{
			Width = header.Width,
			Height = header.Height,
			IsIndexed = indexed,
			Indexes = indexes,
			Palette = palette,
			Rgba = rgba
		};
		return true;
	}

	private static byte[] Slice(byte[] file, Chunk chunk)
	{
		byte[] result = new byte[chunk.Length];
		Array.Copy(file, chunk.Start, result, 0, chunk.Length);
		return result;
	}

	private static int Channels(PngColorType type)
	{
		return type switch
		{
			PngColorType.Gray => 1, 
			PngColorType.Rgb => 3, 
			PngColorType.Indexed => 1, 
			PngColorType.GrayAlpha => 2, 
			_ => 4, 
		};
	}

	private static bool TryReadChunks(byte[] file, out List<Chunk> chunks, out string error)
	{
		chunks = new List<Chunk>();
		error = null;
		if (file == null || file.Length == 0)
		{
			error = "The file is empty.";
			return false;
		}
		if (!HasPngSignature(file))
		{
			error = "That file is not a PNG picture.";
			return false;
		}
		int position = Signature.Length;
		bool sawEnd = false;
		while (position + 12 <= file.Length)
		{
			long length = ReadInt(file, position) & 0xFFFFFFFFu;
			if (length > file.Length - position - 12)
			{
				error = "The PNG file is cut off (part of it is missing).";
				return false;
			}
			string type = Encoding.ASCII.GetString(file, position + 4, 4);
			if ((file[position + 4] & 0x20) == 0 && Crc(file, position + 4, 4 + (int)length) != ReadInt(file, position + 8 + (int)length))
			{
				error = "The PNG file is damaged (its " + type + " part does not match its checksum).";
				return false;
			}
			chunks.Add(new Chunk(type, position + 8, (int)length));
			position += 12 + (int)length;
			if (type == "IEND")
			{
				sawEnd = true;
				break;
			}
		}
		if (!sawEnd)
		{
			error = "The PNG file is cut off (it has no end).";
			return false;
		}
		return true;
	}

	private static bool TryParseHeader(byte[] file, List<Chunk> chunks, out PngHeader header, out string error)
	{
		header = null;
		error = null;
		if (chunks.Count == 0 || chunks[0].Type != "IHDR" || chunks[0].Length != 13)
		{
			error = "The PNG file is damaged (it does not start with a header).";
			return false;
		}
		int start = chunks[0].Start;
		int width = ReadInt(file, start);
		int height = ReadInt(file, start + 4);
		byte depth = file[start + 8];
		byte type = file[start + 9];
		if (width <= 0 || height <= 0)
		{
			error = "The PNG file is damaged (its size is not valid).";
			return false;
		}
		if (file[start + 10] != 0 || file[start + 11] != 0 || file[start + 12] > 1)
		{
			error = "The PNG file uses a method this program does not know.";
			return false;
		}
		if (!(type switch
		{
			0 => depth == 1 || depth == 2 || depth == 4 || depth == 8 || depth == 16, 
			2 => depth == 8 || depth == 16, 
			3 => depth == 1 || depth == 2 || depth == 4 || depth == 8, 
			4 => depth == 8 || depth == 16, 
			6 => depth == 8 || depth == 16, 
			_ => false, 
		}))
		{
			error = $"The PNG file is damaged (colour type {type} with {depth} bits is not valid).";
			return false;
		}
		header = new PngHeader
		{
			Width = width,
			Height = height,
			BitDepth = depth,
			ColorType = (PngColorType)type,
			Interlaced = (file[start + 12] == 1)
		};
		return true;
	}

	private static List<Pass> Passes(int width, int height, bool interlaced)
	{
		List<Pass> result = new List<Pass>();
		if (!interlaced)
		{
			result.Add(new Pass(0, 0, 1, 1, width, height));
			return result;
		}
		(int, int, int, int)[] adam = Adam7;
		for (int i = 0; i < adam.Length; i++)
		{
			(int, int, int, int) tuple = adam[i];
			int x = tuple.Item1;
			int y = tuple.Item2;
			int stepX = tuple.Item3;
			int stepY = tuple.Item4;
			int passWidth = (width - x + stepX - 1) / stepX;
			int passHeight = (height - y + stepY - 1) / stepY;
			if (passWidth > 0 && passHeight > 0)
			{
				result.Add(new Pass(x, y, stepX, stepY, passWidth, passHeight));
			}
		}
		return result;
	}

	private static bool TryUnfilter(byte filter, byte[] row, byte[] previous, int bytesPerPixel)
	{
		switch (filter)
		{
		case 0:
			return true;
		case 1:
		{
			for (int l = bytesPerPixel; l < row.Length; l++)
			{
				row[l] += row[l - bytesPerPixel];
			}
			return true;
		}
		case 2:
		{
			for (int j = 0; j < row.Length; j++)
			{
				row[j] += previous[j];
			}
			return true;
		}
		case 3:
		{
			for (int k = 0; k < row.Length; k++)
			{
				row[k] = (byte)(row[k] + (((k >= bytesPerPixel) ? row[k - bytesPerPixel] : 0) + previous[k] >> 1));
			}
			return true;
		}
		case 4:
		{
			for (int i = 0; i < row.Length; i++)
			{
				int a = ((i >= bytesPerPixel) ? row[i - bytesPerPixel] : 0);
				int b = previous[i];
				int c = ((i >= bytesPerPixel) ? previous[i - bytesPerPixel] : 0);
				int num = a + b - c;
				int num2 = Math.Abs(num - a);
				int num3 = Math.Abs(num - b);
				int num4 = Math.Abs(num - c);
				int pa = num2;
				int pb = num3;
				int pc = num4;
				row[i] = (byte)(row[i] + ((pa <= pb && pa <= pc) ? a : ((pb <= pc) ? b : c)));
			}
			return true;
		}
		default:
			return false;
		}
	}

	/// <summary>One sample (colour number or one channel of a colour) of the pixel at 'pixel' of an unfiltered row.</summary>
	private static int Sample(byte[] row, int pixel, int channel, int channels, int depth)
	{
		switch (depth)
		{
		case 8:
			return row[pixel * channels + channel];
		case 16:
		{
			int at = (pixel * channels + channel) * 2;
			return (row[at] << 8) | row[at + 1];
		}
		default:
		{
			int bit = (pixel * channels + channel) * depth;
			return (row[bit >> 3] >> 8 - depth - (bit & 7)) & ((1 << depth) - 1);
		}
		}
	}

	/// <summary>Scales a sample of any bit depth to 0..255.</summary>
	private static byte To8(int value, int depth)
	{
		if (depth == 8)
		{
			return (byte)value;
		}
		int max = (1 << depth) - 1;
		return (byte)((value * 255 + max / 2) / max);
	}

	private static void WritePixel(byte[] rgba, int at, byte[] row, int pixel, PngHeader header, byte[] transparency)
	{
		int depth = header.BitDepth;
		switch (header.ColorType)
		{
		case PngColorType.Gray:
		{
			int gray = Sample(row, pixel, 0, 1, depth);
			byte g8 = To8(gray, depth);
			rgba[at] = (rgba[at + 1] = (rgba[at + 2] = g8));
			rgba[at + 3] = (byte)((transparency == null || transparency.Length < 2 || gray != ((transparency[0] << 8) | transparency[1])) ? byte.MaxValue : 0);
			break;
		}
		case PngColorType.GrayAlpha:
		{
			byte g9 = To8(Sample(row, pixel, 0, 2, depth), depth);
			rgba[at] = (rgba[at + 1] = (rgba[at + 2] = g9));
			rgba[at + 3] = To8(Sample(row, pixel, 1, 2, depth), depth);
			break;
		}
		case PngColorType.Rgb:
		{
			int r = Sample(row, pixel, 0, 3, depth);
			int g = Sample(row, pixel, 1, 3, depth);
			int b = Sample(row, pixel, 2, 3, depth);
			rgba[at] = To8(r, depth);
			rgba[at + 1] = To8(g, depth);
			rgba[at + 2] = To8(b, depth);
			bool keyed = transparency != null && transparency.Length >= 6 && r == ((transparency[0] << 8) | transparency[1]) && g == ((transparency[2] << 8) | transparency[3]) && b == ((transparency[4] << 8) | transparency[5]);
			rgba[at + 3] = (byte)((!keyed) ? byte.MaxValue : 0);
			break;
		}
		default:
			rgba[at] = To8(Sample(row, pixel, 0, 4, depth), depth);
			rgba[at + 1] = To8(Sample(row, pixel, 1, 4, depth), depth);
			rgba[at + 2] = To8(Sample(row, pixel, 2, 4, depth), depth);
			rgba[at + 3] = To8(Sample(row, pixel, 3, 4, depth), depth);
			break;
		}
	}

	/// <summary>
	/// Makes a palette PNG. 'pixels' holds colour numbers ([x, y]) and 'palette' the colours (0xRRGGBB) they stand for.
	/// Up to 16 colours are stored with 4 bits per pixel, more with 8 bits.
	/// </summary>
	public static byte[] EncodeIndexed(int[,] pixels, IReadOnlyList<int> palette)
	{
		if (palette == null || palette.Count < 1 || palette.Count > 256)
		{
			throw new ArgumentException("A palette picture needs 1 to 256 colours.", "palette");
		}
		int width = pixels.GetLength(0);
		int height = pixels.GetLength(1);
		if (width < 1 || height < 1)
		{
			throw new ArgumentException("The picture has no pixels.", "pixels");
		}
		int depth = ((palette.Count <= 16) ? 4 : 8);
		int rowBytes = (width * depth + 7) / 8;
		byte[] raw = new byte[(rowBytes + 1) * height];
		for (int y = 0; y < height; y++)
		{
			int row = y * (rowBytes + 1) + 1;
			for (int x = 0; x < width; x++)
			{
				int value = pixels[x, y];
				if (value < 0 || value >= palette.Count)
				{
					throw new ArgumentException($"The pixel at {x}, {y} ({value}) is not a colour of the palette.", "pixels");
				}
				if (depth == 8)
				{
					raw[row + x] = (byte)value;
				}
				else
				{
					raw[row + x / 2] |= (byte)((x % 2 == 0) ? (value << 4) : value);
				}
			}
		}
		MemoryStream output = new MemoryStream();
		output.Write(Signature, 0, Signature.Length);
		byte[] header = new byte[13];
		WriteInt(header, 0, width);
		WriteInt(header, 4, height);
		header[8] = (byte)depth;
		header[9] = 3;
		WriteChunk(output, "IHDR", header);
		byte[] colors = new byte[palette.Count * 3];
		for (int i = 0; i < palette.Count; i++)
		{
			colors[i * 3] = (byte)(palette[i] >> 16);
			colors[i * 3 + 1] = (byte)(palette[i] >> 8);
			colors[i * 3 + 2] = (byte)palette[i];
		}
		WriteChunk(output, "PLTE", colors);
		MemoryStream packed = new MemoryStream();
		using (ZLibStream deflate = new ZLibStream(packed, CompressionLevel.Optimal, leaveOpen: true))
		{
			deflate.Write(raw, 0, raw.Length);
		}
		WriteChunk(output, "IDAT", packed.ToArray());
		WriteChunk(output, "IEND", Array.Empty<byte>());
		return output.ToArray();
	}

	private static void WriteChunk(Stream output, string type, byte[] data)
	{
		byte[] bytes = new byte[12 + data.Length];
		WriteInt(bytes, 0, data.Length);
		for (int i = 0; i < 4; i++)
		{
			bytes[4 + i] = (byte)type[i];
		}
		Array.Copy(data, 0, bytes, 8, data.Length);
		WriteInt(bytes, 8 + data.Length, Crc(bytes, 4, 4 + data.Length));
		output.Write(bytes, 0, bytes.Length);
	}

	private static int ReadInt(byte[] data, int at)
	{
		return (data[at] << 24) | (data[at + 1] << 16) | (data[at + 2] << 8) | data[at + 3];
	}

	private static void WriteInt(byte[] data, int at, int value)
	{
		data[at] = (byte)(value >> 24);
		data[at + 1] = (byte)(value >> 16);
		data[at + 2] = (byte)(value >> 8);
		data[at + 3] = (byte)value;
	}

	private static int Crc(byte[] data, int start, int length)
	{
		if (crcTable == null)
		{
			uint[] table = new uint[256];
			for (uint n = 0u; n < 256; n++)
			{
				uint c = n;
				for (int k = 0; k < 8; k++)
				{
					c = (((c & 1) != 0) ? (0xEDB88320u ^ (c >> 1)) : (c >> 1));
				}
				table[n] = c;
			}
			crcTable = table;
		}
		uint crc = uint.MaxValue;
		for (int i = 0; i < length; i++)
		{
			crc = crcTable[(crc ^ data[start + i]) & 0xFF] ^ (crc >> 8);
		}
		return (int)crc ^ -1;
	}
}
