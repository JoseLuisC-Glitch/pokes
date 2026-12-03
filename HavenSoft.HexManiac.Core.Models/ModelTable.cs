using System;
using System.Collections;
using System.Collections.Generic;
using System.Dynamic;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models;

public class ModelTable : DynamicObject, IReadOnlyList<ModelArrayElement>, IEnumerable<ModelArrayElement>, IEnumerable, IReadOnlyCollection<ModelArrayElement>
{
	private readonly IDataModel model;

	private readonly int arrayAddress;

	private readonly Func<ModelDelta> tokenFactory;

	private readonly ITableRun run;

	public int Count => run?.ElementCount ?? 0;

	public ITableRun Run => run;

	public ModelArrayElement this[int value] => new ModelArrayElement(model, arrayAddress, value, tokenFactory, run);

	public ModelArrayElement this[string value]
	{
		get
		{
			ITableRun table = run;
			if (ArrayRunEnumSegment.TryMatch(value, table.ElementNames, out var index))
			{
				return this[index];
			}
			throw new NotImplementedException();
		}
	}

	public int __len__()
	{
		return Count;
	}

	public ModelTable(IDataModel model, ITableRun table, Func<ModelDelta> tokenFactory = null)
		: this(model, table.Start, tokenFactory, table)
	{
	}

	public ModelTable(IDataModel model, int address, Func<ModelDelta> tokenFactory = null, ITableRun tableRun = null)
	{
		this.model = model;
		arrayAddress = address;
		run = tableRun ?? (model.GetNextRun(address) as ITableRun);
		this.tokenFactory = tokenFactory ?? ((Func<ModelDelta>)(() => new NoDataChangeDeltaModel()));
	}

	public override bool TryGetMember(GetMemberBinder binder, out object? result)
	{
		result = this[binder.Name];
		return true;
	}

	public IEnumerator<ModelArrayElement> GetEnumerator()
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
