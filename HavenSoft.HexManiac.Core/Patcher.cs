using System;
using System.Collections.Generic;
using System.Linq;
using Force.Crc32;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core;

public static class Patcher
{
	public enum UpsPatchDirection
	{
		Fail,
		SourceToDestination,
		DestinationToSource
	}

	public static byte[] BuildIpsPatch(byte[] source, byte[] destination)
	{
		List<byte> patch = new List<byte>();
		if (source.Length < destination.Length)
		{
			source = source.Concat(new byte[destination.Length - source.Length]).ToArray();
		}
		patch.AddRange("PATCH".Select((char c) => (byte)c));
		for (int i = 0; i < destination.Length; i++)
		{
			if (source[i] != destination[i])
			{
				int j;
				for (j = i + 1; j < destination.Length && source[j] != destination[j] && j - i < 65535; j++)
				{
				}
				patch.AddRange(BuildChunk(destination, i, j - i));
				if (source[j] != destination[j])
				{
					j--;
				}
				i = j;
			}
		}
		patch.AddRange("EOF".Select((char c) => (byte)c));
		return patch.ToArray();
	}

	public static byte[] BuildChunk(byte[] data, int start, int length)
	{
		List<byte> chunk = new List<byte>();
		bool num = length > 4 && length.Range().All((int i) => data[start + i] == data[start]);
		chunk.Add((byte)(start >> 16));
		chunk.Add((byte)(start >> 8));
		chunk.Add((byte)start);
		if (num)
		{
			chunk.AddRange(new byte[5]
			{
				0,
				0,
				(byte)(length >> 8),
				(byte)length,
				data[start]
			});
			return chunk.ToArray();
		}
		chunk.AddRange(new byte[2]
		{
			(byte)(length >> 8),
			(byte)length
		});
		chunk.AddRange(from i in length.Range()
			select data[start + i]);
		return chunk.ToArray();
	}

	/// <returns>The first offset that was edited</returns>
	public static int ApplyIPSPatch(IDataModel model, byte[] patch, ModelDelta token)
	{
		int start = 5;
		int firstOffset = -1;
		while (patch.Length - start >= 6)
		{
			int offset = (patch[start] << 16) + (patch[start + 1] << 8) + patch[start + 2];
			if (firstOffset < 0)
			{
				firstOffset = offset;
			}
			start += 3;
			int length = (patch[start] << 8) + patch[start + 1];
			start += 2;
			if (length > 0)
			{
				model.ExpandData(token, offset + length - 1);
				while (length > 0)
				{
					token.ChangeData(model, offset, patch[start]);
					offset++;
					start++;
					length--;
				}
				continue;
			}
			length = (patch[start] << 8) + patch[start + 1];
			start += 2;
			model.ExpandData(token, offset + length - 1);
			while (length > 0)
			{
				token.ChangeData(model, offset, patch[start]);
				offset++;
				length--;
			}
			start++;
		}
		return firstOffset;
	}

	public static byte[] BuildUpsPatch(byte[] source, byte[] destination)
	{
		List<byte> patch = new List<byte>();
		patch.AddRange("UPS1".Select((char c) => (byte)c));
		patch.AddRange(WriteVariableWidthInteger(source.Length));
		patch.AddRange(WriteVariableWidthInteger(destination.Length));
		int offset = 0;
		bool writing = false;
		for (int i = 0; i < destination.Length; i++)
		{
			byte sourceVal = (byte)((source.Length > i) ? source[i] : 0);
			if (sourceVal == destination[i])
			{
				if (writing)
				{
					writing = false;
					offset = i + 1;
					patch.Add(0);
				}
			}
			else
			{
				if (!writing)
				{
					patch.AddRange(WriteVariableWidthInteger(i - offset));
					writing = true;
				}
				patch.Add((byte)(sourceVal ^ destination[i]));
			}
		}
		if (writing)
		{
			patch.Add(0);
		}
		patch.AddRange(BitConverter.GetBytes(CalcCRC32(source)));
		patch.AddRange(BitConverter.GetBytes(CalcCRC32(destination)));
		patch.AddRange(BitConverter.GetBytes(CalcCRC32(patch.ToArray())));
		return patch.ToArray();
	}

