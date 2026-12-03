using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public interface IPaletteRun : IPagedRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload
{
	PaletteFormat PaletteFormat { get; }

	IReadOnlyList<short> GetPalette(IDataModel model, int page);

	IPaletteRun SetPalette(IDataModel model, ModelDelta token, int page, IReadOnlyList<short> colors);

	IPaletteRun Duplicate(PaletteFormat newFormat);
}
