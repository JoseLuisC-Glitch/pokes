using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// The pokedex order of a pokeemerald-expansion ROM (CUBE), which keeps it in different places than the vanilla games:
/// * the national dex number of every species is the 'dexNumber' field of the species table (gSpeciesInfo[].natDexNum).
///   All the forms of a species share their number, and the pokedex shows the species whose number is N in slot N.
/// * the regional (Hoenn) dex is 'data.pokedex.hoennToNational' (sHoennToNationalOrder): the national number in each Hoenn slot.
///   Its entries are 4 bytes (enum NationalDexOrder); tomls written before this knew it as '[national:]428', 2-byte halves, which is read the same way.
/// * the search orders 'data.pokedex.search.alpha/weight/size' (gPokedexOrder_*) are lists of national numbers.
/// The dex entries themselves (height, weight, description) belong to the species, so they follow it with no copying.
/// </summary>
public static class ExpansionDex
{
	public static readonly IReadOnlyList<string> NationalFieldNames = new string[3] { "dexNumber", "natDexNum", "nationalDexNum" };

	public static readonly IReadOnlyList<string> SearchTables = new string[3] { "data.pokedex.search.alpha", "data.pokedex.search.weight", "data.pokedex.search.size" };

	/// <summary>True when the species table carries the national dex number itself (the expansion layout) and there is no vanilla dex order table.</summary>
	public static bool IsExpansionLayout(IDataModel model)
	{
		if (model.GetTable("data.pokedex.national") != null)
		{
			return false;
		}
		return NationalField(model) != null;
	}

	/// <summary>Null when the expansion dex can be reordered, else why not (for the message the user sees).</summary>
	public static string WhyUnavailable(IDataModel model)
	{
		if (!IsExpansionLayout(model))
		{
			return "This ROM's pokedex tables were not found.";
		}
		if (HoennTable(model).count == 0)
		{
			return "The regional dex table 'data.pokedex.hoennToNational' (sHoennToNationalOrder) is missing from this ROM's metadata, so the pokedex can't be reordered safely. Add the anchor to the .toml (or load a newer CUBE .toml) to use this.";
		}
		if (NationalCount(model) < 1)
		{
			return "No species in this ROM has a national dex number.";
		}
		return null;
	}

