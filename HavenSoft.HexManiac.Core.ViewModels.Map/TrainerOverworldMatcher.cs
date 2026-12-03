using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

/// <summary>
/// Finds the overworld sprite that goes with a trainer picture, using only the names of the two lists.
/// It never guesses: the answer comes from an explicit table or from two names that are the same
/// (once the class prefix, the FRLG suffix and punctuation are ignored). Everything else is "no match" (-1),
/// and the caller keeps whatever overworld sprite is already selected.
/// </summary>
public static class TrainerOverworldMatcher
{
	private static readonly string[] IgnoredNamePrefixes = new string[2] { "TRAINER_PIC_", "OBJ_EVENT_GFX_" };

	private static readonly string[] ClassPrefixes = new string[12]
	{
		"AQUA_LEADER_", "MAGMA_LEADER_", "ELITE_FOUR_", "CHAMPION_", "LEADER_", "SALON_MAIDEN_", "DOME_ACE_", "PALACE_MAVEN_", "ARENA_TYCOON_", "FACTORY_HEAD_",
		"PIKE_QUEEN_", "PYRAMID_KING_"
	};

	private const string FrlgSuffix = "_FRLG";

	/// <summary>
	/// Trainer pictures whose overworld sprite has a different name. The first name that exists in the overworld list wins.
	/// This table is checked before the name comparison, so it also decides when the same name would give the wrong style
	/// (the Emerald cooltrainer wears the MAN_3 sprite, not the FireRed COOLTRAINER_M one).
	/// </summary>
	private static readonly Dictionary<string, string[]> Curated = new Dictionary<string, string[]>
	{
		["AQUA_GRUNT_M"] = new string[1] { "AQUA_MEMBER_M" },
		["AQUA_GRUNT_F"] = new string[1] { "AQUA_MEMBER_F" },
		["AQUA_ADMIN_M"] = new string[1] { "AQUA_MEMBER_M" },
		["AQUA_ADMIN_F"] = new string[1] { "AQUA_MEMBER_F" },
		["MAGMA_GRUNT_M"] = new string[1] { "MAGMA_MEMBER_M" },
		["MAGMA_GRUNT_F"] = new string[1] { "MAGMA_MEMBER_F" },
		["MAGMA_ADMIN"] = new string[1] { "MAGMA_MEMBER_M" },
		["AQUA_LEADER_ARCHIE"] = new string[1] { "ARCHIE" },
		["MAGMA_LEADER_MAXIE"] = new string[1] { "MAXIE" },
		["BRENDAN"] = new string[1] { "RIVAL_BRENDAN_NORMAL" },
		["MAY"] = new string[1] { "RIVAL_MAY_NORMAL" },
		["RS_BRENDAN"] = new string[1] { "LINK_RS_BRENDAN" },
		["RS_MAY"] = new string[1] { "LINK_RS_MAY" },
		["TWINS"] = new string[1] { "TWIN" },
		["TWINS_FRLG"] = new string[1] { "TWIN" },
		["LEADER_TATE_AND_LIZA"] = new string[2] { "TATE", "LIZA" },
		["PROFESSOR_OAK_FRLG"] = new string[1] { "PROF_OAK" },
		["RIVAL_EARLY_FRLG"] = new string[1] { "BLUE" },
		["RIVAL_LATE_FRLG"] = new string[1] { "BLUE" },
		["CHAMPION_RIVAL_FRLG"] = new string[1] { "BLUE" },
		["ROCKET_GRUNT_M_FRLG"] = new string[1] { "ROCKET_M" },
		["ROCKET_GRUNT_F_FRLG"] = new string[1] { "ROCKET_F" },
		["FISHERMAN_FRLG"] = new string[1] { "FISHER" },
		["SWIMMER_M_FRLG"] = new string[1] { "SWIMMER_M_WATER" },
		["SWIMMER_F_FRLG"] = new string[1] { "SWIMMER_F_WATER" },
		["COOLTRAINER_M"] = new string[1] { "MAN_3" },
		["COOLTRAINER_F"] = new string[1] { "WOMAN_5" },
		["DRAGON_TAMER"] = new string[1] { "MAN_3" },
		["BIRD_KEEPER"] = new string[1] { "MAN_5" },
		["GUITARIST"] = new string[1] { "MAN_5" },
		["KINDLER"] = new string[1] { "MAN_5" },
		["POKEMON_BREEDER_M"] = new string[1] { "MAN_4" },
		["POKEMON_BREEDER_F"] = new string[1] { "WOMAN_2" },
		["AROMA_LADY"] = new string[1] { "WOMAN_2" },
		["LADY"] = new string[1] { "WOMAN_2" },
		["COLLECTOR"] = new string[1] { "MANIAC" },
		["POKEMANIAC"] = new string[1] { "MANIAC" },
		["BUG_MANIAC"] = new string[1] { "MANIAC" },
		["RUIN_MANIAC"] = new string[1] { "HIKER" },
		["PSYCHIC_F"] = new string[1] { "LASS" },
		["SR_AND_JR"] = new string[1] { "LASS" },
		["SCHOOL_KID_F"] = new string[1] { "GIRL_3" },
		["BATTLE_GIRL"] = new string[1] { "GIRL_3" },
		["SWIMMING_TRIATHLETE_M"] = new string[1] { "SWIMMER_M" },
		["SWIMMING_TRIATHLETE_F"] = new string[1] { "SWIMMER_F" },
		["POKEMON_RANGER_M"] = new string[1] { "CAMPER" },
		["POKEMON_RANGER_F"] = new string[1] { "PICNICKER" }
	};

