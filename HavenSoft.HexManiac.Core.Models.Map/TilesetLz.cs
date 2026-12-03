using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Map;

/// <summary>
/// LZ77 compression (the format of the GBA BIOS: header 0x10 and a 3 byte length, then groups of 8 tokens behind a flag byte,
/// a token is one plain byte or a copy of 3 to 18 bytes from up to 4096 bytes back) that makes the smallest data the format allows.
/// The tile data of a tileset has to fit where the old compressed tiles are, or the tileset has to move: the smaller the data, the more often it can stay.
/// The compression of <see cref="M:HavenSoft.HexManiac.Core.Models.Runs.Sprites.LZRun.Compress(System.Collections.Generic.IReadOnlyList{System.Byte},System.Int32,System.Int32)" /> only looks at even positions and even distances and makes data that is about 9% bigger than the data the game ships with.
/// The data the game ships with uses every position and every distance except 1 (the picture memory is written 16 bits at a time, so the decompressor of the BIOS
/// can't copy from the byte it has just written), and so does this: a copy never reaches back less than 2 bytes.
/// </summary>
public static class TilesetLz
{
	public const int MinimumRun = 3;

	public const int MaximumRun = 18;

	public const int MinimumDistance = 2;

	public const int MaximumDistance = 4096;

	/// <summary>The smallest LZ data that decompresses to <paramref name="data" />, with the same header and flag layout the game's data has.</summary>
	public static byte[] Compress(byte[] data)
	{
		int length = data.Length;
		byte[] bestLength = new byte[length];
		short[] bestDistance = new short[length];
		FindMatches(data, bestLength, bestDistance);
		int[] cost = new int[length + 1];
		byte[] choice = new byte[length];
		for (int i = length - 1; i >= 0; i--)
		{
			int best = cost[i + 1] + 9;
			byte run = 1;
			int num;
			for (int l = 3; l <= bestLength[i]; l++)
			{
				if (cost[i + l] + 17 < best)
				{
					num = cost[i + l] + 17;
					byte b = (byte)l;
					best = num;
					run = b;
				}
			}
			ref int reference = ref cost[i];
			ref byte reference2 = ref choice[i];
			num = best;
			byte b2 = run;
			reference = num;
			reference2 = b2;
		}
		List<byte> result = new List<byte>(length / 2 + 16)
		{
			16,
			(byte)length,
			(byte)(length >> 8),
			(byte)(length >> 16)
		};
		int flagAt = -1;
		int i2 = 0;
		int token = 0;
		while (i2 < length)
		{
			if (token % 8 == 0)
			{
				flagAt = result.Count;
				result.Add(0);
			}
			if (choice[i2] == 1)
			{
				result.Add(data[i2]);
				i2++;
			}
			else
			{
				byte run2 = choice[i2];
				int distance = bestDistance[i2] - 1;
				result[flagAt] |= (byte)(128 >> token % 8);
				result.Add((byte)((run2 - 3 << 4) | (distance >> 8)));
				result.Add((byte)distance);
				i2 += run2;
			}
			token++;
		}
		return result.ToArray();
	}

	/// <summary>For every position: the longest copy (up to 18 bytes) of earlier data that starts there, and how far back it is.</summary>
	private static void FindMatches(byte[] data, byte[] bestLength, short[] bestDistance)
	{
		int length = data.Length;
		int[] head = new int[65536];
		int[] previous = new int[length];
		Array.Fill(head, -1);
		for (int i = 0; i < length; i++)
		{
			if (i + 3 > length)
			{
				continue;
			}
			int hash = Hash(data, i);
			int limit = Math.Min(18, length - i);
			int longest = 0;
			int back = 0;
			int candidate = head[hash];
			while (candidate >= 0 && i - candidate <= 4096)
			{
				int distance = i - candidate;
				if (distance >= 2)
				{
					int run;
					for (run = 0; run < limit && data[candidate + run] == data[i + run]; run++)
					{
					}
					if (run > longest)
					{
						int num = run;
						int num2 = distance;
						longest = num;
						back = num2;
					}
					if (longest == limit)
					{
						break;
					}
				}
				candidate = previous[candidate];
			}
			if (longest >= 3)
			{
				ref byte reference = ref bestLength[i];
				ref short reference2 = ref bestDistance[i];
				byte b = (byte)longest;
				short num3 = (short)back;
				reference = b;
				reference2 = num3;
			}
			previous[i] = head[hash];
			head[hash] = i;
		}
	}

	private static int Hash(byte[] data, int i)
	{
		return ((data[i] * 251 + data[i + 1]) * 251 + data[i + 2]) & 0xFFFF;
	}
}
