using System;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

/// <summary>
/// Converts from a start index to an IFormattedRun, for comparison purposes.
/// </summary>
public class CompareFormattedRun : IFormattedRun, ISearchTreePayload
{
	public int Start { get; }

	public int Length => 0;

	public string FormatString
	{
		get
		{
			throw new NotImplementedException();
		}
	}

	public SortedSpan<int> PointerSources
	{
		get
		{
			throw new NotImplementedException();
		}
	}

	public CompareFormattedRun(int start)
	{
		Start = start;
	}

	public IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		throw new NotImplementedException();
	}

	public IFormattedRun MergeAnchor(SortedSpan<int> other)
	{
		throw new NotImplementedException();
	}

	public IFormattedRun RemoveSource(int source)
	{
		throw new NotImplementedException();
	}

	public IFormattedRun Duplicate(int start, SortedSpan<int> pointerSources)
	{
		throw new NotImplementedException();
	}
}
