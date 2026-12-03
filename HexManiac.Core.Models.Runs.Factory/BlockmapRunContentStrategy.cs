using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Factory;
using HexManiac.Core.Models.Runs.Sprites;

namespace HexManiac.Core.Models.Runs.Factory;

public class BlockmapRunContentStrategy : RunStrategy
{
	public override int LengthForNewRun(IDataModel model, int pointerAddress)
	{
		int num = model.ReadMultiByteValue(pointerAddress - 12, 4);
		int height = model.ReadMultiByteValue(pointerAddress - 8, 4);
		return num * height * 2;
	}

	public override bool Matches(IFormattedRun run)
	{
		return run is BlockmapRun;
	}

	public override bool TryAddFormatAtDestination(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex)
	{
		if (token is NoDataChangeDeltaModel)
		{
			return true;
		}
		BlockmapRun run = new BlockmapRun(owner, destination, SortedSpan.One(source));
		owner.ClearFormat(token, run.Start, run.Length);
		owner.ObserveRunWritten(token, run);
		return true;
	}

	public override ErrorInfo TryParseData(IDataModel model, string name, int dataIndex, ref IFormattedRun run)
	{
		run = new BlockmapRun(model, dataIndex, run.PointerSources);
		return ErrorInfo.NoError;
	}

	/// <summary>
	/// Try to add a new BlockmapRun.
	/// But fail to do so if the BlockmapRun would run over any of its pointers.
	/// </summary>
	public override void UpdateNewRunFromPointerFormat(IDataModel model, ModelDelta token, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex, ref IFormattedRun run)
	{
		int sanitySize = 100000;
		BlockmapRun runAttempt = new BlockmapRun(model, run.Start, run.PointerSources);
		if ((run.PointerSources == null || !run.PointerSources.Any((int source) => runAttempt.Start <= source && source < runAttempt.Start + runAttempt.Length)) && runAttempt.Length > 0 && runAttempt.BlockWidth <= sanitySize && runAttempt.BlockHeight <= sanitySize)
		{
			run = runAttempt.MergeAnchor(run.PointerSources);
			model.ClearFormat(token, run.Start, run.Length);
		}
	}

	public override IFormattedRun WriteNewRun(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments)
	{
		BlockmapRun runAttempt = new BlockmapRun(owner, destination, SortedSpan.One(source));
		for (int i = 0; i < runAttempt.Length; i++)
		{
			token.ChangeData(owner, destination + i, 0);
		}
		return runAttempt;
	}
}
