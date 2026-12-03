using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

/// <summary>
/// Works out the display names of maps ("Littleroot Town.0-9").
/// Everything that is the same for every map (the bank table, the name table, the name of a region) is looked up once,
/// so listing all of a ROM's maps (hundreds of them) doesn't do it all again for each one.
/// </summary>
public sealed class MapNameLookup
{
	private readonly int offset;

	private readonly ModelTable mapBanks;

	private readonly ModelTable names;

	private readonly Dictionary<int, ModelTable> banks = new Dictionary<int, ModelTable>();

	private readonly Dictionary<int, string> regionNames = new Dictionary<int, string>();

	public MapNameLookup(IDataModel model)
	{
		offset = (model.IsFRLG() ? 88 : 0);
		mapBanks = new ModelTable(model, model.GetTable("data.maps.banks").Start);
		names = model.GetTableModel("data.maps.names");
	}

	public string Text(int group, int map)
	{
		if (!banks.TryGetValue(group, out ModelTable bank))
		{
			bank = mapBanks[group].GetSubTable("maps");
			banks[group] = bank;
		}
		if (bank != null)
		{
			if (bank.Count > map)
			{
				ModelTable mapTable = bank[map]?.GetSubTable("map");
				if (mapTable != null)
				{
					if (mapTable[0].HasField("regionSectionID"))
					{
						int key = mapTable[0].GetValue("regionSectionID") - offset;
						if (!regionNames.TryGetValue(key, out string name))
						{
							name = ((names == null) ? string.Empty : names[key].GetStringValue("name"));
							name = BlockMapViewModel.SanitizeName(name);
							if (name.Length == 0)
							{
								name = "(unnamed)";
							}
							regionNames[key] = name;
						}
						return $"{name}.{group}-{map}";
					}
					return $"{group}-{map}";
				}
				return $"{group}-{map}";
			}
			return $"{group}-{map}";
		}
		return $"{group}-{map}";
	}
}
