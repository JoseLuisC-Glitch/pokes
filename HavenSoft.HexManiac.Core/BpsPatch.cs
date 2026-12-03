using System;
using System.IO;
using System.IO.Compression;

namespace HavenSoft.HexManiac.Core;

/// <summary>
/// Decoder for byuu's BPS patch format ("BPS1").
///
/// header:  "BPS1", varint sourceSize, varint targetSize, varint metadataSize, metadata bytes
/// actions: varint ((length - 1) &lt;&lt; 2 | command)
///          0 SourceRead  copy 'length' bytes from the source at the current output offset
///          1 TargetRead  'length' literal bytes follow in the patch
///          2 SourceCopy  varint v: sourceRelativeOffset += (v &amp; 1 ? -1 : 1) * (v &gt;&gt; 1); copy from the source there (and advance)
///          3 TargetCopy  same, but copying from the already written part of the target (byte by byte, so ranges may overlap)
/// footer:  three little-endian CRC32 values: source file, target file, and everything in the patch before the last 4 bytes.
/// </summary>
public static class BpsPatch
{
	private const int FooterLength = 12;

	/// <summary>Safety valve so that a damaged header can not make us allocate gigabytes.</summary>
	public const long MaxTargetSize = 268435456L;

	public static bool LooksLikeBps(byte[] patch)
	{
		if (patch != null && patch.Length >= 19 && patch[0] == 66 && patch[1] == 80 && patch[2] == 83)
		{
			return patch[3] == 49;
		}
		return false;
	}

	/// <summary>Patches shipped inside the app are gzip-compressed; this returns the raw .bps bytes for either form.</summary>
	public static byte[] DecompressIfGzip(byte[] data)
	{
		if (data == null || data.Length < 2 || data[0] != 31 || data[1] != 139)
		{
			return data;
		}
		using MemoryStream input = new MemoryStream(data);
		using GZipStream gzip = new GZipStream(input, CompressionMode.Decompress);
		using MemoryStream output = new MemoryStream();
		gzip.CopyTo(output);
		return output.ToArray();
	}

	/// <summary>Reads source/target sizes and checksums from the patch. Returns null if this is not a BPS patch.</summary>
	public static BpsInfo ReadInfo(byte[] patch)
	{
		if (!LooksLikeBps(patch))
		{
			return null;
		}
		int footer = patch.Length - 12;
		int position = 4;
		if (!TryReadNumber(patch, ref position, footer, out var sourceSize))
		{
			return null;
		}
		if (!TryReadNumber(patch, ref position, footer, out var targetSize))
		{
			return null;
		}
		return new BpsInfo
		{
			SourceSize = (long)sourceSize,
			TargetSize = (long)targetSize,
			SourceCrc32 = ReadUInt32(patch, footer),
			TargetCrc32 = ReadUInt32(patch, footer + 4),
			PatchCrc32 = ReadUInt32(patch, footer + 8)
		};
	}

