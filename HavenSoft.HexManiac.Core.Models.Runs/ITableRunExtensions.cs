using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Runs.Factory;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public static class ITableRunExtensions
{
	/// <summary>
	/// Which segment each byte of an element belongs to, worked out once per list of segments.
	/// The grid asks for the segment of every cell it draws (a table with a hundred fields means a hundred steps each time), and a list of segments never changes after it is made.
	/// </summary>
	private sealed class SegmentLookup
	{
		public readonly int[] SegmentIndexOfByte;

		public readonly int[] SegmentStartOfByte;

		public SegmentLookup(IReadOnlyList<ArrayRunElementSegment> segments)
		{
			int total = 0;
			for (int i = 0; i < segments.Count; i++)
			{
				total += segments[i].Length;
			}
			SegmentIndexOfByte = new int[total];
			SegmentStartOfByte = new int[total];
			int start = 0;
			for (int j = 0; j < segments.Count; j++)
			{
				for (int k = 0; k < segments[j].Length; k++)
				{
					SegmentIndexOfByte[start + k] = j;
					SegmentStartOfByte[start + k] = start;
				}
				start += segments[j].Length;
			}
		}
	}

	private static readonly ConditionalWeakTable<IReadOnlyList<ArrayRunElementSegment>, SegmentLookup> segmentLookups = new ConditionalWeakTable<IReadOnlyList<ArrayRunElementSegment>, SegmentLookup>();

	public static ITableRun GetTable(this IDataModel model, string name)
	{
		int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, name);
		return model.GetNextRun(address) as ITableRun;
	}

	public static ModelTable GetTableModel(this IDataModel model, string name, Func<ModelDelta> tokenFactory = null)
	{
		ITableRun table = model.GetTable(name);
		if (table == null)
		{
			return null;
		}
		return new ModelTable(model, table, tokenFactory);
	}

	/// <param name="byteOffset">Ranges from 0 to Model.Count</param>
	public static ArrayOffset ConvertByteOffsetToArrayOffset(this ITableRun self, int byteOffset)
	{
		int num = byteOffset - self.Start;
		int elementIndex = num / self.ElementLength;
		int elementOffset = num % self.ElementLength;
		IReadOnlyList<ArrayRunElementSegment> content = self.ElementContent;
		if (content != null && elementOffset >= 0)
		{
			SegmentLookup lookup = segmentLookups.GetValue(content, (IReadOnlyList<ArrayRunElementSegment> list) => new SegmentLookup(list));
			if (elementOffset < lookup.SegmentIndexOfByte.Length)
			{
				int start = lookup.SegmentStartOfByte[elementOffset];
				return new ArrayOffset(elementIndex, lookup.SegmentIndexOfByte[elementOffset], byteOffset - (elementOffset - start), elementOffset - start);
			}
		}
		int segmentIndex = 0;
		int segmentOffset;
		for (segmentOffset = elementOffset; self.ElementContent[segmentIndex].Length <= segmentOffset; segmentIndex++)
		{
			segmentOffset -= self.ElementContent[segmentIndex].Length;
		}
		return new ArrayOffset(elementIndex, segmentIndex, byteOffset - segmentOffset, segmentOffset);
	}

	public static bool IsUnused(this ArrayRunElementSegment segment)
	{
		if (!(segment is ArrayRunCommentSegment) && !segment.Name.StartsWith("unused"))
		{
			return segment.Name.StartsWith("padding");
		}
		return true;
	}

	public static IDataFormat CreateSegmentDataFormat(this ITableRun self, IDataModel data, int index)
	{
		ArrayOffset offsets = self.ConvertByteOffsetToArrayOffset(index);
		ArrayRunElementSegment currentSegment = self.ElementContent[offsets.SegmentIndex];
		int position = index - offsets.SegmentStart;
		if (currentSegment is ArrayRunRecordSegment recordSegment)
		{
			currentSegment = recordSegment.CreateConcrete(data, self, index);
		}
		if (currentSegment.Type == ElementContentType.Integer)
		{
			if (currentSegment is ArrayRunEnumSegment enumSegment)
			{
				string value = enumSegment.ToText(data, offsets.SegmentStart, 0);
				return new IntegerEnum(offsets.SegmentStart, position, value, currentSegment.Length);
			}
			if (currentSegment is ArrayRunTupleSegment tupleSegment)
			{
				return new HavenSoft.HexManiac.Core.ViewModels.DataFormats.Tuple(data, tupleSegment, offsets.SegmentStart, position);
			}
			if (currentSegment is ArrayRunHexSegment)
			{
				int value2 = data.ReadMultiByteValue(offsets.SegmentStart, currentSegment.Length);
				return new IntegerHex(offsets.SegmentStart, position, value2, currentSegment.Length)
				{
					IsUnused = currentSegment.IsUnused()
				};
			}
			if (currentSegment is ArrayRunColorSegment)
			{
				short color = PaletteRun.FlipColorChannels((short)data.ReadMultiByteValue(offsets.SegmentStart, currentSegment.Length));
				return new UncompressedPaletteColor(offsets.SegmentStart, position, color);
			}
			if (currentSegment is ArrayRunSignedSegment signed)
			{
				int signedValue = signed.ReadValue(data, offsets.SegmentStart);
				return new Integer(offsets.SegmentStart, position, signedValue, currentSegment.Length);
			}
			int value3 = ((offsets.SegmentStart < data.Count - currentSegment.Length) ? ArrayRunElementSegment.ToInteger(data, offsets.SegmentStart, currentSegment.Length) : 0);
			return new Integer(offsets.SegmentStart, position, value3, currentSegment.Length)
			{
				IsUnused = currentSegment.IsUnused()
			};
		}
		if (currentSegment.Type == ElementContentType.Pointer)
		{
			int destination = data.ReadPointer(offsets.SegmentStart);
			string destinationName = data.GetAnchorFromAddress(offsets.SegmentStart, destination);
			IFormattedRun destinationRun = data.GetNextRun(destination);
			bool hasError = data.PointerHasError(destination, destinationRun, currentSegment);
			return new Pointer(offsets.SegmentStart, position, destination, 0, destinationName, hasError);
		}
		if (currentSegment.Type == ElementContentType.BitArray)
		{
			string displayValue = string.Join(" ", from i in currentSegment.Length.Range()
				select data[offsets.SegmentStart + i].ToHexString());
			return new BitArray(offsets.SegmentStart, position, currentSegment.Length, displayValue);
		}
		if (currentSegment.Type == ElementContentType.PCS)
		{
			return new PCS(offsets.SegmentStart, offsets.SegmentOffset, data.TextConverter.Convert(data, offsets.SegmentStart, currentSegment.Length), PCSString.PCS[index]);
		}
		throw new NotImplementedException();
	}

	public static bool PointerHasError(this IDataModel data, int destination, IFormattedRun destinationRun, ArrayRunElementSegment currentSegment = null)
	{
		bool hasError = false;
		if (destination >= 0 && destination < data.Count)
		{
			if (destinationRun is ArrayRun { SupportsInnerPointers: not false } arrayRun)
			{
				hasError = arrayRun.Start > destination || (destination - arrayRun.Start) % arrayRun.ElementLength != 0;
			}
			else
			{
				IFormattedRun run = destinationRun;
				hasError = destinationRun.Start != destination;
				if (currentSegment is ArrayRunPointerSegment pointerSegment && !(run is ITableRun))
				{
					RunStrategy strategy = data.FormatRunFactory.GetStrategy(pointerSegment.InnerFormat);
					if (strategy != null)
					{
						hasError |= strategy.TryParseData(data, string.Empty, destination, ref run).HasError;
					}
				}
			}
		}
		else
		{
			hasError = true;
		}
		return hasError;
	}

	public static void AppendTo(ITableRun self, IDataModel data, StringBuilder text, int start, int length, int depth)
	{
		IReadOnlyList<string> names = self.ElementNames;
		ArrayOffset offsets = self.ConvertByteOffsetToArrayOffset(start);
		length += offsets.SegmentOffset;
		Dictionary<int, string> comments = new Dictionary<int, string>();
		foreach (ArrayRunElementSegment item in self.ElementContent)
		{
			if (item is ArrayRunCommentSegment comment)
			{
				if (comments.ContainsKey(comment.Index))
				{
					Dictionary<int, string> dictionary = comments;
					int index = comment.Index;
					dictionary[index] = dictionary[index] + Environment.NewLine + comment.RenderCommentLine();
				}
				else
				{
					comments[comment.Index] = comment.RenderCommentLine();
				}
			}
		}
		for (int i = offsets.ElementIndex; i < self.ElementCount; i++)
		{
			if (length <= 0)
			{
				break;
			}
			if (comments.TryGetValue(i, out var comment2))
			{
				if (i != 0)
				{
					text.AppendLine();
				}
				text.AppendLine(comment2);
			}
			int offset = offsets.SegmentStart;
			bool couldBeExtension = offsets.ElementIndex > 0 || (self is TableStreamRun streamRun && streamRun.AllowsZeroElements);
			if ((offsets.SegmentIndex == 0) & couldBeExtension)
			{
				text.Append('+');
			}
			for (int j = offsets.SegmentIndex; j < self.ElementContent.Count; j++)
			{
				if (length <= 0)
				{
					break;
				}
				ArrayRunElementSegment segment = self.ElementContent[j];
				if (j == 0 && segment.Type != ElementContentType.PCS && names != null && names.Count > i && !string.IsNullOrEmpty(names[i]))
				{
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(2, 3, text);
					handler.AppendFormatted('#');
					handler.AppendFormatted(names[i]);
					handler.AppendFormatted('#');
					handler.AppendLiteral(", ");
					text.Append(ref handler);
				}
				if (segment.Length > 0)
				{
					if (segment is ArrayRunRecordSegment rSeg)
					{
						text.Append(rSeg.ToText(data, self, offset, depth)?.Trim() ?? string.Empty);
					}
					else
					{
						text.Append(segment.ToText(data, offset, depth)?.Trim() ?? string.Empty);
					}
					if (j + 1 < self.ElementContent.Count)
					{
						text.Append(", ");
					}
					offset += segment.Length;
					length -= segment.Length;
				}
			}
			if (i + 1 < self.ElementCount)
			{
				text.Append(Environment.NewLine);
			}
			offsets = new ArrayOffset(i + 1, 0, offset, 0);
		}
	}

	public static void Clear(ITableRun self, IDataModel data, ModelDelta token, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			ArrayOffset offset = self.ConvertByteOffsetToArrayOffset(start + i);
			if (self.ElementContent[offset.SegmentIndex].Type == ElementContentType.PCS)
			{
				token.ChangeData(data, start + i, byte.MaxValue);
			}
			else
			{
				token.ChangeData(data, start + i, 0);
			}
		}
	}

	public static bool DependsOn(this ITableRun self, string anchorName)
	{
		foreach (ArrayRunElementSegment segment in self.ElementContent)
		{
			if (segment is ArrayRunEnumSegment enumSegment && enumSegment.EnumName == anchorName)
			{
				return true;
			}
			if (segment is ArrayRunTupleSegment tupleSegment && tupleSegment.DependsOn(anchorName))
			{
				return true;
			}
			if (segment is ArrayRunRecordSegment recordSegment && recordSegment.DependsOn(anchorName))
			{
				return true;
			}
		}
		return false;
	}

	private static void UpdateRecordType(ITableRun self, IDataModel model, ModelDelta token, int elementIndex, int segmentIndex, ArrayRunRecordSegment recordSegment, int previousValue)
	{
		int offset = self.ElementContent.Take(segmentIndex).Sum((ArrayRunElementSegment seg) => seg.Length);
		ArrayRunElementSegment sourceSegment = self.ElementContent[segmentIndex];
		int elementStart = self.Start + self.ElementLength * elementIndex;
		int newValue = model.ReadMultiByteValue(elementStart + offset, sourceSegment.Length);
		if (previousValue == newValue)
		{
			return;
		}
		ArrayRunElementSegment previousConcrete = recordSegment.CreateConcrete(model.FormatRunFactory, model.TextConverter, previousValue);
		ArrayRunElementSegment newConcrete = recordSegment.CreateConcrete(model.FormatRunFactory, model.TextConverter, newValue);
		if (previousConcrete.Type == ElementContentType.Pointer != (newConcrete.Type == ElementContentType.Pointer))
		{
			int pointerOffset = self.ElementContent.Until((ArrayRunElementSegment seg) => seg == recordSegment).Sum((ArrayRunElementSegment seg) => seg.Length);
			int pointerDestination = model.ReadPointer(elementStart + pointerOffset);
			if (previousConcrete.Type == ElementContentType.Pointer)
			{
				model.ClearPointer(token, elementStart + pointerOffset, pointerDestination);
			}
			if (newConcrete.Type == ElementContentType.Pointer)
			{
				model.UpdateArrayPointer(token, newConcrete, self.ElementContent, elementIndex, elementStart + pointerOffset, pointerDestination);
			}
		}
	}

	/// <summary>Does the stream of this pointer format take its length from this segment? Either the segment itself, or a field of it when it is a tuple of bit fields.</summary>
	private static bool IsLengthOf(string innerFormat, ArrayRunElementSegment segment)
	{
		if (innerFormat.EndsWith("/" + segment.Name))
		{
			return true;
		}
		if (segment is ArrayRunTupleSegment tuple)
		{
			return tuple.Elements.Any((TupleSegment element) => !string.IsNullOrEmpty(element.Name) && innerFormat.EndsWith("/" + element.Name));
		}
		return false;
	}

	public static ErrorInfo NotifyChildren(this ITableRun self, IDataModel model, ModelDelta token, int elementIndex, int segmentIndex, int previousValue = 233684719)
	{
		int offset = 0;
		ErrorInfo info = ErrorInfo.NoError;
		foreach (ArrayRunElementSegment segment in self.ElementContent)
		{
			if (previousValue != 233684719 && segment is ArrayRunRecordSegment recordSegment && recordSegment.MatchField == self.ElementContent[segmentIndex].Name)
			{
				UpdateRecordType(self, model, token, elementIndex, segmentIndex, recordSegment, previousValue);
			}
			if (segment is ArrayRunPointerSegment pointerSegment)
			{
				int pointerSource = self.Start + elementIndex * self.ElementLength + offset;
				int destination = model.ReadPointer(pointerSource);
				IFormattedRun run = model.GetNextRun(destination);
				if (destination == -134217728 && (IsLengthOf(pointerSegment.InnerFormat, self.ElementContent[segmentIndex]) || (pointerSegment.InnerFormat == TrainerPokemonTeamRun.SharedFormatString && self.ElementContent[segmentIndex].Name == "pokemonCount") || (pointerSegment.InnerFormat == ExpansionTrainerTeamRun.SharedFormatString && self.ElementContent[segmentIndex].Name == "pokemonCount")))
				{
					int length = model.FormatRunFactory.GetStrategy(pointerSegment.InnerFormat).LengthForNewRun(model, pointerSource);
					if (length > 0)
					{
						int insert = model.FindFreeSpace(0, length);
						if (insert == -1)
						{
							insert = model.Count;
							model.ExpandData(token, model.Count + length);
						}
						pointerSegment.WriteNewFormat(model, token, pointerSource, insert, self.ElementContent);
						destination = insert;
						run = model.GetNextRun(destination);
					}
				}
				if (run.Start == destination && run is IUpdateFromParentRun childRun)
				{
					IUpdateFromParentRun newRun = childRun.UpdateFromParent(token, segmentIndex, pointerSource);
					if (newRun != null)
					{
						model.ObserveRunWritten(token, newRun);
						if (newRun.Start != childRun.Start)
						{
							info = new ErrorInfo($"{childRun.RepointContentShortName} was automatically moved to {newRun.Start:X6}. Pointers were updated.", isWarningLevel: true);
						}
					}
					else
					{
						info = new ErrorInfo(childRun.RepointContentShortName + " was automatically deleted. Data set to null.", isWarningLevel: true);
					}
				}
				else if (run.Start == destination && run is OverworldSpriteListRun oslRun)
				{
					OverworldSpriteListRun newRun2 = oslRun.UpdateFromParent(token, segmentIndex, pointerSource, out var spritesMoved);
					model.ObserveRunWritten(token, newRun2);
					if (newRun2.Start != oslRun.Start)
					{
						info = new ErrorInfo($"Overworld sprite was automatically moved to {newRun2.Start:X6}. Pointers were updated.", isWarningLevel: true);
					}
					if (spritesMoved)
					{
						info = new ErrorInfo("Overworld sprites were automatically moved after resize. Pointers were updated.", isWarningLevel: true);
					}
				}
			}
			offset += segment.Length;
		}
		return info;
	}

	public static bool DataFormatMatches(this ITableRun self, ITableRun other)
	{
		if (self.ElementContent.Count != other.ElementContent.Count)
		{
			return false;
		}
		for (int i = 0; i < self.ElementContent.Count; i++)
		{
			if (self.ElementContent[i].Type != other.ElementContent[i].Type)
			{
				return false;
			}
			if (self.ElementContent[i].Length != other.ElementContent[i].Length)
			{
				return false;
			}
			if (self.ElementContent[i] is ArrayRunPointerSegment pSegment)
			{
				if (!(other.ElementContent[i] is ArrayRunPointerSegment pSegment2))
				{
					return false;
				}
				if (pSegment.InnerFormat != pSegment2.InnerFormat)
				{
					return false;
				}
			}
			if (other.ElementContent[i] is ArrayRunPointerSegment && !(self.ElementContent[i] is ArrayRunPointerSegment))
			{
				return false;
			}
		}
		return true;
	}

	public static bool DataFormatMatches(this IReadOnlyList<ArrayRunElementSegment> segments, IDataModel model, int start, int elementIndex, bool deepCheck = true)
	{
		ArrayRun.FormatMatchFlags flags = (ArrayRun.FormatMatchFlags)0;
		if (segments.Count == 1)
		{
			flags = ArrayRun.FormatMatchFlags.IsSingleSegment;
		}
		for (int i = 0; i < segments.Count; i++)
		{
			if (!ArrayRun.DataMatchesSegmentFormat(model, start, segments[i], flags, segments, elementIndex, deepCheck))
			{
				return false;
			}
			start += segments[i].Length;
		}
		return true;
	}

	public static byte[] Sort(this ITableRun self, IDataModel model, int fieldIndex)
	{
		int fieldOffset = self.ElementContent.Take(fieldIndex).Sum((ArrayRunElementSegment seg) => seg.Length);
		ArrayRunElementSegment field = self.ElementContent[fieldIndex];
		List<int> indexed = self.ElementCount.Range().ToList();
		indexed.Sort((int index, int index2) => value(index).CompareTo(value(index2)));
		byte[] result = new byte[self.ElementCount * self.ElementLength];
		for (int i = 0; i < self.ElementCount; i++)
		{
			int sourceIndex = indexed[i];
			for (int j = 0; j < self.ElementLength; j++)
			{
				result[i * self.ElementLength + j] = model[self.Start + self.ElementLength * sourceIndex + j];
			}
		}
		return result;
		int value(int index)
		{
			return model.ReadMultiByteValue(self.Start + self.ElementLength * index + fieldOffset, field.Length);
		}
	}

	public static int ReadPointer(this ITableRun self, IDataModel model, int elementIndex, int fieldIndex = 0)
	{
		int fieldOffset = self.ElementContent.Take(fieldIndex).Sum((ArrayRunElementSegment seg) => seg.Length);
		return model.ReadPointer(self.Start + self.ElementLength * elementIndex + fieldOffset);
	}

	public static int ReadPointer(this ITableRun self, IDataModel model, int elementIndex, string fieldName)
	{
		ArrayRunElementSegment field = self.ElementContent.Single((ArrayRunElementSegment seg) => seg.Name == fieldName);
		int fieldIndex = self.ElementContent.IndexOf(field);
		return self.ReadPointer(model, elementIndex, fieldIndex);
	}

	public static void WritePointer(this ITableRun self, int destination, IDataModel model, ModelDelta token, int elementIndex, int fieldIndex = 0)
	{
		int fieldOffset = self.ElementContent.Take(fieldIndex).Sum((ArrayRunElementSegment seg) => seg.Length);
		model.WritePointer(token, self.Start + self.ElementLength * elementIndex + fieldOffset, destination);
	}

	public static void WritePointer(this ITableRun self, int destination, IDataModel model, ModelDelta token, int elementIndex, string fieldName)
	{
		ArrayRunElementSegment field = self.ElementContent.Single((ArrayRunElementSegment seg) => seg.Name == fieldName);
		int fieldIndex = self.ElementContent.IndexOf(field);
		self.WritePointer(destination, model, token, elementIndex, fieldIndex);
	}

	public static int ReadValue(this ITableRun self, IDataModel model, int elementIndex, int fieldIndex = 0)
	{
		int fieldOffset = self.ElementContent.Take(fieldIndex).Sum((ArrayRunElementSegment seg) => seg.Length);
		if (self.ElementContent[fieldIndex].Length == 0 && self.ElementContent[fieldIndex] is ArrayRunCalculatedSegment calcSeg)
		{
			return (int)Math.Round(calcSeg.CalculatedValue(self.Start + elementIndex * self.ElementLength));
		}
		return model.ReadMultiByteValue(self.Start + self.ElementLength * elementIndex + fieldOffset, self.ElementContent[fieldIndex].Length);
	}

	public static double ReadCalculatedValue(this ITableRun self, int elementIndex, int calculatedSegmentFieldIndex)
	{
		return ((ArrayRunCalculatedSegment)self.ElementContent[calculatedSegmentFieldIndex]).CalculatedValue(self.Start + elementIndex * self.ElementLength);
	}

	public static int ReadValue(this ITableRun self, IDataModel model, int elementIndex, string fieldName)
	{
		ArrayRunElementSegment field = self.ElementContent.Single((ArrayRunElementSegment seg) => seg.Name == fieldName);
		int fieldIndex = self.ElementContent.IndexOf(field);
		return self.ReadValue(model, elementIndex, fieldIndex);
	}

	public static void WriteValue(this ITableRun self, int value, IDataModel model, ModelDelta token, int elementIndex, int fieldIndex = 0)
	{
		int fieldOffset = self.ElementContent.Take(fieldIndex).Sum((ArrayRunElementSegment seg) => seg.Length);
		if (self.ElementContent[fieldIndex].Length == 0 && self.ElementContent[fieldIndex] is ArrayRunCalculatedSegment)
		{
			throw new NotImplementedException("Cannot write value to a calculated field!");
		}
		if (self.ElementContent[fieldIndex].Length == 0 && self.ElementContent[fieldIndex] is ArrayRunOffsetRenderSegment)
		{
			throw new NotImplementedException("Cannot write value to a render field!");
		}
		model.WriteMultiByteValue(self.Start + self.ElementLength * elementIndex + fieldOffset, self.ElementContent[fieldIndex].Length, token, value);
	}

	public static void WriteValue(this ITableRun self, int value, IDataModel model, ModelDelta token, int elementIndex, string fieldName)
	{
		ArrayRunElementSegment field = self.ElementContent.Single((ArrayRunElementSegment seg) => seg.Name == fieldName);
		int fieldIndex = self.ElementContent.IndexOf(field);
		self.WriteValue(value, model, token, elementIndex, fieldIndex);
	}

	public static string ReadText(this ITableRun self, IDataModel model, int elementIndex, int fieldIndex = 0)
	{
		int segOffset = self.ElementContent.Take(fieldIndex).Sum((ArrayRunElementSegment seg) => seg.Length);
		int textStart = self.Start + self.ElementLength * elementIndex + segOffset;
		int length = PCSString.ReadString(model.RawData, textStart, allowCharacterRepeates: true, self.ElementContent[fieldIndex].Length);
		return model.TextConverter.Convert(model.RawData, textStart, length);
	}

	public static IEnumerable<(int, int)> Search(this ITableRun self, IDataModel model, string baseName, int index)
	{
		int segmentOffset = 0;
		for (int i = 0; i < self.ElementContent.Count; i++)
		{
			ArrayRunElementSegment arrayRunElementSegment = self.ElementContent[i];
			if (arrayRunElementSegment is ArrayRunRecordSegment recordSeg)
			{
				for (int j = 0; j < self.ElementCount; j++)
				{
					int segmentStart = self.Start + j * self.ElementLength + segmentOffset;
					if (recordSeg.CreateConcrete(model, segmentStart) is ArrayRunEnumSegment enumSeg && !(enumSeg.EnumName != baseName) && model.Count >= segmentStart + recordSeg.Length && model.ReadMultiByteValue(segmentStart, recordSeg.Length) == index)
					{
						yield return (segmentStart, segmentStart + recordSeg.Length - 1);
					}
				}
			}
			arrayRunElementSegment = self.ElementContent[i];
			if (arrayRunElementSegment is ArrayRunEnumSegment segment && segment.EnumName == baseName)
			{
				for (int j = 0; j < self.ElementCount; j++)
				{
					int segmentStart2 = self.Start + j * self.ElementLength + segmentOffset;
					if (model.Count >= segmentStart2 + segment.Length && model.ReadMultiByteValue(segmentStart2, segment.Length) == index + segment.ValueOffset)
					{
						yield return (segmentStart2, segmentStart2 + segment.Length - 1);
					}
				}
			}
			arrayRunElementSegment = self.ElementContent[i];
			if (arrayRunElementSegment is ArrayRunTupleSegment tupSeg)
			{
				int j = 0;
				for (int tupleElementIndex = 0; tupleElementIndex < tupSeg.Elements.Count; tupleElementIndex++)
				{
					if (tupSeg.Elements[tupleElementIndex].SourceName == baseName)
					{
						for (int k = 0; k < self.ElementCount; k++)
						{
							int segmentStart3 = self.Start + k * self.ElementLength + segmentOffset;
							if (tupSeg.Elements[tupleElementIndex].Read(model, segmentStart3, j) == index)
							{
								yield return (segmentStart3, segmentStart3 + tupSeg.Length - 1);
							}
						}
					}
					j += tupSeg.Elements[tupleElementIndex].BitWidth;
				}
			}
			segmentOffset += self.ElementContent[i].Length;
		}
	}
}
