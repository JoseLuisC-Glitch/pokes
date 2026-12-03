namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public interface IPagedRun : IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	int Pages { get; }
}
