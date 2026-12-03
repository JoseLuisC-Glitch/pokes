using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models;

public record TableGroup(string GroupName, IReadOnlyList<string> Tables)
{
	private string hash;

	public string Hash
	{
		get
		{
			if (hash == null)
			{
				hash = StoredList.GenerateHash(Tables);
			}
			return hash;
		}
	}

	public bool HashMatches => StoredList.GenerateHash(Tables) == Hash;

	public TableGroup(string groupName, IReadOnlyList<string> tables, string hash)
		: this(groupName, tables)
	{
		if (hash == null)
		{
			hash = StoredList.GenerateHash(tables);
		}
		this.hash = hash;
	}
}
