using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

/// <summary>
/// Reads the 'smol' compression of the pokeemerald-expansion (graphics/*.smol, see tools/compresSmol and src/decompress.c there).
/// HexManiac only reads it: edited graphics are written back as plain LZ77, which the expansion's DecompressDataWithHeader also accepts.
/// </summary>
public static class SmolDecoder
{
	private struct Column
	{
		public byte Symbol;

		public byte K;

		public int Y;
	}

	private const int TableSize = 64;

	public const int ImageSizeMultiplier = 4;

	private const int BaseOnly = 1;

	private const int EncodeSyms = 2;

	private const int EncodeDeltaSyms = 3;

	private const int EncodeLo = 4;

	private const int EncodeBoth = 5;

	private const int EncodeBothDeltaSyms = 6;

	private static bool IsLoEncoded(int mode)
	{
		if (mode != 4 && mode != 5)
		{
			return mode == 6;
		}
		return true;
	}

	private static bool IsSymEncoded(int mode)
	{
		if (mode != 2 && mode != 3 && mode != 5)
		{
			return mode == 6;
		}
		return true;
	}

	private static bool IsSymDelta(int mode)
	{
		if (mode != 3)
		{
			return mode == 6;
		}
		return true;
	}

	/// <summary>Cheap test of the first byte: the mode is in the low nibble, 0 is plain LZ77, 7 and 8 are frame containers and tilemaps (not handled).</summary>
	public static bool LooksLikeSmol(IReadOnlyList<byte> data, int start)
	{
		if (start < 0 || start + 8 > data.Count)
		{
			return false;
		}
		int mode = data[start] & 0xF;
		if (mode >= 1)
		{
			return mode <= 6;
		}
		return false;
	}

	/// <summary>The size of the decompressed data according to the header, or -1 if this is not a smol header.</summary>
	public static int GetDecompressedLength(IReadOnlyList<byte> data, int start)
	{
		if (!LooksLikeSmol(data, start))
		{
			return -1;
		}
		return (int)(((ReadWord(data, start) >> 4) & 0x3FFF) * 4);
	}

	/// <returns>The length of the compressed data (a multiple of 4), or -1 if it is not valid smol data.</returns>
	public static int GetCompressedLength(IReadOnlyList<byte> data, int start)
	{
		if (!TryDecompress(data, start, out byte[] _, out int length))
		{
			return -1;
		}
		return length;
	}

	public static byte[] Decompress(IReadOnlyList<byte> data, int start)
	{
		if (!TryDecompress(data, start, out byte[] result, out int _))
		{
			return null;
		}
		return result;
	}

	public static bool TryDecompress(IReadOnlyList<byte> data, int start, out byte[] result, out int compressedLength)
	{
		result = null;
		compressedLength = -1;
		try
		{
			return TryDecompressUnsafe(data, start, out result, out compressedLength);
		}
		catch (IndexOutOfRangeException)
		{
			result = null;
			return false;
		}
		catch (ArgumentOutOfRangeException)
		{
			result = null;
			return false;
		}
	}

	private static bool TryDecompressUnsafe(IReadOnlyList<byte> data, int start, out byte[] result, out int compressedLength)
	{
		result = null;
		compressedLength = -1;
		if (!LooksLikeSmol(data, start))
		{
			return false;
		}
		uint num = ReadWord(data, start);
		uint word1 = ReadWord(data, start + 4);
		int mode = (int)(num & 0xF);
		int imageBytes = (int)(((num >> 4) & 0x3FFF) * 4);
		int symSize = (int)((num >> 18) & 0x3FFF);
		int initialState = (int)(word1 & 0x3F);
		int bitstreamSize = (int)((word1 >> 6) & 0x1FFF);
		int loSize = (int)((word1 >> 19) & 0x1FFF);
		if (imageBytes == 0 || symSize == 0 || loSize == 0)
		{
			return false;
		}
		bool loEncoded = IsLoEncoded(mode);
		bool symEncoded = IsSymEncoded(mode);
		int position = start + 8;
		int[] loFreqs = null;
		int[] symFreqs = null;
		if (loEncoded)
		{
			loFreqs = UnpackFrequencies(data, position);
			position += 12;
		}
		if (symEncoded)
		{
			symFreqs = UnpackFrequencies(data, position);
			position += 12;
		}
		if (loFreqs != null && !FrequenciesAreValid(loFreqs))
		{
			return false;
		}
		if (symFreqs != null && !FrequenciesAreValid(symFreqs))
		{
			return false;
		}
		int bitCount = 0;
		uint[] bits = null;
		if (loEncoded | symEncoded)
		{
			bits = new uint[bitstreamSize];
			for (int i = 0; i < bitstreamSize; i++)
			{
				bits[i] = ReadWord(data, position + i * 4);
			}
			position += bitstreamSize * 4;
			bitCount = bitstreamSize * 32;
		}
		byte[] loVec = new byte[loSize];
		ushort[] symVec = new ushort[symSize];
		int bitIndex = 0;
		int state = initialState;
		if (loEncoded)
		{
			Column[] table = BuildTable(loFreqs);
			byte[] nibbles = new byte[loSize * 2];
			if (!DecodeNibbles(table, bits, bitCount, ref state, nibbles, ref bitIndex, !symEncoded))
			{
				return false;
			}
			for (int j = 0; j < loSize; j++)
			{
				loVec[j] = (byte)(nibbles[2 * j] + (nibbles[2 * j + 1] << 4));
			}
		}
		if (symEncoded)
		{
			Column[] table2 = BuildTable(symFreqs);
			byte[] nibbles2 = new byte[symSize * 4];
			if (!DecodeNibbles(table2, bits, bitCount, ref state, nibbles2, ref bitIndex, last: true))
			{
				return false;
			}
			if (IsSymDelta(mode))
			{
				int previous = 0;
				for (int k = 0; k < nibbles2.Length; k++)
				{
					previous = (nibbles2[k] + previous) & 0xF;
					nibbles2[k] = (byte)previous;
				}
			}
			for (int l = 0; l < symSize; l++)
			{
				symVec[l] = (ushort)(nibbles2[l * 4] | (nibbles2[l * 4 + 1] << 4) | (nibbles2[l * 4 + 2] << 8) | (nibbles2[l * 4 + 3] << 12));
			}
		}
		else
		{
			for (int m = 0; m < symSize; m++)
			{
				symVec[m] = (ushort)(data[position + 2 * m] | (data[position + 2 * m + 1] << 8));
			}
			position += symSize * 2;
		}
		if (!loEncoded)
		{
			for (int n = 0; n < loSize; n++)
			{
				loVec[n] = data[position + n];
			}
			position += loSize;
		}
		byte[] output = new byte[imageBytes];
		if (!DecodeInstructions(loVec, symVec, output))
		{
			return false;
		}
		compressedLength = (position - start + 3) & -4;
		result = output;
		return true;
	}

