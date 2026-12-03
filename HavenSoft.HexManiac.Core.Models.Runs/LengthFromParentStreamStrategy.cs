using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class LengthFromParentStreamStrategy : IStreamEndStrategy
{
	private readonly IDataModel model;

	private readonly string parentName;

	private readonly string parentFieldForLength;

	private readonly string parentFieldForThis;

	private readonly IReadOnlyList<ArrayRunElementSegment> sourceSegments;

	public int ExtraLength => 0;

	public LengthFromParentStreamStrategy(IDataModel model, string[] tokens, string tableFieldName, IReadOnlyList<ArrayRunElementSegment> sourceSegments)
	{
		this.model = model;
		parentName = tokens[0];
		parentFieldForLength = tokens[1];
		parentFieldForThis = tableFieldName;
		this.sourceSegments = sourceSegments;
	}

	public int GetCount(TableStreamRun table, int start, int elementLength, IReadOnlyList<int> pointerSources)
	{
		int defaultValue = 1;
		int parentIndex = ((pointerSources != null) ? GetParentIndex(pointerSources) : (-1));
		ITableRun obj = ((parentIndex >= 0) ? (model.GetNextRun(parentIndex) as ITableRun) : null);
		int countSegmentIndex = -1;
		IReadOnlyList<ArrayRunElementSegment> segments = obj?.ElementContent ?? sourceSegments;
		countSegmentIndex = GetCountSegmentIndex(segments, parentFieldForLength, out (int, TupleSegment) countBits);
		if (countSegmentIndex == -1)
		{
			return defaultValue;
		}
		int countSegmentOffset = segments.Take(countSegmentIndex).Sum((ArrayRunElementSegment segment) => segment.Length);
		int pointerSegmentIndex = GetSegmentIndex(segments, parentFieldForThis);
		int pointerSegmentOffset = segments.Take(pointerSegmentIndex).Sum((ArrayRunElementSegment segment) => segment.Length);
		foreach (int source in pointerSources.OrderBy((int result) => result))
		{
			if (source >= parentIndex)
			{
				return Math.Max(ReadCount(source - pointerSegmentOffset + countSegmentOffset, segments[countSegmentIndex], countBits), defaultValue);
			}
		}
		return defaultValue;
	}

	public TableStreamRun Append(TableStreamRun run, ModelDelta token, int length)
	{
		int parentIndex = GetParentIndex(run.PointerSources);
		ITableRun parent = ((parentIndex >= 0) ? (model.GetNextRun(parentIndex) as ITableRun) : null);
		int segmentIndex = GetCountSegmentIndex(parent?.ElementContent, parentFieldForLength, out (int, TupleSegment) _);
		UpdateParents(token, parent, segmentIndex, run.ElementCount + length, run.PointerSources);
		int naturalLength = run.Length;
		TableStreamRun newRun = model.RelocateForExpansion(token, run, naturalLength + length * run.ElementLength);
		for (int i = 0; i < run.ElementLength * length; i++)
		{
			int prevIndex;
			for (prevIndex = newRun.Start + naturalLength + i - newRun.ElementLength * length; prevIndex < newRun.Start; prevIndex += newRun.ElementLength)
			{
			}
			byte prevData = (byte)((prevIndex >= newRun.Start) ? model[prevIndex] : 0);
			token.ChangeData(model, newRun.Start + naturalLength + i, prevData);
		}
		for (int j = 0; j < -length; j++)
		{
			int segmentOffset = 0;
			for (int k = 0; k < run.ElementContent.Count; k++)
			{
				ArrayRunElementSegment segment = run.ElementContent[k];
				int source = run.Start + run.Length - (1 + j) * run.ElementLength + segmentOffset;
				if (segment.Type == ElementContentType.Pointer)
				{
					model.ClearPointer(token, source, model.ReadPointer(source));
				}
				if (segment.Type == ElementContentType.PCS)
				{
					token.ChangeData(model, source, segment.Length.Range((int num) => byte.MaxValue).ToArray());
				}
				else
				{
					model.WriteMultiByteValue(source, segment.Length, token, -1);
				}
				segmentOffset += segment.Length;
			}
		}
		return new TableStreamRun(model, newRun.Start, run.PointerSources, run.FormatString, run.ElementContent, this, (newRun.ElementCount + length).LimitToRange(1, int.MaxValue));
	}

	public TableStreamRun UpdateFromParentStream(TableStreamRun run, ModelDelta token, int parentSegmentIndex)
	{
		int parentAddress = GetParentIndex(run.PointerSources);
		if (!(model.GetNextRun(parentAddress) is ITableRun parent))
		{
			return run;
		}
		int segmentIndex = GetCountSegmentIndex(parent.ElementContent, parentFieldForLength, out (int, TupleSegment) countBits);
		if (segmentIndex == -1 || segmentIndex != parentSegmentIndex)
		{
			return run;
		}
		int segmentOffset = parent.ElementContent.Take(segmentIndex).Sum((ArrayRunElementSegment segment) => segment.Length);
		ArrayOffset offsets = parent.ConvertByteOffsetToArrayOffset(parentAddress);
		int newElementCount = ReadCount(parent.Start + offsets.ElementIndex * parent.ElementLength + segmentOffset, parent.ElementContent[segmentIndex], countBits);
		newElementCount = newElementCount.LimitToRange(0, 1000);
		TableStreamRun newRun = run;
		if (newElementCount == 0)
		{
			model.ClearFormatAndData(token, run.Start, run.Length);
			model.UpdateArrayPointer(token, parent.ElementContent[offsets.SegmentIndex], parent.ElementContent, offsets.ElementIndex, parentAddress, -134217728);
			newRun = null;
		}
		else if (newElementCount != newRun.ElementCount)
		{
			int endOfCurrentRun = run.Start + run.Length;
			int nextRunMinimumStart = newRun.Start + newRun.ElementLength * newElementCount;
			if (TableStreamRun.DataMatches(model, newRun, newElementCount) && model.GetNextRun(nextRunMinimumStart).Start >= nextRunMinimumStart && run.ElementCount <= 1)
			{
				model.ClearFormat(token, endOfCurrentRun, nextRunMinimumStart - endOfCurrentRun);
				UpdateParents(token, parent, segmentIndex, newElementCount, newRun.PointerSources);
				newRun = new TableStreamRun(model, newRun.Start, newRun.PointerSources, newRun.FormatString, newRun.ElementContent, this);
			}
			else
			{
				newRun = (TableStreamRun)newRun.Append(token, newElementCount - newRun.ElementCount);
				UpdateParents(token, parent, segmentIndex, newElementCount, newRun.PointerSources);
			}
		}
		return newRun;
	}

	private int GetParentIndex(IReadOnlyList<int> pointerSources)
	{
		if (parentName == string.Empty)
		{
			List<int> matches = pointerSources.Where(SourceIsFromParentTable).ToList();
			if (matches.Count == 0)
			{
				return -1;
			}
			foreach (int match in matches)
			{
				if (model.GetNextRun(match) is ITableRun run)
				{
					IReadOnlyList<ArrayRunElementSegment> segments = run?.ElementContent ?? sourceSegments;
					int pointerSegmentIndex = GetSegmentIndex(segments, parentFieldForThis);
					int pointerSegmentOffset = segments.Take(pointerSegmentIndex).Sum((ArrayRunElementSegment segment) => segment.Length);
					ArrayOffset offset = run.ConvertByteOffsetToArrayOffset(match - pointerSegmentOffset);
					if (offset.SegmentIndex == 0 && offset.SegmentOffset == 0)
					{
						return match;
					}
				}
			}
			return matches[0];
		}
		return model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, parentName);
	}

	private int GetSegmentIndex(IReadOnlyList<ArrayRunElementSegment> sourceSegments, string segmentName)
	{
		if (sourceSegments == null)
		{
			return -1;
		}
		for (int i = 0; i < sourceSegments.Count; i++)
		{
			if (sourceSegments[i].Name == segmentName)
			{
				return i;
			}
		}
		return -1;
	}

	private bool SourceIsFromParentTable(int source)
	{
		if (!(model.GetNextRun(source) is ITableRun run))
		{
			return false;
		}
		return run.ElementContent.Any((ArrayRunElementSegment segment) => segment.Name == parentFieldForLength);
	}

	private void UpdateParents(ModelDelta token, ITableRun parent, int segmentIndex, int newValue, IReadOnlyList<int> pointerSources)
	{
		foreach (int source in pointerSources)
		{
			ITableRun table = parent ?? ((model.GetNextRun(source) is ITableRun candidate && candidate.Start <= source) ? candidate : null);
			if (table == null)
			{
				continue;
			}
			int index = ((parent != null) ? segmentIndex : GetCountSegmentIndex(table.ElementContent, parentFieldForLength, out (int, TupleSegment) _));
			if (index == -1)
			{
				continue;
			}
			int segmentOffset = table.ElementContent.Take(index).Sum((ArrayRunElementSegment arrayRunElementSegment) => arrayRunElementSegment.Length);
			ArrayRunElementSegment segment = table.ElementContent[index];
			(int, TupleSegment) bits2 = CountBits(segment, parentFieldForLength);
			ArrayOffset offsets = table.ConvertByteOffsetToArrayOffset(source);
			if (offsets.ElementIndex >= 0 && offsets.ElementIndex <= table.ElementCount)
			{
				int lengthAddress = table.Start + offsets.ElementIndex * table.ElementLength + segmentOffset;
				if (ReadCount(lengthAddress, segment, bits2) != newValue)
				{
					WriteCount(token, lengthAddress, segment, bits2, newValue);
				}
			}
		}
	}

	public int MaxCount(TableStreamRun run)
	{
		int parentIndex = GetParentIndex(run.PointerSources);
		IReadOnlyList<ArrayRunElementSegment> segments = ((parentIndex >= 0) ? (model.GetNextRun(parentIndex) as ITableRun) : null)?.ElementContent ?? sourceSegments;
		int segmentIndex = GetCountSegmentIndex(segments, parentFieldForLength, out (int, TupleSegment) bits);
		if (segmentIndex == -1)
		{
			return int.MaxValue;
		}
		if (bits.Item2 != null)
		{
			return (1 << bits.Item2.BitWidth) - 1;
		}
		int length = segments[segmentIndex].Length;
		if (length < 4)
		{
			return (1 << 8 * length) - 1;
		}
		return int.MaxValue;
	}

	private static (int bitOffset, TupleSegment element) CountBits(ArrayRunElementSegment segment, string name)
	{
		if (!(segment is ArrayRunTupleSegment tuple) || segment.Name == name)
		{
			return (bitOffset: 0, element: null);
		}
		int bitOffset = 0;
		foreach (TupleSegment element in tuple.Elements)
		{
			if (element.Name == name)
			{
				return (bitOffset: bitOffset, element: element);
			}
			bitOffset += element.BitWidth;
		}
		return (bitOffset: 0, element: null);
	}

	private static int GetCountSegmentIndex(IReadOnlyList<ArrayRunElementSegment> segments, string name, out (int bitOffset, TupleSegment element) bits)
	{
		bits = (bitOffset: 0, element: null);
		if (segments == null)
		{
			return -1;
		}
		for (int i = 0; i < segments.Count; i++)
		{
			if (segments[i].Name == name)
			{
				return i;
			}
		}
		for (int j = 0; j < segments.Count; j++)
		{
			if (segments[j] is ArrayRunTupleSegment tuple)
			{
				bits = CountBits(tuple, name);
				if (bits.element != null)
				{
					return j;
				}
			}
		}
		return -1;
	}

	private int ReadCount(int address, ArrayRunElementSegment segment, (int bitOffset, TupleSegment element) bits)
	{
		if (bits.element != null)
		{
			return bits.element.Read(model, address, bits.bitOffset);
		}
		return model.ReadMultiByteValue(address, segment.Length);
	}

	private void WriteCount(ModelDelta token, int address, ArrayRunElementSegment segment, (int bitOffset, TupleSegment element) bits, int value)
	{
		if (bits.element != null)
		{
			bits.element.Write(model, token, address, bits.bitOffset, value);
		}
		else
		{
			model.WriteMultiByteValue(address, segment.Length, token, value);
		}
	}
}
