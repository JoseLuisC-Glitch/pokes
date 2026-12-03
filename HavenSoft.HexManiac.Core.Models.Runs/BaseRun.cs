using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public abstract class BaseRun : IFormattedRun, ISearchTreePayload
{
	public const char AnchorStart = '^';

	public int Start { get; private set; }

	public abstract int Length { get; }

	public abstract string FormatString { get; }

	public SortedSpan<int> PointerSources { get; private set; }

	protected bool CreateForLeftEdge { get; private set; }

	protected int ExpectedDisplayWidth { get; private set; }

	public BaseRun(int start, SortedSpan<int> sources = null)
	{
		Start = start;
		PointerSources = sources;
	}

	public IDataFormat CreateDataFormat(IDataModel data, int index, bool leftEdgeHint, int displayWidth)
	{
		CreateForLeftEdge = leftEdgeHint;
		ExpectedDisplayWidth = displayWidth;
		return CreateDataFormat(data, index);
	}

	public abstract IDataFormat CreateDataFormat(IDataModel data, int index);

	public IFormattedRun MergeAnchor(SortedSpan<int> sources)
	{
		if (sources == null)
		{
			return this;
		}
		if (PointerSources == null)
		{
			return Clone(sources);
		}
		if (PointerSources.ContainsAll(sources))
		{
			return this;
		}
		return Clone(PointerSources.Add(sources));
	}

	public virtual IFormattedRun RemoveSource(int source)
	{
		return Clone(PointerSources?.Remove1(source) ?? SortedSpan<int>.None);
	}

	public IFormattedRun Duplicate(int start, SortedSpan<int> pointerSources)
	{
		int myStart = Start;
		Start = start;
		BaseRun result = Clone(pointerSources);
		Start = myStart;
		return result;
	}

	protected abstract BaseRun Clone(SortedSpan<int> newPointerSources);
}
