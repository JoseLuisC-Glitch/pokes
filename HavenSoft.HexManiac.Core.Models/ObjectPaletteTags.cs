using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>The names of the object palette tags (the numbers that identify the entries of the overworld palette table).</summary>
public static class ObjectPaletteTags
{
	/// <summary>The tag that means 'no palette' (OBJ_EVENT_PAL_TAG_NONE).</summary>
	public const int None = 4607;

	/// <summary>A metadata list called like this has the tag as its index and the name (OBJ_EVENT_PAL_TAG_BRENDAN...) as its content.</summary>
	public const string ListName = "objectpalettetags";

	private static readonly Dictionary<int, string> Emerald = new Dictionary<int, string>
	{
		[4352] = "Brendan",
		[4353] = "Brendan reflection",
		[4354] = "Bridge reflection",
		[4355] = "NPC 1",
		[4356] = "NPC 2",
		[4357] = "NPC 3",
		[4358] = "NPC 4",
		[4359] = "NPC 1 reflection",
		[4360] = "NPC 2 reflection",
		[4361] = "NPC 3 reflection",
		[4362] = "NPC 4 reflection",
		[4363] = "Quinty Plump",
		[4364] = "Quinty Plump reflection",
		[4365] = "Truck",
		[4366] = "Vigoroth",
		[4367] = "Zigzagoon",
		[4368] = "May",
		[4369] = "May reflection",
		[4370] = "Moving box",
		[4371] = "Cable car",
		[4372] = "SS Tidal",
		[4373] = "Player underwater",
		[4374] = "Kyogre",
		[4375] = "Kyogre reflection",
		[4376] = "Groudon",
		[4377] = "Groudon reflection",
		[4378] = "Unused",
		[4379] = "Submarine shadow",
		[4380] = "Poochyena",
		[4381] = "Red Leaf",
		[4382] = "Deoxys",
		[4383] = "Birth Island stone",
		[4384] = "Ho-Oh",
		[4385] = "Lugia",
		[4386] = "Ruby/Sapphire Brendan",
		[4387] = "Ruby/Sapphire May"
	};

	/// <summary>The name of a tag, or null if nothing in the ROM's metadata (or the unedited Emerald) names it.</summary>
	public static string Name(IDataModel model, int tag)
	{
		if (model.TryGetList("objectpalettetags", out ValidationList list) && list != null)
		{
			if (tag >= 0 && tag < list.Count && !string.IsNullOrWhiteSpace(list[tag]))
			{
				return Humanize(list[tag]);
			}
			return null;
		}
		if (!IsEmerald(model))
		{
			return null;
		}
		if (!Emerald.TryGetValue(tag, out string name))
		{
			return null;
		}
		return name;
	}

	/// <summary>True for a tag whose name says it is a reflection.</summary>
	public static bool IsReflectionName(string name)
	{
		return name?.EndsWith("reflection", StringComparison.OrdinalIgnoreCase) ?? false;
	}

	private static bool IsEmerald(IDataModel model)
	{
		return model.GetGameCode().StartsWith("BPEE");
	}

	/// <summary>OBJ_EVENT_PAL_TAG_QUINTY_PLUMP_REFLECTION without its prefix becomes "Quinty Plump reflection".</summary>
	public static string Humanize(string constant)
	{
		constant = (constant ?? string.Empty).Trim();
		if (constant.StartsWith("OBJ_EVENT_PAL_TAG_", StringComparison.OrdinalIgnoreCase))
		{
			constant = constant.Substring("OBJ_EVENT_PAL_TAG_".Length);
		}
		string[] words = constant.Split(new char[2] { '_', ' ' }, StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < words.Length; i++)
		{
			string word = words[i];
			if (word.Equals("reflection", StringComparison.OrdinalIgnoreCase))
			{
				words[i] = "reflection";
			}
			else if (word.Equals("npc", StringComparison.OrdinalIgnoreCase) || word.Equals("rs", StringComparison.OrdinalIgnoreCase) || word.Equals("ss", StringComparison.OrdinalIgnoreCase))
			{
				words[i] = word.ToUpper();
			}
			else
			{
				words[i] = char.ToUpper(word[0]) + word.Substring(1).ToLower();
			}
		}
		return string.Join(" ", words);
	}
}
