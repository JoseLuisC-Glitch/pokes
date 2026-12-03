using System;
using System.Collections.Generic;
using System.Text;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The CUBE "scripts": optional gameplay systems that are always compiled into CUBE and switched on or off by one byte each.
/// The bytes live in gCubeScriptConfig (anchor cube.scripts.config, format [on.]16), the level caps in gCubeLevelCaps (anchor cube.scripts.levelcaps).
/// The HMA scripts in resources/Scripts/CUBE write those bytes; the Goto entries Scripts &gt; EXP Share / Level Cap lead to them.
///
/// A CUBE that was modified and saved with an older metadata file (.toml) does not have those anchors. RepairMissingTables finds the tables by their content
/// when the ROM is loaded, so everything above works for it too. A ROM without the tables (not a CUBE, or an older CUBE) has no scripts:
/// every lookup here is tolerant and answers "unavailable".
/// </summary>
public static class CubeScripts
{
	public const string ConfigAnchor = "cube.scripts.config";

	public const string LevelCapAnchor = "cube.scripts.levelcaps";

	public const string NewGameSpawnAnchor = "cube.newgame.spawn";

	public const string ConfigFormat = "[on.]16";

	public const string LevelCapFormat = "[capAppliesWhileFlagSet:scriptflagaliases level. padding.]10";

	public const string NewGameSpawnFormat = "[magic\"\"8 mapGroup. mapNum. x:|z y:|z shakeTruck. padding.]1";

	public const int ExpAllIndex = 0;

	public const int ExpAllPercentIndex = 1;

	public const int EvoItemsIndex = 2;

	public const int NoCharacterCustomizationIndex = 3;

	public const int RandomizerMenuIndex = 4;

	public const int LevelCapIndex = 5;

	public const int ReusableTmsIndex = 6;

	public const int ConfigLength = 16;

	public const int DefaultExpAllPercent = 20;

	public const int LevelCapCount = 10;

	public const int LevelCapLength = 4;

	public const int FirstLevelCapFlag = 2304;

	public const int NewGameSpawnLength = 16;

	public const string NewGameSpawnMagic = "CUBESPWN";

	/// <summary>Flag lists that name flags: the one of the script editor (setflag, checkflag...) and the one of the tables (such as the level cap table).</summary>
	public static readonly string[] FlagListNames = new string[2] { "scriptnamedflags", "scriptflagaliases" };

	/// <summary>The name of cap flag 1-10 (flag 0x900 + number - 1) in the flag lists, so scripts can say 'setflag FLAG_CUBE_LEVEL_CAP_3'.</summary>
	public static string LevelCapFlagName(int number)
	{
		return $"FLAG_CUBE_LEVEL_CAP_{number}";
	}

