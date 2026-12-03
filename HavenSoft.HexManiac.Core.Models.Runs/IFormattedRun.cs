using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public interface IFormattedRun : ISearchTreePayload
{
	new int Start { get; }

	int Length { get; }

	SortedSpan<int> PointerSources { get; }

	string FormatString { get; }

	IDataFormat CreateDataFormat(IDataModel data, int index);

	IFormattedRun MergeAnchor(SortedSpan<int> sources);

	IFormattedRun RemoveSource(int source);

	IFormattedRun Duplicate(int start, SortedSpan<int> pointerSources);
}
