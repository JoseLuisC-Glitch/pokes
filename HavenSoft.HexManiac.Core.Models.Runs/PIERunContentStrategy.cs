using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models.Runs.Factory;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class PIERunContentStrategy : RunStrategy
{
	public override int LengthForNewRun(IDataModel model, int pointerAddress)
	{
		return 6;
	}

	public override bool Matches(IFormattedRun run)
	{
		return run is PIERun;
	}

	public override bool TryAddFormatAtDestination(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex)
	{
		owner.ObserveRunWritten(token, new PIERun(owner, destination, new SortedSpan<int>(source)));
		return true;
	}

	public override ErrorInfo TryParseData(IDataModel model, string name, int dataIndex, ref IFormattedRun run)
	{
		run = new PIERun(model, dataIndex);
		return ErrorInfo.NoError;
	}

	public override void UpdateNewRunFromPointerFormat(IDataModel model, ModelDelta token, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex, ref IFormattedRun run)
	{
		run = new PIERun(model, run.Start, run.PointerSources);
	}

	public override IFormattedRun WriteNewRun(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments)
	{
		for (int i = 0; i < 6; i++)
		{
			token.ChangeData(owner, destination + i, 0);
		}
		return new PIERun(owner, destination, new SortedSpan<int>(source));
	}
}
