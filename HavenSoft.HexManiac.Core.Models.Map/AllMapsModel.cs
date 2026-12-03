using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models.Map;

public record AllMapsModel(ModelTable Table) : IEnumerable<MapBankModel>, IEnumerable
{
	public MapBankModel? this[int index]
	{
		get
		{
			ModelTable bank = Table[index].GetSubTable("maps");
			if (bank == null)
			{
				return null;
			}
			return new MapBankModel(bank, index);
		}
	}

	public int Count => Table?.Count ?? 0;

	public static AllMapsModel Create(IDataModel model, Func<ModelDelta> tokenFactory = null)
	{
		return new AllMapsModel(model.GetTableModel("data.maps.banks", tokenFactory));
	}

	public IEnumerator<MapBankModel> GetEnumerator()
	{
		return Enumerate().GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}

	private IEnumerable<MapBankModel> Enumerate()
	{
		for (int i = 0; i < Count; i++)
		{
			yield return this[i];
		}
	}

	[CompilerGenerated]
	protected virtual bool PrintMembers(StringBuilder builder)
	{
		RuntimeHelpers.EnsureSufficientExecutionStack();
		builder.Append("Table = ");
		builder.Append(Table);
		builder.Append(", Count = ");
		builder.Append(Count.ToString());
		return true;
	}
}
