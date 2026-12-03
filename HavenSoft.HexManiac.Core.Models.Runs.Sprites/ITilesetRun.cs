namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public interface ITilesetRun : ISpriteRun, IPagedRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	TilesetFormat TilesetFormat { get; }
}