	/// <summary>
	/// Applies a patch. The source array is never modified.
	/// The checks run in this order: header, patch checksum, source length, source checksum, actions, target checksum.
	/// </summary>
	public static BpsApplyResult Apply(byte[] patch, byte[] source)
	{
		if (patch == null)
		{
			throw new ArgumentNullException("patch");
		}
		if (source == null)
		{
			throw new ArgumentNullException("source");
		}
		if (!LooksLikeBps(patch))
		{
			return BpsApplyResult.Fail(BpsError.NotBps, "This is not a BPS patch (it does not start with 'BPS1').");
		}
		int footer = patch.Length - 12;
		uint expectedPatchCrc = ReadUInt32(patch, footer + 8);
		if (Crc32(patch, footer + 8) != expectedPatchCrc)
		{
			return BpsApplyResult.Fail(BpsError.CorruptPatch, "The patch file is damaged (its checksum does not match).");
		}
		int position = 4;
		if (!TryReadNumber(patch, ref position, footer, out var sourceSize) || !TryReadNumber(patch, ref position, footer, out var targetSize) || !TryReadNumber(patch, ref position, footer, out var metadataSize))
		{
			return BpsApplyResult.Fail(BpsError.CorruptPatch, "The patch header is damaged.");
		}
		if (metadataSize > (ulong)(footer - position))
		{
			return BpsApplyResult.Fail(BpsError.CorruptPatch, "The patch header is damaged (metadata is cut off).");
		}
		position += (int)metadataSize;
		if (targetSize > 268435456)
		{
			return BpsApplyResult.Fail(BpsError.CorruptPatch, "The patch header is damaged (implausible result size).");
		}
		uint expectedSourceCrc = ReadUInt32(patch, footer);
		uint expectedTargetCrc = ReadUInt32(patch, footer + 4);
		if ((ulong)source.Length != sourceSize)
		{
			return BpsApplyResult.Fail(BpsError.WrongSourceSize, $"The input file has {source.Length:N0} bytes, but this patch is for a file with {sourceSize:N0} bytes.");
		}
		if (Crc32(source, source.Length) != expectedSourceCrc)
		{
			return BpsApplyResult.Fail(BpsError.WrongSourceCrc, "The input file is not the file this patch was made for (its checksum does not match).");
		}
		byte[] target = new byte[(uint)targetSize];
		int output = 0;
		int sourceRelative = 0;
		int targetRelative = 0;
		while (position < footer)
		{
			if (!TryReadNumber(patch, ref position, footer, out var data))
			{
				return Corrupt("an action is cut off");
			}
			int command = (int)(data & 3);
			ulong lengthValue = (data >> 2) + 1;
			if (lengthValue > (ulong)(target.Length - output))
			{
				return Corrupt("an action writes past the end of the result");
			}
			int length = (int)lengthValue;
			switch (command)
			{
			case 0:
				if (output + length > source.Length)
				{
					return Corrupt("a SourceRead action reads past the end of the input");
				}
				Buffer.BlockCopy(source, output, target, output, length);
				break;
			case 1:
				if (length > footer - position)
				{
					return Corrupt("a TargetRead action is cut off");
				}
				Buffer.BlockCopy(patch, position, target, output, length);
				position += length;
				break;
			case 2:
			{
				if (!TryReadNumber(patch, ref position, footer, out var sourceDelta))
				{
					return Corrupt("an action is cut off");
				}
				sourceRelative = AddOffset(sourceRelative, sourceDelta);
				if (sourceRelative < 0 || sourceRelative > source.Length - length)
				{
					return Corrupt("a SourceCopy action reads outside the input");
				}
				Buffer.BlockCopy(source, sourceRelative, target, output, length);
				sourceRelative += length;
				break;
			}
			default:
			{
				if (!TryReadNumber(patch, ref position, footer, out var targetDelta))
				{
					return Corrupt("an action is cut off");
				}
				targetRelative = AddOffset(targetRelative, targetDelta);
				if (targetRelative < 0 || targetRelative >= output)
				{
					return Corrupt("a TargetCopy action reads data that was not written yet");
				}
				if (output - targetRelative >= length)
				{
					Buffer.BlockCopy(target, targetRelative, target, output, length);
				}
				else
				{
					for (int i = 0; i < length; i++)
					{
						target[output + i] = target[targetRelative + i];
					}
				}
				targetRelative += length;
				break;
			}
			}
			output += length;
		}
		if (output != target.Length)
		{
			return Corrupt("the actions do not fill the result");
		}
		if (Crc32(target, target.Length) != expectedTargetCrc)
		{
			return BpsApplyResult.Fail(BpsError.WrongTargetCrc, "The patched result failed its checksum.");
		}
		return BpsApplyResult.Ok(target);
	}

	private static BpsApplyResult Corrupt(string detail)
	{
		return BpsApplyResult.Fail(BpsError.CorruptPatch, "The patch file is damaged (" + detail + ").");
	}

	/// <summary>Same number encoding as UPS: 7 bits per byte, the last byte has bit 7 set, every continuation adds one.</summary>
	private static bool TryReadNumber(byte[] data, ref int position, int end, out ulong result)
	{
		result = 0uL;
		ulong shift = 1uL;
		while (true)
		{
			if (position >= end)
			{
				return false;
			}
			byte x = data[position++];
			result += (ulong)((long)(x & 0x7F) * (long)shift);
			if ((x & 0x80) != 0)
			{
				return true;
			}
			shift <<= 7;
			if (shift > 72057594037927936L)
			{
				break;
			}
			result += shift;
		}
		return false;
	}

	private static int AddOffset(int current, ulong encodedDelta)
	{
		long delta = (long)(encodedDelta >> 1);
		if ((encodedDelta & 1) != 0L)
		{
			delta = -delta;
		}
		long result = current + delta;
		if (result < int.MinValue || result > int.MaxValue)
		{
			return -1;
		}
		return (int)result;
	}

	private static uint ReadUInt32(byte[] data, int index)
	{
		return (uint)(data[index] | (data[index + 1] << 8) | (data[index + 2] << 16) | (data[index + 3] << 24));
	}

	/// <summary>CRC32 of the first 'length' bytes.</summary>
	private static uint Crc32(byte[] data, int length)
	{
		if (length != data.Length)
		{
			byte[] copy = new byte[length];
			Buffer.BlockCopy(data, 0, copy, 0, length);
			data = copy;
		}
		return (uint)Patcher.CalcCRC32(data);
	}
}