	/// <summary>Address of gCubeScriptConfig, or Pointer.NULL if this ROM has no such anchor.</summary>
	public static int ConfigAddress(IDataModel model)
	{
		if (model == null)
		{
			return -134217728;
		}
		try
		{
			int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "cube.scripts.config");
			if (address == -134217728 || address < 0 || address + 16 > model.Count)
			{
				return -134217728;
			}
			return address;
		}
		catch (Exception)
		{
			return -134217728;
		}
	}

	public static bool IsAvailable(IDataModel model)
	{
		return ConfigAddress(model) != -134217728;
	}

	/// <summary>The raw byte of a switch (0 if the ROM has no scripts).</summary>
	public static int GetByte(IDataModel model, int index)
	{
		int address = ConfigAddress(model);
		if (address != -134217728)
		{
			return model[address + index];
		}
		return 0;
	}

	public static bool IsOn(IDataModel model, int index)
	{
		return GetByte(model, index) != 0;
	}

	/// <summary>Address of the level cap table, or Pointer.NULL.</summary>
	public static int LevelCapAddress(IDataModel model)
	{
		if (model == null)
		{
			return -134217728;
		}
		try
		{
			return model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "cube.scripts.levelcaps");
		}
		catch (Exception)
		{
			return -134217728;
		}
	}

	/// <summary>
	/// True if a gCubeLevelCaps table starts at 'address': ten entries of {u16 flag, u8 level, u8 padding} whose flags are 0x900, 0x901 ... 0x909 in order.
	/// The levels and the padding are not looked at: they are the part that users edit, and the flags are specific enough.
	/// </summary>
	public static bool LooksLikeLevelCaps(IReadOnlyList<byte> data, int address)
	{
		if (address < 16 || address + 40 > data.Count)
		{
			return false;
		}
		for (int i = 0; i < 10; i++)
		{
			int flag = 2304 + i;
			if (data[address + i * 4] != (flag & 0xFF) || data[address + i * 4 + 1] != flag >> 8)
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// True if the 16 bytes at 'address' can be gCubeScriptConfig: switches (any value, nonzero means on), the EXP percentage, and reserved bytes that are 0 or 1.
	/// </summary>
	public static bool LooksLikeConfig(IReadOnlyList<byte> data, int address)
	{
		if (address < 0 || address + 16 > data.Count)
		{
			return false;
		}
		for (int i = 6; i < 16; i++)
		{
			if (data[address + i] > 1)
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// Finds gCubeLevelCaps by content. gCubeScriptConfig is the 16 bytes immediately in front of it, and has to look like one.
	/// Returns the address of the level caps (the config is 16 bytes before it), or Pointer.NULL if there is no table or more than one candidate.
	/// </summary>
	public static int FindLevelCaps(byte[] data)
	{
		int found = -134217728;
		for (int address = 16; address + 40 <= data.Length; address += 2)
		{
			if (data[address] == 0 && data[address + 1] == 9 && LooksLikeLevelCaps(data, address) && LooksLikeConfig(data, address - 16))
			{
				if (found != -134217728)
				{
					return -134217728;
				}
				found = address;
			}
		}
		return found;
	}

	/// <summary>Finds gCubeNewGameSpawn by its 8 byte magic. Pointer.NULL if the magic is missing, or is there more than once.</summary>
	public static int FindNewGameSpawn(byte[] data)
	{
		if (data == null)
		{
			return -134217728;
		}
		byte[] magic = Encoding.ASCII.GetBytes("CUBESPWN");
		int found = -134217728;
		int start = 0;
		while (start + 16 <= data.Length)
		{
			int at = ((ReadOnlySpan<byte>)data).Slice(start).IndexOf(magic);
			if (at < 0)
			{
				break;
			}
			int address = start + at;
			start = address + 1;
			if (address + 16 > data.Length)
			{
				break;
			}
			if (found != -134217728)
			{
				return -134217728;
			}
			found = address;
		}
		return found;
	}

	/// <summary>
	/// Called when a ROM is loaded. If the metadata has no anchor for the CUBE script tables (a CUBE that was modified and saved with an older .toml),
	/// finds the tables by their content and gives them the anchors, and names the flags of the level caps (FLAG_CUBE_LEVEL_CAP_1 - 10) in the flag lists.
	/// Nothing is written to the ROM and no metadata format is added: an older HMA loads a metadata file with these anchors like any other.
	/// An anchor that is already there is never touched, and an odd ROM must never fail to load because of this convenience.
	/// </summary>
	public static void RepairMissingTables(IDataModel model)
	{
		try
		{
			NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
			byte[] data = model.RawData;
			if (data == null)
			{
				return;
			}
			if (!Has("cube.scripts.config") || !Has("cube.scripts.levelcaps"))
			{
				int caps = FindLevelCaps(data);
				if (caps != -134217728)
				{
					int config = caps - 16;
					int configAnchorAt = model.GetAddressFromAnchor(noChange, -1, "cube.scripts.config");
					int capsAnchorAt = model.GetAddressFromAnchor(noChange, -1, "cube.scripts.levelcaps");
					if ((configAnchorAt == -134217728 || configAnchorAt == config) && (capsAnchorAt == -134217728 || capsAnchorAt == caps))
					{
						if (configAnchorAt == -134217728)
						{
							AddAnchor(model, "cube.scripts.config", config, "[on.]16", 16);
						}
						if (capsAnchorAt == -134217728)
						{
							AddAnchor(model, "cube.scripts.levelcaps", caps, "[capAppliesWhileFlagSet:scriptflagaliases level. padding.]10", 40);
						}
					}
				}
			}
			if (!Has("cube.newgame.spawn"))
			{
				int spawn = FindNewGameSpawn(data);
				if (spawn != -134217728)
				{
					AddAnchor(model, "cube.newgame.spawn", spawn, "[magic\"\"8 mapGroup. mapNum. x:|z y:|z shakeTruck. padding.]1", 16);
				}
			}
			int capTable = LevelCapAddress(model);
			if (capTable != -134217728 && LooksLikeLevelCaps(data, capTable))
			{
				string[] flagListNames = FlagListNames;
				foreach (string listName in flagListNames)
				{
					NameLevelCapFlags(model, listName);
				}
			}
			bool Has(string anchor)
			{
				return model.GetAddressFromAnchor(noChange, -1, anchor) != -134217728;
			}
		}
		catch (Exception)
		{
		}
	}

	private static bool AddAnchor(IDataModel model, string name, int address, string format, int length)
	{
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
		if (address < 0 || address + length > model.Count)
		{
			return false;
		}
		IFormattedRun run = model.GetNextRun(address);
		while (run.Start < address + length)
		{
			if (run.Start + run.Length > address && (!(run is NoInfoRun) || !string.IsNullOrEmpty(model.GetAnchorFromAddress(-1, run.Start))))
			{
				return false;
			}
			run = model.GetNextRun(Math.Max(run.Start + run.Length, run.Start + 1));
		}
		ErrorInfo error = PokemonModel.ApplyAnchor(model, noChange, address, "^" + name + format, allowAnchorOverwrite: true);
		if (error.HasError && !error.IsWarning)
		{
			return false;
		}
		return model.GetAddressFromAnchor(noChange, -1, name) == address;
	}

	private static void NameLevelCapFlags(IDataModel model, string listName)
	{
		if (!model.TryGetList(listName, out ValidationList list))
		{
			return;
		}
		List<string> names = new List<string>(list);
		bool changed = false;
		for (int i = 0; i < 10; i++)
		{
			int flag = 2304 + i;
			while (names.Count <= flag)
			{
				names.Add(null);
			}
			string current = names[flag];
			string wanted = LevelCapFlagName(i + 1);
			if (!(current == wanted) && (string.IsNullOrWhiteSpace(current) || current == flag.ToString() || Flags.IsFreeName(current)))
			{
				names[flag] = wanted;
				changed = true;
			}
		}
		if (changed)
		{
			model.SetList(new NoDataChangeDeltaModel(), listName, names, list.Comments ?? new Dictionary<int, string>(), list.StoredHash);
		}
	}
}
