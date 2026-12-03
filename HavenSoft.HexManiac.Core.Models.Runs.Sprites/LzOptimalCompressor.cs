using System;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

/// <summary>
/// GBA LZ77 (type 0x10) compressor with an optimal parse, the same algorithm as CUBE's build tool (tools/gbagfx/lz.c):
/// every position gets its longest match (3 to 18 bytes, distance 2 to 0x1000, the nearest distance wins a tie),
/// then a backward pass picks the cheapest mix of literals (9 bits) and matches (17 bits) for the whole stream.
/// The result is an ordinary LZ77 stream (LZ77UnCompWram/Vram safe, distance &gt;= 2) that decompresses to exactly the input.
/// It is never larger than what the greedy compressors produce for the same data, and usually a few percent smaller.
/// The output only depends on the input bytes.
/// </summary>
public static class LzOptimalCompressor
{
	public const int MinimumVramDistance = 2;

	/// <param name="padToFour">Pad the stream with zeros to a multiple of 4 bytes, like the build tool does.</param>
	public static byte[] Compress(byte[] src, bool padToFour = false, int minDistance = 2)
	{
		if (src == null || src.Length == 0 || src.Length > 16777215)
		{
			throw new ArgumentException("LZ77 can compress 1 to 16 MB of data.", "src");
		}
		if (minDistance < 1)
		{
			minDistance = 1;
		}
		int n = src.Length;
		int[] matchLength = new int[n + 1];
		int[] matchDistance = new int[n + 1];
		int[] chainHead = new int[65536];
		int[] chainPrev = new int[n + 1];
		Array.Fill(chainHead, -1);
		for (int pos = 0; pos < n; pos++)
		{
			chainPrev[pos] = -1;
			if (pos + 3 > n)
			{
				continue;
			}
			int hash = ((src[pos] << 8) ^ (src[pos + 1] << 4) ^ (src[pos + 2] * 2533)) & 0xFFFF;
			int candidate = chainHead[hash];
			while (candidate >= 0 && pos - candidate <= 4096)
			{
				int distance = pos - candidate;
				if (distance >= minDistance)
				{
					int length;
					for (length = 0; length < 18 && pos + length < n && src[candidate + length] == src[pos + length]; length++)
					{
					}
					if (length > matchLength[pos])
					{
						matchLength[pos] = length;
						matchDistance[pos] = distance;
						if (length == 18)
						{
							break;
						}
					}
				}
				candidate = chainPrev[candidate];
			}
			chainPrev[pos] = chainHead[hash];
			chainHead[hash] = pos;
		}
		int[] cost = new int[n + 1];
		int[] choice = new int[n + 1];
		for (int pos2 = n - 1; pos2 >= 0; pos2--)
		{
			cost[pos2] = cost[pos2 + 1] + 9;
			choice[pos2] = 1;
			for (int i = 3; i <= matchLength[pos2]; i++)
			{
				int c = cost[pos2 + i] + 17;
				if (c <= cost[pos2])
				{
					cost[pos2] = c;
					choice[pos2] = i;
				}
			}
		}
		byte[] dest = new byte[4 + n + (n + 7) / 8 + 4];
		dest[0] = 16;
		dest[1] = (byte)n;
		dest[2] = (byte)(n >> 8);
		dest[3] = (byte)(n >> 16);
		int srcPos = 0;
		int destPos = 4;
		while (srcPos < n)
		{
			int flagIndex = destPos++;
			dest[flagIndex] = 0;
			for (int j = 0; j < 8; j++)
			{
				if (srcPos >= n)
				{
					break;
				}
				int length2 = choice[srcPos];
				if (length2 >= 3)
				{
					int distance2 = matchDistance[srcPos] - 1;
					dest[flagIndex] |= (byte)(128 >> j);
					dest[destPos++] = (byte)((length2 - 3 << 4) | (distance2 >> 8));
					dest[destPos++] = (byte)distance2;
					srcPos += length2;
				}
				else
				{
					dest[destPos++] = src[srcPos++];
				}
			}
		}
		if (padToFour)
		{
			while (destPos % 4 != 0)
			{
				dest[destPos++] = 0;
			}
		}
		byte[] result = new byte[destPos];
		Array.Copy(dest, result, destPos);
		return result;
	}
}
