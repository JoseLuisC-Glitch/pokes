using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ASERun : BaseRun, IScriptStartRun, IFormattedRun, ISearchTreePayload
{
	public static string SharedFormatString => "`ase`";

	public override int Length => 1;

	public override string FormatString => SharedFormatString;

	public ASERun(int start, SortedSpan<int> sources = null)
		: base(start, sources)
	{
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		return None.Instance;
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new ASERun(Start, newPointerSources);
	}
}
