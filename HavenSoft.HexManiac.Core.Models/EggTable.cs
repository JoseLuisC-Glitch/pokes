using System;
using System.Collections;
using System.Collections.Generic;
using System.Dynamic;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models;

public class EggTable : DynamicObject, IReadOnlyList<EggElement>, IEnumerable<EggElement>, IEnumerable, IReadOnlyCollection<EggElement>
{
	private readonly IDataModel model;

	private readonly Func<ModelDelta> tokenFactory;

	private EggMoveRun eggRun;

	public int Count => eggRun.Length / 2;

	public EggMoveRun Run => eggRun;

	public EggElement this[int value] => new EggElement(model, eggRun.Start + value * 2, tokenFactory, eggRun);

	public int __len__()
	{
		return Count;
	}

	public EggTable(IDataModel model, Func<ModelDelta> tokenFactory, EggMoveRun eggRun)
	{
		this.model = model;
		this.tokenFactory = tokenFactory;
		this.eggRun = eggRun;
	}

	public IEnumerator<EggElement> GetEnumerator()
	{
		int count = Count;
		for (int i = 0; i < count; i++)
		{
			yield return this[i];
		}
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}
}
