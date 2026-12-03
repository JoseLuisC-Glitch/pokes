using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

public class GameReferenceTables : IReadOnlyList<ReferenceTable>, IEnumerable<ReferenceTable>, IEnumerable, IReadOnlyCollection<ReferenceTable>
{
	private readonly IReadOnlyList<ReferenceTable> core;

	public ReferenceTable this[string name] => core.FirstOrDefault((ReferenceTable table) => table.Name == name);

	public ReferenceTable this[int index] => core[index];

	public int Count => core.Count;

	public GameReferenceTables(IReadOnlyList<ReferenceTable> list)
	{
		core = list;
	}

	public IEnumerator<ReferenceTable> GetEnumerator()
	{
		return core.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return core.GetEnumerator();
	}

	/// <summary>
	/// Given an address, finds the reference table nearest to that address
	/// and returns its index.
	/// </summary>
	public int GetIndexOfNearestAddress(int address)
	{
		int distance = int.MaxValue;
		int index = -1;
		for (int i = 0; i < Count; i++)
		{
			int currentDistance = Math.Abs(this[i].Address - address);
			if (currentDistance != 0 && currentDistance <= distance)
			{
				distance = currentDistance;
				index = i;
			}
		}
		return index;
	}
}