	/// <summary>True if at least one name is a real name. Index-only lists ("0", "1", ...) can't be matched by name.</summary>
	public static bool HasNames(IReadOnlyList<string> names)
	{
		return names?.Any((string name) => Key(name) != null) ?? false;
	}

	/// <summary>
	/// The index of the overworld sprite that goes with the trainer picture, or -1 if there is no sprite that clearly goes with it.
	/// </summary>
	/// <param name="trainerPicName">The name of the trainer picture, like AQUA_GRUNT_M or TRAINER_PIC_AQUA_GRUNT_M.</param>
	/// <param name="overworldNames">The names of the overworld sprites, in table order. Entries may be null.</param>
	public static int Find(string trainerPicName, IReadOnlyList<string> overworldNames)
	{
		if (overworldNames == null)
		{
			return -1;
		}
		string picName = Normalize(trainerPicName);
		if (Key(picName) == null)
		{
			return -1;
		}
		Dictionary<string, int> firstWithKey = new Dictionary<string, int>();
		for (int i = 0; i < overworldNames.Count; i++)
		{
			string key = Key(overworldNames[i]);
			if (key != null)
			{
				firstWithKey.TryAdd(key, i);
			}
		}
		foreach (string candidate in GetCandidates(picName))
		{
			string key2 = Key(candidate);
			if (key2 != null && firstWithKey.TryGetValue(key2, out var index))
			{
				return index;
			}
		}
		return -1;
	}

	/// <summary>For each trainer picture, the index of its overworld sprite or -1.</summary>
	public static IReadOnlyList<int> BuildMapping(IReadOnlyList<string> trainerPicNames, IReadOnlyList<string> overworldNames)
	{
		int[] results = new int[trainerPicNames.Count];
		for (int i = 0; i < results.Length; i++)
		{
			results[i] = Find(trainerPicNames[i], overworldNames);
		}
		return results;
	}

	/// <summary>The overworld sprite names that would be accepted for a picture, best first.</summary>
	public static IEnumerable<string> GetCandidates(string trainerPicName)
	{
		string name = Normalize(trainerPicName);
		if (name == null)
		{
			yield break;
		}
		if (Curated.TryGetValue(name, out string[] curated))
		{
			string[] array = curated;
			for (int i = 0; i < array.Length; i++)
			{
				yield return array[i];
			}
		}
		yield return name;
		string withoutPrefix = name;
		string[] classPrefixes = ClassPrefixes;
		foreach (string prefix in classPrefixes)
		{
			if (name.StartsWith(prefix, StringComparison.Ordinal))
			{
				withoutPrefix = name.Substring(prefix.Length);
				break;
			}
		}
		bool hasPrefix = withoutPrefix != name;
		bool hasSuffix = name.EndsWith("_FRLG", StringComparison.Ordinal);
		if (hasPrefix)
		{
			yield return withoutPrefix;
		}
		if (hasSuffix)
		{
			yield return name.Substring(0, name.Length - "_FRLG".Length);
		}
		if ((hasPrefix & hasSuffix) && withoutPrefix.EndsWith("_FRLG", StringComparison.Ordinal))
		{
			yield return withoutPrefix.Substring(0, withoutPrefix.Length - "_FRLG".Length);
		}
	}

	/// <summary>Upper case with underscores, and without the prefix that the decomp puts in front of every constant.</summary>
	private static string Normalize(string name)
	{
		if (name == null)
		{
			return null;
		}
		name = name.Trim().Trim('"').Trim()
			.ToUpperInvariant()
			.Replace(' ', '_')
			.Replace('-', '_');
		string[] ignoredNamePrefixes = IgnoredNamePrefixes;
		foreach (string prefix in ignoredNamePrefixes)
		{
			if (name.StartsWith(prefix, StringComparison.Ordinal))
			{
				name = name.Substring(prefix.Length);
			}
		}
		return name;
	}

	/// <summary>Letters and digits only, so POKEMANIAC and POKE_MANIAC are the same name. Null if there are no letters (an index is not a name).</summary>
	private static string Key(string name)
	{
		name = Normalize(name);
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}
		string key = new string(name.Where(char.IsLetterOrDigit).ToArray());
		if (!key.Any(char.IsLetter))
		{
			return null;
		}
		return key;
	}
}
