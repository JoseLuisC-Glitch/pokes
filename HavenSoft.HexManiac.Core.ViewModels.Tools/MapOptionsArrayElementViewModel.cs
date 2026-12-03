using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class MapOptionsArrayElementViewModel : ViewModelCore, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private record MapUse(int Bank, int Map, IEventModel Event);

	private readonly IWorkDispatcher dispatcher;

	private readonly MapEditorViewModel mapEditor;

	private readonly string tableName;

	private readonly int index;

	private bool visible;

	private string theme;

	private int zIndex;

	private bool cancel;

	private bool showPreviews;

	public bool Visible
	{
		get
		{
			return visible;
		}
		set
		{
			Set(ref visible, value, "Visible");
		}
	}

	public string Theme
	{
		get
		{
			return theme;
		}
		set
		{
			Set(ref theme, value, "Theme");
		}
	}

	public bool IsInError => false;

	public string ErrorText => string.Empty;

	public int ZIndex
	{
		get
		{
			return zIndex;
		}
		set
		{
			Set(ref zIndex, value, "ZIndex");
		}
	}

	public bool ShowPreviews
	{
		get
		{
			return showPreviews;
		}
		set
		{
			Set(ref showPreviews, value, "ShowPreviews");
		}
	}

	public ObservableCollection<GotoMapButton> MapPreviews { get; } = new ObservableCollection<GotoMapButton>();

	public event EventHandler DataChanged;

	public event EventHandler DataSelected;

	public bool TryCopy(IArrayElementViewModel other)
	{
		cancel = true;
		return false;
	}

	public MapOptionsArrayElementViewModel(IWorkDispatcher dispatcher, IDelayWorkTimer timer, MapEditorViewModel mapEditor, string tableName, int index)
	{
		this.dispatcher = dispatcher;
		this.mapEditor = mapEditor;
		this.tableName = tableName;
		this.index = index;
		timer.DelayCall(TimeSpan.FromSeconds(0.5), Load);
	}

	private void Load()
	{
		dispatcher.RunBackgroundWork(() =>
		{
			try
			{
				foreach (GotoMapButton button in (tableName == "graphics.overworld.sprites") ? FindOverworldUses() : FindObjectUses())
				{
					if (cancel)
					{
						break;
					}
					dispatcher.BlockOnUIWork(() =>
					{
						if (!cancel)
						{
							Visible = true;
							MapPreviews.Add(button);
						}
					});
				}
			}
			catch (Exception)
			{
			}
		});
	}

	private IEnumerable<GotoMapButton> FindOverworldUses()
	{
		IDataModel model = mapEditor.ViewPort.Model;
		if (!model.CurrentCacheScope.GetOrAdd("map-usage-overworld", () => BuildOverworldUseIndex(model)).TryGetValue(index, out List<MapUse> matches))
		{
			yield break;
		}
		foreach (MapUse use in matches)
		{
			if (!cancel)
			{
				yield return new GotoMapButton(mapEditor, this, use.Bank, use.Map, use.Event);
				continue;
			}
			yield break;
		}
	}

	private IEnumerable<GotoMapButton> FindObjectUses()
	{
		IDataModel model = mapEditor.ViewPort.Model;
		ScriptParser parser = mapEditor.ViewPort.Tools.CodeTool.ScriptParser;
		if (!model.CurrentCacheScope.GetOrAdd("map-usage:" + tableName, () => BuildObjectUseIndex(model, parser, tableName)).TryGetValue(index, out List<MapUse> matches))
		{
			yield break;
		}
		foreach (MapUse use in matches)
		{
			if (!cancel)
			{
				yield return new GotoMapButton(mapEditor, this, use.Bank, use.Map, use.Event);
				continue;
			}
			yield break;
		}
	}

	/// <summary>
	/// Searching every event script in every map is expensive.
	/// Instead of searching again for each table element, find the uses of every element in one pass.
	/// The results are cached until the model data changes, so stepping through a table doesn't repeat the search.
	/// </summary>
	private static IReadOnlyDictionary<int, List<MapUse>> BuildObjectUseIndex(IDataModel model, ScriptParser parser, string tableName)
	{
		Dictionary<int, List<MapUse>> results = new Dictionary<int, List<MapUse>>();
		List<IScriptLine> lines = parser.DependsOn(tableName).ToList();
		List<byte> filter = new List<byte>();
		foreach (IScriptLine line in lines)
		{
			if (line is MacroScriptLine macro && macro.Args[0] is SilentMatchArg silent)
			{
				filter.Add(silent.ExpectedValue);
			}
			if (line is ScriptLine)
			{
				filter.Add(line.LineCode[0]);
			}
		}
		byte[] filterArray = filter.ToArray();
		bool isItemTable = tableName == "data.items.stats";
		bool isMapNameTable = tableName == "data.maps.names";
		bool checkScripts = lines.Count > 0;
		AllMapsModel allMaps = AllMapsModel.Create(model);
		for (int bankIndex = 0; bankIndex < allMaps.Count; bankIndex++)
		{
			MapBankModel bank = allMaps[bankIndex];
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
				bool validPreview = map.Layout.Width.InRange(1, 256) && map.Layout.Height.InRange(1, 256);
				if (checkScripts & validPreview)
				{
					HavenSoft.HexManiac.Core.Models.Map.EventGroupModel events = map.Events;
					if ((object)events != null)
					{
						foreach (IScriptEventModel ev in events.Objects.Concat<IScriptEventModel>(events.Scripts))
						{
							if (ev is SignpostEventModel { HasScript: false })
							{
								continue;
							}
							List<int> valuesForEvent = new List<int>();
							foreach (ScriptSpot spot in Flags.GetAllScriptSpots(model, parser, new int[1] { ev.ScriptAddress }, filterArray))
							{
								int check = spot.Address + spot.Line.LineCode.Count;
								foreach (IScriptArg arg in spot.Line.Args)
								{
									int length = arg.Length(model, check);
									if (arg.EnumTableName == tableName)
									{
										int value = model.ReadMultiByteValue(check, length);
										if (!valuesForEvent.Contains(value))
										{
											valuesForEvent.Add(value);
										}
									}
									check += length;
								}
							}
							foreach (int item in valuesForEvent)
							{
								AddUse(item, new MapUse(bankIndex, mapIndex, ev));
							}
						}
					}
				}
				if (isItemTable & validPreview)
				{
					HavenSoft.HexManiac.Core.Models.Map.EventGroupModel signEvents = map.Events;
					if ((object)signEvents != null)
					{
						foreach (SignpostEventModel ev2 in signEvents.Signposts)
						{
							if (ev2.IsHiddenItem)
							{
								AddUse(ev2.ItemValue, new MapUse(bankIndex, mapIndex, ev2));
							}
						}
						continue;
					}
				}
				if (isMapNameTable)
				{
					AddUse(map.NameIndex, new MapUse(bankIndex, mapIndex, null));
				}
			}
		}
		return results;
		void AddUse(int key, MapUse use)
		{
			if (!results.TryGetValue(key, out List<MapUse> list))
			{
				list = (results[key] = new List<MapUse>());
			}
			list.Add(use);
		}
	}

	private static IReadOnlyDictionary<int, List<MapUse>> BuildOverworldUseIndex(IDataModel model)
	{
		Dictionary<int, List<MapUse>> results = new Dictionary<int, List<MapUse>>();
		AllMapsModel allMaps = AllMapsModel.Create(model);
		for (int bankIndex = 0; bankIndex < allMaps.Count; bankIndex++)
		{
			MapBankModel bank = allMaps[bankIndex];
			if (bank == null)
			{
				continue;
			}
			for (int mapIndex = 0; mapIndex < bank.Count; mapIndex++)
			{
				MapModel map = bank[mapIndex];
				if ((object)map == null)
				{
					continue;
				}
				HavenSoft.HexManiac.Core.Models.Map.EventGroupModel events = map.Events;
				if ((object)events == null || !map.Layout.Width.InRange(1, 256) || !map.Layout.Height.InRange(1, 256))
				{
					continue;
				}
				foreach (ObjectEventModel ev in events.Objects)
				{
					if (!results.TryGetValue(ev.Graphics, out var list))
					{
						list = (results[ev.Graphics] = new List<MapUse>());
					}
					list.Add(new MapUse(bankIndex, mapIndex, ev));
				}
			}
		}
		return results;
	}
}
