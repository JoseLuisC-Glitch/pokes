using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public interface ISpriteRun : IPagedRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	bool SupportsImport { get; }

	bool SupportsEdit { get; }

	SpriteFormat SpriteFormat { get; }

	int DecompressedLength { get; }

	int[,] GetPixels(IDataModel model, int page, int tableIndex);

	ISpriteRun SetPixels(IDataModel model, ModelDelta token, int page, int[,] pixels);

	ISpriteRun SetPixels(IDataModel model, ModelDelta token, IReadOnlyList<int[,]> tiles);

	ISpriteRun Duplicate(SpriteFormat newFormat);

	byte[] GetData();
}
