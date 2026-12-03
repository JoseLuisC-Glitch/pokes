namespace HavenSoft.HexManiac.Core.Models.Runs;

public interface IUpdateFromParentRun : IFormattedRun, ISearchTreePayload
{
	string RepointContentShortName { get; }

	IUpdateFromParentRun UpdateFromParent(ModelDelta token, int parentSegmentChange, int pointerSource);
}
