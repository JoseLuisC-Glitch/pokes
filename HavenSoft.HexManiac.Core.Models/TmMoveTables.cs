using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Which move a TM or HM teaches. Emerald and the games made from it keep one list of moves (TM01 to TM50, then HM01 to HM08: 'data.pokemon.moves.tms').
/// The pokeemerald-expansion of CUBE has 100 TMs and keeps the list twice, as two arrays of 108 moves that the game reads at different places (the item's move, and the check of what a Pokémon can learn):
/// 'data.pokemon.moves.tmhm' and 'data.pokemon.moves.tmhm.copy'. Changing the move of a TM means changing all of them, so that the game agrees with itself.
/// The old metadata of CUBE has a different table under the name 'data.pokemon.moves.tms' (items with moves, 59 rows) that the game does not read: it is left alone.
/// </summary>
public static class TmMoveTables
{
	public const string Primary = "data.pokemon.moves.tmhm";

	public const string Copy = "data.pokemon.moves.tmhm.copy";

	public const string Classic = "data.pokemon.moves.tms";

	public const string MoveFormat = "[move:data.pokemon.moves.stats]";

	private static readonly int[] HmMoves = new int[8] { 15, 19, 57, 70, 148, 249, 127, 291 };

	/// <summary>The tables that hold the moves (one move per element), the one the game reads for the item first.</summary>
	public static IReadOnlyList<ITableRun> Find(IDataModel model)
	{
		List<ITableRun> result = new List<ITableRun>();
		string[] array = new string[3] { "data.pokemon.moves.tmhm", "data.pokemon.moves.tmhm.copy", "data.pokemon.moves.tms" };
		foreach (string name in array)
		{
			int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, name);
			if (address != -134217728 && model.GetNextRun(address) is ITableRun table && table.Start == address && table.ElementContent.Count == 1 && !(table.ElementContent[0].Name != "move") && table.ElementLength == 2)
			{
				result.Add(table);
			}
		}
		return result;
	}

	/// <summary>The first item of the TMs ('TM01'), or -1 if the item table has no such name.</summary>
	public static int FirstTmItem(IDataModel model)
	{
		ModelTable items = model.GetTableModel("data.items.stats");
		if (items == null)
		{
			return -1;
		}
		for (int i = 1; i < items.Count; i++)
		{
			string name;
			try
			{
				name = items[i].GetStringValue("name");
			}
			catch (Exception)
			{
				return -1;
			}
			if (string.Equals(name?.Trim(), "TM01", StringComparison.OrdinalIgnoreCase))
			{
				return i;
			}
		}
		return -1;
	}

	/// <summary>The place of an item in the lists: TM01 is 0, TM50 is 49, and the HMs follow the last TM.</summary>
	public static int IndexOf(IDataModel model, int item)
	{
		int first = FirstTmItem(model);
		if (first >= 0 && item >= first)
		{
			return item - first;
		}
		return -1;
	}

	/// <summary>
	/// Gives the two arrays of CUBE their names (and the format of moves) if they are not named yet. They are found by the HMs at their end: the list is as long as the items between TM01 and HM01 and the HMs have their usual moves.
	/// Returns how many arrays were named.
	/// </summary>
	public static int NameCubeArrays(IDataModel model)
	{
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
		if (Find(model).Any((ITableRun table) => table.ElementCount > 58))
		{
			return 0;
		}
		int first = FirstTmItem(model);
		if (first < 0)
		{
			return 0;
		}
		ModelTable items = model.GetTableModel("data.items.stats");
		int hm = -1;
		for (int i = first; i < items.Count; i++)
		{
			if (string.Equals(items[i].GetStringValue("name")?.Trim(), "HM01", StringComparison.OrdinalIgnoreCase))
			{
				hm = i;
				break;
			}
		}
		int tmCount = hm - first;
		if (tmCount < 51 || tmCount > 120)
		{
			return 0;
		}
		int total = tmCount + HmMoves.Length;
		byte[] data = model.RawData;
		List<int> found = new List<int>();
		for (int at = tmCount * 2; at + HmMoves.Length * 2 <= data.Length; at += 2)
		{
			bool match = true;
			for (int i2 = 0; (i2 < HmMoves.Length) & match; i2++)
			{
				match = data[at + i2 * 2] == (HmMoves[i2] & 0xFF) && data[at + i2 * 2 + 1] == HmMoves[i2] >> 8;
			}
			if (!match)
			{
				continue;
			}
			int start = at - tmCount * 2;
			if (start >= 512)
			{
				bool plausible = true;
				for (int i3 = 0; (i3 < 20) & plausible; i3++)
				{
					int move = data[start + i3 * 2] | (data[start + i3 * 2 + 1] << 8);
					plausible = move > 0 && move < 1500;
				}
				if (plausible)
				{
					found.Add(start);
				}
				if (found.Count > 4)
				{
					return 0;
				}
			}
		}
		if (found.Count == 0)
		{
			return 0;
		}
		int named = 0;
		for (int i4 = 0; i4 < found.Count && i4 < 2; i4++)
		{
			IFormattedRun existing = model.GetNextRun(found[i4]);
			if (existing.Start != found[i4] || !(existing is ITableRun))
			{
				string name = ((i4 == 0) ? "data.pokemon.moves.tmhm" : "data.pokemon.moves.tmhm.copy");
				if (model.GetAddressFromAnchor(noChange, -1, name) == -134217728)
				{
					PokemonModel.ApplyAnchor(model, noChange, found[i4], "^" + name + "[move:data.pokemon.moves.stats]" + total, allowAnchorOverwrite: false);
					named++;
				}
			}
		}
		return named;
	}

	/// <summary>Writes a move into every list at the place of an item. False if there is no list that holds it.</summary>
	public static bool Write(IDataModel model, ModelDelta token, int item, int move)
	{
		int index = IndexOf(model, item);
		if (index < 0)
		{
			return false;
		}
		bool wrote = false;
		foreach (ITableRun table in Find(model))
		{
			if (index < table.ElementCount)
			{
				model.WriteMultiByteValue(table.Start + index * 2, 2, token, move);
				wrote = true;
			}
		}
		return wrote;
	}
}
