using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public class LZRun : BaseRun, IStreamRun, IFormattedRun, ISearchTreePayload, IAppendToBuilderRun
{
	private interface ILzDataToken
	{
		byte CompressionBit(int offset);

		IEnumerable<byte> Render();
	}

	private class LzUncompressedToken : ILzDataToken
	{
		public byte Value { get; }

		public LzUncompressedToken(byte value)
		{
			Value = value;
		}

		public byte CompressionBit(int offset)
		{
			return 0;
		}

		public IEnumerable<byte> Render()
		{
			yield return Value;
		}
	}

	private class LzCompressedToken : ILzDataToken
	{
		public byte Length { get; }

		public short Offset { get; }

		public LzCompressedToken(byte length, short offset)
		{
			byte b = length;
			short num = offset;
			Length = b;
			Offset = num;
		}

		public byte CompressionBit(int offset)
		{
			return (byte)(1 << 7 - offset);
		}

		public IEnumerable<byte> Render()
		{
			int offset = (Offset - 1).LimitToRange(0, 4095);
			int length = (Length - 3).LimitToRange(0, 15);
			yield return (byte)((length << 4) | (offset >> 8));
			yield return (byte)offset;
		}
	}

	public static readonly int GeneralDecompressionError = -1;

	public static readonly int DecompressedTooLong = -2;

	private int length;

	private IDisposable previousScope;

	private IDataFormat[] cache;

	public IDataModel Model { get; }

	public override int Length => length;

	public int DecompressedLength { get; }

	public override string FormatString => "`lz`";

	public bool AllowLengthErrors { get; }

	public bool HasLengthErrors { get; }

	/// <summary>True if the data is the pokeemerald-expansion's 'smol' compression instead of LZ77. HexManiac reads it, and writes plain LZ77 (which the expansion's decompression accepts) when it is edited.</summary>
	public bool IsSmol { get; }

	public IReadOnlyList<IPixelViewModel> Visualizations => new List<IPixelViewModel>();

	public ITextPreProcessor PreFormatter { get; }

	protected void InvalidateLength()
	{
		length = -1;
	}

	/// <summary>False if a run of this kind cannot be made from data that decompresses to this many bytes (a sprite needs enough bytes for all of its tiles).</summary>
	protected virtual bool IsValidDecompressedLength(int decompressedLength)
	{
		return true;
	}

	public LZRun(IDataModel data, int start, bool allowLengthErrors = false, SortedSpan<int> sources = null)
		: base(start, sources)
	{
		Model = data;
		AllowLengthErrors = allowLengthErrors;
		length = IsCompressedLzData(data, start, allowLengthErrors, out var hasLengthErrors);
		HasLengthErrors = hasLengthErrors;
		IsSmol = SmolDecoder.LooksLikeSmol(data, start);
		if (start.InRange(0, data.Count - 4))
		{
			DecompressedLength = ReadDecompressedLength(data, start);
		}
	}

	/// <summary>The decompressed size from the header of LZ77 or smol data.</summary>
	public static int ReadDecompressedLength(IReadOnlyList<byte> data, int start)
	{
		if (SmolDecoder.LooksLikeSmol(data, start))
		{
			return SmolDecoder.GetDecompressedLength(data, start);
		}
		return data.ReadMultiByteValue(start + 1, 3);
	}

	/// <returns>The length of the compressed data</returns>
	public static int IsCompressedLzData(IReadOnlyList<byte> data, int start, bool allowLengthErrors = false)
	{
		bool hasLengthErrors;
		return IsCompressedLzData(data, start, allowLengthErrors, out hasLengthErrors);
	}

	/// <returns>
	/// The length of the compressed data.
	/// If the decompressed data is longer than expected and allowLengthErrors is false, returns -2.
	/// Any other decompression error returns -1.
	/// </returns>
	public static int IsCompressedLzData(IReadOnlyList<byte> data, int start, bool allowLengthErrors, out bool hasLengthErrors)
	{
		hasLengthErrors = false;
		int initialStart = start;
		if (SmolDecoder.LooksLikeSmol(data, start))
		{
			return SmolDecoder.GetCompressedLength(data, start);
		}
		int length = ReadHeader(data, ref start);
		if (length < 1)
		{
			return GeneralDecompressionError;
		}
		int index = 0;
		while (index < length && start < data.Count)
		{
			byte bitField = data[start];
			start++;
			for (int i = 0; i < 8; i++)
			{
				if (index > length)
				{
					break;
				}
				if (index == length)
				{
					if (bitField != 0)
					{
						return GeneralDecompressionError;
					}
					return start - initialStart;
				}
				if (!IsNextTokenCompressed(ref bitField))
				{
					index++;
					start++;
					continue;
				}
				var (runLength, runOffset) = ReadCompressedToken(data, ref start);
				if (index - runOffset < 0 || runLength < 0)
				{
					return GeneralDecompressionError;
				}
				index += runLength;
			}
		}
		hasLengthErrors = index != length || start > data.Count;
		if (allowLengthErrors)
		{
			return start - initialStart;
		}
		if (!hasLengthErrors)
		{
			return start - initialStart;
		}
		if (index > length)
		{
			return DecompressedTooLong;
		}
		return GeneralDecompressionError;
	}

	public static bool TryDecompress(IReadOnlyList<byte> data, int start, bool allowLengthErrors, out byte[] result)
	{
		return (result = Decompress(data, start, allowLengthErrors)) != null;
	}

	public static byte[] Decompress(IReadOnlyList<byte> data, int start, bool allowLengthErrors = false)
	{
		if (SmolDecoder.LooksLikeSmol(data, start))
		{
			return SmolDecoder.Decompress(data, start);
		}
		int length = ReadHeader(data, ref start);
		if (length < 1)
		{
			return null;
		}
		int index = 0;
		byte[] result = new byte[length];
		while (index < length)
		{
			byte bitField = data[start];
			start++;
			for (int i = 0; i < 8; i++)
			{
				if (index > length)
				{
					break;
				}
				if (index == length)
				{
					if (bitField != 0)
					{
						return null;
					}
					return result;
				}
				if (start >= data.Count)
				{
					return null;
				}
				if (!IsNextTokenCompressed(ref bitField))
				{
					result[index] = data[start];
					index++;
					start++;
					continue;
				}
				if (start + 2 > data.Count)
				{
					return null;
				}
				var (runLength, runOffset) = ReadCompressedToken(data, ref start);
				if (index - runOffset < 0)
				{
					return null;
				}
				for (int j = 0; j < runLength; j++)
				{
					if (index + j < result.Length)
					{
						result[index + j] = result[index + j - runOffset];
					}
				}
				index += runLength;
			}
			if (bitField != 0)
			{
				return null;
			}
		}
		if (allowLengthErrors)
		{
			return result;
		}
		if (index != length)
		{
			return null;
		}
		return result;
	}

	public static (int runLength, int runOffset) ReadCompressedToken(IReadOnlyList<byte> data, ref int start)
	{
		if (data.Count < start + 2)
		{
			return (runLength: -1, runOffset: -1);
		}
		byte b = data[start];
		byte byte2 = data[start + 1];
		start += 2;
		int runLength = (b >> 4) + 3;
		int runOffset = (((b & 0xF) << 8) | byte2) + 1;
		return (runLength: runLength, runOffset: runOffset);
	}

	public static IReadOnlyList<byte> Compress(IReadOnlyList<byte> data)
	{
		return Compress(data, 0, data.Count);
	}

	public static IReadOnlyList<byte> Compress(IReadOnlyList<byte> data, int start, int length)
	{
		List<ILzDataToken> tokens = new List<ILzDataToken>();
		int index = start;
		while (index < start + length)
		{
			var (runLength, runOffset) = FindLongestMatch(data, index, start, start + length);
			if (runLength < 3)
			{
				tokens.Add(new LzUncompressedToken(data[index]));
				index++;
			}
			else
			{
				tokens.Add(new LzCompressedToken((byte)runLength, (short)runOffset));
				index += runLength;
			}
		}
		List<byte> result = new List<byte>
		{
			16,
			(byte)length,
			(byte)(length >> 8),
			(byte)(length >> 16)
		};
		for (int i = 0; i < tokens.Count; i++)
		{
			if (i % 8 == 0)
			{
				byte bitfield = 0;
				for (int j = 0; j < 8 && i + j < tokens.Count; j++)
				{
					bitfield |= tokens[i + j].CompressionBit(j);
				}
				result.Add(bitfield);
			}
			result.AddRange(tokens[i].Render());
		}
		return result;
	}

	public static IReadOnlyList<byte> CompressedToken(byte runLength, short runOffset)
	{
		return new LzCompressedToken(runLength, runOffset).Render().ToList();
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		ModelCacheScope scope = ModelCacheScope.GetCache(data);
		if (previousScope != scope)
		{
			UpdateCache(scope, data);
		}
		return cache[index - Start];
	}

	/// <summary>
	/// In response to a change to the raw data,
	/// shorten or lengthen the run.
	/// </summary>
	public LZRun FixupEnd(IDataModel model, ModelDelta token, int fixupStart)
	{
		if (IsSmol)
		{
			return null;
		}
		IReadOnlyList<byte> newData = RecommendedFixup(fixupStart);
		if (newData == null)
		{
			return null;
		}
		if (!IsValidDecompressedLength(newData.ReadMultiByteValue(1, 3)))
		{
			return null;
		}
		if (IsCompressedLzData(newData, 0, AllowLengthErrors) < 1)
		{
			return null;
		}
		LZRun newRun = model.RelocateForExpansion(token, this, newData.Count);
		int newStart = newRun.Start;
		for (int i = 0; i < newData.Count; i++)
		{
			token.ChangeData(model, newStart + i, newData[i]);
		}
		for (int j = newData.Count; j < Length; j++)
		{
			token.ChangeData(model, newStart + j, byte.MaxValue);
		}
		return (LZRun)Duplicate(newStart, newRun.PointerSources);
	}

	public string SerializeRun()
	{
		byte[] uncompressed = Decompress(Model, Start, AllowLengthErrors);
		StringBuilder builder = new StringBuilder();
		for (int i = 0; i < (uncompressed?.Length ?? 0); i++)
		{
			if (i % 16 != 0)
			{
				builder.Append(" ");
			}
			else if (i != 0)
			{
				builder.AppendLine();
			}
			builder.Append(uncompressed[i].ToHexString());
		}
		return builder.ToString();
	}

	public IStreamRun DeserializeRun(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out IReadOnlyList<int> changedRuns)
	{
		changedRuns = new List<int>();
		List<byte> uncompressed = new List<byte>();
		string[] array = content.Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < array.Length; i++)
		{
			if (byte.TryParse(array[i], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var value))
			{
				uncompressed.Add(value);
			}
		}
		IReadOnlyList<byte> compressed = Compress(uncompressed, 0, uncompressed.Count);
		IStreamRun run = this;
		if (compressed.Count > Length)
		{
			run = Model.RelocateForExpansion(token, this, compressed.Count);
		}
		for (int j = 0; j < compressed.Count; j++)
		{
			token.ChangeData(Model, run.Start + j, compressed[j]);
		}
		for (int k = compressed.Count; k < Length; k++)
		{
			token.ChangeData(Model, run.Start + k, byte.MaxValue);
		}
		changedOffsets = new List<int>();
		return (LZRun)Duplicate(run.Start, PointerSources);
	}

	public IReadOnlyList<AutocompleteItem> GetAutoCompleteOptions(string line, int caretLineIndex, int caretCharacterIndex)
	{
		return new List<AutocompleteItem>();
	}

	public bool DependsOn(string anchorName)
	{
		return false;
	}

	/// <summary>
	/// Without worrying about available space, rectify the end of the data to make it the appropriate length.
	/// </summary>
	/// <param name="fixupStart">
	/// The first index of the compressed data that is allowed to change.
	/// </param>
	/// <returns>
	/// null, only if the data tail cannot safely be modified to make the length correct.
	/// </returns>
	private IReadOnlyList<byte> RecommendedFixup(int fixupStart)
	{
		List<byte> newCompressedData = new List<byte>(new byte[4]
		{
			Model[Start],
			Model[Start + 1],
			Model[Start + 2],
			Model[Start + 3]
		});
		int uncompressedLength = newCompressedData.ReadMultiByteValue(1, 3);
		int currentLength = 0;
		int readIndex = Start + 4;
		byte header = 0;
		while (currentLength < uncompressedLength)
		{
			if (newCompressedData.Count < fixupStart)
			{
				header = Model[readIndex];
				readIndex++;
			}
			else
			{
				int num = uncompressedLength - currentLength;
				int desiredCompressedTokens = (int)Math.Ceiling((double)num / 18.0);
				if (num < 3)
				{
					desiredCompressedTokens = 0;
				}
				if (desiredCompressedTokens > 8)
				{
					desiredCompressedTokens = 8;
				}
				header = (byte)(255 << 8 - desiredCompressedTokens);
				if (readIndex == Start + 4)
				{
					header &= 0x7F;
				}
			}
			newCompressedData.Add(header);
			for (int i = 0; i < 8; i++)
			{
				if (currentLength >= uncompressedLength)
				{
					break;
				}
				if (IsNextTokenCompressed(ref header))
				{
					if (newCompressedData.Count < fixupStart)
					{
						var (runLength, runOffset) = ReadCompressedToken(Model, ref readIndex);
						newCompressedData.AddRange(new LzCompressedToken((byte)runLength, (short)runOffset).Render());
						currentLength += runLength;
						continue;
					}
					int minLeftover = MinimumLengthNeededToFullfillHeader(header);
					int desiredLength = uncompressedLength - currentLength - minLeftover;
					if (desiredLength > 18)
					{
						desiredLength = 18;
					}
					if (desiredLength < 3)
					{
						return null;
					}
					newCompressedData.AddRange(new LzCompressedToken((byte)desiredLength, 1).Render());
					currentLength += desiredLength;
					readIndex += 2;
				}
				else
				{
					if (newCompressedData.Count < fixupStart)
					{
						newCompressedData.Add(Model[readIndex]);
					}
					else
					{
						newCompressedData.Add(0);
					}
					readIndex++;
					currentLength++;
				}
			}
		}
		if (header == 0 && currentLength == uncompressedLength)
		{
			return newCompressedData;
		}
		return null;
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new LZRun(Model, Start, AllowLengthErrors, newPointerSources);
	}

	private static int ReadHeader(IReadOnlyList<byte> data, ref int start)
	{
		int originalStart = start;
		start += 4;
		if (data.Count <= start || originalStart < 0)
		{
			return -1;
		}
		if (originalStart < 0 || start > data.Count)
		{
			return -1;
		}
		if (data[originalStart] != 16)
		{
			return -1;
		}
		return data.ReadMultiByteValue(originalStart + 1, 3);
	}

	private static (int runLength, int runOffset) FindLongestMatch(IReadOnlyList<byte> data, int start, int earliest, int end)
	{
		if (start % 2 == 1)
		{
			return (runLength: 2, runOffset: -1);
		}
		int bestLength = 2;
		int bestOffset = -1;
		for (int runOffset = 2; runOffset <= 4096 && start - runOffset >= earliest; runOffset += 2)
		{
			int runLength;
			for (runLength = 0; start + runLength < end && runLength < 18 && data[start - runOffset + runLength] == data[start + runLength]; runLength++)
			{
			}
			if (runLength > bestLength)
			{
				int num = runLength;
				int num2 = runOffset;
				bestLength = num;
				bestOffset = num2;
			}
		}
		return (runLength: bestLength, runOffset: bestOffset);
	}

	private static bool IsNextTokenCompressed(ref byte bitField)
	{
		bool result = (bitField & 0x80) != 0;
		bitField <<= 1;
		return result;
	}

	private static int MinimumLengthNeededToFullfillHeader(byte bitField)
	{
		if (bitField == 0)
		{
			return 0;
		}
		int minimum = 0;
		while (bitField != 0)
		{
			minimum = (((bitField & 0x80) == 0) ? (minimum + 1) : (minimum + 3));
			bitField <<= 1;
		}
		return minimum;
	}

	private void UpdateCache(IDisposable scope, IReadOnlyList<byte> data)
	{
		previousScope = scope;
		cache = new IDataFormat[Length];
		int start = Start;
		int cacheIndex = 4;
		int decompressedLength = ReadHeader(data, ref start);
		cache[0] = new LzMagicIdentifier(Start);
		cache[1] = new Integer(Start + 1, 0, decompressedLength, 3);
		cache[2] = new Integer(Start + 1, 1, decompressedLength, 3);
		cache[3] = new Integer(Start + 1, 2, decompressedLength, 3);
		while (cacheIndex < cache.Length)
		{
			cache[cacheIndex] = new LzGroupHeader(start);
			byte bitfield = data[start];
			cacheIndex++;
			start++;
			for (int i = 0; i < 8; i++)
			{
				if (cacheIndex >= cache.Length)
				{
					break;
				}
				if (IsNextTokenCompressed(ref bitfield))
				{
					if (cacheIndex + 2 > cache.Length)
					{
						cache[cacheIndex] = new LzUncompressed(start);
						cacheIndex++;
						continue;
					}
					var (runLength, runOffset) = ReadCompressedToken(data, ref start);
					cache[cacheIndex] = new LzCompressed(start - 2, 0, runLength, runOffset);
					cache[cacheIndex + 1] = new LzCompressed(start - 2, 1, runLength, runOffset);
					cacheIndex += 2;
				}
				else
				{
					cache[cacheIndex] = new LzUncompressed(start);
					cacheIndex++;
					start++;
				}
			}
		}
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		while (length > 0 && start < Start + Length)
		{
			IDataFormat format;
			for (format = CreateDataFormat(model, start); format is IDataFormatDecorator decorator; format = decorator.OriginalFormat)
			{
			}
			if (format is LzMagicIdentifier)
			{
				builder.Append("lz ");
				start++;
				length--;
				continue;
			}
			if (format is Integer integer)
			{
				int uncompressedLength = model.ReadMultiByteValue(integer.Source, 3);
				StringBuilder stringBuilder = builder;
				StringBuilder stringBuilder2 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(1, 1, stringBuilder);
				handler.AppendFormatted(uncompressedLength);
				handler.AppendLiteral(" ");
				stringBuilder2.Append(ref handler);
				start += 3 - integer.Position;
				length -= 3 - integer.Position;
				continue;
			}
			if (format is LzGroupHeader)
			{
				builder.Append(model[start].ToHexString() + " ");
				start++;
				length--;
				continue;
			}
			if (format is LzUncompressed)
			{
				builder.Append(model[start].ToHexString() + " ");
				start++;
				length--;
				continue;
			}
			if (format is LzCompressed compressed)
			{
				int tempStart = start - compressed.Position;
				(int runLength, int runOffset) tuple = ReadCompressedToken(model, ref tempStart);
				int runLength = tuple.runLength;
				int runOffset = tuple.runOffset;
				StringBuilder stringBuilder = builder;
				StringBuilder stringBuilder3 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 2, stringBuilder);
				handler.AppendFormatted(runLength);
				handler.AppendLiteral(":");
				handler.AppendFormatted(runOffset);
				handler.AppendLiteral(" ");
				stringBuilder3.Append(ref handler);
				length -= tempStart - start;
				start = tempStart;
				continue;
			}
			throw new NotImplementedException();
		}
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			changeToken.ChangeData(model, start + i, 0);
		}
		FixupEnd(model, changeToken, start + length);
	}
}
