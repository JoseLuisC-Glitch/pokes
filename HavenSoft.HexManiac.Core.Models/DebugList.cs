using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models;

public class DebugList : List<IFormattedRun>, IList<IFormattedRun>, ICollection<IFormattedRun>, IEnumerable<IFormattedRun>, IEnumerable
{
	private static readonly int[] TargetAddresses = new int[0];

	public int InsertCount { get; private set; }

	public int RemoveCount { get; private set; }

	public Dictionary<Type, int> RemovedRunTypes { get; } = new Dictionary<Type, int>();

	public int ReplaceCount { get; private set; }

	IFormattedRun IList<IFormattedRun>.this[int index]
	{
		get
		{
			return base[index];
		}
		set
		{
			if (Enumerable.Contains(TargetAddresses, value.Start))
			{
				Debugger.Break();
			}
			ReplaceCount++;
			base[index] = value;
		}
	}

	void ICollection<IFormattedRun>.Add(IFormattedRun item)
	{
		if (Enumerable.Contains(TargetAddresses, item.Start))
		{
			Debugger.Break();
		}
		InsertCount++;
		Add(item);
	}

	void IList<IFormattedRun>.Insert(int index, IFormattedRun item)
	{
		if (Enumerable.Contains(TargetAddresses, item.Start))
		{
			Debugger.Break();
		}
		InsertCount++;
		Insert(index, item);
	}

	void IList<IFormattedRun>.RemoveAt(int index)
	{
		IFormattedRun item = base[index];
		if (Enumerable.Contains(TargetAddresses, item.Start))
		{
			Debugger.Break();
		}
		RemoveCount++;
		Type type = item.GetType();
		if (!RemovedRunTypes.ContainsKey(type))
		{
			RemovedRunTypes[type] = 0;
		}
		RemovedRunTypes[type]++;
		RemoveAt(index);
	}
}