	public static int ApplyUPSPatch(IDataModel model, byte[] patch, Func<ModelDelta> tokenFactory, bool ignoreChecksums, out UpsPatchDirection direction)
	{
		direction = UpsPatchDirection.Fail;
		if (!(from b in patch.Take(4)
			select (char)b).SequenceEqual("UPS1"))
		{
			return -1;
		}
		int num = CalcCRC32(model.RawData);
		int patchSourceFileCRC = patch.ReadMultiByteValue(patch.Length - 12, 4);
		int patchDestinationFileCRC = patch.ReadMultiByteValue(patch.Length - 8, 4);
		if (num == patchSourceFileCRC)
		{
			direction = UpsPatchDirection.SourceToDestination;
		}
		if (num == patchDestinationFileCRC)
		{
			direction = UpsPatchDirection.DestinationToSource;
		}
		if (direction == UpsPatchDirection.Fail && !ignoreChecksums)
		{
			return -2;
		}
		if (direction == UpsPatchDirection.Fail)
		{
			direction = UpsPatchDirection.SourceToDestination;
		}
		byte[] patchWithoutCRC = new byte[patch.Length - 4];
		Array.Copy(patch, patchWithoutCRC, patchWithoutCRC.Length);
		if (CalcCRC32(patchWithoutCRC) != patch.ReadMultiByteValue(patch.Length - 4, 4))
		{
			return -3;
		}
		int readIndex = 4;
		int firstEdit = int.MaxValue;
		int sourceSize = ReadVariableWidthInteger(patch, ref readIndex);
		int destinationSize = ReadVariableWidthInteger(patch, ref readIndex);
		int writeLength = destinationSize;
		if (direction == UpsPatchDirection.DestinationToSource)
		{
			int num2 = destinationSize;
			int num3 = sourceSize;
			sourceSize = num2;
			destinationSize = num3;
		}
		if (sourceSize != model.Count && !ignoreChecksums)
		{
			return -4;
		}
		ModelDelta token = tokenFactory();
		model.ExpandData(token, destinationSize - 1);
		token.ChangeData(model, sourceSize, new byte[Math.Max(0, destinationSize - sourceSize)]);
		token.ChangeData(model, destinationSize, new byte[Math.Max(0, sourceSize - destinationSize)]);
		firstEdit = RunUPSPatchAlgorithm(model, patch, token, writeLength, destinationSize, ref readIndex);
		if (firstEdit < 0)
		{
			return firstEdit;
		}
		model.ContractData(token, destinationSize - 1);
		if (!ignoreChecksums)
		{
			int finalCRC = CalcCRC32(model.RawData);
			if (direction == UpsPatchDirection.SourceToDestination && finalCRC != patchDestinationFileCRC)
			{
				return -5;
			}
			if (direction == UpsPatchDirection.DestinationToSource && finalCRC != patchSourceFileCRC)
			{
				return -5;
			}
		}
		if (direction == UpsPatchDirection.SourceToDestination && readIndex != patch.Length - 12)
		{
			return -6;
		}
		return firstEdit;
	}

	public static int CalcCRC32(byte[] array)
	{
		return (int)Crc32Algorithm.Compute(array);
	}

	public static int ReadVariableWidthInteger(byte[] data, ref int index)
	{
		int result = 0;
		int shift = 0;
		do
		{
			result += (data[index] & 0x7F) << shift;
			if (shift != 0)
			{
				result += 1 << shift;
			}
			shift += 7;
			index++;
		}
		while ((data[index - 1] & 0x80) == 0);
		return result;
	}

	public static IEnumerable<byte> WriteVariableWidthInteger(int value)
	{
		do
		{
			int payload = value & 0x7F;
			value >>= 7;
			if (value == 0)
			{
				payload |= 0x80;
			}
			value--;
			yield return (byte)payload;
		}
		while (value >= 0);
	}

	private static int RunUPSPatchAlgorithm(IDataModel model, byte[] patch, ModelDelta token, int writeLength, int destinationSize, ref int readIndex)
	{
		int writeIndex = 0;
		int firstEdit = int.MaxValue;
		while (readIndex < patch.Length - 12 && writeIndex < destinationSize)
		{
			int skipSize = ReadVariableWidthInteger(patch, ref readIndex);
			writeIndex += skipSize;
			if (writeIndex > writeLength)
			{
				return -7;
			}
			if (firstEdit == int.MaxValue)
			{
				firstEdit = skipSize;
			}
			while (patch[readIndex] != 0 && writeIndex < destinationSize)
			{
				token.ChangeData(model, writeIndex, (byte)(patch[readIndex] ^ model[writeIndex]));
				readIndex++;
				writeIndex++;
				if (writeIndex > writeLength)
				{
					return -7;
				}
			}
			readIndex++;
			writeIndex++;
		}
		return firstEdit;
	}
}
