using System.Collections;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models;

public class LimitSet<T> : HashSet<T>, ISet<T>, ICollection<T>, IEnumerable<T>, IEnumerable
{
	private readonly int limit;

	public LimitSet(int limit)
	{
		this.limit = limit;
	}

	bool ISet<T>.Add(T element)
	{
		if (Count >= limit)
		{
			return false;
		}
		return Add(element);
	}
}
