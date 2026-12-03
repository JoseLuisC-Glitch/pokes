using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class NoInfoRun : BaseRun
{
	public static NoInfoRun NullRun { get; } = new NoInfoRun(int.MaxValue);

	public override int Length => 1;

	public override string FormatString => string.Empty;

	public static NoInfoRun FromPointer(IDataModel model, int source)
	{
		return new NoInfoRun(model.ReadPointer(source), SortedSpan.One(source));
	}

	public NoInfoRun(int start, SortedSpan<int> sources = null)
		: base(start, sources)
	{
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		return None.Instance;
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new NoInfoRun(Start, newPointerSources);
	}

	public static NoInfoRun Proxy(IFormattedRun run)
	{
		return new NoInfoRun(run.Start, run.PointerSources);
	}
}