	private static bool DecodeInstructions(byte[] loVec, ushort[] symVec, byte[] output)
	{
		int loIndex = 0;
		int symIndex = 0;
		int outIndex = 0;
		while (loIndex < loVec.Length)
		{
			int length = loVec[loIndex++] & 0x7F;
			if ((loVec[loIndex - 1] & 0x80) != 0)
			{
				length += loVec[loIndex++] << 7;
			}
			int offset = loVec[loIndex++] & 0x7F;
			if ((loVec[loIndex - 1] & 0x80) != 0)
			{
				offset += loVec[loIndex++] << 7;
			}
			if (length != 0)
			{
				if (symIndex >= symVec.Length || outIndex + 2 > output.Length)
				{
					return false;
				}
				WriteShort(output, ref outIndex, symVec[symIndex++]);
				if (offset == 0 || offset * 2 > outIndex)
				{
					return false;
				}
				for (int i = 0; i < length; i++)
				{
					if (outIndex + 2 > output.Length)
					{
						return false;
					}
					output[outIndex] = output[outIndex - offset * 2];
					output[outIndex + 1] = output[outIndex + 1 - offset * 2];
					outIndex += 2;
				}
				continue;
			}
			for (int j = 0; j < offset; j++)
			{
				if (symIndex >= symVec.Length || outIndex + 2 > output.Length)
				{
					return false;
				}
				WriteShort(output, ref outIndex, symVec[symIndex++]);
			}
		}
		return outIndex == output.Length;
	}

	private static void WriteShort(byte[] output, ref int index, ushort value)
	{
		output[index++] = (byte)value;
		output[index++] = (byte)(value >> 8);
	}

	private static bool FrequenciesAreValid(int[] frequencies)
	{
		int total = 0;
		foreach (int f in frequencies)
		{
			total += f;
		}
		return total == 64;
	}

	private static int[] UnpackFrequencies(IReadOnlyList<byte> data, int position)
	{
		int[] result = new int[16];
		int freq15 = 0;
		for (int i = 0; i < 3; i++)
		{
			uint value = ReadWord(data, position + i * 4);
			for (int j = 0; j < 5; j++)
			{
				result[i * 5 + j] = (int)((value >> 6 * j) & 0x3F);
			}
			freq15 += (int)(((value >> 30) & 3) << 2 * i);
		}
		result[15] = freq15;
		return result;
	}

	private static Column[] BuildTable(int[] frequencies)
	{
		Column[] table = new Column[64];
		int column = 0;
		for (int symbol = 0; symbol < 16; symbol++)
		{
			for (int j = 0; j < frequencies[symbol]; j++)
			{
				int y = frequencies[symbol] + j;
				int k;
				for (k = 0; y << k < 64; k++)
				{
				}
				table[column++] = new Column
				{
					Symbol = (byte)symbol,
					Y = y,
					K = (byte)k
				};
			}
		}
		return table;
	}

	private static bool DecodeNibbles(Column[] table, uint[] bits, int bitCount, ref int state, byte[] nibbles, ref int bitIndex, bool last)
	{
		for (int i = 0; i < nibbles.Length; i++)
		{
			Column column = table[state];
			nibbles[i] = column.Symbol;
			if ((i + 1 == nibbles.Length) & last)
			{
				return true;
			}
			int next = column.Y << (int)column.K;
			for (int j = 0; j < column.K; j++)
			{
				if (bitIndex >= bitCount)
				{
					return false;
				}
				next += (int)(((bits[bitIndex >> 5] >> bitIndex) & 1) << j);
				bitIndex++;
			}
			state = next - 64;
			if (state < 0 || state >= 64)
			{
				return false;
			}
		}
		return true;
	}

	private static uint ReadWord(IReadOnlyList<byte> data, int index)
	{
		return (uint)(data[index] | (data[index + 1] << 8) | (data[index + 2] << 16) | (data[index + 3] << 24));
	}
}
