using System;
using System.Collections;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class SelectionRangeGroup : SelectionRange, IEnumerable<SelectionRange>, IEnumerable
{
	private readonly List<SelectionRange> children = new List<SelectionRange>();

	public override int Start
	{
		get
		{
			throw new NotImplementedException();
		}
		init
		{
			base.Start = value;
		}
	}

	public override int End
	{
		get
		{
			throw new NotImplementedException();
		}
		init
		{
			base.End = value;
		}
	}

	public SelectionRange this[int i] => children[i];

	public void Add(SelectionRange range)
	{
		children.Add(range);
	}

	public IEnumerator<SelectionRange> GetEnumerator()
	{
		return children.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return children.GetEnumerator();
	}
}
