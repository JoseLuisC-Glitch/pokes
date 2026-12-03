using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

/// <summary>
/// What makes a ROM "CUBE" and "optimized CUBE".
///
/// CUBE: the game code is BPEE, the internal title (0xA0) is "POKEMON CUBE" and pokeemerald-expansion's "RHHEXP" header is in the first 0x400 bytes.
/// Every CUBE build so far (perf29 and later) has all three.
///
/// Optimized: the ROM holds the 16 bytes "CUBE_OPTIMIZED_1". A CUBE built with the optimization has them in its header, right after the RHHEXP header
/// (src/rom_header_cube.c). A CUBE that was optimized in place by <see cref="T:HavenSoft.HexManiac.Core.ViewModels.QuickEditItems.ApplyCubeOptimization" /> has them in free space under the anchor
/// <see cref="F:HavenSoft.HexManiac.Core.ViewModels.QuickEditItems.CubeOptimization.MarkerAnchor" />. Both are found by a search of the whole ROM (a few milliseconds), so they also survive repointing.
/// </summary>
public static class CubeOptimization
{
	/// <summary>One LZ77 stream that gets a smaller encoding of exactly the same data.</summary>
	public record Recode(int Start, int OldLength, byte[] NewData);

	public const string MarkerText = "CUBE_OPTIMIZED_1";

	public const string MarkerAnchor = "cube.optimized";

	public const string CubeTitle = "POKEMON CUBE";

	public const int TitleAddress = 160;

	public const int GameCodeAddress = 172;

	public const int HeaderSearchLength = 1024;

	private static readonly byte[] markerBytes = Encoding.ASCII.GetBytes("CUBE_OPTIMIZED_1");

	private static readonly byte[] expansionMagic = Encoding.ASCII.GetBytes("RHHEXP");

	public static IReadOnlyList<byte> Marker => markerBytes;

	public static bool IsCube(byte[] data)
	{
		if (data == null || data.Length < 1024)
		{
			return false;
		}
		if (Encoding.ASCII.GetString(data, 160, "POKEMON CUBE".Length) != "POKEMON CUBE")
		{
			return false;
		}
		if (Encoding.ASCII.GetString(data, 172, 4) != "BPEE")
		{
			return false;
		}
		return new ReadOnlySpan<byte>(data, 0, 1024).IndexOf(new ReadOnlySpan<byte>(expansionMagic)) >= 0;
	}

	/// <returns>The address of the marker, or -1.</returns>
	public static int FindMarker(byte[] data)
	{
		if (data == null)
		{
			return -1;
		}
		return new ReadOnlySpan<byte>(data).IndexOf(new ReadOnlySpan<byte>(markerBytes));
	}

	public static bool SameBytes(byte[] a, byte[] b)
	{
		if (a != null && b != null)
		{
			return new ReadOnlySpan<byte>(a).SequenceEqual(new ReadOnlySpan<byte>(b));
		}
		return false;
	}

	public static CubeRomState GetState(byte[] data)
	{
		if (!IsCube(data))
		{
			return CubeRomState.NotCube;
		}
		if (FindMarker(data) < 0)
		{
			return CubeRomState.PreviousCube;
		}
		return CubeRomState.OptimizedCube;
	}

	/// <summary>
	/// For each LZ77 stream (start, length as the model sees it), re-encode it with <see cref="T:HavenSoft.HexManiac.Core.Models.Runs.Sprites.LzOptimalCompressor" />.
	/// A stream is only kept when the new encoding is shorter and decompresses to exactly the same bytes as the old one.
	/// Streams that do not decompress cleanly (length errors, damaged data) are left alone. Works on a copy of the data, so it can run in the background.
	/// </summary>
	public static List<Recode> PlanRecompression(byte[] data, IReadOnlyList<(int start, int length)> streams)
	{
		Recode[] results = new Recode[streams.Count];
		Parallel.For(0, streams.Count, (int i) =>
		{
			var (num, num2) = streams[i];
			if (num >= 0 && num2 >= 5 && num + num2 <= data.Length && !SmolDecoder.LooksLikeSmol(data, num) && LZRun.IsCompressedLzData(data, num) == num2)
			{
				byte[] array = LZRun.Decompress(data, num);
				if (array != null && array.Length != 0)
				{
					byte[] array2 = LzOptimalCompressor.Compress(array);
					if (array2.Length < num2)
					{
						byte[] array3 = LZRun.Decompress(array2, 0);
						if (array3 != null && SameBytes(array3, array) && LZRun.IsCompressedLzData(array2, 0) == array2.Length)
						{
							results[i] = new Recode(num, num2, array2);
						}
					}
				}
			}
		});
		return results.Where((Recode result) => result != null).ToList();
	}
}
