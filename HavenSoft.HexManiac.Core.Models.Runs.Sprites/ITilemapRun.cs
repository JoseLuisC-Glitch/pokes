namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public interface ITilemapRun : ISpriteRun, IPagedRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	TilemapFormat Format { get; }

	int BytesPerTile { get; }

	byte[] GetTilemapData();

	int FindMatchingTileset(IDataModel model);

	ITilemapRun Duplicate(TilemapFormat format);

	ITilemapRun ReplaceData(byte[] newRawData, ModelDelta token);
}
