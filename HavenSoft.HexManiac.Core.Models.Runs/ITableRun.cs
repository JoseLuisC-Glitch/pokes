using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public interface ITableRun : IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	int ElementCount { get; }

	int ElementLength { get; }

	IReadOnlyList<string> ElementNames { get; }

	IReadOnlyList<ArrayRunElementSegment> ElementContent { get; }

	bool CanAppend { get; }

	ITableRun Append(ModelDelta token, int length);

	ITableRun Duplicate(int start, SortedSpan<int> pointerSources, IReadOnlyList<ArrayRunElementSegment> segments);
}
