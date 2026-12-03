using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

public class LazyList<T> : IReadOnlyList<T>, IEnumerable<T>, IEnumerable, IReadOnlyCollection<T>
{
	private IEnumerable<T> lazyData;

	private IReadOnlyList<T> concreteData;

	public int Count => Init().Count;

	public T this[int index] => Init()[index];

	public LazyList(IEnumerable<T> data)
	{
		lazyData = data;
	}

	private IReadOnlyList<T> Init()
	{
		if (concreteData != null)
		{
			return concreteData;
		}
		lock (this)
		{
			if (lazyData == null)
			{
				return concreteData;
			}
			concreteData = lazyData.ToList();
			lazyData = null;
		}
		return concreteData;
	}

	public IEnumerator<T> GetEnumerator()
	{
		return Init().GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return Init().GetEnumerator();
	}
}
