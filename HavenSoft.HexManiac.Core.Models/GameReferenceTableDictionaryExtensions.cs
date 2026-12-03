using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

public static class GameReferenceTableDictionaryExtensions
{
	public static string[] GuessSources(this IReadOnlyDictionary<string, GameReferenceTables> self, string code, int address)
	{
		string[] result = (from num in self.Count.Range()
			select string.Empty).ToArray();
		if (!self.TryGetValue(code, out GameReferenceTables tables))
		{
			return result;
		}
		int index = tables.GetIndexOfNearestAddress(address);
		string name = tables[index].Name;
		int diff = address - tables[index].Address;
		string[] keys = self.Keys.ToArray();
		for (int i = 0; i < self.Count; i++)
		{
			ReferenceTable currentTable = self[keys[i]].FirstOrDefault((ReferenceTable table) => table.Name == name);
			if (currentTable != null)
			{
				result[i] = (currentTable.Address + diff).ToAddress();
			}
		}
		return result;
	}
}
