using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class DynamicStreamStrategy : IStreamEndStrategy
{
	private readonly IDataModel model;

	private readonly IReadOnlyList<ArrayRunElementSegment> segments;

	public int ExtraLength => 0;

	public DynamicStreamStrategy(IDataModel model, IReadOnlyList<ArrayRunElementSegment> segments)
	{
		this.model = model;
		this.segments = segments;
	}

	public TableStreamRun Append(TableStreamRun run, ModelDelta token, int length)
	{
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
		for (int j = naturalLength + length * run.ElementLength; j < naturalLength; j++)
		{
			token.ChangeData(model, newRun.Start + j, byte.MaxValue);
		}
		return new TableStreamRun(model, newRun.Start, run.PointerSources, run.FormatString, run.ElementContent, this, run.ElementCount + length);
	}

	public int GetCount(TableStreamRun run, int start, int elementLength, IReadOnlyList<int> pointerSources)
	{
		IReadOnlyList<ArrayRunElementSegment> segments = this.segments ?? run.ElementContent;
		int forceEnd = int.MaxValue;
		int i = 0;
		while (true)
		{
			IFormattedRun existingRun = model.GetNextRun(start);
			if (existingRun.Start >= start && existingRun.Start < start + elementLength)
			{
				if (existingRun.PointerSources != null && !(existingRun is NoInfoRun) && !(existingRun is PointerRun))
				{
					return i;
				}
				if (!string.IsNullOrEmpty(model.GetAnchorFromAddress(-1, existingRun.Start)))
				{
					return i;
				}
			}
			if (run.ElementContent.Count == 1 && run.ElementContent[0].Type == ElementContentType.Pointer)
			{
				int destination = model.ReadPointer(start);
				if (destination >= start)
				{
					forceEnd = Math.Min(destination, forceEnd);
				}
			}
			if (!segments.DataFormatMatches(model, start, i, deepCheck: false))
			{
				return i;
			}
			if (start >= forceEnd)
			{
				break;
			}
			start += elementLength;
			i++;
		}
		return i;
	}
}
