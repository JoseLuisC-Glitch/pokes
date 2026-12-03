using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs.Factory;

public class XseRunContentStrategy : RunStrategy
{
	public override int LengthForNewRun(IDataModel model, int pointerAddress)
	{
		return 1;
	}

	public override bool Matches(IFormattedRun run)
	{
		return run is XSERun;
	}

	public override bool TryAddFormatAtDestination(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex)
	{
		XSERun run = new XSERun(destination, new SortedSpan<int>(source));
		if (run.Length < 1)
		{
			return false;
		}
		if (!(token is NoDataChangeDeltaModel))
		{
			owner.ClearFormat(token, run.Start, run.Length);
			owner.ObserveRunWritten(token, run);
		}
		return true;
	}

	public override ErrorInfo TryParseData(IDataModel model, string name, int dataIndex, ref IFormattedRun run)
	{
		run = new XSERun(dataIndex, run.PointerSources);
		return ErrorInfo.NoError;
	}

	public override void UpdateNewRunFromPointerFormat(IDataModel model, ModelDelta token, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex, ref IFormattedRun run)
	{
		if (!(run is XSERun))
		{
			run = new XSERun(run.Start, run.PointerSources);
		}
	}

	public override IFormattedRun WriteNewRun(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments)
	{
		token.ChangeData(owner, destination, 2);
		return new XSERun(destination);
	}
}
