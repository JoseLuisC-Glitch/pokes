using System;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models.Runs;

/// <summary>
/// We need a run with a length, but it's not actually going to be added to the model
/// </summary>
public class FakeRun : BaseRun
{
	private int length;

	public override int Length => length;

	public override string FormatString
	{
		get
		{
			throw new NotImplementedException();
		}
	}

	public FakeRun(int start, int length, SortedSpan<int> sources = null)
		: base(start, sources)
	{
		this.length = length;
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		throw new NotImplementedException();
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new FakeRun(Start, length, newPointerSources);
	}
}
