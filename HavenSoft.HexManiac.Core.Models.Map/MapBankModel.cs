using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;

namespace HavenSoft.HexManiac.Core.Models.Map;

public record MapBankModel(ModelTable Table, int Group) : IEnumerable<MapModel>, IEnumerable
{
	public MapModel? this[int index]
	{
		get
		{
			ModelTable table = Table[index].GetSubTable("map");
			if (table == null)
			{
				return null;
			}
			return new MapModel(table[0], Group, index);
		}
	}

	public int Count => Table.Count;

	public IEnumerator<MapModel> GetEnumerator()
	{
		return Enumerate().GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}

	private IEnumerable<MapModel> Enumerate()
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
		builder.Append(", Group = ");
		builder.Append(Group.ToString());
		builder.Append(", Count = ");
		builder.Append(Count.ToString());
		return true;
	}
}