	public static ArrayRunElementSegment NationalField(IDataModel model)
	{
		ITableRun stats = model.GetTable("data.pokemon.stats");
		if (stats == null)
		{
			return null;
		}
		foreach (string name in NationalFieldNames)
		{
			ArrayRunElementSegment seg = stats.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == name);
			if (seg != null && seg.Type == ElementContentType.Integer && seg.Length == 2)
			{
				return seg;
			}
		}
		return null;
	}

	private static int NationalFieldAddress(ITableRun stats, ArrayRunElementSegment field, int species)
	{
		int offset = 0;
		foreach (ArrayRunElementSegment seg in stats.ElementContent)
		{
			if (seg == field)
			{
				break;
			}
			offset += seg.Length;
		}
		return stats.Start + stats.ElementLength * species + offset;
	}

	/// <summary>The national dex number of every species (index 0 is SPECIES_NONE).</summary>
	public static int[] ReadNationalNumbers(IDataModel model)
	{
		ITableRun stats = model.GetTable("data.pokemon.stats");
		ArrayRunElementSegment field = NationalField(model);
		if (stats == null || field == null)
		{
			return new int[0];
		}
		int[] result = new int[stats.ElementCount];
		for (int i = 0; i < result.Length; i++)
		{
			result[i] = model.ReadMultiByteValue(NationalFieldAddress(stats, field, i), 2);
		}
		return result;
	}

	/// <summary>How many slots the national dex has: the highest national number of any species.</summary>
	public static int NationalCount(IDataModel model)
	{
		int[] numbers = ReadNationalNumbers(model);
		if (numbers.Length >= 2)
		{
			return numbers.Skip(1).Max();
		}
		return 0;
	}

	/// <summary>For each national number, the species that have it, lowest species id first (the base form comes first in gSpeciesInfo).</summary>
	public static Dictionary<int, List<int>> SpeciesByNational(IDataModel model)
	{
		int[] numbers = ReadNationalNumbers(model);
		Dictionary<int, List<int>> result = new Dictionary<int, List<int>>();
		for (int species = 1; species < numbers.Length; species++)
		{
			int national = numbers[species];
			if (national != 0)
			{
				if (!result.TryGetValue(national, out var list))
				{
					list = (result[national] = new List<int>());
				}
				list.Add(species);
			}
		}
		return result;
	}

	/// <summary>The species the game shows for a national number (NationalPokedexNumToSpecies: the first species with that number), or 0.</summary>
	public static int SpeciesForNational(IReadOnlyDictionary<int, List<int>> speciesByNational, int national)
	{
		if (!speciesByNational.TryGetValue(national, out List<int> list) || list.Count <= 0)
		{
			return 0;
		}
		return list[0];
	}

	/// <summary>Where the regional table is and how wide its entries are. A 2-byte table whose every second half is 0 holds 4-byte entries.</summary>
	private static (int start, int width, int count) HoennTable(IDataModel model)
	{
		ITableRun table = model.GetTable("data.pokedex.hoennToNational");
		if (table == null || table.ElementCount == 0)
		{
			return (start: -1, width: 0, count: 0);
		}
		if (table.ElementLength == 4)
		{
			return (start: table.Start, width: 4, count: table.ElementCount);
		}
		if (table.ElementLength != 2)
		{
			return (start: -1, width: 0, count: 0);
		}
		int count = table.ElementCount;
		if (count % 2 == 0)
		{
			bool wide = true;
			for (int i = 1; (i < count) & wide; i += 2)
			{
				wide = model.ReadMultiByteValue(table.Start + i * 2, 2) == 0;
			}
			if (wide)
			{
				return (start: table.Start, width: 4, count: count / 2);
			}
		}
		return (start: table.Start, width: 2, count: count);
	}

	/// <summary>The national number in each regional (Hoenn) slot, slot 1 first.</summary>
	public static int[] ReadRegional(IDataModel model)
	{
		(int start, int width, int count) tuple = HoennTable(model);
		int start = tuple.start;
		int width = tuple.width;
		int count = tuple.count;
		int[] result = new int[count];
		for (int i = 0; i < count; i++)
		{
			result[i] = model.ReadMultiByteValue(start + i * width, width);
		}
		return result;
	}

	public static void WriteRegional(IDataModel model, ModelDelta token, IReadOnlyList<int> nationals)
	{
		var (start, width, count) = HoennTable(model);
		if (nationals.Count != count)
		{
			throw new ArgumentException($"The regional dex has {count} slots, not {nationals.Count}.");
		}
		for (int i = 0; i < count; i++)
		{
			if (model.ReadMultiByteValue(start + i * width, width) != nationals[i])
			{
				model.WriteMultiByteValue(start + i * width, width, token, nationals[i]);
			}
		}
	}

	/// <summary>
	/// Renumbers the national dex. newOrder[slot - 1] is the old national number that should now be in that slot (0 for an empty slot).
	/// Every species (with all its forms) gets its new number, and the regional dex and search orders, which store national numbers, follow.
	/// </summary>
	public static void ApplyNationalOrder(IDataModel model, ModelDelta token, IReadOnlyList<int> newOrder)
	{
		Dictionary<int, int> renumber = new Dictionary<int, int>();
		for (int slot = 1; slot <= newOrder.Count; slot++)
		{
			int old = newOrder[slot - 1];
			if (old != 0)
			{
				if (renumber.ContainsKey(old))
				{
					throw new ArgumentException($"National dex number {old} is in the new order twice.");
				}
				renumber[old] = slot;
			}
		}
		if (renumber.All((KeyValuePair<int, int> pair) => pair.Key == pair.Value))
		{
			return;
		}
		ITableRun stats = model.GetTable("data.pokemon.stats");
		ArrayRunElementSegment field = NationalField(model);
		for (int species = 1; species < stats.ElementCount; species++)
		{
			int address = NationalFieldAddress(stats, field, species);
			int old2 = model.ReadMultiByteValue(address, 2);
			int updated = Map(old2);
			if (updated != old2)
			{
				model.WriteMultiByteValue(address, 2, token, updated);
			}
		}
		int[] regional = ReadRegional(model);
		if (regional.Length != 0)
		{
			WriteRegional(model, token, regional.Select(Map).ToList());
		}
		foreach (string name in SearchTables)
		{
			ITableRun table = model.GetTable(name);
			if (table == null || table.ElementLength != 2 || table.ElementContent.Count != 1)
			{
				continue;
			}
			for (int i = 0; i < table.ElementCount; i++)
			{
				int address2 = table.Start + i * 2;
				int old3 = model.ReadMultiByteValue(address2, 2);
				int updated2 = Map(old3);
				if (updated2 != old3)
				{
					model.WriteMultiByteValue(address2, 2, token, updated2);
				}
			}
		}
		int Map(int num)
		{
			if (!renumber.TryGetValue(num, out var value))
			{
				return num;
			}
			return value;
		}
	}
}
