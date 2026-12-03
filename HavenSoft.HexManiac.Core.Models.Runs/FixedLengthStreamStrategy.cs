using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class FixedLengthStreamStrategy : IStreamEndStrategy
{
	public int Count { get; }

	public int ExtraLength => 0;

	public FixedLengthStreamStrategy(int count)
	{
		Count = count;
	}

	public int GetCount(TableStreamRun table, int start, int elementLength, IReadOnlyList<int> pointerSources)
	{
		return Count;
	}

	public TableStreamRun Append(TableStreamRun run, ModelDelta token, int length)
	{
		return run;
	}
}
