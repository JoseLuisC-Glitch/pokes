using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models.Runs.Factory;

/// <summary>
/// Format Specifier:     `ucpB:P` where B=bits, P=Pages. Ex: `ucp4`
/// Represents an uncompressed stream of bytes for a palette, where each color is 2 bytes long.
/// The palette will either be for a 4-bit-per-color image (16 colors) or 8-bit-per-color image (256 colors)
/// Uncompressed palettes do not currently support paging. The byte length is determined soley by the bitness.
/// </summary>
public class PaletteRunContentStrategy : RunStrategy
{
	private readonly PaletteFormat paletteFormat;

	public PaletteRunContentStrategy(PaletteFormat paletteFormat)
	{
		this.paletteFormat = paletteFormat;
	}

	public override int LengthForNewRun(IDataModel model, int pointerAddress)
	{
		return paletteFormat.ExpectedByteLengthPerPage;
	}

	public override bool TryAddFormatAtDestination(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex)
	{
		PaletteRun palRun = new PaletteRun(destination, paletteFormat, new SortedSpan<int>(source));
		if (!(token is NoDataChangeDeltaModel))
		{
			owner.ClearFormat(token, palRun.Start + 1, palRun.Length - 1);
			owner.ObserveRunWritten(token, palRun);
		}
		return true;
	}

	public override bool Matches(IFormattedRun run)
	{
		if (run is PaletteRun palRun)
		{
			return palRun.FormatString == Format;
		}
		return false;
	}

	public override IFormattedRun WriteNewRun(IDataModel owner, ModelDelta token, int source, int destination, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments)
	{
		int length = paletteFormat.ExpectedByteLengthPerPage;
		for (int i = 0; i < length; i++)
		{
			token.ChangeData(owner, destination + i, 0);
		}
		return new PaletteRun(destination, paletteFormat);
	}

	public override void UpdateNewRunFromPointerFormat(IDataModel model, ModelDelta token, string name, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex, ref IFormattedRun run)
	{
		PaletteRun runAttempt = new PaletteRun(run.Start, paletteFormat, run.PointerSources);
		if (runAttempt.Length > 0 && !run.PointerSources.Any((int source) => runAttempt.Start <= source && source < runAttempt.Start + runAttempt.Length))
		{
			run = runAttempt.MergeAnchor(run.PointerSources);
			model.ClearFormat(token, run.Start, run.Length);
		}
	}

	public override ErrorInfo TryParseData(IDataModel model, string name, int dataIndex, ref IFormattedRun run)
	{
		ErrorInfo error = IsValid(paletteFormat.Bits);
		if (error.HasError)
		{
			return error;
		}
		run = new PaletteRun(dataIndex, paletteFormat, run.PointerSources);
		return ErrorInfo.NoError;
	}

	public static ErrorInfo IsValid(int bitness)
	{
		if (bitness != 4 && bitness != 8)
		{
			return new ErrorInfo("Palette bpp must be 4 or 8.");
		}
		return ErrorInfo.NoError;
	}
}
