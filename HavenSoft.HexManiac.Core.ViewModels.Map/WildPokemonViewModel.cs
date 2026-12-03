using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class WildPokemonViewModel : ViewModelCore
{
	private const string Grass = "grass";

	private const string Surf = "surf";

	private const string Tree = "tree";

	private const string Fish = "fish";

	private const string Hidden = "hidden";

	private static readonly string[] Terrains = new string[5] { "grass", "surf", "tree", "fish", "hidden" };

	private static readonly string[] TimeKeys = new string[4] { "morning", "day", "evening", "night" };

	private static readonly string[] TimeNames = new string[4] { "Morning", "Day", "Evening", "Night" };

	private readonly IEditableViewPort viewPort;

	private readonly IDataModel model;

	private readonly Func<ModelDelta> tokenFactory;

	private readonly MapTutorialsViewModel tutorials;

	private readonly int bank;

	private readonly int map;

	private bool? hasTimesOfDay;

	private int selectedTimeOfDay;

	private int wildDataIndex = int.MinValue;

	private bool showWildData;

	private string wildText;

	private StubCommand gotoWildData;

	/// <summary>
	/// CUBE (pokeemerald-expansion with Overworld Wild Encounters): one bit per map, set = no overworld wild Pokemon on that map
	/// (random grass/cave/surf battles instead). Byte [group * 32 + map / 8], bit (map % 8). All zero = overworld Pokemon everywhere.
	/// ROMs/TOMLs without this anchor don't show the checkbox.
	/// </summary>
	public const string OverworldTableName = "data.maps.wild.overworld";

	public const int OverworldGroups = 256;

	public const int OverworldBytesPerGroup = 32;

	private StubCommand gotoGrass;

	private StubCommand gotoTree;

	private StubCommand gotoFishing;

	private StubCommand gotoSurf;

	private StubCommand gotoHidden;

	/// <summary>True for the pokeemerald-expansion, where every terrain has a separate table for morning/day/evening/night.</summary>
	public bool HasTimesOfDay
	{
		get
		{
			if (!hasTimesOfDay.HasValue)
			{
				hasTimesOfDay = model.GetTable("data.pokemon.wild")?.ElementContent.Any((ArrayRunElementSegment segment) => segment.Name == TimeKeys[0] + "Grass") ?? false;
			}
			return hasTimesOfDay.Value;
		}
	}

	public IReadOnlyList<string> TimeOfDayOptions => TimeNames;

	public bool IsMorning
	{
		get
		{
			return selectedTimeOfDay == 0;
		}
		set
		{
			if (value)
			{
				SelectedTimeOfDay = 0;
			}
		}
	}

	public bool IsDay
	{
		get
		{
			return selectedTimeOfDay == 1;
		}
		set
		{
			if (value)
			{
				SelectedTimeOfDay = 1;
			}
		}
	}

	public bool IsEvening
	{
		get
		{
			return selectedTimeOfDay == 2;
		}
		set
		{
			if (value)
			{
				SelectedTimeOfDay = 2;
			}
		}
	}

	public bool IsNight
	{
		get
		{
			return selectedTimeOfDay == 3;
		}
		set
		{
			if (value)
			{
				SelectedTimeOfDay = 3;
			}
		}
	}

	public int SelectedTimeOfDay
	{
		get
		{
			return selectedTimeOfDay;
		}
		set
		{
			value = value.LimitToRange(0, TimeKeys.Length - 1);
			if (selectedTimeOfDay != value)
			{
				selectedTimeOfDay = value;
				NotifyPropertiesChanged("SelectedTimeOfDay", "IsMorning", "IsDay", "IsEvening", "IsNight", "GrassExists", "SurfExists", "TreeExists", "FishingExists", "HiddenExists");
			}
		}
	}

	public bool HasWildData
	{
		get
		{
			if (wildDataIndex == int.MinValue)
			{
				wildDataIndex = FindWildData();
			}
			return wildDataIndex != -1;
		}
	}

	public bool ShowWildData
	{
		get
		{
			return showWildData;
		}
		set
		{
			Set(ref showWildData, value, "ShowWildData");
			if (!showWildData || HasWildData)
			{
				return;
			}
			ModelDelta token = tokenFactory();
			ITableRun wildTable = model.GetTable("data.pokemon.wild");
			if (wildTable == null)
			{
				return;
			}
			int originalStart = wildTable.Start;
			wildTable = model.RelocateForExpansion(token, wildTable, wildTable.Length + wildTable.ElementLength);
			wildTable = wildTable.Append(token, 1);
			model.ObserveRunWritten(token, wildTable);
			ModelArrayElement element = new ModelArrayElement(model, wildTable.Start, wildTable.ElementCount - 1, tokenFactory, wildTable);
			element.SetValue("bank", bank);
			element.SetValue("map", map);
			foreach (ArrayRunElementSegment segment in wildTable.ElementContent)
			{
				if (segment.Type == ElementContentType.Pointer)
				{
					element.SetAddress(segment.Name, -134217728);
				}
				else if (segment.Name != "bank" && segment.Name != "map")
				{
					for (int i = 0; i < segment.Length; i++)
					{
						token.ChangeData(model, element.Start + SegmentOffset(wildTable, segment) + i, 0);
					}
				}
			}
			wildDataIndex = wildTable.ElementCount - 1;
			if (wildTable.Start != originalStart)
			{
				InformRepoint(new DataMovedEventArgs("Wild", wildTable.Start));
			}
			wildText = null;
			NotifyPropertiesChanged("HasWildData", "WildSummary");
			NotifyExistsChanged();
			viewPort.ChangeHistory.ChangeCompleted();
		}
	}

	public string WildSummary
	{
		get
		{
			if (wildText != null)
			{
				return wildText;
			}
			if (wildDataIndex == int.MinValue)
			{
				wildDataIndex = FindWildData();
			}
			StringBuilder text = new StringBuilder();
			if (wildDataIndex < 0)
			{
				return text.ToString();
			}
			ModelArrayElement wild = model.GetTableModel("data.pokemon.wild")[wildDataIndex];
			string[] terrains = Terrains;
			foreach (string terrain in terrains)
			{
				if (!TerrainSupported(terrain))
				{
					continue;
				}
				if (!HasTimesOfDay)
				{
					BuildWildTooltip(text, wild, FieldName(terrain, 0), terrain);
					continue;
				}
				List<(int, List<int>)> groups = new List<(int, List<int>)>();
				int morning = (wild.HasField(FieldName(terrain, 0)) ? wild.GetAddress(FieldName(terrain, 0)) : (-134217728));
				for (int time = 0; time < TimeKeys.Length; time++)
				{
					string field2 = FieldName(terrain, time);
					if (!wild.HasField(field2))
					{
						continue;
					}
					int address = wild.GetAddress(field2);
					if (address == -134217728)
					{
						address = morning;
					}
					if (address != -134217728)
					{
						int group = groups.FindIndex(((int address, List<int> times) g) => g.address == address);
						if (group == -1)
						{
							groups.Add((address, new List<int> { time }));
						}
						else
						{
							groups[group].Item2.Add(time);
						}
					}
				}
				foreach (var group2 in groups)
				{
					string times = ((group2.Item2.Count == TimeKeys.Length) ? string.Empty : (" (" + string.Join("/", group2.Item2.Select((int num) => TimeNames[num].ToLower())) + ")"));
					BuildWildTooltip(text, wild, FieldName(terrain, group2.Item2[0]), terrain + times);
				}
			}
			wildText = text.TrimEnd().ToString();
			if (string.IsNullOrWhiteSpace(wildText))
			{
				wildText = "No Wild Pokemon (yet!)";
			}
			return wildText;
		}
	}

	public ICommand GotoWildData => StubCommand(ref gotoWildData, () =>
	{
		ITableRun table = model.GetTable("data.pokemon.wild");
		if (table != null && HasWildData)
		{
			viewPort.Goto.Execute(table.Start + table.ElementLength * wildDataIndex);
			tutorials.Complete(Tutorial.ToolbarButton_GotoWildData);
		}
	}, () => model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "data.pokemon.wild") != -134217728);

	/// <summary>Address of the byte holding this map's bit, or -1 when the ROM has no (valid) overworld table.</summary>
	private int OverworldByteAddress
	{
		get
		{
			if (bank < 0 || bank >= 256 || map < 0 || map >= 256)
			{
				return -1;
			}
			int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "data.maps.wild.overworld");
			if (address < 0 || address >= model.Count)
			{
				return -1;
			}
			IFormattedRun run = model.GetNextRun(address);
			if (run.Start != address || run.Length < 8192)
			{
				return -1;
			}
			if (address + 8192 > model.Count)
			{
				return -1;
			}
			return address + bank * 32 + map / 8;
		}
	}

	public bool HasOverworldWildPokemonOption => OverworldByteAddress >= 0;

	/// <summary>Checked (the default) = wild Pokemon walk around in the overworld and only touching one starts a battle.</summary>
	public bool OverworldWildPokemon
	{
		get
		{
			int address = OverworldByteAddress;
			if (address < 0)
			{
				return true;
			}
			return (model[address] & (1 << map % 8)) == 0;
		}
		set
		{
			int address = OverworldByteAddress;
			if (address >= 0 && value != OverworldWildPokemon)
			{
				int bit = 1 << map % 8;
				byte original = model[address];
				byte updated = (byte)(value ? (original & ~bit) : (original | bit));
				tokenFactory().ChangeData(model, address, updated);
				viewPort.ChangeHistory.ChangeCompleted();
				NotifyPropertyChanged("OverworldWildPokemon");
			}
		}
	}

	public bool GrassExists => Exists("grass");

	public ICommand GotoGrass => StubCommand(ref gotoGrass, () =>
	{
		GotoData("grass");
	});

	public bool SurfExists => Exists("surf");

	public ICommand GotoSurf => StubCommand(ref gotoSurf, () =>
	{
		GotoData("surf");
	});

	public bool TreeExists => Exists("tree");

	public ICommand GotoTree => StubCommand(ref gotoTree, () =>
	{
		GotoData("tree");
	});

	public bool FishingExists => Exists("fish");

	public ICommand GotoFishing => StubCommand(ref gotoFishing, () =>
	{
		GotoData("fish");
	});

	/// <summary>Hidden (special) encounters only exist in the expansion.</summary>
	public bool HasHidden
	{
		get
		{
			if (HasTimesOfDay)
			{
				return TerrainSupported("hidden");
			}
			return false;
		}
	}

	public bool HiddenExists => Exists("hidden");

	public ICommand GotoHidden => StubCommand(ref gotoHidden, () =>
	{
		GotoData("hidden");
	});

	public WildPokemonViewModel(IEditableViewPort viewPort, MapTutorialsViewModel tutorials, int group, int map)
	{
		IEditableViewPort editableViewPort = viewPort;
		Func<ModelDelta> func = () => viewPort.ChangeHistory.CurrentChange;
		this.viewPort = editableViewPort;
		tokenFactory = func;
		IDataModel dataModel = viewPort.Model;
		model = dataModel;
		this.tutorials = tutorials;
		bank = group;
		this.map = map;
	}

	private string FieldName(string terrain, int timeOfDay)
	{
		if (!HasTimesOfDay)
		{
			return terrain;
		}
		return TimeKeys[timeOfDay] + char.ToUpperInvariant(terrain[0]) + terrain.Substring(1);
	}

	private bool TerrainSupported(string terrain)
	{
		ITableRun table = model.GetTable("data.pokemon.wild");
		if (table == null)
		{
			return false;
		}
		string name = FieldName(terrain, 0);
		return table.ElementContent.Any((ArrayRunElementSegment segment) => segment.Name == name);
	}

	private int FindWildData()
	{
		ModelTable wildData = model.GetTableModel("data.pokemon.wild");
		if (wildData == null)
		{
			return -1;
		}
		for (int i = 0; i < wildData.Count; i++)
		{
			int bank = wildData[i].GetValue("bank");
			int map = wildData[i].GetValue("map");
			if (this.bank == bank && this.map == map)
			{
				return i;
			}
		}
		return -1;
	}

	private static int SegmentOffset(ITableRun table, ArrayRunElementSegment target)
	{
		int offset = 0;
		foreach (ArrayRunElementSegment segment in table.ElementContent)
		{
			if (segment == target)
			{
				return offset;
			}
			offset += segment.Length;
		}
		return offset;
	}

	private static bool BuildWildTooltip(StringBuilder text, ModelArrayElement wild, string field, string heading)
	{
		ModelTable terrain = wild.GetSubTable(field);
		if (terrain == null || terrain.Count == 0)
		{
			return false;
		}
		ModelTable list = terrain[0].GetSubTable("list");
		if (list == null)
		{
			return false;
		}
		text.Append(heading);
		text.AppendLine(":");
		if (field.EndsWith("fish", StringComparison.OrdinalIgnoreCase))
		{
			text.Append("old rod: ");
			AppendHistogram(text, list.Take(2), "species");
			text.AppendLine();
			text.Append("good rod: ");
			AppendHistogram(text, list.Skip(2).Take(3), "species");
			text.AppendLine();
			text.Append("super rod: ");
			AppendHistogram(text, list.Skip(5), "species");
		}
		else
		{
			AppendHistogram(text, list, "species");
		}
		text.AppendLine();
		text.AppendLine();
		return true;
	}

	private static void AppendHistogram(StringBuilder text, IEnumerable<ModelArrayElement> elements, string fieldName)
	{
		Dictionary<string, int> histogram = elements.Select((ModelArrayElement element) => element.GetEnumValue(fieldName)).ToHistogram();
		text.AppendJoin(", ", histogram.Keys.Select((string key) => (histogram[key] != 1) ? $"{key} x{histogram[key]}" : key));
	}

	private void NotifyExistsChanged()
	{
		NotifyPropertiesChanged("GrassExists", "SurfExists", "TreeExists", "FishingExists", "HiddenExists");
	}

	private bool Exists(string terrain)
	{
		if (wildDataIndex == int.MinValue)
		{
			wildDataIndex = FindWildData();
		}
		if (wildDataIndex == -1)
		{
			return false;
		}
		ModelArrayElement wild = model.GetTableModel("data.pokemon.wild")[wildDataIndex];
		string field = FieldName(terrain, selectedTimeOfDay);
		if (!wild.HasField(field))
		{
			return false;
		}
		return wild.GetAddress(field) != -134217728;
	}

	private (int rate, byte minLevel, byte maxLevel, string species, int fallbackSpecies, int count) Defaults(string terrain)
	{
		bool frlg = model.IsFRLG();
		return terrain switch
		{
			"grass" => (rate: 20, minLevel: (byte)2, maxLevel: (byte)3, species: frlg ? "RATTATA" : "ZIGZAGOON", fallbackSpecies: frlg ? 19 : (HasTimesOfDay ? 263 : 288), count: 12), 
			"surf" => (rate: 4, minLevel: (byte)5, maxLevel: (byte)35, species: "TENTACOOL", fallbackSpecies: 72, count: 5), 
			"tree" => (rate: 20, minLevel: (byte)10, maxLevel: (byte)15, species: "GEODUDE", fallbackSpecies: 74, count: 5), 
			"fish" => (rate: 30, minLevel: (byte)5, maxLevel: (byte)10, species: "MAGIKARP", fallbackSpecies: 129, count: 10), 
			_ => (rate: 10, minLevel: (byte)5, maxLevel: (byte)10, species: frlg ? "RATTATA" : "ZIGZAGOON", fallbackSpecies: frlg ? 19 : 263, count: 3), 
		};
	}

	private int FindSpecies(string name, int fallback)
	{
		IReadOnlyList<string> options = model.GetOptions(HardcodeTablesModel.GetSpeciesNameTable(model));
		if (options == null)
		{
			return fallback;
		}
		for (int i = 0; i < options.Count; i++)
		{
			if (string.Equals(options[i]?.Trim('"'), name, StringComparison.OrdinalIgnoreCase))
			{
				return i;
			}
		}
		return fallback;
	}

	private void GotoData(string terrain)
	{
		if (wildDataIndex == int.MinValue)
		{
			wildDataIndex = FindWildData();
		}
		if (wildDataIndex == -1)
		{
			return;
		}
		ModelArrayElement wild = model.GetTableModel("data.pokemon.wild", tokenFactory)[wildDataIndex];
		string field = FieldName(terrain, selectedTimeOfDay);
		if (!wild.HasField(field))
		{
			return;
		}
		int address = wild.GetAddress(field);
		tutorials.Complete(Tutorial.ToolbarButton_GotoWildData);
		ShowWildData = false;
		if (address != -134217728)
		{
			viewPort.Goto.Execute(address);
			return;
		}
		(int rate, byte minLevel, byte maxLevel, string species, int fallbackSpecies, int count) tuple = Defaults(terrain);
		int rate = tuple.rate;
		byte minLevel = tuple.minLevel;
		byte maxLevel = tuple.maxLevel;
		string speciesName = tuple.species;
		int fallbackSpecies = tuple.fallbackSpecies;
		int count = tuple.count;
		int subtableStart = model.FindFreeSpace(model.FreeSpaceStart, 8 + 4 * count);
		if (subtableStart < 0)
		{
			viewPort.RaiseError("Could not find free space for the new wild data.");
			return;
		}
		int dataStart = subtableStart + 8;
		ModelDelta token = tokenFactory();
		int source = FindOtherTimeOfDay(wild, terrain, count);
		if (source != -134217728)
		{
			int sourceList = model.ReadPointer(source + 4);
			model.WriteMultiByteValue(subtableStart, 4, token, model.ReadMultiByteValue(source, 4));
			model.WritePointer(token, subtableStart + 4, dataStart);
			for (int i = 0; i < count * 4; i++)
			{
				token.ChangeData(model, dataStart + i, model[sourceList + i]);
			}
		}
		else
		{
			int species = FindSpecies(speciesName, fallbackSpecies);
			model.WriteMultiByteValue(subtableStart, 4, token, rate);
			model.WritePointer(token, subtableStart + 4, dataStart);
			for (int j = 0; j < count; j++)
			{
				token.ChangeData(model, dataStart + j * 4, minLevel);
				token.ChangeData(model, dataStart + j * 4 + 1, maxLevel);
				model.WriteMultiByteValue(dataStart + j * 4 + 2, 2, token, species);
			}
		}
		wild.SetAddress(field, subtableStart);
		viewPort.Goto.Execute(subtableStart);
		string when = (HasTimesOfDay ? (" (" + TimeNames[selectedTimeOfDay].ToLower() + ")") : string.Empty);
		viewPort.RaiseMessage($"New {terrain}{when} data was added at {subtableStart:X6}.");
		wildText = null;
		NotifyPropertiesChanged("WildSummary");
		NotifyExistsChanged();
	}

	/// <summary>Finds the address of an existing, readable table for this terrain at another time of day.</summary>
	private int FindOtherTimeOfDay(ModelArrayElement wild, string terrain, int count)
	{
		if (!HasTimesOfDay)
		{
			return -134217728;
		}
		for (int time = 0; time < TimeKeys.Length; time++)
		{
			if (time == selectedTimeOfDay)
			{
				continue;
			}
			string field = FieldName(terrain, time);
			if (!wild.HasField(field))
			{
				continue;
			}
			int address = wild.GetAddress(field);
			if (address >= 0 && address + 8 <= model.Count)
			{
				int list = model.ReadPointer(address + 4);
				if (list >= 0 && list + count * 4 <= model.Count)
				{
					return address;
				}
			}
		}
		return -134217728;
	}

	public void ClearCache()
	{
		wildDataIndex = int.MinValue;
		wildText = null;
		hasTimesOfDay = null;
		NotifyPropertiesChanged("HasWildData", "WildSummary", "HasTimesOfDay", "HasHidden", "HasOverworldWildPokemonOption", "OverworldWildPokemon");
		NotifyExistsChanged();
	}

	private void InformRepoint(DataMovedEventArgs e)
	{
		viewPort.RaiseMessage($"{e.Type} data was moved to {e.Address:X6}.");
	}
}
