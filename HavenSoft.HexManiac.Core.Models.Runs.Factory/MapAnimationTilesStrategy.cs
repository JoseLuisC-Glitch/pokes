using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs.Factory;

/// <summary>
/// Table of pointers to uncompressed tiles.
/// The kicker is that each pointer points to N tiles.
/// N is decided by the 'tiles' field in a parent table.
/// Number of pointers is decided by 'frames' field in parent table.
/// </summary>
public class MapAnimationTilesStrategy : RunStrategy
{
	public override int LengthForNewRun(IDataModel model, int pointerAddress)
	{
		return 4;
	}

	public override bool Matches(IFormattedRun run)
	{
		if (!(run is TableStreamRun tableRun))
		{
			return false;
		}
		if (!tableRun.AllowsZeroElements)
		{
			return false;
		}
		if (tableRun.ElementContent.Count != 1)
		{
			return false;
		}
		if (!(tableRun.ElementContent[0] is ArrayRunPointerSegment pointerSegment))
		{
			return false;
		}
		if (pointerSegment.InnerFormat.StartsWith("`uct4x"))
		{
			return pointerSegment.InnerFormat.EndsWith("`");
		}
		return false;
	}

	public override bool TryAddFormatAtDestination(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex)
	{
		IFormattedRun run = new NoInfoRun(destination, SortedSpan.One(source));
		if (TryParseData(owner, null, 0, ref run).HasError)
		{
			return false;
		}
		owner.ObserveRunWritten(token, run);
		return true;
	}

	public override ErrorInfo TryParseData(IDataModel model, string name, int dataIndex, ref IFormattedRun run)
	{
		int source = run.PointerSources[0];
		int destination = run.Start;
		run = new MapAnimationTilesRun(model, destination, SortedSpan.One(source));
		return ErrorInfo.NoError;
	}

	public override void UpdateNewRunFromPointerFormat(IDataModel model, ModelDelta token, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex, ref IFormattedRun run)
	{
		TryParseData(model, name, 0, ref run);
		model.ClearFormat(token, run.Start, run.Length);
	}

	public override IFormattedRun WriteNewRun(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments)
	{
		return new MapAnimationTilesRun(owner, destination, SortedSpan.One(source));
	}
}
