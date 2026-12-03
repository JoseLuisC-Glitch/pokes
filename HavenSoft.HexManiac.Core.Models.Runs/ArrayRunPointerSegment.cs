using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models.Runs.Factory;

namespace HavenSoft.HexManiac.Core.Models.Runs;

/// <summary>
/// For pointers that contain nested formatting instructions.
/// For example, pointing to a text stream or a plm (pokemon learnable moves) stream
/// </summary>
public class ArrayRunPointerSegment : ArrayRunElementSegment
{
	private bool? childIsTable;

	private List<ArrayRunElementSegment> childSegmentCache;

	private IStreamEndStrategy childEndCache;

	public IFormatRunFactory Factory { get; }

	public string InnerFormat { get; }

	public bool IsInnerFormatValid => Factory.GetStrategy(InnerFormat) != null;

	public override string SerializeFormat => Name + "<" + InnerFormat + ">";

	public ArrayRunPointerSegment(IFormatRunFactory factory, string name, string innerFormat)
		: base(name, ElementContentType.Pointer, 4)
	{
		Factory = factory;
		InnerFormat = innerFormat;
	}

	public bool DestinationDataMatchesPointerFormat(IDataModel owner, ModelDelta token, int source, int destination, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex)
	{
		if (destination == -134217728)
		{
			return true;
		}
		IFormattedRun run = owner.GetNextRun(destination);
		bool possibleFalseRun = false;
		if (run.Start < destination && !(run is ITableRun))
		{
			if (!(run is PCSRun) && !(run is PointerRun))
			{
				return false;
			}
			possibleFalseRun = true;
		}
		if (((run.Start < destination) & possibleFalseRun) || run.Start > destination || (run.Start == destination && (run is NoInfoRun || run is PointerRun)))
		{
			if (destination < 0 || destination >= owner.Count)
			{
				return false;
			}
			return Factory.GetStrategy(InnerFormat)?.TryAddFormatAtDestination(owner, token, source, destination, Name, sourceSegments, parentIndex) ?? false;
		}
		RunStrategy strategy = Factory.GetStrategy(InnerFormat);
		if (strategy == null)
		{
			return false;
		}
		if (strategy.Matches(run))
		{
			return true;
		}
		if (run is ITableRun)
		{
			return !strategy.TryParseData(owner, string.Empty, destination, ref run).HasError;
		}
		return strategy.TryAddFormatAtDestination(owner, token, source, destination, Name, sourceSegments, parentIndex);
	}

	public void WriteNewFormat(IDataModel owner, ModelDelta token, int source, int destination, IReadOnlyList<ArrayRunElementSegment> sourceSegments)
	{
		owner.WritePointer(token, source, destination);
		IFormattedRun newRun = Factory.GetStrategy(InnerFormat).WriteNewRun(owner, token, source, destination, Name, sourceSegments);
		owner.ObserveRunWritten(token, newRun.MergeAnchor(new SortedSpan<int>(source)));
	}

	public bool TryParseTableStream(IDataModel model, int start, SortedSpan<int> sources, IReadOnlyList<ArrayRunElementSegment> segments, bool validate, out TableStreamRun tableStream)
	{
		if (!childIsTable.HasValue)
		{
			childIsTable = TableStreamRun.TryParseSegmentsAndEndStrategy(model, Name, InnerFormat, segments, out childSegmentCache, out childEndCache);
		}
		if (childIsTable == false)
		{
			tableStream = null;
			return false;
		}
		return TableStreamRun.TryBuildTableStream(model, start, sources, Name, InnerFormat, childSegmentCache, childEndCache, validate, out tableStream);
	}
}
