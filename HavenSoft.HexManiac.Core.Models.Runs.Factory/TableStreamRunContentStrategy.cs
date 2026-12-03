using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Runs.Factory;

/// <summary>
/// Format Specifier:     []...
/// Represents a general type of run where there are a number of sections, each with the same format, followed by an optional terminator.
/// TableStreams are very broad in application. Basically, any table that points to another table, the inner table is a tablestream.
/// TableStreams can nest.
/// </summary>
public class TableStreamRunContentStrategy : RunStrategy
{
	public override int LengthForNewRun(IDataModel model, int pointerAddress)
	{
		ITableRun tableRun = GetTable(model, pointerAddress);
		ArrayRunPointerSegment pointerSegment = GetSegment(tableRun, pointerAddress);
		TableStreamRun.TryParseTableStream(model, -1, new SortedSpan<int>(pointerAddress), pointerSegment.Name, pointerSegment.InnerFormat, tableRun.ElementContent, out TableStreamRun newStream);
		return newStream.Length;
	}

	public override bool TryAddFormatAtDestination(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex)
	{
		if (TableStreamRun.TryParseTableStream(owner, destination, new SortedSpan<int>(source), name, Format, sourceSegments, out TableStreamRun tsRun))
		{
			if (!(token is NoDataChangeDeltaModel) && (!(owner.GetNextRun(tsRun.Start) is ITableRun existingTable) || existingTable.Start >= tsRun.Start))
			{
				owner.ClearFormat(token, tsRun.Start + 1, tsRun.Length - 1);
				owner.ObserveRunWritten(token, tsRun);
			}
			return true;
		}
		return false;
	}

	public override bool Matches(IFormattedRun run)
	{
		if (run == null || run.FormatString != Format)
		{
			return false;
		}
		return run is ITableRun;
	}

	public override IFormattedRun WriteNewRun(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments)
	{
		TableStreamRun.TryParseTableStream(owner, destination, new SortedSpan<int>(source), name, Format, sourceSegments, out TableStreamRun tableStream);
		if (TableStreamRun.TryWriteNewEndToken(token, ref tableStream))
		{
			return tableStream;
		}
		IReadOnlyList<int> changedOffsets;
		List<int> movedChildren;
		return tableStream.DeserializeRun(Environment.NewLine.Join(from i in tableStream.ElementCount.Range()
			select " "), token, out changedOffsets, out movedChildren);
	}

	public override void UpdateNewRunFromPointerFormat(IDataModel model, ModelDelta token, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex, ref IFormattedRun run)
	{
		if (TableStreamRun.TryParseTableStream(model, run.Start, run.PointerSources, name, Format, sourceSegments, out TableStreamRun runAttempt))
		{
			UpdateNewRunFromPointerFormat(model, token, ref run, runAttempt);
		}
	}

	public void UpdateNewRunFromPointerFormat(IDataModel model, ModelDelta token, ArrayRunPointerSegment segment, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex, ref IFormattedRun run)
	{
		if (segment.TryParseTableStream(model, run.Start, run.PointerSources, sourceSegments, validate: true, out TableStreamRun runAttempt))
		{
			UpdateNewRunFromPointerFormat(model, token, ref run, runAttempt);
		}
	}

	private void UpdateNewRunFromPointerFormat(IDataModel model, ModelDelta token, ref IFormattedRun run, TableStreamRun runAttempt)
	{
		if (!(run is ITableRun table) || !(runAttempt.FormatString == table.FormatString) || runAttempt.Length != table.Length)
		{
			model.ClearFormat(token, run.Start, runAttempt.Length);
		}
		run = runAttempt;
	}

	public override ErrorInfo TryParseData(IDataModel model, string name, int dataIndex, ref IFormattedRun run)
	{
		SortedSpan<int> pointerSources = model.GetUnmappedSourcesToAnchor(name);
		pointerSources = new SortedSpan<int>(pointerSources.Where((int source) => model.ReadValue(source) == 0).ToList());
		if (run != null && run.PointerSources != null)
		{
			pointerSources = pointerSources.Add(run.PointerSources);
		}
		ErrorInfo errorInfo = ArrayRun.TryParse(model, name, Format, dataIndex, pointerSources, out ITableRun arrayRun);
		if (errorInfo == ErrorInfo.NoError)
		{
			run = arrayRun;
		}
		else if (Format != string.Empty)
		{
			return new ErrorInfo("Format " + Format + " was not understood: " + errorInfo.ErrorMessage);
		}
		return ErrorInfo.NoError;
	}
}
