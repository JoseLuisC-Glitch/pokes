using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class Flags
{
	public record ScriptUsage(HashSet<int> ItemFlags, HashSet<int> TrainerFlags, HashSet<int> Variables);

	private const int ScriptLengthLimit = 4096;

	private const int ScriptCountLimit = 100;

	/// <summary>
	/// Some vars are not used in scripts, but are used in thumb code.
	/// We need to remember these vars explicitly.
	/// </summary>
	public static HashSet<int> RS_ThumbVars = new HashSet<int>
	{
		16448, 16449, 16450, 16454, 16455, 16458, 16459, 16460, 16463, 16468,
		16535, 16578
	};

	/// <summary>
	/// Some vars are not used in scripts, but are used in thumb code.
	/// We need to remember these vars explicitly.
	/// </summary>
	public static HashSet<int> FRLG_ThumbVars = new HashSet<int>
	{
		16437, 16439, 16440, 16441, 16443, 16444, 16445, 16448, 16450, 16451,
		16452, 16453, 16454, 16455, 16456, 16460, 16461, 16462, 16463, 16554,
		16555, 16556, 16557, 16558, 16564, 16565, 16566, 16567, 16568, 16569,
		16570, 16571, 16572, 16591, 16614, 16615, 16616, 16617, 16618, 16619,
		16625
	};

	/// <summary>
	/// Some vars are not used in scripts, but are used in thumb code.
	/// We need to remember these vars explicitly.
	/// </summary>
	public static HashSet<int> Emerald_ThumbVars = new HashSet<int>
	{
		16438, 16440, 16446, 16448, 16449, 16450, 16454, 16455, 16458, 16459,
		16460, 16463, 16535, 16578, 16589, 16592, 16596, 16605, 16606, 16607,
		16608, 16609, 16610, 16611, 16612, 16614, 16615, 16616, 16617, 16618,
		16619, 16620, 16622, 16623, 16624, 16625, 16629, 16630
	};

	private static readonly byte[] FlagCommands = new byte[3] { 41, 42, 43 };

	private static readonly byte[] TrainerBattleCommands = new byte[1] { 92 };

	private static readonly byte[] VariableCommands = new byte[8] { 22, 23, 24, 25, 26, 33, 34, 38 };

	public const string FlagListName = "scriptflagaliases";

	public const string VariableListName = "scriptvariablealiases";

	/// <summary>
	/// Finds every used flag, trainer flag, and variable with a single pass over every script in the game.
	/// This is equivalent to calling GetUsedItemFlags, GetUsedTrainerFlags, and GetUsedVariables,
	/// but walks the scripts only once instead of three times.
	/// </summary>
	public static ScriptUsage GetScriptUsage(IDataModel model, ScriptParser parser)
	{
		List<ScriptSpot> flagSpots = new List<ScriptSpot>();
		List<ScriptSpot> trainerSpots = new List<ScriptSpot>();
		List<ScriptSpot> variableSpots = new List<ScriptSpot>();
		byte[] filter = FlagCommands.Concat(TrainerBattleCommands).Concat(VariableCommands).ToArray();
		foreach (ScriptSpot spot in GetAllScriptSpots(model, parser, GetAllTopLevelScripts(model), filter))
		{
			byte command = model[spot.Address];
			if (Enumerable.Contains(FlagCommands, command))
			{
				flagSpots.Add(spot);
			}
			else if (Enumerable.Contains(TrainerBattleCommands, command))
			{
				trainerSpots.Add(spot);
			}
			else
			{
				variableSpots.Add(spot);
			}
		}
		return new ScriptUsage(GetUsedItemFlags(model, flagSpots), GetUsedTrainerFlags(model, trainerSpots), GetUsedVariables(model, variableSpots));
	}

	/// <summary>
	/// IDs of every used flag
	/// </summary>
	public static HashSet<int> GetUsedItemFlags(IDataModel model, ScriptParser parser)
	{
		return GetUsedItemFlags(model, GetAllScriptSpots(model, parser, GetAllTopLevelScripts(model), FlagCommands));
	}

	/// <summary>
	/// Scripts aren't the only thing that uses flags and variables: the game's own code does too (badges, system flags, story progress...).
	/// Every flag/variable the ROM's constants give a real name to is treated as spoken for. Names that say UNUSED, and the
	/// CUSTOM_ pool that CUBE adds for hackers, are the ones that are free to hand out.
	/// </summary>
	public static HashSet<int> GetReservedFlags(IDataModel model)
	{
		return GetReserved(model, "scriptflagaliases");
	}

	public static HashSet<int> GetReservedVariables(IDataModel model)
	{
		return GetReserved(model, "scriptvariablealiases");
	}

	private static HashSet<int> GetReserved(IDataModel model, string listName)
	{
		HashSet<int> result = new HashSet<int>();
		if (!model.TryGetList(listName, out ValidationList list))
		{
			return result;
		}
		for (int i = 0; i < list.Count; i++)
		{
			string name = list[i];
			if (!string.IsNullOrEmpty(name) && !(name == i.ToString()) && !IsFreeName(name))
			{
				result.Add(i);
			}
		}
		return result;
	}

	public static bool IsFreeName(string name)
	{
		if (!name.Contains("UNUSED", StringComparison.OrdinalIgnoreCase))
		{
			return name.Contains("CUSTOM", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	/// <summary>The first flag of the spare pool (FLAG_CUSTOM_000 in CUBE), or -1 if the ROM doesn't have one.</summary>
	public static int CustomFlagStart(IDataModel model)
	{
		return FirstWithName(model, "scriptflagaliases", "_CUSTOM_");
	}

	/// <summary>The first variable of the spare pool (VAR_CUSTOM_000 in CUBE), or -1 if the ROM doesn't have one.</summary>
	public static int CustomVariableStart(IDataModel model)
	{
		return FirstWithName(model, "scriptvariablealiases", "_CUSTOM_");
	}

	/// <summary>
	/// The first flag that isn't in 'used' (scripts, map events and the game's named flags) and whose name, if it has one, says it's free.
	/// ROMs with a spare pool (CUBE's FLAG_CUSTOM_000...) hand out pool flags first.
	/// </summary>
	public static int NextFreeFlag(IDataModel model, ISet<int> used)
	{
		return NextFree(model, used, "scriptflagaliases", CustomFlagStart(model), 33, 65535);
	}

	public static int NextFreeVariable(IDataModel model, ISet<int> used)
	{
		return NextFree(model, used, "scriptvariablealiases", CustomVariableStart(model), 16436, 32767);
	}

	private static int NextFree(IDataModel model, ISet<int> used, string listName, int poolStart, int classicStart, int limit)
	{
		model.TryGetList(listName, out ValidationList list);
		for (int value = ((poolStart >= 0) ? poolStart : classicStart); value <= limit; value++)
		{
			if (IsFree(value))
			{
				return value;
			}
		}
		for (int i = classicStart; i <= limit; i++)
		{
			if (!used.Contains(i))
			{
				return i;
			}
		}
		return classicStart;
		bool IsFree(int num)
		{
			if (!used.Contains(num))
			{
				if (list != null && num < list.Count && !string.IsNullOrEmpty(list[num]) && !(list[num] == num.ToString()))
				{
					return IsFreeName(list[num]);
				}
				return true;
			}
			return false;
		}
	}

	private static int FirstWithName(IDataModel model, string listName, string marker)
	{
		if (!model.TryGetList(listName, out ValidationList list))
		{
			return -1;
		}
		for (int i = 0; i < list.Count; i++)
		{
			if (list[i] != null && list[i].Contains(marker, StringComparison.OrdinalIgnoreCase))
			{
				return i;
			}
		}
		return -1;
	}

	/// <param name="flagSpots">Every spot in every script that uses a flag command (setflag, clearflag, checkflag).</param>
	private static HashSet<int> GetUsedItemFlags(IDataModel model, IEnumerable<ScriptSpot> flagSpots)
	{
		HashSet<int> usedFlags = GetReservedFlags(model);
		int hiddenItemFlagStart = 600;
		if (model.IsEmerald())
		{
			for (int i = 348; i <= 425; i++)
			{
				usedFlags.Add(i);
			}
			hiddenItemFlagStart = 500;
		}
		else if (model.IsFRLG())
		{
			hiddenItemFlagStart = 1000;
		}
		foreach (ModelArrayElement element in GetAllEvents(model, "objects"))
		{
			if (element.HasField("flag"))
			{
				usedFlags.Add(element.GetValue("flag"));
			}
		}
		foreach (ModelArrayElement allEvent in GetAllEvents(model, "signposts"))
		{
			SignpostEventModel signpost = new SignpostEventModel(allEvent);
			if (signpost.IsHiddenItem)
			{
				usedFlags.Add(hiddenItemFlagStart + signpost.HiddenItemFlag);
			}
		}
		foreach (ScriptSpot spot in flagSpots)
		{
			usedFlags.Add(model.ReadMultiByteValue(spot.Address + 1, 2));
		}
		return usedFlags;
	}

	/// <returns>Every address where this flag is used</returns>
	public static HashSet<(int, int)> FindFlagUsages(IDataModel model, ScriptParser parser, int flag)
	{
		HashSet<(int, int)> usages = new HashSet<(int, int)>();
		foreach (ModelArrayElement element in GetAllEvents(model, "objects"))
		{
			if (element.GetValue("flag") == flag)
			{
				usages.Add((element.Start, element.Start + element.Length - 1));
			}
		}
		foreach (ScriptSpot spot in GetAllScriptSpots(model, parser, GetAllTopLevelScripts(model), 41, 42, 43))
		{
			int address = spot.Address;
			if (model.ReadMultiByteValue(address + 1, 2) == flag)
			{
				usages.Add((address, address + spot.Line.CompiledByteLength(model, address, null) - 1));
			}
		}
		return usages;
	}

	public static HashSet<int> GetUsedVariables(IDataModel model, ScriptParser parser)
	{
		return GetUsedVariables(model, GetAllScriptSpots(model, parser, GetAllTopLevelScripts(model), VariableCommands));
	}

	/// <param name="variableSpots">Every spot in every script that uses a variable command (setvar, addvar, subvar, copyvar, setorcopyvar, compare, comparevars, special2).</param>
	private static HashSet<int> GetUsedVariables(IDataModel model, IEnumerable<ScriptSpot> variableSpots)
	{
		HashSet<int> usedVariables = GetReservedVariables(model);
		if (model.IsFRLG())
		{
			usedVariables.AddRange(FRLG_ThumbVars);
		}
		else if (model.IsEmerald())
		{
			usedVariables.AddRange(Emerald_ThumbVars);
		}
		else
		{
			usedVariables.AddRange(RS_ThumbVars);
		}
		foreach (ModelArrayElement element in GetAllEvents(model, "scripts"))
		{
			if (element.HasField("trigger"))
			{
				usedVariables.Add(element.GetValue("trigger"));
			}
		}
		foreach (ScriptSpot spot in variableSpots)
		{
			usedVariables.Add(model.ReadMultiByteValue(spot.Address + 1, 2));
		}
		return usedVariables;
	}

	public static HashSet<(int, int)> FindVarUsages(IDataModel model, ScriptParser parser, int variable)
	{
		HashSet<(int, int)> usages = new HashSet<(int, int)>();
		foreach (ModelArrayElement element in GetAllEvents(model, "scripts"))
		{
			if (element.HasField("trigger") && element.GetValue("trigger") == variable)
			{
				usages.Add((element.Start, element.Start + element.Length - 1));
			}
		}
		foreach (ScriptSpot spot in GetAllScriptSpots(model, parser, GetAllTopLevelScripts(model), 22, 23, 24, 25, 26, 33, 34, 38))
		{
			int address = spot.Address;
			if (model.ReadMultiByteValue(address + 1, 2) == variable)
			{
				usages.Add((address, address + spot.Line.CompiledByteLength(model, address, null) - 1));
			}
		}
		return usages;
	}

	/// <summary>
	/// Instead of just finding out which flags are used,
	/// this method attempts to find all the context for each flag.
	/// Any flag in this dictionary is used at least once by a header, object, script, or signpost.
	/// You can check the flag to see info about what calls it.
	/// * The exact address that uses the flag
	/// * the Bank/Map that uses the flag, as well as the event type and index
	/// * For header scripts, the type of script that uses it
	/// </summary>
	public static Dictionary<int, List<FlagContext>> GetAllFlagContext(IDataModel model, ScriptParser parser)
	{
		Dictionary<int, List<FlagContext>> usedFlags = new Dictionary<int, List<FlagContext>>();
		byte[] filter = new byte[3] { 41, 42, 43 };
		AllMapsModel banks = AllMapsModel.Create(model);
		for (int bankIndex = 0; bankIndex < banks.Count; bankIndex++)
		{
			MapBankModel bank = banks[bankIndex];
			if (bank == null)
			{
				continue;
			}
			for (int mapIndex = 0; mapIndex < bank.Count; mapIndex++)
			{
				MapModel map = bank[mapIndex];
				if (map == null)
				{
					continue;
				}
				ModelTable headerScripts = map.MapScripts;
				if (headerScripts != null)
				{
					for (int scriptIndex = 0; scriptIndex < headerScripts.Count; scriptIndex++)
					{
						ModelArrayElement script = headerScripts[scriptIndex];
						if (script == null)
						{
							continue;
						}
						if (script.GetValue("type").IsAny(2, 4))
						{
							int start = script.GetAddress("pointer");
							if (start >= model.Count || start < 0)
							{
								continue;
							}
							int initialStart = start;
							while (!model.ReadMultiByteValue(start, 2).IsAny(0, 65535))
							{
								Add(model.ReadPointer(start + 4), (ScriptSpot spot) => new HeaderFlagContext(spot.Address, bankIndex, mapIndex, script.GetValue("type")));
								start += 8;
								if (start - initialStart > 100)
								{
									break;
								}
							}
						}
						else
						{
							Add(script.GetAddress("pointer"), (ScriptSpot spot) => new HeaderFlagContext(spot.Address, bankIndex, mapIndex, script.GetValue("type")));
						}
					}
				}
				List<ObjectEventModel> objects = map.Events.Objects;
				int objectIndex;
				for (objectIndex = 0; objectIndex < objects.Count; objectIndex++)
				{
					ObjectEventModel obj = objects[objectIndex];
					if (obj == null)
					{
						continue;
					}
					int objFlag = obj.Flag;
					if (objFlag != 0)
					{
						if (!usedFlags.ContainsKey(objFlag))
						{
							usedFlags.Add(objFlag, new List<FlagContext>());
						}
						usedFlags[objFlag].Add(new ObjectFlagContext(obj.Element.Start, bankIndex, mapIndex, objectIndex));
					}
					Add(obj.ScriptAddress, (ScriptSpot spot) => new ObjectFlagContext(spot.Address, bankIndex, mapIndex, objectIndex));
				}
				List<ScriptEventModel> scripts = map.Events.Scripts;
				int scriptIndex2;
				for (scriptIndex2 = 0; scriptIndex2 < scripts.Count; scriptIndex2++)
				{
					ScriptEventModel script2 = scripts[scriptIndex2];
					if (!(script2 == null))
					{
						Add(script2.ScriptAddress, (ScriptSpot spot) => new ScriptFlagContext(spot.Address, bankIndex, mapIndex, scriptIndex2));
					}
				}
				List<SignpostEventModel> signposts = map.Events.Signposts;
				int signpostIndex;
				for (signpostIndex = 0; signpostIndex < signposts.Count; signpostIndex++)
				{
					SignpostEventModel signpost = signposts[signpostIndex];
					if (!(signpost == null) && signpost.HasScript)
					{
						Add(signpost.ScriptAddress, (ScriptSpot spot) => new SignpostFlagContext(spot.Address, bankIndex, mapIndex, signpostIndex));
					}
				}
			}
		}
		return usedFlags;
		void Add(int scriptAddress, Func<ScriptSpot, FlagContext> predicate)
		{
			foreach (ScriptSpot spot in GetAllScriptSpots(model, parser, new int[1] { scriptAddress }, filter))
			{
				int flag = model.ReadMultiByteValue(spot.Address + 1, 2);
				if (!usedFlags.ContainsKey(flag))
				{
					usedFlags.Add(flag, new List<FlagContext>());
				}
				usedFlags[flag].Add(predicate(spot));
			}
		}
	}

	public static Dictionary<int, BerrySpot> GetBerrySpots(IDataModel model, ScriptParser parser)
	{
		string code = model.GetGameCode();
		if (!code.StartsWith("AXPE") && !code.StartsWith("AXVE") && !code.StartsWith("BPEE"))
		{
			return new Dictionary<int, BerrySpot>();
		}
		int start = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "scripts.newgame.setflags");
		if (start < 0 || start >= model.Count)
		{
			return new Dictionary<int, BerrySpot>();
		}
		Dictionary<int, BerrySpot> results = new Dictionary<int, BerrySpot>();
		int offset = BerryIdOffset(model);
		foreach (ScriptSpot spot in GetAllScriptSpots(model, parser, new int[1] { start }, 138))
		{
			byte plantID = model[spot.Address + 1];
			byte berryID = model[spot.Address + 2];
			results[plantID] = new BerrySpot(spot.Address, berryID - offset, model[spot.Address + 3]);
		}
		return results;
	}

	/// <summary>
	/// setberrytree's berry argument is 1-based. The vanilla berry table starts at Cheri (so subtract 1),
	/// but decomp hacks such as pokeemerald-expansion keep an empty entry 0 so the table is indexed by the raw id.
	/// </summary>
	public static int BerryIdOffset(IDataModel model)
	{
		ModelTable berries = model.GetTableModel("data.items.berry.stats");
		if (berries == null || berries.Count < 2)
		{
			return 1;
		}
		string first = berries[0].GetStringValue("name") ?? string.Empty;
		if ((berries[1].GetStringValue("name") ?? string.Empty).Trim().Equals("Cheri", StringComparison.OrdinalIgnoreCase) && !first.Trim().Equals("Cheri", StringComparison.OrdinalIgnoreCase))
		{
			return 0;
		}
		if (string.IsNullOrWhiteSpace(first) || Enumerable.All(first.Trim(), (char c) => c == '?'))
		{
			return 0;
		}
		return 1;
	}

	/// <summary>
	/// True for pokeemerald-expansion ROMs. They differ from the vanilla games in ways the event templates care about:
	/// trainers have a 52-byte record and a unified trainerbattle, move tutors are given a move id (not a tutor-table index),
	/// and the in-game trade specials read the trade number from script variable 0x8005.
	/// </summary>
	public static bool IsExpansion(IDataModel model)
	{
		return IsUnifiedTrainerBattle(model);
	}

	/// <summary>True for ROMs (pokeemerald-expansion 1.17+) whose trainerbattle command is the unified 41-byte form.</summary>
	public static bool IsUnifiedTrainerBattle(IDataModel model)
	{
		ModelTable trainers = model.GetTableModel("data.trainers.stats");
		if (trainers != null)
		{
			return TrainerLayout.For(trainers.Run) != TrainerLayout.Vanilla;
		}
		return false;
	}

	public static ISet<int> GetUsedTrainerFlags(IDataModel model, ScriptParser parser)
	{
		return GetUsedTrainerFlags(model, GetAllScriptSpots(model, parser, GetAllTopLevelScripts(model), TrainerBattleCommands));
	}

	/// <param name="trainerBattleSpots">Every spot in every script that uses the trainerbattle command.</param>
	private static HashSet<int> GetUsedTrainerFlags(IDataModel model, IEnumerable<ScriptSpot> trainerBattleSpots)
	{
		HashSet<int> trainerFlags = new HashSet<int>();
		bool expansionLayout = IsUnifiedTrainerBattle(model);
		foreach (ScriptSpot spot in trainerBattleSpots)
		{
			if (expansionLayout)
			{
				int[] array = new int[2]
				{
					model.ReadMultiByteValue(spot.Address + 3, 2),
					model.ReadMultiByteValue(spot.Address + 18, 2)
				};
				foreach (int id in array)
				{
					if (id > 0)
					{
						trainerFlags.Add(id);
					}
				}
			}
			else
			{
				trainerFlags.Add(model.ReadMultiByteValue(spot.Address + 2, 2));
			}
		}
		ModelTable rematchesRSE = model.GetTableModel("data.trainers.rematches");
		if (rematchesRSE != null)
		{
			foreach (ModelArrayElement rematch in rematchesRSE)
			{
				if (!rematch.TryGetValue("base", out var baseTrainer) || !trainerFlags.Contains(baseTrainer))
				{
					continue;
				}
				for (int j = 1; j <= 4; j++)
				{
					if (rematch.TryGetValue("rematch" + j, out var later) && later > 0)
					{
						trainerFlags.Add(later);
					}
				}
			}
		}
		ModelTable rematches = model.GetTableModel("data.trainers.vsseeker");
		if (rematches != null)
		{
			foreach (ModelArrayElement rematch2 in rematches)
			{
				if (!trainerFlags.Contains(rematch2.GetValue("match1")))
				{
					continue;
				}
				foreach (int match in new string[5] { "match2", "match3", "match4", "match5", "match6" }.Select(rematch2.GetValue))
				{
					trainerFlags.Add(match);
				}
			}
		}
		return trainerFlags;
	}

	public static IReadOnlyDictionary<int, int> GetMinimumLevelForPokemon(IDataModel model)
	{
		ModelTable evolutions = model.GetTableModel("data.pokemon.evolutions");
		if (evolutions == null)
		{
			return null;
		}
		int[] levelMethods = new int[8] { 4, 8, 9, 10, 11, 12, 13, 14 };
		Dictionary<int, int> results = new Dictionary<int, int>();
		foreach (ModelArrayElement evo in evolutions)
		{
			for (int i = 0; i < evo.Length; i += 8)
			{
				int method = model.ReadMultiByteValue(evo.Start + i, 2);
				if (Enumerable.Contains(levelMethods, method))
				{
					int level = model.ReadMultiByteValue(evo.Start + i + 2, 2);
					int species = model.ReadMultiByteValue(evo.Start + i + 4, 2);
					results[species] = level;
				}
			}
		}
		return results;
	}

	/// <summary>
	/// For a given pokemon, find what pokemon (if any evolves into it)
	/// </summary>
	public static IReadOnlyDictionary<int, int> GetPokemonDevolutions(IDataModel model)
	{
		ModelTable evolutions = model.GetTableModel("data.pokemon.evolutions");
		if (evolutions == null)
		{
			return null;
		}
		_ = new int[8] { 4, 8, 9, 10, 11, 12, 13, 14 };
		Dictionary<int, int> results = new Dictionary<int, int>();
		foreach (ModelArrayElement evo in evolutions)
		{
			for (int i = 0; i < evo.Length; i += 8)
			{
				int species = model.ReadMultiByteValue(evo.Start + i + 4, 2);
				results[species] = evo.ArrayIndex;
			}
		}
		return results;
	}

	public static IReadOnlyDictionary<int, IReadOnlyList<int>> GetPokemonEggMoves(IDataModel model)
	{
		int start = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "data.pokemon.moves.egg");
		if (!start.InRange(0, model.Count))
		{
			return null;
		}
		if (!(model.GetNextRun(start) is EggMoveRun eggRun))
		{
			return null;
		}
		EggTable eggTable = new EggTable(model, null, eggRun);
		int currentPokemon = -1;
		AutoDictionary<int, List<int>> results = new AutoDictionary<int, List<int>>((int i) => new List<int>());
		foreach (EggElement element in eggTable)
		{
			int value = model.ReadMultiByteValue(element.Address, 2);
			if (element.is_pokemon)
			{
				value -= 20000;
				currentPokemon = value;
			}
			else
			{
				results[currentPokemon].Add(value);
			}
		}
		return new Dictionary<int, IReadOnlyList<int>>(results.Select((KeyValuePair<int, List<int>> kvp) => new KeyValuePair<int, IReadOnlyList<int>>(kvp.Key, kvp.Value)));
	}

	public static IReadOnlyDictionary<int, IReadOnlyList<int>> GetPokemonLevelupMoves(IDataModel model)
	{
		int start = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "data.pokemon.moves.levelup");
		if (!start.InRange(0, model.Count))
		{
			return null;
		}
		if (!(model.GetNextRun(start) is ArrayRun array))
		{
			return null;
		}
		ModelTable modelTable = new ModelTable(model, array);
		AutoDictionary<int, List<int>> results = new AutoDictionary<int, List<int>>((int i) => new List<int>());
		foreach (ModelArrayElement element in modelTable)
		{
			ModelTable sub = element.GetSubTable("movesFromLevel");
			foreach (ModelArrayElement move in sub)
			{
				int moveIndex;
				if (sub.Run.ElementContent.Count == 1)
				{
					results[element.ArrayIndex].Add(model.ReadMultiByteValue(move.Start, 2) & 0x1FF);
				}
				else if (move.TryGetValue("move", out moveIndex))
				{
					results[element.ArrayIndex].Add(moveIndex);
				}
			}
		}
		return new Dictionary<int, IReadOnlyList<int>>(results.Select((KeyValuePair<int, List<int>> kvp) => new KeyValuePair<int, IReadOnlyList<int>>(kvp.Key, kvp.Value)));
	}

	public static IReadOnlyDictionary<int, IReadOnlyList<int>> GetPokemonTutorMoves(IDataModel model)
	{
		int start = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "data.pokemon.moves.tutorcompatibility");
		if (!start.InRange(0, model.Count))
		{
			return null;
		}
		if (!(model.GetNextRun(start) is ArrayRun array))
		{
			return null;
		}
		ModelTable table = new ModelTable(model, array);
		ModelTable options = model.GetTableModel("data.pokemon.moves.tutors");
		if (options == null)
		{
			return null;
		}
		AutoDictionary<int, List<int>> results = new AutoDictionary<int, List<int>>((int num) => new List<int>());
		foreach (ModelArrayElement element in table)
		{
			if (!element.HasField("moves"))
			{
				break;
			}
			ModelTupleElement move = element.GetTuple("moves");
			for (int i = 0; i < move.FieldCount; i++)
			{
				if ((model[element.Start + i / 8] & (1 << i)) != 0)
				{
					results[element.ArrayIndex].Add(options[i].GetValue(0));
				}
			}
		}
		return new Dictionary<int, IReadOnlyList<int>>(results.Select((KeyValuePair<int, List<int>> kvp) => new KeyValuePair<int, IReadOnlyList<int>>(kvp.Key, kvp.Value)));
	}

	public static IReadOnlyDictionary<int, IReadOnlyList<int>> GetPokemonTmMoves(IDataModel model)
	{
		int start = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "data.pokemon.moves.tmcompatibility");
		if (!start.InRange(0, model.Count))
		{
			return null;
		}
		if (!(model.GetNextRun(start) is ArrayRun array))
		{
			return null;
		}
		ModelTable table = new ModelTable(model, array);
		ModelTable options = model.GetTableModel("data.pokemon.moves.tms");
		if (options == null)
		{
			return null;
		}
		AutoDictionary<int, List<int>> results = new AutoDictionary<int, List<int>>((int num) => new List<int>());
		foreach (ModelArrayElement element in table)
		{
			if (!element.HasField("moves"))
			{
				break;
			}
			ModelTupleElement move = element.GetTuple("moves");
			for (int i = 0; i < move.FieldCount; i++)
			{
				if ((model[element.Start + i / 8] & (1 << i)) != 0)
				{
					results[element.ArrayIndex].Add(options[i].GetValue(0));
				}
			}
		}
		return new Dictionary<int, IReadOnlyList<int>>(results.Select((KeyValuePair<int, List<int>> kvp) => new KeyValuePair<int, IReadOnlyList<int>>(kvp.Key, kvp.Value)));
	}

	public static ISet<int> GetTrainerFlagUsages(IDataModel model, ScriptParser parser, int flag)
	{
		HashSet<int> flagUsages = new HashSet<int>();
		int trainerOffset = (IsUnifiedTrainerBattle(model) ? 3 : 2);
		foreach (ScriptSpot spot in GetAllScriptSpots(model, parser, GetAllTopLevelScripts(model), 92))
		{
			if (model.ReadMultiByteValue(spot.Address + trainerOffset, 2) == flag)
			{
				flagUsages.Add(spot.Address + trainerOffset);
			}
		}
		return flagUsages;
	}

	public static IReadOnlyDictionary<int, TrainerPreference> GetTrainerPreference(IDataModel model, ScriptParser parser)
	{
		ModelTable trainers = model.GetTableModel("data.trainers.stats");
		int trainerOffset = (IsUnifiedTrainerBattle(model) ? 3 : 2);
		Dictionary<int, Dictionary<int, int>> classHistogram = new Dictionary<int, Dictionary<int, int>>();
		Dictionary<int, Dictionary<int, int>> musicHistogram = new Dictionary<int, Dictionary<int, int>>();
		Dictionary<int, Dictionary<int, int>> spriteHistogram = new Dictionary<int, Dictionary<int, int>>();
		foreach (ModelArrayElement element in GetAllEvents(model, "objects"))
		{
			if (!element.HasField("graphics"))
			{
				continue;
			}
			int graphics = element.GetValue("graphics");
			if (!classHistogram.TryGetValue(graphics, out var desiredClass))
			{
				desiredClass = (classHistogram[graphics] = new Dictionary<int, int>());
			}
			if (!musicHistogram.TryGetValue(graphics, out var desiredMusic))
			{
				desiredMusic = (musicHistogram[graphics] = new Dictionary<int, int>());
			}
			if (!spriteHistogram.TryGetValue(graphics, out var desiredSprite))
			{
				desiredSprite = (spriteHistogram[graphics] = new Dictionary<int, int>());
			}
			foreach (ScriptSpot spot in GetAllScriptSpots(model, parser, new int[1] { element.GetAddress("script") }, 92))
			{
				int trainerFlag = model.ReadMultiByteValue(spot.Address + trainerOffset, 2);
				if (trainerFlag > 0 && trainerFlag < trainers.Count)
				{
					ModelArrayElement trainer = trainers[trainerFlag];
					TrainerPreference pref = new TrainerPreference(trainer.GetValue("class"), trainer.GetValue("introMusicAndGender"), trainer.GetValue("sprite"));
					if (!desiredClass.TryGetValue(pref.TrainerClass, out var count))
					{
						desiredClass[pref.TrainerClass] = 0;
					}
					desiredClass[pref.TrainerClass]++;
					if (!desiredMusic.TryGetValue(pref.MusicAndGender, out count))
					{
						desiredMusic[pref.MusicAndGender] = 0;
					}
					desiredMusic[pref.MusicAndGender]++;
					if (!desiredSprite.TryGetValue(pref.Sprite, out count))
					{
						desiredSprite[pref.Sprite] = 0;
					}
					desiredSprite[pref.Sprite]++;
				}
			}
		}
		Dictionary<int, TrainerPreference> results = new Dictionary<int, TrainerPreference>();
		foreach (int key in classHistogram.Keys)
		{
			results[key] = new TrainerPreference(GetKeyWithHighestValue(classHistogram[key]), GetKeyWithHighestValue(musicHistogram[key]), GetKeyWithHighestValue(spriteHistogram[key]));
		}
		return results;
	}

	private static T GetKeyWithHighestValue<T>(IReadOnlyDictionary<T, int> dict)
	{
		T bestKey = default;
		int bestValue = -1;
		foreach (KeyValuePair<T, int> item in dict)
		{
			item.Deconstruct(out var key, out var value);
			T k = key;
			int v = value;
			if (v > bestValue)
			{
				value = v;
				bestKey = k;
				bestValue = value;
			}
		}
		return bestKey;
	}

	public static IEnumerable<ScriptSpot> GetAllScriptSpots(IDataModel model, ScriptParser parser, IEnumerable<int> initialAddresses, params byte[] filter)
	{
		return GetAllScriptSpots(model, parser, initialAddresses, includeMacros: true, filter);
	}

	public static IEnumerable<ScriptSpot> GetAllScriptSpots(IDataModel model, ScriptParser parser, IEnumerable<int> initialAddresses, bool includeMacros, params byte[] filter)
	{
		foreach (int scriptStart in initialAddresses)
		{
			if (scriptStart < 0 || scriptStart >= model.Count)
			{
				continue;
			}
			List<int> scriptsToCheck = new List<int> { scriptStart };
			HashSet<int> scriptsSeen = new HashSet<int> { scriptStart };
			for (int i = 0; i < scriptsToCheck.Count; i++)
			{
				int address = scriptsToCheck[i];
				int length;
				for (int currentScriptLength = 0; currentScriptLength < 4096; currentScriptLength += length)
				{
					IScriptLine line = (includeMacros ? parser.GetMacro(model, address) : null);
					if (line == null)
					{
						line = parser.GetLine(model, address);
					}
					if (line == null)
					{
						break;
					}
					length = line.CompiledByteLength(model, address, null);
					if (Enumerable.Contains(filter, model[address]))
					{
						yield return new ScriptSpot(address, line);
					}
					int commandOffset = line.LineCode.Count;
					foreach (IScriptArg arg in line.Args)
					{
						if (arg.PointerType == ExpectedPointerType.Script)
						{
							int destination = model.ReadPointer(address + commandOffset);
							if (destination >= 0 && destination < model.Count && scriptsToCheck.Count < 100 && scriptsSeen.Add(destination))
							{
								scriptsToCheck.Add(destination);
							}
						}
						commandOffset += arg.Length(model, -1);
					}
					if (line.IsEndingCommand)
					{
						break;
					}
					address += length;
				}
			}
		}
	}

	/// <summary>
	/// Finds the start address of every script referenced by a map (object, script, and signpost events, plus map header scripts).
	/// Walking every map is slow, so the result is cached until the model's data changes.
	/// The returned set is shared: callers must not modify it.
	/// </summary>
	public static ISet<int> GetAllTopLevelScripts(IDataModel model)
	{
		return model.CurrentCacheScope.GetOrAdd("flags.top-level-scripts", () => FindAllTopLevelScripts(model));
	}

	private static HashSet<int> FindAllTopLevelScripts(IDataModel model)
	{
		HashSet<int> scriptAddresses = new HashSet<int>();
		foreach (ModelArrayElement element in GetAllEvents(model, "objects"))
		{
			scriptAddresses.Add(element.GetAddress("script"));
		}
		foreach (ModelArrayElement element2 in GetAllEvents(model, "scripts"))
		{
			scriptAddresses.Add(element2.GetAddress("script"));
		}
		foreach (ModelArrayElement element3 in GetAllEvents(model, "signposts"))
		{
			scriptAddresses.Add(element3.GetAddress("arg"));
		}
		foreach (MapBankModel bank in AllMapsModel.Create(model))
		{
			if (bank == null)
			{
				continue;
			}
			foreach (MapModel map in bank)
			{
				if (map == null)
				{
					continue;
				}
				ModelTable scripts = map.MapScripts;
				if (scripts == null)
				{
					continue;
				}
				foreach (ModelArrayElement script in scripts)
				{
					if (script == null)
					{
						continue;
					}
					if (script.GetValue("type").IsAny(2, 4))
					{
						int start = script.GetAddress("pointer");
						int childCount = 0;
						if (start >= model.Count || start < 0)
						{
							continue;
						}
						while (!model.ReadMultiByteValue(start, 2).IsAny(0, 65535))
						{
							scriptAddresses.Add(model.ReadPointer(start + 4));
							start += 8;
							childCount++;
							if (childCount > 100)
							{
								break;
							}
						}
					}
					else
					{
						scriptAddresses.Add(script.GetAddress("pointer"));
					}
				}
			}
		}
		return scriptAddresses;
	}

	/// <summary>
	/// Collects the events of the requested type from every map in the game.
	/// Walking every map is slow (and this gets called from several different scans), so the result is cached until the model's data changes.
	/// </summary>
	/// <param name="type">Expects "objects" "scripts" or "signposts"</param>
	/// <returns>A read-only list of every event of that type.</returns>
	public static IList<ModelArrayElement> GetAllEvents(IDataModel model, string type)
	{
		return model.CurrentCacheScope.GetOrAdd("flags.all-events:" + type, () => FindAllEvents(model, type).AsReadOnly());
	}

	private static List<ModelArrayElement> FindAllEvents(IDataModel model, string type)
	{
		List<ModelArrayElement> elements = new List<ModelArrayElement>();
		ModelTable banks = model.GetTableModel("data.maps.banks");
		if (banks == null)
		{
			return elements;
		}
		foreach (ModelArrayElement item in banks)
		{
			ModelTable maps = item.GetSubTable("maps");
			if (maps == null)
			{
				continue;
			}
			foreach (ModelArrayElement item2 in maps)
			{
				ModelTable mapTable = item2.GetSubTable("map");
				if (mapTable == null)
				{
					continue;
				}
				ModelArrayElement mapElement = mapTable[0];
				if (mapElement == null || !mapElement.HasField("events"))
				{
					continue;
				}
				ModelTable eventTable = mapElement.GetSubTable("events");
				if (eventTable == null)
				{
					continue;
				}
				ModelArrayElement events = eventTable[0];
				if (events != null)
				{
					ModelTable objects = events.GetSubTable(type);
					if (objects != null)
					{
						elements.AddRange(objects);
					}
				}
			}
		}
		return elements;
	}
}
