namespace HavenSoft.HexManiac.Core.Models.Runs;

public interface ISupportInnerPointersRun : IFormattedRun, ISearchTreePayload
{
	bool SupportsInnerPointers { get; }

	ISupportInnerPointersRun RemoveInnerSource(int source);

	ISupportInnerPointersRun AddSourcePointingWithinRun(int source);
}
