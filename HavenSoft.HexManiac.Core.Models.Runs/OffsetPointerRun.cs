using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class OffsetPointerRun : PointerRun
{
	public int Offset { get; }

	public OffsetPointerRun(int start, int offset, SortedSpan<int> sources = null)
		: base(start, sources)
	{
		Offset = offset;
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		int destinationAddress = data.ReadPointer(Start);
		string anchor = data.GetAnchorFromAddress(Start, destinationAddress);
		return new Pointer(Start, index - Start, destinationAddress, Offset, anchor, destinationAddress < 0);
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new OffsetPointerRun(Start, Offset, newPointerSources);
	}
}
