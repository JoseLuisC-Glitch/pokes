using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class PointerRun : BaseRun
{
	public const char PointerStart = '<';

	public const char PointerEnd = '>';

	public override int Length => 4;

	public override string FormatString => string.Empty;

	public PointerRun(int start, SortedSpan<int> sources = null)
		: base(start, sources)
	{
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		int destinationAddress = data.ReadPointer(Start);
		string anchor = data.GetAnchorFromAddress(Start, destinationAddress);
		IFormattedRun run = data.GetNextRun(destinationAddress);
		bool hasError = data.PointerHasError(destinationAddress, run);
		return new Pointer(Start, index - Start, destinationAddress, 0, anchor, hasError);
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new PointerRun(Start, newPointerSources);
	}
}
