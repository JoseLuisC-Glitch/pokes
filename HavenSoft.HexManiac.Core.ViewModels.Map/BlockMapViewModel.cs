using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class BlockMapViewModel : ViewModelCore, IPixelViewModel, INotifyPropertyChanged
{
	private record WaveSpot(Point CollapsedPoint, WaveCell CellBeforeCollapse);

	private record CollapseAttempt(WaveSpot SpotToCollapse, int ChosenCollapse, List<WaveSpot> NeighborsBeforeCollapse)
	{
		public int AttemptCount { get; set; }
	}

	/// <summary>
	/// Building the event view models is expensive (each object event inspects its script, trainer data, etc).
	/// The event list is requested constantly (every time the mouse moves to a new tile, every click, every redraw),
	/// so reuse the same event view models until the model data actually changes.
	/// The model's cache scope is replaced whenever any data in the model is written, so it works as a version stamp.
	/// </summary>
	private sealed record EventGroupCache(ModelCacheScope Version, EventGroupModel Events);

	private readonly Format format;

	private readonly IFileSystem fileSystem;

	private readonly MapTutorialsViewModel tutorials;

	private readonly IEditableViewPort viewPort;

	private readonly IDataModel model;

	private readonly EventTemplate eventTemplate;

	private readonly Func<ModelDelta> tokenFactory;

	private readonly int group;

	private readonly int map;

	private int zIndex;

	private IEventViewModel selectedEvent;

	private bool movingEvent;

	private MapHeaderViewModel header;

	private short transparent;

	private int pixelWidth;

	private int pixelHeight;

	private readonly object pixelWriteLock = new object();

	private short[] pixelData;

	private int renderedGridOpacity = 40;

	private double spriteScale = 1.0;

	private bool isSelected;

	private int topEdge;

	private int leftEdge;

	private ImageLocation hoverPoint = new ImageLocation(0.0, 0.0);

	private bool showBeneath;

	private MapDisplayOptions showEvents;

	private IPixelViewModel blockPixels;

	private int collisionHighlight = -1;

	private short[][] palettes;

	private int[][,] tiles;

	private byte[][] blocks;

	private byte[][] blockAttributes;

	private readonly List<IPixelViewModel> blockRenders = new List<IPixelViewModel>();

	private IReadOnlyList<IEventViewModel> eventRenders;

	private bool includeBorders = true;

	private IPixelViewModel borderBlock;

	private ObservableCollection<string> availableNames;

	private ObservableCollection<string> sortedAvailableNames;

	private ObservableCollection<JumpMapInfo> layoutUseCache;

	private BlockEditor blockEditor;

	private BorderEditor borderEditor;

	private MapRepointer mapRepointer;

	private MapScriptCollection mapScriptCollection;

	private WildPokemonViewModel wildPokemon;

	private SurfConnectionViewModel surfConnection;

	private BerryInfo berryInfo;

	private int lastDrawVal;

	private int lastDrawX;

	private int lastDrawY;

	private bool[,] current9gridInteractionMap;

	private int[,]? innerCornersFor9Grid;

	private const int SizeX = 7;

	private const int SizeY = 7;

	private CancellationTokenSource? waveFunctionActive;

	public const int DefaultCollisionGridOpacity = 40;

	private static int collisionGridOpacity = 40;

	public const int BlocksPerRow = 8;

	private IPixelViewModel defaultOverworldSprite;

	private IReadOnlyList<IPixelViewModel> allOverworldSprites;

	private EventGroupCache eventGroupCache;

	private List<int>[]? dynamicOverworldSprites;

	private int PrimaryTiles { get; }

	private int PrimaryBlocks { get; }

	private int TotalBlocks => 1024;

	private int PrimaryPalettes { get; }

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

	public IEditableViewPort ViewPort => viewPort;

	public IEventViewModel SelectedEvent
	{
		get
		{
			return selectedEvent;
		}
		set
		{
			IEventViewModel oldValue = selectedEvent;
			selectedEvent = value;
			NotifyPropertyChanged("SelectedEvent");
			HandleSelectedEventChanged(oldValue);
		}
	}

	public ObservableCollection<EventSelector> EventSelectors { get; } = new ObservableCollection<EventSelector>();

	private static int MapSizeLimit => 10240;

	public int MapID => group * 1000 + map;

	public MapHeaderViewModel Header
	{
		get
		{
			if (header == null)
			{
				header = new MapHeaderViewModel(GetMapModel(), format, tokenFactory);
				header.Bind("PrimaryIndex", (MapHeaderViewModel sender, PropertyChangedEventArgs e) =>
				{
					ClearCaches();
				});
				header.Bind("SecondaryIndex", (MapHeaderViewModel sender, PropertyChangedEventArgs e) =>
				{
					ClearCaches();
				});
			}
			return header;
		}
	}

	public bool IsValidMap => GetMapModel() != null;

	public short Transparent
	{
		get
		{
			return transparent;
		}
		private set
		{
			Set(ref transparent, value, "Transparent");
		}
	}

	public int PixelWidth
	{
		get
		{
			return pixelWidth;
		}
		private set
		{
			Set(ref pixelWidth, value, "PixelWidth");
		}
	}

	public int PixelHeight
	{
		get
		{
			return pixelHeight;
		}
		private set
		{
			Set(ref pixelHeight, value, "PixelHeight");
		}
	}

	public short[] PixelData
	{
		get
		{
			lock (pixelWriteLock)
			{
				if (pixelData == null || renderedGridOpacity != CollisionGridOpacity)
				{
					FillMapPixelData();
				}
				return pixelData;
			}
		}
	}

	public double SpriteScale
	{
		get
		{
			return spriteScale;
		}
		set
		{
			Set(ref spriteScale, value, (double old) =>
			{
				UpdateEdgesFromScale(old, old * (double)pixelWidth / 2.0, old * (double)pixelHeight / 2.0);
			}, "SpriteScale");
		}
	}

	public bool IsSelected
	{
		get
		{
			return isSelected;
		}
		set
		{
			Set(ref isSelected, value, (bool old) =>
			{
				ClearPixelCache();
			}, "IsSelected");
		}
	}

	public int TopEdge
	{
		get
		{
			return topEdge;
		}
		set
		{
			Set(ref topEdge, value, "TopEdge");
		}
	}

	public int LeftEdge
	{
		get
		{
			return leftEdge;
		}
		set
		{
			Set(ref leftEdge, value, "LeftEdge");
		}
	}

	public int BottomEdge => topEdge + (int)((double)PixelHeight * SpriteScale);

	public int RightEdge => leftEdge + (int)((double)PixelWidth * SpriteScale);

	public ImageLocation HoverPoint
	{
		get
		{
			return hoverPoint;
		}
		set
		{
			hoverPoint = value;
			NotifyPropertyChanged("HoverPoint");
		}
	}

	public double WidthRatio => 80.0 / (double)PixelWidth / Math.Min(1.0, SpriteScale);

	public double HeightRatio => 80.0 / (double)PixelHeight / Math.Min(1.0, SpriteScale);

	public bool ShowBeneath
	{
		get
		{
			return showBeneath;
		}
		set
		{
			Set(ref showBeneath, value, (bool old) =>
			{
				NotifyPropertiesChanged("WidthRatio", "HeightRatio");
				tutorials.Complete(Tutorial.SpaceBar_ShowBeneath);
			}, "ShowBeneath");
		}
	}

	public MapDisplayOptions ShowEvents
	{
		get
		{
			return showEvents;
		}
		set
		{
			SetEnum(ref showEvents, value, (MapDisplayOptions old) =>
			{
				ClearPixelCache();
			}, "ShowEvents");
		}
	}

	public IPixelViewModel BlockPixels
	{
		get
		{
			if (blockPixels == null)
			{
				FillBlockPixelData();
			}
			return blockPixels;
		}
	}

	public int CollisionHighlight
	{
		get
		{
			return collisionHighlight;
		}
		set
		{
			Set(ref collisionHighlight, value, (int old) =>
			{
				ClearPixelCache();
			}, "CollisionHighlight");
		}
	}

	public IReadOnlyList<IPixelViewModel> BlockRenders
	{
		get
		{
			lock (blockRenders)
			{
				if (blockRenders.Count == 0)
				{
					RefreshBlockRenderCache();
				}
			}
			return blockRenders;
		}
	}

	public bool IncludeBorders
	{
		get
		{
			return includeBorders;
		}
		set
		{
			Set(ref includeBorders, value, IncludeBordersChanged, "IncludeBorders");
		}
	}

	public IPixelViewModel BorderBlock
	{
		get
		{
			if (borderBlock == null)
			{
				RefreshBorderRender();
			}
			return borderBlock;
		}
		set
		{
			borderBlock = value;
			NotifyPropertyChanged("BorderBlock");
		}
	}

	public string FullName => MapIDToText(model, MapID);

	public string Name => $"({group}-{map})";

	public ObservableCollection<string> AvailableNames
	{
		get
		{
			if (availableNames != null)
			{
				return availableNames;
			}
			availableNames = new ObservableCollection<string>();
			foreach (string name in viewPort.Model.GetOptions("data.maps.names"))
			{
				availableNames.Add(SanitizeName(name.Trim('"')));
			}
			return availableNames;
		}
	}

	public ObservableCollection<string> SortedAvailableNames
	{
		get
		{
			if (sortedAvailableNames != null)
			{
				return sortedAvailableNames;
			}
			sortedAvailableNames = new ObservableCollection<string>(AvailableNames.OrderBy((string name) => name));
			return sortedAvailableNames;
		}
	}

	public int SelectedNameIndex
	{
		get
		{
			int offset = (model.IsFRLG() ? 88 : 0);
			ModelArrayElement map = model.GetTableModel("data.maps.banks")[group].GetSubTable("maps")[this.map];
			if (map == null)
			{
				return -1;
			}
			ModelTable subTable = map.GetSubTable("map");
			if (subTable == null)
			{
				return -1;
			}
			ModelArrayElement self = subTable[0];
			if (!self.HasField("regionSectionID"))
			{
				return -1;
			}
			return self.GetValue("regionSectionID") - offset;
		}
		set
		{
			int offset = (model.IsFRLG() ? 88 : 0);
			ModelTable maps = model.GetTableModel("data.maps.banks", tokenFactory)[group].GetSubTable("maps");
			ModelTable subTable = maps[map].GetSubTable("map");
			if (subTable != null)
			{
				_ = subTable[0];
				ModelArrayElement self = maps[map].GetSubTable("map")[0];
				if (self.HasField("regionSectionID"))
				{
					self.SetValue("regionSectionID", value + offset);
					NotifyPropertyChanged("FullName");
				}
			}
		}
	}

	public int GotoNameIndex
	{
		get
		{
			int index = SelectedNameIndex;
			if (index >= 0 && index < AvailableNames.Count)
			{
				return SortedAvailableNames.IndexOf(AvailableNames[index]);
			}
			return -1;
		}
		set
		{
			if (value.InRange(0, SortedAvailableNames.Count))
			{
				string name = sortedAvailableNames[value];
				int tableIndex = availableNames.IndexOf(name);
				MapModel mapWithName = AllMapsModel.Create(model).SelectMany((MapBankModel bank) => bank).FirstOrDefault((MapModel map) => map.NameIndex == tableIndex);
				if (mapWithName == null)
				{
					viewPort.RaiseError("Could not find a map named " + name);
					return;
				}
				name = MapIDToText(model, mapWithName.Group, mapWithName.Map);
				viewPort.Goto.Execute($"maps.bank{mapWithName.Group}.{name}");
			}
		}
	}

	public bool BlockMapIsShared => FindLayoutUses().Count > 1;

	public int BlockMapShareCount => FindLayoutUses().Count;

	public ObservableCollection<JumpMapInfo> BlockMapUses => FindLayoutUses();

	public BlockEditor BlockEditor
	{
		get
		{
			if (blockEditor == null)
			{
				ModelArrayElement layout = GetLayout();
				if (layout == null)
				{
					return null;
				}
				BlocksetModel blockModel1 = new BlocksetModel(model, layout.GetAddress("blockdata1"));
				BlocksetModel blockModel2 = new BlocksetModel(model, layout.GetAddress("blockdata2"));
				if (palettes == null)
				{
					RefreshPaletteCache(layout, blockModel1, blockModel2);
				}
				if (tiles == null)
				{
					RefreshTileCache(layout, blockModel1, blockModel2);
				}
				if (blocks == null)
				{
					RefreshBlockCache(layout, blockModel1, blockModel2);
				}
				if (blockAttributes == null)
				{
					RefreshBlockAttributeCache(layout, blockModel1, blockModel2);
				}
				blockEditor = new BlockEditor(viewPort.ChangeHistory, model, tutorials, palettes, tiles, blocks, blockAttributes);
				blockEditor.BlocksChanged += HandleBlocksChanged;
				blockEditor.BlockAttributesChanged += HandleBlockAttributesChanged;
				blockEditor.AutoscrollTiles += HandleAutoscrollTiles;
				BlockEditor.SendMessage += (object? sender, string e) =>
				{
					viewPort.RaiseMessage(e);
				};
				blockEditor.Bind("ShowTiles", (BlockEditor editor, PropertyChangedEventArgs args) =>
				{
					BorderEditor.ShowBorderPanel &= !editor.ShowTiles;
				});
				blockEditor.Bind("BlockIndex", (BlockEditor editor, PropertyChangedEventArgs args) =>
				{
					lastDrawX = (lastDrawY = -1);
					ClearPixelCache();
				});
			}
			return blockEditor;
		}
	}

	public BorderEditor BorderEditor
	{
		get
		{
			if (borderEditor == null)
			{
				borderEditor = new BorderEditor(this, tutorials);
				borderEditor.BorderChanged += HandleBorderChanged;
				borderEditor.Bind("ShowBorderPanel", (BorderEditor editor, PropertyChangedEventArgs args) =>
				{
					if (BlockEditor != null)
					{
						BlockEditor.ShowTiles &= !editor.ShowBorderPanel;
						HideSidePanels.Raise(this);
					}
				});
			}
			return borderEditor;
		}
	}

	public MapRepointer MapRepointer => mapRepointer;

	public MapScriptCollection MapScriptCollection
	{
		get
		{
			if (mapScriptCollection.Unloaded)
			{
				ModelArrayElement map = GetMapModel();
				mapScriptCollection.Load(map);
			}
			return mapScriptCollection;
		}
	}

	public WildPokemonViewModel WildPokemon
	{
		get
		{
			if (wildPokemon == null)
			{
				wildPokemon = new WildPokemonViewModel(viewPort, tutorials, group, map);
			}
			return wildPokemon;
		}
	}

	public SurfConnectionViewModel SurfConnection
	{
		get
		{
			if (surfConnection == null)
			{
				surfConnection = new SurfConnectionViewModel(viewPort, group, map);
				surfConnection.RequestChangeMap += (object? sender, ChangeMapEventArgs e) =>
				{
					RequestChangeMap.Raise(this, e);
				};
				surfConnection.ConnectNewMap += (object? sender, ConnectionInfo e) =>
				{
					ConnectNewMap(e);
				};
				surfConnection.ConnectExistingMap += (object? sender, ConnectionInfo e) =>
				{
					ConnectExistingMap(e);
				};
				surfConnection.RequestRemoveConnection += (object? sender, EventArgs e) =>
				{
					IList<ConnectionModel> connections = AllMapsModel.Create(model, tokenFactory)[group]?[map]?.Connections;
					if (connections != null)
					{
						List<int> toRemove = (from i in connections.Count.Range()
							where connections[i].Direction.IsAny(MapDirection.Dive, MapDirection.Emerge)
							select i).ToList();
						RemoveConnections(toRemove);
					}
				};
			}
			return surfConnection;
		}
	}

	public BerryInfo BerryInfo
	{
		get
		{
			if (berryInfo != null)
			{
				return berryInfo;
			}
			return berryInfo = SetupBerryInfo();
		}
		set
		{
			berryInfo = value;
			NotifyPropertyChanged("BerryInfo");
		}
	}

	public bool CanCreateFlyEvent
	{
		get
		{
			ModelArrayElement map = GetMapModel();
			if (map == null)
			{
				return false;
			}
			int region = map.GetValue(Format.RegionSection);
			if (model.IsFRLG())
			{
				region -= 88;
			}
			ModelTable connections = model.GetTableModel("data.maps.fly.connections");
			if (region < 0 || region >= connections.Count)
			{
				return false;
			}
			return connections[region].GetValue("flight") == 0;
		}
	}

	/// <summary>
	/// 0 to 100: how strongly the movement-permission grid is drawn over matching blocks.
	/// Shared by every map and saved with the application settings. The View menu and the slider in the map editor both change this value.
	/// The default draws the grid as dark as it was before the setting existed.
	/// </summary>
	public static int CollisionGridOpacity
	{
		get
		{
			return collisionGridOpacity;
		}
		set
		{
			collisionGridOpacity = value.LimitToRange(0, 100);
		}
	}

	/// <summary>How dark the movement-permission grid is drawn (0 = invisible, 31 = black).</summary>
	public static int CollisionHighlightStrength => (CollisionGridOpacity * 31 + 50) / 100;

	public IReadOnlyList<IPixelViewModel> AllOverworldSprites
	{
		get
		{
			if (allOverworldSprites == null)
			{
				allOverworldSprites = GetOverworldSpriteRenders(model);
			}
			return allOverworldSprites;
		}
		init
		{
			allOverworldSprites = value;
		}
	}

	public EventGroupModel EventGroup
	{
		get
		{
			ModelCacheScope version = model.CurrentCacheScope;
			EventGroupCache cache = eventGroupCache;
			if (version != null && cache != null && cache.Version == version)
			{
				return cache.Events;
			}
			EventGroupModel events = BuildEventGroup();
			eventGroupCache = ((events == null || version == null) ? null : new EventGroupCache(version, events));
			return events;
		}
	}

	public event EventHandler RequestClearMapCaches;

	public event EventHandler NeighborsChanged;

	public event EventHandler AutoscrollTiles;

	public event EventHandler HideSidePanels;

	public event EventHandler<ChangeMapEventArgs> RequestChangeMap;

	public event EventHandler CanEditTilesetChanged;

	private void HandleSelectedEventChanged(IEventViewModel old)
	{
		if (old == selectedEvent)
		{
			return;
		}
		if (old != null)
		{
			old.EventVisualUpdated -= RefreshFromEventChange;
			old.CycleEvent -= CycleActiveEvent;
		}
		if (selectedEvent != null)
		{
			selectedEvent.EventVisualUpdated += RefreshFromEventChange;
			selectedEvent.CycleEvent += CycleActiveEvent;
		}
		RedrawEvents();
		EventSelectors.Clear();
		if (selectedEvent == null)
		{
			return;
		}
		string[] array = selectedEvent.EventIndex.Split("/");
		int index = int.Parse(array[0]) - 1;
		int count = int.Parse(array[1]);
		for (int i = 0; i < count; i++)
		{
			EventSelector selector = new EventSelector
			{
				IsSelected = (i == index),
				Index = i
			};
			selector.Bind("IsSelected", (EventSelector sender, PropertyChangedEventArgs e) =>
			{
				List<IEventViewModel> list = (from ev in GetEvents()
					where ev.GetType() == selectedEvent.GetType()
					select ev).ToList();
				SelectedEvent = list[sender.Index];
			});
			EventSelectors.Add(selector);
		}
	}

	private void RefreshFromEventChange(object sender, EventArgs e)
	{
		if (!movingEvent)
		{
			RedrawEvents();
		}
	}

	private void CycleActiveEvent(object sender, EventCycleDirection direction)
	{
		IReadOnlyList<IEventViewModel> events = GetEvents();
		List<List<IEventViewModel>> categories = new List<List<IEventViewModel>>
		{
			new List<IEventViewModel>(),
			new List<IEventViewModel>(),
			new List<IEventViewModel>(),
			new List<IEventViewModel>(),
			new List<IEventViewModel>()
		};
		int selectionIndex = -1;
		int selectedCategory = -1;
		for (int i = 0; i < events.Count; i++)
		{
			int currentCategory = ((!(events[i] is ObjectEventViewModel)) ? ((events[i] is WarpEventViewModel) ? 1 : ((events[i] is ScriptEventViewModel) ? 2 : ((events[i] is SignpostEventViewModel) ? 3 : ((events[i] is FlyEventViewModel) ? 4 : (-1))))) : 0);
			categories[currentCategory].Add(events[i]);
			if (events[i].Equals(selectedEvent))
			{
				selectionIndex = categories[currentCategory].Count - 1;
				selectedCategory = currentCategory;
			}
		}
		for (int j = 0; j < categories.Count; j++)
		{
			if (categories[j].Count == 0)
			{
				categories.RemoveAt(j);
				if (selectedCategory > j)
				{
					selectedCategory--;
				}
				j--;
			}
		}
		switch (direction)
		{
		case EventCycleDirection.PreviousCategory:
			selectedCategory += categories.Count - 1;
			selectionIndex = 0;
			break;
		case EventCycleDirection.NextCategory:
			selectedCategory++;
			selectionIndex = 0;
			break;
		case EventCycleDirection.PreviousEvent:
			selectionIndex += categories[selectedCategory].Count - 1;
			break;
		case EventCycleDirection.NextEvent:
			selectionIndex++;
			break;
		default:
			throw new NotImplementedException();
		case EventCycleDirection.None:
			break;
		}
		if (selectedCategory < 0)
		{
			SelectedEvent = null;
			return;
		}
		selectedCategory %= categories.Count;
		selectionIndex %= categories[selectedCategory].Count;
		SelectedEvent = categories[selectedCategory][selectionIndex];
		tutorials.Complete(Tutorial.EventButtons_CycleEvent);
	}

	public static bool IsMapWithinSizeLimit(int width, int height)
	{
		return (width + 15) * (height + 14) <= MapSizeLimit;
	}

	private void UpdateEdgesFromScale(double old, double centerX, double centerY)
	{
		LeftEdge += (int)(centerX * (1.0 - SpriteScale / old));
		TopEdge += (int)(centerY * (1.0 - SpriteScale / old));
	}

	/// <summary>Throw away the rendered map so it's redrawn (for example after the movement-permission grid strength changes).</summary>
	public void ClearPixelCache()
	{
		lock (pixelWriteLock)
		{
			pixelData = null;
			NotifyPropertyChanged("PixelData");
		}
	}

	private void IncludeBordersChanged(bool oldValue)
	{
		int width = PixelWidth;
		int height = PixelHeight;
		RefreshMapSize();
		LeftEdge -= (int)((double)((PixelWidth - width) / 2) * SpriteScale);
		TopEdge -= (int)((double)((PixelHeight - height) / 2) * SpriteScale);
	}

	public static string SanitizeName(string name)
	{
		return name.Replace("\\CC0000", " ");
	}

	private ObservableCollection<JumpMapInfo> FindLayoutUses()
	{
		if (layoutUseCache != null)
		{
			return layoutUseCache;
		}
		ModelArrayElement map = GetMapModel();
		ModelArrayElement layout = GetLayout(map);
		if (layout == null)
		{
			return null;
		}
		IFormattedRun modelRun = model.GetNextRun(layout.Start);
		if (modelRun.Start != layout.Start)
		{
			return null;
		}
		ObservableCollection<JumpMapInfo> uses = new ObservableCollection<JumpMapInfo>();
		IReadOnlyList<string> names = model.GetOptions("data.maps.names");
		foreach (MapModel candidate in GetAllMaps())
		{
			if (modelRun.PointerSources.Contains(candidate.Element.Start))
			{
				int nameIndex = candidate.NameIndex;
				string name = (nameIndex.InRange(0, names.Count) ? names[nameIndex] : "unknown");
				uses.Add(new JumpMapInfo(candidate.Group, candidate.Map, name, (ChangeMapEventArgs args) =>
				{
					RequestChangeMap.Raise(this, args);
				}));
			}
		}
		return layoutUseCache = uses;
	}

	public BlockMapViewModel(IFileSystem fileSystem, MapTutorialsViewModel tutorials, IEditableViewPort viewPort, Format format, EventTemplate eventTemplate, int group, int map)
	{
		BlockMapViewModel blockMapViewModel = this;
		this.format = format;
		this.fileSystem = fileSystem;
		this.tutorials = tutorials;
		this.viewPort = viewPort;
		model = viewPort.Model;
		this.eventTemplate = eventTemplate;
		tokenFactory = () => viewPort.ChangeHistory.CurrentChange;
		int num = group;
		int num2 = map;
		this.group = num;
		this.map = num2;
		Transparent = -1;
		GetMapModel();
		RefreshMapSize();
		PrimaryTiles = (PrimaryBlocks = (model.IsFRLG() ? 640 : 512));
		PrimaryPalettes = (model.IsFRLG() ? 7 : 6);
		num2 = -PixelWidth / 2;
		num = -PixelHeight / 2;
		int num3 = (LeftEdge = num2);
		num3 = (TopEdge = num);
		mapScriptCollection = new MapScriptCollection(viewPort, eventTemplate);
		mapScriptCollection.NewMapScriptsCreated += (object? sender, NewMapScriptsCreatedEventArgs e) =>
		{
			blockMapViewModel.GetMapModel().SetAddress("mapscripts", e.Address);
		};
		mapRepointer = new MapRepointer(format, fileSystem, viewPort, viewPort.ChangeHistory, MapID, () =>
		{
			blockMapViewModel.Header.Refresh();
			blockMapViewModel.layoutUseCache = null;
			blockMapViewModel.NotifyPropertiesChanged("BlockMapShareCount", "BlockMapUses", "BlockMapIsShared");
		});
		mapRepointer.ChangeMap += (object? sender, ChangeMapEventArgs e) =>
		{
			blockMapViewModel.RequestChangeMap.Raise(blockMapViewModel, e);
		};
		mapRepointer.DataMoved += (object? sender, DataMovedEventArgs e) =>
		{
			blockMapViewModel.ClearCaches();
			if (!(e == null))
			{
				blockMapViewModel.InformRepoint(e);
				if (e.Type == "Layout")
				{
					blockMapViewModel.UpdateLayoutID();
				}
			}
		};
	}

	private BerryInfo SetupBerryInfo()
	{
		ObservableCollection<string> collection = new ObservableCollection<string>();
		IReadOnlyList<string> options = model.GetOptions("data.items.berry.stats");
		if (options == null)
		{
			options = (from i in 100.Range()
				select i.ToString()).ToList();
		}
		foreach (string option in options)
		{
			collection.Add(option);
		}
		return new BerryInfo(Flags.GetBerrySpots(model, ViewPort.Tools.CodeTool.ScriptParser), collection, Flags.BerryIdOffset(model));
	}

	public void InformRepoint(DataMovedEventArgs e)
	{
		viewPort.RaiseMessage($"{e.Type} data was moved to {e.Address:X6}.");
	}

	public void InformCreate(DataMovedEventArgs e)
	{
		viewPort.RaiseMessage($"{e.Type} data was created at {e.Address:X6}.");
	}

	public IReadOnlyList<BlockMapViewModel> GetNeighbors(MapDirection direction)
	{
		List<BlockMapViewModel> list = new List<BlockMapViewModel>();
		Border border = GetBorderThickness();
		if (border == null)
		{
			return list;
		}
		IReadOnlyList<ConnectionModel> connections = GetConnections();
		if (connections == null)
		{
			return list;
		}
		foreach (ConnectionModel connection in connections)
		{
			if (connection.Direction == direction)
			{
				BlockMapViewModel vm = GetNeighbor(connection, border);
				list.Add(vm);
			}
		}
		return list;
	}

	public bool UpdateFrom(BlockMapViewModel other)
	{
		if (other == null)
		{
			return false;
		}
		if (other == this)
		{
			return true;
		}
		if (other.MapID == MapID)
		{
			IncludeBorders = other.IncludeBorders;
			SpriteScale = other.SpriteScale;
			LeftEdge = other.LeftEdge;
			TopEdge = other.TopEdge;
			ZIndex = other.ZIndex;
			IsSelected = other.IsSelected;
			return true;
		}
		return false;
	}

	public void GotoData()
	{
		ModelArrayElement map = GetMapModel();
		viewPort.Goto.Execute(map.Start);
	}

	public void ClearCaches()
	{
		palettes = null;
		tiles = null;
		blocks = null;
		lock (blockRenders)
		{
			blockRenders.Clear();
		}
		blockPixels = null;
		eventRenders = null;
		ClearEventGroupCache();
		borderBlock = null;
		berryInfo = null;
		WildPokemon.ClearCache();
		dynamicOverworldSprites = null;
		RefreshMapSize(clearPixels: false);
		RefreshBlockAttributeCache();
		if (this.borderEditor != null)
		{
			bool oldShowBorder = this.borderEditor.ShowBorderPanel;
			this.borderEditor.BorderChanged -= HandleBorderChanged;
			BorderEditor borderEditor = this.borderEditor;
			this.borderEditor = null;
			BorderEditor.ShowBorderPanel = oldShowBorder;
			borderEditor.ShowBorderPanel = false;
			NotifyPropertyChanged("BorderEditor");
		}
		Header.UpdateFromModel();
		ClearPixelCache();
		if (!MapScriptCollection.Unloaded)
		{
			MapScriptCollection.Load(GetMapModel());
		}
		surfConnection?.RefreshFromModel();
		NotifyPropertiesChanged("BlockRenders", "BlockPixels", "BerryInfo");
		if (SelectedEvent != null)
		{
			CycleActiveEvent(null, EventCycleDirection.None);
		}
	}

	/// <summary>The View menu changed how graphics-variable events are drawn: draw all the events again.</summary>
	public void RefreshEventGraphics()
	{
		allOverworldSprites = null;
		ClearEventGroupCache();
		RedrawEvents();
	}

	public void RedrawEvents()
	{
		eventRenders = null;
		NotifyPropertyChanged("CanCreateFlyEvent");
		ClearPixelCache();
	}

	public void Scale(double x, double y, bool enlarge)
	{
		lastDrawX = -1;
		lastDrawY = -1;
		double old = spriteScale;
		spriteScale = NextScale(spriteScale, enlarge);
		if (old != spriteScale)
		{
			UpdateEdgesFromScale(old, x - (double)leftEdge, y - (double)topEdge);
		}
		NotifyPropertyChanged("SpriteScale");
	}

	/// <summary>The scale one zoom step away: whole numbers from 1 to 10, then halves below 1 (down to 1/16).</summary>
	public static double NextScale(double scale, bool enlarge)
	{
		if (enlarge && scale < 10.0)
		{
			if (scale < 1.0)
			{
				return scale * 2.0;
			}
			return scale + 1.0;
		}
		if (!enlarge && scale > 0.1)
		{
			if (scale > 1.0)
			{
				return scale - 1.0;
			}
			return scale / 2.0;
		}
		return scale;
	}

	/// <summary>
	/// One frame of a zoom animation: put the map at the given scale, so that the screen point (x, y) stays over the same spot of the map.
	/// The position is worked out from where the map was when the zoom started (startLeft, startTop, startScale), not from where it is now,
	/// so the rounding of one frame doesn't add up over the animation. With whole-pixel start values and the final scale this gives
	/// the same position that Scale gives.
	/// Returns the exact position (the edges themselves are whole pixels). A zoom that gets redirected starts from the exact position:
	/// at a small scale one pixel of rounding is many pixels once the map is zoomed in.
	/// </summary>
	public (double left, double top) ZoomFrame(double startLeft, double startTop, double startScale, double x, double y, double scale)
	{
		lastDrawX = -1;
		lastDrawY = -1;
		bool flag = spriteScale != scale;
		spriteScale = scale;
		double factor = 1.0 - scale / startScale;
		double num = (x - startLeft) * factor;
		double num2 = (y - startTop) * factor;
		double dx = num;
		double dy = num2;
		LeftEdge = (int)Math.Round(startLeft) + (int)dx;
		TopEdge = (int)Math.Round(startTop) + (int)dy;
		if (flag)
		{
			NotifyPropertyChanged("SpriteScale");
		}
		return (left: startLeft + dx, top: startTop + dy);
	}

	public BlockMapViewModel CreateMapForWarp(WarpEventViewModel warp)
	{
		int option = MapRepointer.GetMapBankForNewMap("Maps are organized into banks. The game doesn't care, so you can use the banks however you like." + Environment.NewLine + "Which map bank do you want to use for the new map?");
		if (option == -1)
		{
			return null;
		}
		ModelDelta token = tokenFactory();
		MapModel mapModel = new MapModel(GetMapModel());
		int blockIndex = mapModel.Blocks[warp.X, warp.Y].Tile;
		int borderBlockAddress = mapModel.Layout.BorderBlockAddress;
		int primaryBlocksetAddress = mapModel.Layout.PrimaryBlockset.Start;
		int secondaryBlocksetAddress = mapModel.Layout.SecondaryBlockset.Start;
		List<MapModel> maps = new List<MapModel>();
		foreach (MapModel map in GetAllMaps())
		{
			if ((((object)map != null && map.Layout?.PrimaryBlockset?.Start == primaryBlocksetAddress) || blockIndex >= PrimaryBlocks) && (((object)map != null && map.Layout?.SecondaryBlockset?.Start == secondaryBlocksetAddress) || blockIndex < PrimaryBlocks))
			{
				maps.Add(map);
			}
		}
		List<WarpEventModel> warps = new List<WarpEventModel>();
		foreach (MapModel map2 in maps)
		{
			_ = map2.Layout;
			foreach (WarpEventModel w in map2.Events.Warps)
			{
				if (w.Element.Start != warp.Element.Start && map2.Blocks[w.X, w.Y].Tile == blockIndex)
				{
					warps.Add(w);
				}
			}
		}
		Dictionary<LayoutPrototype, List<WarpEventModel>> prototypes = new Dictionary<LayoutPrototype, List<WarpEventModel>>();
		foreach (WarpEventModel w2 in warps)
		{
			MapModel m = w2.TargetMap;
			if (m == null)
			{
				continue;
			}
			MiniBlocksetModel primaryBlockset = m.Layout.PrimaryBlockset;
			MiniBlocksetModel secondaryBlockset = m.Layout.SecondaryBlockset;
			int borderBlockAddress2 = m.Layout.BorderBlockAddress;
			MiniBlocksetModel primary = primaryBlockset;
			MiniBlocksetModel secondary = secondaryBlockset;
			int border = borderBlockAddress2;
			if (!(primary == null) && !(secondary == null) && border != -134217728)
			{
				LayoutPrototype prototype = new LayoutPrototype(primary.Start, secondary.Start, border);
				if (!prototypes.ContainsKey(prototype))
				{
					prototypes.Add(prototype, new List<WarpEventModel>());
				}
				prototypes[prototype].Add(w2);
			}
		}
		List<LayoutPrototype> orderedPrototypes = prototypes.Keys.ToList();
		int[,] initialBlockmap = new int[9, 9];
		bool warpIsBottomSquare = true;
		if (orderedPrototypes.Count > 1)
		{
			List<int[,]> initialBlockmaps = new List<int[,]>();
			List<bool> warpIsBottomSquareForIndex = new List<bool>();
			List<VisualOption> images = new List<VisualOption>();
			foreach (LayoutPrototype prototype2 in orderedPrototypes)
			{
				List<WarpEventModel> targets = prototypes[prototype2];
				var (render, blockmap, isBottomSquare) = RenderPrototype(targets);
				initialBlockmaps.Add(blockmap);
				warpIsBottomSquareForIndex.Add(isBottomSquare);
				string[] array = MapIDToText(model, targets[0].Bank, targets[0].Map).SplitLast('.');
				string targetLocation = array[0];
				string targetName = array[1];
				VisualOption visOption = new VisualOption
				{
					Index = orderedPrototypes.IndexOf(prototype2),
					Option = "Like " + targetLocation,
					ShortDescription = targetName,
					Visual = render
				};
				images.Add(visOption);
			}
			initialBlockmaps.Add(new int[9, 9]);
			LayoutPrototype blank = new LayoutPrototype(primaryBlocksetAddress, secondaryBlocksetAddress, borderBlockAddress);
			orderedPrototypes.Add(blank);
			CanvasPixelViewModel blankRender = new CanvasPixelViewModel(144, 144)
			{
				SpriteScale = images[0].Visual.SpriteScale
			};
			VisualOption blankVisOption = new VisualOption
			{
				Index = orderedPrototypes.Count - 1,
				Option = "Blank",
				ShortDescription = "Use Current Blocksets",
				Visual = blankRender
			};
			warpIsBottomSquareForIndex.Add(item: true);
			images.Add(blankVisOption);
			int choice = fileSystem.ShowOptions("Create New Map", "Start from which template?", null, images.ToArray());
			if (choice == -1)
			{
				return null;
			}
			LayoutPrototype layoutPrototype = orderedPrototypes[choice];
			primaryBlocksetAddress = layoutPrototype.PrimaryBlockset;
			secondaryBlocksetAddress = layoutPrototype.SecondaryBlockset;
			borderBlockAddress = layoutPrototype.BorderBlock;
			initialBlockmap = initialBlockmaps[choice];
			warpIsBottomSquare = warpIsBottomSquareForIndex[choice];
		}
		else if (orderedPrototypes.Count == 1)
		{
			LayoutPrototype layoutPrototype2 = orderedPrototypes[0];
			primaryBlocksetAddress = layoutPrototype2.PrimaryBlockset;
			secondaryBlocksetAddress = layoutPrototype2.SecondaryBlockset;
			borderBlockAddress = layoutPrototype2.BorderBlock;
			(IPixelViewModel, int[,], bool) tuple2 = RenderPrototype(prototypes.Values.Single());
			int[,] blockmap2 = tuple2.Item2;
			bool item = tuple2.Item3;
			initialBlockmap = blockmap2;
			warpIsBottomSquare = item;
		}
		BlockMapViewModel newMap = CreateNewMap(token, option, 9, 9);
		if (newMap == null)
		{
			if (model.GetTable("data.maps.layouts") == null)
			{
				viewPort.RaiseError("Cannot create a new map when data.maps.layouts is missing.");
			}
			else
			{
				viewPort.RaiseError("Banks cannot have more than 127 maps.");
			}
			return null;
		}
		ModelArrayElement layout = newMap.GetLayout();
		layout.SetAddress(Format.BorderBlock, borderBlockAddress);
		layout.SetAddress(Format.PrimaryBlockset, primaryBlocksetAddress);
		layout.SetAddress(Format.SecondaryBlockset, secondaryBlocksetAddress);
		int start = layout.GetAddress(Format.BlockMap);
		for (int x = 0; x < 9; x++)
		{
			for (int y = 0; y < 9; y++)
			{
				model.WriteMultiByteValue(start + (y * 9 + x) * 2, 2, token, initialBlockmap[x, y]);
			}
		}
		WarpEventViewModel warpEventViewModel = warp;
		int num = newMap.group;
		int num2 = newMap.map;
		int num3 = (warp.Bank = num);
		num3 = (warp.Map = num2);
		num3 = (warpEventViewModel.WarpID = 1);
		WarpEventViewModel returnWarp = newMap.CreateWarpEvent(group, this.map);
		returnWarp.WarpID = warp.Element.ArrayIndex + 1;
		warpEventViewModel = returnWarp;
		num2 = (warpEventViewModel.X = 4);
		num2 = (returnWarp.Y = 8);
		if (!warpIsBottomSquare)
		{
			warpEventViewModel = returnWarp;
			num2 = (warpEventViewModel.X = 4);
			num2 = (returnWarp.Y = 7);
		}
		newMap.MapRepointer.RepointBorderBlock.Execute();
		return newMap;
	}

	public void UpdateClone(BlockMapViewModel neighbor, ObjectEventViewModel parentEvent, bool deleted = false)
	{
		if (!model.IsFRLG() || neighbor == null || parentEvent == null)
		{
			return;
		}
		ObjectEventViewModel obj = EventGroup?.Objects.FirstOrDefault((ObjectEventViewModel objectEventViewModel) => objectEventViewModel.Kind && objectEventViewModel.Elevation == parentEvent.Element.ArrayIndex + 1 && objectEventViewModel.TrainerType == neighbor.map && objectEventViewModel.TrainerRangeOrBerryID == neighbor.group);
		(int, int) tuple = ConvertCoordinates(0.0, 0.0);
		int thisX = tuple.Item1;
		int item = tuple.Item2;
		(int, int) tuple2 = neighbor.ConvertCoordinates(0.0, 0.0);
		int thatX = tuple2.Item1;
		int thatY = tuple2.Item2;
		int num = thisX - thatX;
		int num2 = item - thatY;
		int xDif = num;
		int yDif = num2;
		int desiredX = parentEvent.X + xDif;
		int desiredY = parentEvent.Y + yDif;
		ModelArrayElement layout = GetLayout();
		num = layout.GetValue("width");
		int value = layout.GetValue("height");
		int width = num;
		int height = value;
		bool needClone = desiredX >= -8 && desiredY >= -8 && desiredX < width + 8 && desiredY < height + 8;
		if (deleted)
		{
			needClone = false;
		}
		if ((obj == null) & needClone)
		{
			obj = CreateObjectEvent(parentEvent.Graphics, -134217728);
			obj.Kind = true;
			obj.Elevation = parentEvent.Element.ArrayIndex + 1;
			obj.TrainerType = neighbor.map;
			obj.TrainerRangeOrBerryID = neighbor.group;
			obj.Flag = parentEvent.Flag;
			ViewPort.RaiseMessage($"Clone added to map ({group}-{map}) for object {parentEvent.Element.ArrayIndex + 1}.");
		}
		else if (!needClone)
		{
			if (obj != null)
			{
				obj.Delete();
				ClearCaches();
				ViewPort.RaiseMessage($"Clone removed from map ({group}-{map}) for object {parentEvent.Element.ArrayIndex + 1}.");
			}
			return;
		}
		obj.X = desiredX;
		obj.Y = desiredY;
		ClearCaches();
	}

	private (IPixelViewModel, int[,], bool) RenderPrototype(List<WarpEventModel> warps)
	{
		int topTile = warps.Select((WarpEventModel warp) => warp.TargetMap.Layout).SelectMany((LayoutModel layoutModel) => (layoutModel.Width - 2).Range((int num5) => layoutModel.BlockMap[num5 + 1, 0].Block)).ToHistogram()
			.MostCommonKey();
		int bottomTile = warps.Select((WarpEventModel warp) => warp.TargetMap.Layout).SelectMany((LayoutModel layoutModel) => (layoutModel.Width - 2).Range((int num5) => layoutModel.BlockMap[num5 + 1, layoutModel.Height - 1].Block)).ToHistogram()
			.MostCommonKey();
		int leftTile = warps.Select((WarpEventModel warp) => warp.TargetMap.Layout).SelectMany((LayoutModel layoutModel) => (layoutModel.Height - 2).Range((int num5) => layoutModel.BlockMap[0, num5 + 1].Block)).ToHistogram()
			.MostCommonKey();
		int rightTile = warps.Select((WarpEventModel warp) => warp.TargetMap.Layout).SelectMany((LayoutModel layoutModel) => (layoutModel.Height - 2).Range((int num5) => layoutModel.BlockMap[layoutModel.Width - 1, num5 + 1].Block)).ToHistogram()
			.MostCommonKey();
		int topLeftTile = (from warp in warps
			select warp.TargetMap.Layout into layoutModel
			select layoutModel.BlockMap[0, 0].Block).ToHistogram().MostCommonKey();
		int topRightTile = (from warp in warps
			select warp.TargetMap.Layout into layoutModel
			select layoutModel.BlockMap[layoutModel.Width - 1, 0].Block).ToHistogram().MostCommonKey();
		int bottomLeftTile = (from warp in warps
			select warp.TargetMap.Layout into layoutModel
			select layoutModel.BlockMap[0, layoutModel.Height - 1].Block).ToHistogram().MostCommonKey();
		int bottomRightTile = (from warp in warps
			select warp.TargetMap.Layout into layoutModel
			select layoutModel.BlockMap[layoutModel.Width - 1, layoutModel.Height - 1].Block).ToHistogram().MostCommonKey();
		List<int> centerTiles = new List<int>();
		foreach (WarpEventModel warp in warps)
		{
			LayoutModel layout = warp.TargetMap.Layout;
			for (int x = 1; x < layout.Width - 1; x++)
			{
				for (int y = 1; y < layout.Height - 1; y++)
				{
					centerTiles.Add(layout.BlockMap[x, y].Block);
				}
			}
		}
		int floorTile = centerTiles.ToHistogram().MostCommonKey();
		int[,] blockMap = new int[9, 9];
		for (int i = 1; i < 8; i++)
		{
			blockMap[0, i] = leftTile;
			blockMap[8, i] = rightTile;
			blockMap[i, 0] = topTile;
			blockMap[i, 8] = bottomTile;
			for (int j = 1; j < 8; j++)
			{
				blockMap[i, j] = floorTile;
			}
		}
		ref int reference = ref blockMap[0, 0];
		ref int reference2 = ref blockMap[8, 0];
		ref int reference3 = ref blockMap[0, 8];
		ref int reference4 = ref blockMap[8, 8];
		int num = topLeftTile;
		int num2 = topRightTile;
		int num3 = bottomLeftTile;
		int num4 = bottomRightTile;
		reference = num;
		reference2 = num2;
		reference3 = num3;
		reference4 = num4;
		bool warpIsAgainstWall = true;
		if (warps.Count > 0)
		{
			MapModel map0 = warps[0].TargetMap;
			List<WarpEventModel> mapWarps = map0.Events.Warps;
			if (mapWarps.Count > warps[0].WarpID)
			{
				WarpEventModel matchingWarp0 = mapWarps[warps[0].WarpID];
				warpIsAgainstWall = matchingWarp0.Y == map0.Layout.Height - 1;
				if (warpIsAgainstWall)
				{
					blockMap[3, 7] = map0.Blocks[matchingWarp0.X - 1, matchingWarp0.Y - 1].Block;
					blockMap[4, 7] = map0.Blocks[matchingWarp0.X, matchingWarp0.Y - 1].Block;
					blockMap[5, 7] = map0.Blocks[matchingWarp0.X + 1, matchingWarp0.Y - 1].Block;
					blockMap[3, 8] = map0.Blocks[matchingWarp0.X - 1, matchingWarp0.Y].Block;
					blockMap[4, 8] = map0.Blocks[matchingWarp0.X, matchingWarp0.Y].Block;
					blockMap[5, 8] = map0.Blocks[matchingWarp0.X + 1, matchingWarp0.Y].Block;
				}
				else
				{
					blockMap[3, 7] = map0.Blocks[matchingWarp0.X - 1, matchingWarp0.Y].Block;
					blockMap[4, 7] = map0.Blocks[matchingWarp0.X, matchingWarp0.Y].Block;
					blockMap[5, 7] = map0.Blocks[matchingWarp0.X + 1, matchingWarp0.Y].Block;
					blockMap[3, 8] = map0.Blocks[matchingWarp0.X - 1, matchingWarp0.Y + 1].Block;
					blockMap[4, 8] = map0.Blocks[matchingWarp0.X, matchingWarp0.Y + 1].Block;
					blockMap[5, 8] = map0.Blocks[matchingWarp0.X + 1, matchingWarp0.Y + 1].Block;
				}
			}
		}
		BlockMapViewModel viewModel = new BlockMapViewModel(fileSystem, tutorials, viewPort, format, eventTemplate, warps[0].Bank, warps[0].Map)
		{
			BerryInfo = BerryInfo
		};
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(144, 144);
		for (int y2 = 0; y2 < 9; y2++)
		{
			for (int x2 = 0; x2 < 9; x2++)
			{
				int blockIndex = blockMap[x2, y2] & 0x3FF;
				IPixelViewModel blockRender = ((blockIndex < viewModel.BlockRenders.Count) ? viewModel.BlockRenders[blockIndex] : null);
				canvas.Draw(blockRender, x2 * 16, y2 * 16);
			}
		}
		canvas.SpriteScale = 0.5;
		return (canvas, blockMap, warpIsAgainstWall);
	}

	private (int, int) ConvertCoordinates(double x, double y)
	{
		double num = (x - (double)leftEdge) / spriteScale;
		double num2 = (y - (double)topEdge) / spriteScale;
		x = num;
		y = num2;
		num = x / 16.0;
		double num3 = y / 16.0;
		x = num;
		y = num3;
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		layout.GetValue("height");
		Border border = GetBorderThickness(layout);
		value = (int)Math.Floor(x) - border.West;
		int num4 = (int)Math.Floor(y) - border.North;
		int xx = value;
		int yy = num4;
		return (xx, yy);
	}

	/// <summary>
	/// Gets the block index and collision index.
	/// </summary>
	public (int blockIndex, int collisionIndex) GetBlock(double x, double y)
	{
		lastDrawX = -1;
		lastDrawY = -1;
		double num = (x - (double)leftEdge) / spriteScale;
		double num2 = (y - (double)topEdge) / spriteScale;
		x = num;
		y = num2;
		num = x / 16.0;
		double num3 = y / 16.0;
		x = num;
		y = num3;
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		Border border = GetBorderThickness(layout);
		value = (int)x - border.West;
		int num4 = (int)y - border.North;
		int xx = value;
		int yy = num4;
		if (xx < 0 || yy < 0 || xx >= width || yy >= height)
		{
			return (blockIndex: -1, collisionIndex: -1);
		}
		int modelAddress = layout.GetAddress("blockmap") + (yy * width + xx) * 2;
		int data = model.ReadMultiByteValue(modelAddress, 2);
		return (blockIndex: data & 0x3FF, collisionIndex: data >> 10);
	}

	/// <summary>
	/// Drawing the same tile twice in a row is skipped (a drag over one tile draws it once).
	/// A new click is always drawn, also when it is on the tile that was drawn last: after undo, or with another collision.
	/// </summary>
	public void StartNewStroke()
	{
		lastDrawX = -1;
		lastDrawY = -1;
	}

	/// <summary>
	/// If collisionIndex is not valid, it's ignored.
	/// If blockIndex is not valid, it's ignored.
	/// </summary>
	public void DrawBlock(ModelDelta token, int blockIndex, int collisionIndex, double x, double y)
	{
		waveFunctionActive?.Cancel();
		var (xx, yy) = ConvertCoordinates(x, y);
		DrawBlock(token, blockIndex, collisionIndex, xx, yy);
	}

	public void DrawBlock(ModelDelta token, int blockIndex, int collisionIndex, int xx, int yy)
	{
		waveFunctionActive?.Cancel();
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		Border border = GetBorderThickness(layout);
		xx = xx.LimitToRange(0, width - 1);
		yy = yy.LimitToRange(0, height - 1);
		if (lastDrawX != xx || lastDrawY != yy)
		{
			int modelAddress = layout.GetAddress("blockmap") + (yy * width + xx) * 2;
			int num = model.ReadMultiByteValue(modelAddress, 2);
			int high = num >> 10;
			int low = num & 0x3FF;
			if (blockIndex >= 0 && blockIndex < blockRenders.Count)
			{
				low = blockIndex;
			}
			if (collisionIndex >= 0 && collisionIndex <= 63)
			{
				high = collisionIndex;
			}
			lastDrawVal = model.ReadMultiByteValue(modelAddress, 2);
			value = xx;
			int num2 = yy;
			lastDrawX = value;
			lastDrawY = num2;
			model.WriteMultiByteValue(modelAddress, 2, token, (high << 10) | low);
			CanvasPixelViewModel canvas = new CanvasPixelViewModel(pixelWidth, pixelHeight, PixelData);
			bool num3 = blockIndex >= 0 && blockIndex < blockRenders.Count;
			bool updateHighlight = collisionIndex == collisionHighlight && collisionHighlight != -1;
			num2 = (xx + border.West) * 16;
			int num4 = (yy + border.North) * 16;
			xx = num2;
			yy = num4;
			if (num3)
			{
				canvas.Draw(blockRenders[blockIndex], xx, yy);
			}
			if (updateHighlight && xx < pixelWidth && yy < pixelHeight)
			{
				HighlightCollision(PixelData, xx, yy);
			}
			if (num3 | updateHighlight)
			{
				NotifyPropertyChanged("PixelData");
			}
			tutorials.Complete(Tutorial.LeftClickMap_DrawBlock);
		}
	}

	public void Draw9Grid(ModelDelta token, int[,] grid, double x, double y)
	{
		waveFunctionActive?.Cancel();
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		(int, int) tuple = ConvertCoordinates(x, y);
		int xx = tuple.Item1;
		int yy = tuple.Item2;
		xx = xx.LimitToRange(0, width - 2);
		yy = yy.LimitToRange(0, height - 2);
		Draw9Grid(token, grid, xx, yy);
	}

	public void DiscoverCornersFor9Grid(int[,] grid)
	{
		innerCornersFor9Grid = null;
		LayoutModel layout = new LayoutModel(GetLayout());
		int np7 = grid[0, 0] & 0x3FF;
		int np8 = grid[1, 0] & 0x3FF;
		int np9 = grid[2, 0] & 0x3FF;
		int np10 = grid[0, 1] & 0x3FF;
		_ = grid[1, 1];
		int np11 = grid[2, 1] & 0x3FF;
		int np12 = grid[0, 2] & 0x3FF;
		int np13 = grid[1, 2] & 0x3FF;
		int np14 = grid[2, 2] & 0x3FF;
		AutoDictionary<int, int> corner7 = new AutoDictionary<int, int>((int _) => 0);
		AutoDictionary<int, int> corner9 = new AutoDictionary<int, int>((int _) => 0);
		AutoDictionary<int, int> corner10 = new AutoDictionary<int, int>((int _) => 0);
		AutoDictionary<int, int> corner11 = new AutoDictionary<int, int>((int _) => 0);
		foreach (MapModel map in GetAllMaps())
		{
			if (map?.Layout?.PrimaryBlockset == null || map.Layout.SecondaryBlockset == null || (map.Layout.PrimaryBlockset.Start != layout.PrimaryBlockset.Start && map.Layout.SecondaryBlockset.Start != layout.SecondaryBlockset.Start))
			{
				continue;
			}
			BlockCells blockMap = map.Layout.BlockMap;
			if (blockMap.Model == null || blockMap.Start < 0 || blockMap.Width <= 0 || blockMap.Height <= 0)
			{
				continue;
			}
			for (int y = 0; y < blockMap.Height; y++)
			{
				bool topEdge = y == 0;
				bool bottomEdge = y == blockMap.Height - 1;
				for (int x = 0; x < blockMap.Width; x++)
				{
					bool leftEdge = x == 0;
					bool rightEdge = x == blockMap.Width - 1;
					int block = blockMap[x, y].Block;
					if (!rightEdge && !bottomEdge && blockMap[x + 1, y].Tile.IsAny(np14, np13) && blockMap[x, y + 1].Tile.IsAny(np14, np11))
					{
						corner7[block]++;
					}
					if (!leftEdge && !bottomEdge && blockMap[x - 1, y].Tile.IsAny(np12, np13) && blockMap[x, y + 1].Tile.IsAny(np12, np10))
					{
						corner9[block]++;
					}
					if (!rightEdge && !topEdge && blockMap[x + 1, y].Tile.IsAny(np8, np9) && blockMap[x, y - 1].Tile.IsAny(np11, np9))
					{
						corner10[block]++;
					}
					if (!leftEdge && !topEdge && blockMap[x - 1, y].Tile.IsAny(np7, np8) && blockMap[x, y - 1].Tile.IsAny(np10, np7))
					{
						corner11[block]++;
					}
				}
			}
		}
		int[,] corners = new int[2, 2];
		int defaultBlock = grid[1, 1] & 0x3FF;
		int key = corner7.MostCommonKey();
		corners[0, 0] = ((key != 0) ? key : defaultBlock);
		key = corner9.MostCommonKey();
		corners[1, 0] = ((key != 0) ? key : defaultBlock);
		key = corner10.MostCommonKey();
		corners[0, 1] = ((key != 0) ? key : defaultBlock);
		key = corner11.MostCommonKey();
		corners[1, 1] = ((key != 0) ? key : defaultBlock);
		innerCornersFor9Grid = corners;
	}

	public void PrepareFor9GridDraw(int[,] grid)
	{
		LayoutModel layout = new LayoutModel(GetLayout());
		current9gridInteractionMap = new bool[layout.Width, layout.Height];
	}

	public static int Get9GridBlock(bool[,] map, Point p, int[,] grid9, int[,] corners)
	{
		int neighborhood = 0;
		for (int y = -1; y < 2; y++)
		{
			for (int x = -1; x < 2; x++)
			{
				if ((p.X + x).InRange(0, map.GetLength(0)) && (p.Y + y).InRange(0, map.GetLength(1)))
				{
					int bit = 8 - ((y + 1) * 3 + x + 1);
					neighborhood |= (map[p.X + x, p.Y + y] ? 1 : 0) << bit;
				}
			}
		}
		return neighborhood switch
		{
			432 => grid9[2, 2], 
			436 => grid9[2, 2], 
			500 => grid9[2, 2], 
			496 => grid9[2, 2], 
			216 => grid9[0, 2], 
			217 => grid9[0, 2], 
			473 => grid9[0, 2], 
			472 => grid9[0, 2], 
			54 => grid9[2, 0], 
			310 => grid9[2, 0], 
			311 => grid9[2, 0], 
			55 => grid9[2, 0], 
			27 => grid9[0, 0], 
			91 => grid9[0, 0], 
			31 => grid9[0, 0], 
			95 => grid9[0, 0], 
			504 => grid9[1, 2], 
			508 => grid9[1, 2], 
			505 => grid9[1, 2], 
			509 => grid9[1, 2], 
			63 => grid9[1, 0], 
			319 => grid9[1, 0], 
			127 => grid9[1, 0], 
			383 => grid9[1, 0], 
			219 => grid9[0, 1], 
			475 => grid9[0, 1], 
			223 => grid9[0, 1], 
			479 => grid9[0, 1], 
			438 => grid9[2, 1], 
			502 => grid9[2, 1], 
			439 => grid9[2, 1], 
			503 => grid9[2, 1], 
			510 => corners[0, 0], 
			507 => corners[1, 0], 
			447 => corners[0, 1], 
			255 => corners[1, 1], 
			_ => grid9[1, 1], 
		};
	}

	public void Draw9Grid(ModelDelta token, int[,] grid, int x, int y)
	{
		waveFunctionActive?.Cancel();
		int[,] innerCornersFor9Grid = this.innerCornersFor9Grid ?? new int[2, 2]
		{
			{
				grid[1, 1],
				grid[1, 1]
			},
			{
				grid[1, 1],
				grid[1, 1]
			}
		};
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		current9gridInteractionMap[x, y] = true;
		current9gridInteractionMap[x + 1, y] = true;
		current9gridInteractionMap[x, y + 1] = true;
		current9gridInteractionMap[x + 1, y + 1] = true;
		int start = layout.GetAddress("blockmap");
		lock (pixelWriteLock)
		{
			for (int dy = -1; dy < 3; dy++)
			{
				for (int dx = -1; dx < 3; dx++)
				{
					value = x + dx;
					int num = y + dy;
					int xx = value;
					int yy = num;
					if (xx.InRange(0, width - 1) && yy.InRange(0, height - 1) && current9gridInteractionMap[xx, yy])
					{
						int chosenBlock = Get9GridBlock(current9gridInteractionMap, new Point(xx, yy), grid, innerCornersFor9Grid);
						model.WriteMultiByteValue(start + (yy * width + xx) * 2, 2, token, chosenBlock);
					}
				}
			}
		}
		ClearPixelCache();
	}

	public void DrawBlocks(ModelDelta token, int[,] tiles, Point source, Point destination)
	{
		waveFunctionActive?.Cancel();
		while (Math.Abs(destination.X - source.X) % tiles.GetLength(0) != 0)
		{
			destination -= new Point(1, 0);
		}
		while (Math.Abs(destination.Y - source.Y) % tiles.GetLength(1) != 0)
		{
			destination -= new Point(0, 1);
		}
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		int start = layout.GetAddress("blockmap");
		int changeCount = 0;
		lock (pixelWriteLock)
		{
			for (int x = 0; x < tiles.GetLength(0); x++)
			{
				for (int y = 0; y < tiles.GetLength(1); y++)
				{
					if (destination.X + x >= 0 && destination.Y + y >= 0 && destination.X + x < width && destination.Y + y < height)
					{
						int address = start + ((destination.Y + y) * width + destination.X + x) * 2;
						if (model.ReadMultiByteValue(address, 2) != tiles[x, y])
						{
							model.WriteMultiByteValue(address, 2, token, tiles[x, y]);
							changeCount++;
						}
					}
				}
			}
		}
		if (changeCount > 0)
		{
			ClearPixelCache();
		}
	}

	public void RepeatBlock(Func<ModelDelta> futureToken, IReadOnlyList<int> blockOptions, int collision, int x, int y, int w, int h, bool refreshScreen)
	{
		waveFunctionActive?.Cancel();
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		int start = layout.GetAddress("blockmap");
		int changeCount = 0;
		Random rnd = new Random();
		lock (pixelWriteLock)
		{
			for (int xx = 0; xx < w; xx++)
			{
				for (int yy = 0; yy < h; yy++)
				{
					if (x + xx >= 0 && y + yy >= 0 && x + xx < width && y + yy < height)
					{
						int address = start + ((yy + y) * width + xx + x) * 2;
						int blockValue = (lastDrawVal = model.ReadMultiByteValue(address, 2));
						int block = blockOptions[0];
						if (blockOptions.Count > 1)
						{
							block = rnd.From(blockOptions);
						}
						if (block >= 0)
						{
							blockValue = (blockValue & 0xFC00) + block;
						}
						if (collision >= 0)
						{
							blockValue = (blockValue & 0x3FF) + (collision << 10);
						}
						if (blockValue != lastDrawVal)
						{
							model.WriteMultiByteValue(address, 2, futureToken(), blockValue);
							changeCount++;
						}
					}
				}
			}
		}
		if ((changeCount > 0) & refreshScreen)
		{
			ClearPixelCache();
		}
	}

	public void RepeatBlocks(Func<ModelDelta> futureToken, int[,] blockValues, int x, int y, int w, int h, bool refreshScreen)
	{
		waveFunctionActive?.Cancel();
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		int start = layout.GetAddress("blockmap");
		int changeCount = 0;
		lock (pixelWriteLock)
		{
			for (int xx = 0; xx < w; xx++)
			{
				for (int yy = 0; yy < h; yy++)
				{
					if (x + xx >= 0 && y + yy >= 0 && x + xx < width && y + yy < height)
					{
						int address = start + ((yy + y) * width + xx + x) * 2;
						int block = ((blockValues == null) ? (-1) : blockValues[xx % blockValues.GetLength(0), yy % blockValues.GetLength(1)]);
						if (block == -1 && collisionHighlight >= 0)
						{
							block = (model.ReadMultiByteValue(address, 2) & 0x3FF) | (collisionHighlight << 10);
						}
						if (block != -1 && model.ReadMultiByteValue(address, 2) != block)
						{
							model.WriteMultiByteValue(address, 2, futureToken(), block);
							changeCount++;
						}
					}
				}
			}
		}
		if ((changeCount > 0) & refreshScreen)
		{
			ClearPixelCache();
		}
	}

	public int[,] ReadRectangle(int x, int y, int w, int h)
	{
		int[,] results = new int[w, h];
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		int start = layout.GetAddress("blockmap");
		for (int xx = 0; xx < w; xx++)
		{
			for (int yy = 0; yy < h; yy++)
			{
				if (x + xx >= 0 && y + yy >= 0 && x + xx < width && y + yy < height)
				{
					int address = start + ((yy + y) * width + xx + x) * 2;
					results[xx, yy] = model.ReadMultiByteValue(address, 2);
				}
			}
		}
		return results;
	}

	public void PaintBlock(ModelDelta token, int blockIndex, int collisionIndex, double x, double y)
	{
		waveFunctionActive?.Cancel();
		if (blockIndex == -1)
		{
			return;
		}
		double num = (x - (double)leftEdge) / spriteScale;
		double num2 = (y - (double)topEdge) / spriteScale;
		x = num;
		y = num2;
		num = x / 16.0;
		double num3 = y / 16.0;
		x = num;
		y = num3;
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		Border border = GetBorderThickness(layout);
		value = (int)x - border.West;
		int num4 = (int)y - border.North;
		int xx = value;
		int yy = num4;
		if (xx >= 0 && yy >= 0 && xx <= width && yy <= height)
		{
			int start = layout.GetAddress("blockmap");
			Point size = new Point(width, height);
			if (collisionIndex < 0)
			{
				collisionIndex = lastDrawVal >> 10;
			}
			value = lastDrawVal;
			int num5 = (collisionIndex << 10) | blockIndex;
			int before = value;
			int after = num5;
			lock (pixelWriteLock)
			{
				PaintBlock(token, new Point[4]
				{
					new Point(xx - 1, yy),
					new Point(xx + 1, yy),
					new Point(xx, yy - 1),
					new Point(xx, yy + 1)
				}, size, start, before, after);
			}
			ClearPixelCache();
		}
	}

	private void PaintBlock(ModelDelta token, Point[] firstPoints, Point size, int start, int before, int after)
	{
		waveFunctionActive?.Cancel();
		if (before == after)
		{
			return;
		}
		Stack<Point> pending = new Stack<Point>(firstPoints);
		while (pending.Count > 0)
		{
			Point p = pending.Pop();
			if (p.X >= 0 && p.Y >= 0 && p.X < size.X && p.Y < size.Y)
			{
				int address = start + (p.Y * size.X + p.X) * 2;
				if (model.ReadMultiByteValue(address, 2) == before)
				{
					model.WriteMultiByteValue(address, 2, token, after);
					pending.Push(p + new Point(-1, 0));
					pending.Push(p + new Point(1, 0));
					pending.Push(p + new Point(0, -1));
					pending.Push(p + new Point(0, 1));
				}
			}
		}
	}

	public void PaintBlockBag(ModelDelta token, List<int> blockIndexes, int collisionIndex, double x, double y)
	{
		waveFunctionActive?.Cancel();
		if (blockIndexes.Count < 1)
		{
			return;
		}
		double num = (x - (double)leftEdge) / spriteScale;
		double num2 = (y - (double)topEdge) / spriteScale;
		x = num;
		y = num2;
		num = x / 16.0;
		double num3 = y / 16.0;
		x = num;
		y = num3;
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		Border border = GetBorderThickness(layout);
		value = (int)x - border.West;
		int num4 = (int)y - border.North;
		int xx = value;
		int yy = num4;
		if (xx < 0 || yy < 0 || xx > width || yy > height)
		{
			return;
		}
		int start = layout.GetAddress("blockmap");
		HashSet<Point> complete = new HashSet<Point>
		{
			new Point(xx, yy)
		};
		List<Point> check = new List<Point>
		{
			new Point(xx - 1, yy),
			new Point(xx + 1, yy),
			new Point(xx, yy - 1),
			new Point(xx, yy + 1)
		};
		List<int> targets = blockIndexes.Select((int bi) => (collisionIndex << 10) | bi).ToList();
		Random rnd = new Random();
		lock (pixelWriteLock)
		{
			while (check.Count > 0)
			{
				Point p = check[check.Count - 1];
				check.RemoveAt(check.Count - 1);
				if (p.X >= 0 && p.Y >= 0 && p.X < width && p.Y < height && !complete.Contains(p))
				{
					complete.Add(p);
					int address = start + (p.Y * width + p.X) * 2;
					if (model.ReadMultiByteValue(address, 2) == lastDrawVal)
					{
						model.WriteMultiByteValue(address, 2, token, rnd.From(targets));
						check.AddRange(new Point[4]
						{
							new Point(p.X - 1, p.Y),
							new Point(p.X + 1, p.Y),
							new Point(p.X, p.Y - 1),
							new Point(p.X, p.Y + 1)
						});
					}
				}
			}
		}
		ClearPixelCache();
	}

	private IEnumerable<Point> GetAllMatchingConnectedBlocks(int x, int y)
	{
		_003C_003Ec__DisplayClass226_0 CS_0024_003C_003E8__locals7 = default;
		CS_0024_003C_003E8__locals7._003C_003E4__this = this;
		HashSet<Point> added = new HashSet<Point>();
		Queue<Point> toAdd = new Queue<Point>();
		toAdd.Enqueue(new Point(x, y));
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		CS_0024_003C_003E8__locals7.width = value;
		int height = value2;
		CS_0024_003C_003E8__locals7.start = layout.GetAddress("blockmap");
		_ = CS_0024_003C_003E8__locals7;
		_ = y;
		_ = CS_0024_003C_003E8__locals7;
		_ = x;
		int matchBlock = read(new Point(x, y));
		while (toAdd.Count > 0)
		{
			Point current = toAdd.Dequeue();
			if (!added.Contains(current) && current.X >= 0 && current.X < CS_0024_003C_003E8__locals7.width && current.Y >= 0 && current.Y < height && read(current) == matchBlock)
			{
				yield return current;
				added.Add(current);
				toAdd.Enqueue(current + new Point(-1, 0));
				toAdd.Enqueue(current + new Point(1, 0));
				toAdd.Enqueue(current + new Point(0, -1));
				toAdd.Enqueue(current + new Point(0, 1));
			}
		}
		int read(Point p)
		{
			return model.ReadMultiByteValue(CS_0024_003C_003E8__locals7.start + (p.Y * CS_0024_003C_003E8__locals7.width + p.X) * 2, 2);
		}
	}

	/// <param name="wave">A function that, for a given x/y pair, returns a superposition of possible block probabilities for that cell, based on its known neighbors.</param>
	public async void PaintWaveFunction(ModelDelta token, double x, double y, Func<int, int, WaveCell> wave, CancellationToken cancelToken)
	{
		waveFunctionActive?.Cancel();
		waveFunctionActive = CancellationTokenSource.CreateLinkedTokenSource(cancelToken);
		cancelToken = waveFunctionActive.Token;
		double num = (x - (double)leftEdge) / spriteScale;
		double num2 = (y - (double)topEdge) / spriteScale;
		x = num;
		y = num2;
		num2 = x / 16.0;
		num = y / 16.0;
		x = num2;
		y = num;
		ModelArrayElement layout = GetLayout();
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		Border border = GetBorderThickness(layout);
		value = (int)x - border.West;
		int num3 = (int)y - border.North;
		int xx = value;
		int yy = num3;
		if (xx < 0 || yy < 0 || xx >= width || yy >= height)
		{
			return;
		}
		int start = layout.GetAddress("blockmap");
		Point right = new Point(1, 0);
		Point down = new Point(0, 1);
		Random rnd = new Random();
		Dictionary<Point, WaveCell> toDraw = new Dictionary<Point, WaveCell>();
		List<Point> allCells = GetAllMatchingConnectedBlocks(xx, yy).ToList();
		int originalValue = model.ReadMultiByteValue(start + (yy * width + xx) * 2, 2);
		lock (pixelWriteLock)
		{
			foreach (Point cell in allCells)
			{
				Fill(cell, 0);
			}
			foreach (Point cell2 in allCells)
			{
				toDraw[cell2] = wave(cell2.X, cell2.Y);
			}
		}
		List<CollapseAttempt> stack = new List<CollapseAttempt>();
		int delayCount = 0;
		int attemptLimit = 10;
		if (toDraw.Count < 300)
		{
			attemptLimit *= 2;
		}
		while (toDraw.Count > 0)
		{
			IEnumerable<WaveCell> cellsWithRestrictions = toDraw.Values.Where((WaveCell waveCell) => waveCell.HasRestrictions);
			int smallest = cellsWithRestrictions.Select((WaveCell v) => v.Probabilities.Count).DefaultIfEmpty(0).Min();
			if (smallest > 0 && (stack.Count == 0 || stack.Sum((CollapseAttempt item) => item.AttemptCount) < attemptLimit) && !cancelToken.IsCancellationRequested)
			{
				List<WaveCell> restrictedCells = cellsWithRestrictions.Where((WaveCell waveCell) => waveCell.Probabilities.Count == smallest).ToList();
				WaveCell cell3 = rnd.From(restrictedCells);
				Point point = toDraw.Keys.Single((Point key) => toDraw[key] == cell3);
				int attempt = cell3.Collapse(rnd);
				List<WaveSpot> uncollapsedNeighbors = GetUncollapsedNeighbors(point, toDraw);
				stack.Add(new CollapseAttempt(new WaveSpot(point, cell3), attempt & 0x3FF, uncollapsedNeighbors));
				lock (pixelWriteLock)
				{
					Fill(point, attempt);
				}
				toDraw.Remove(point);
				foreach (Point neighbor in new List<Point>
				{
					point - right,
					point + right,
					point - down,
					point + down,
					point - right - down,
					point + right - down,
					point - right + down,
					point + right + down
				})
				{
					if (toDraw.ContainsKey(neighbor))
					{
						toDraw[neighbor] = wave(neighbor.X, neighbor.Y);
					}
				}
			}
			else
			{
				if (cancelToken.IsCancellationRequested)
				{
					RestoreBlankCells(toDraw.Keys.ToList());
					break;
				}
				if (stack.Count == 0)
				{
					RestoreBlankCells(toDraw.Keys.ToList());
					viewPort.RaiseError("Wave Function Collapse failed: no valid options remain.");
					break;
				}
				CollapseAttempt lastAttempt = stack.Last();
				stack.RemoveAt(stack.Count - 1);
				toDraw[lastAttempt.SpotToCollapse.CollapsedPoint] = lastAttempt.SpotToCollapse.CellBeforeCollapse;
				foreach (WaveSpot neighbor2 in lastAttempt.NeighborsBeforeCollapse)
				{
					toDraw[neighbor2.CollapsedPoint] = neighbor2.CellBeforeCollapse;
				}
				lock (pixelWriteLock)
				{
					Fill(lastAttempt.SpotToCollapse.CollapsedPoint, 0);
				}
				CollapseProbability badOption = lastAttempt.SpotToCollapse.CellBeforeCollapse.Probabilities.Single((CollapseProbability prob) => prob.Block == lastAttempt.ChosenCollapse);
				lastAttempt.SpotToCollapse.CellBeforeCollapse.Probabilities.Remove(badOption);
				if (stack.Count > 0)
				{
					stack[stack.Count - 1].AttemptCount++;
				}
			}
			delayCount++;
			if (delayCount == 50)
			{
				await Task.Delay(5);
				delayCount = 0;
				ClearPixelCache();
			}
		}
		ClearPixelCache();
		void Fill(Point p, int value3)
		{
			model.WriteMultiByteValue(start + (p.Y * width + p.X) * 2, 2, token, value3);
		}
		void RestoreBlankCells(IEnumerable<Point> cells)
		{
			lock (pixelWriteLock)
			{
				foreach (Point p in cells)
				{
					if (model.ReadMultiByteValue(start + (p.Y * width + p.X) * 2, 2) == 0)
					{
						Fill(p, originalValue);
					}
				}
			}
		}
	}

	private static List<WaveSpot> GetUncollapsedNeighbors(Point point, Dictionary<Point, WaveCell> toDraw)
	{
		List<WaveSpot> results = new List<WaveSpot>();
		Point right = new Point(1, 0);
		Point down = new Point(0, 1);
		Point[] array = new Point[8]
		{
			-right - down,
			-right,
			-right + down,
			down,
			-down,
			right + down,
			right,
			right - down
		};
		foreach (Point direction in array)
		{
			if (toDraw.TryGetValue(point + direction, out WaveCell cell))
			{
				results.Add(new WaveSpot(point + direction, cell));
			}
		}
		return results;
	}

	public void UpdateEventLocation(IEventViewModel ev, double x, double y)
	{
		lastDrawX = -1;
		lastDrawY = -1;
		ModelArrayElement layout = GetLayout();
		Border border = GetBorderThickness(layout);
		if (border == null || ev == null)
		{
			return;
		}
		double num = (x - (double)leftEdge) / spriteScale;
		double num2 = (y - (double)topEdge) / spriteScale;
		x = num;
		y = num2;
		int num3 = (int)(x / 16.0) - border.West;
		int num4 = (int)(y / 16.0) - border.North;
		int xx = num3;
		int yy = num4;
		if ((ev.X == xx && ev.Y == yy) || xx < 0 || yy < 0)
		{
			return;
		}
		num3 = layout.GetValue("width");
		int value = layout.GetValue("height");
		int width = num3;
		int height = value;
		if (xx < width && yy < height)
		{
			movingEvent = true;
			try
			{
				ev.X = xx;
				ev.Y = yy;
			}
			finally
			{
				movingEvent = false;
			}
			SelectedEvent = ev;
			ClearPixelCache();
		}
	}

	public IReadOnlyList<IEventViewModel> EventsUnderCursor(double x, double y, bool autoSelect = true)
	{
		List<IEventViewModel> matches = new List<IEventViewModel>();
		if (showEvents == MapDisplayOptions.NoEvents)
		{
			return matches;
		}
		ModelArrayElement layout = GetLayout();
		Border border = GetBorderThickness(layout);
		int tileX = (int)((x - (double)LeftEdge) / SpriteScale / 16.0) - border.West;
		int tileY = (int)((y - (double)TopEdge) / SpriteScale / 16.0) - border.North;
		foreach (IEventViewModel e in GetEvents())
		{
			if (e.X == tileX && e.Y == tileY)
			{
				matches.Add(e);
			}
		}
		if (autoSelect && SelectedEvent != matches.LastOrDefault())
		{
			SelectedEvent = matches.LastOrDefault();
			ClearPixelCache();
		}
		return matches;
	}

	public IPixelViewModel AutoCrop(int warpID)
	{
		if (allOverworldSprites == null)
		{
			allOverworldSprites = GetOverworldSpriteRenders(model);
		}
		if (defaultOverworldSprite == null)
		{
			defaultOverworldSprite = GetDefaultOW(model);
		}
		ModelArrayElement map = GetMapModel();
		if (map == null)
		{
			return null;
		}
		EventGroupModel events = new EventGroupModel(this, GotoAddress, GotoBankMap, map.GetSubTable("events")[0], eventTemplate, allOverworldSprites, defaultOverworldSprite, BerryInfo, group, this.map);
		if (events.Warps.Count <= warpID)
		{
			return null;
		}
		WarpEventViewModel warp = events.Warps[warpID];
		return AutoCrop(warp.X, warp.Y);
	}

	public IPixelViewModel AutoCrop(int centerX, int centerY)
	{
		ModelArrayElement map = GetMapModel();
		if (map == null)
		{
			return null;
		}
		ModelArrayElement layout = GetLayout(map);
		if (layout == null)
		{
			return null;
		}
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		int startX = centerX - 3;
		int startY = centerY - 3;
		for (; startX < 0; startX++)
		{
		}
		for (; startY < 0; startY++)
		{
		}
		while (startX + 7 > width)
		{
			startX--;
		}
		while (startY + 7 > height)
		{
			startY--;
		}
		return ReadonlyPixelViewModel.Crop(this, startX * 16, startY * 16, 112, 112);
	}

	public void DeselectEvent()
	{
		if (selectedEvent != null)
		{
			SelectedEvent = null;
			ClearPixelCache();
		}
	}

	public IEnumerable<MapSlider> GetMapSliders()
	{
		IReadOnlyList<ConnectionModel> connections = GetConnections();
		if (connections == null)
		{
			yield break;
		}
		Border border = GetBorderThickness();
		if (border == null)
		{
			yield break;
		}
		int tileSize = (int)(16.0 * spriteScale);
		int id = 0;
		(int down, int up, int left, int right) connectionCount = (down: 0, up: 0, left: 0, right: 0);
		foreach (ConnectionModel connection in connections)
		{
			BlockMapViewModel map = GetNeighbor(connection, border);
			(int group, int map) sourceMapInfo = (group: group, map: this.map);
			if (connection.Direction == MapDirection.Up)
			{
				connectionCount.up++;
				yield return new ConnectionSlider(connection, sourceMapInfo, Notify, id, MapSliderIcons.LeftRight, tutorials, int.MinValue, int.MinValue, map.LeftEdge, map.BottomEdge - tileSize);
				yield return new ConnectionSlider(connection, sourceMapInfo, Notify, id + 1, MapSliderIcons.LeftRight, tutorials, map.RightEdge, int.MinValue, int.MinValue, map.BottomEdge - tileSize);
			}
			if (connection.Direction == MapDirection.Down)
			{
				connectionCount.down++;
				yield return new ConnectionSlider(connection, sourceMapInfo, Notify, id, tutorials: tutorials, right: map.LeftEdge, icon: MapSliderIcons.LeftRight, left: int.MinValue, top: map.TopEdge + tileSize);
				yield return new ConnectionSlider(connection, sourceMapInfo, Notify, id + 1, MapSliderIcons.LeftRight, tutorials, map.RightEdge, map.TopEdge + tileSize);
			}
			if (connection.Direction == MapDirection.Left)
			{
				connectionCount.left++;
				yield return new ConnectionSlider(connection, sourceMapInfo, Notify, id, MapSliderIcons.UpDown, tutorials, int.MinValue, int.MinValue, map.RightEdge - tileSize, map.TopEdge);
				yield return new ConnectionSlider(connection, sourceMapInfo, Notify, id + 1, tutorials: tutorials, right: map.RightEdge - tileSize, icon: MapSliderIcons.UpDown, left: int.MinValue, top: map.BottomEdge);
			}
			if (connection.Direction == MapDirection.Right)
			{
				connectionCount.right++;
				yield return new ConnectionSlider(connection, sourceMapInfo, Notify, id, MapSliderIcons.UpDown, tutorials, map.LeftEdge + tileSize, int.MinValue, int.MinValue, map.TopEdge);
				yield return new ConnectionSlider(connection, sourceMapInfo, Notify, id + 1, MapSliderIcons.UpDown, tutorials, map.LeftEdge + tileSize, map.BottomEdge);
			}
			id += 2;
		}
		int centerX = (LeftEdge + RightEdge - 20) / 2;
		int centerY = (TopEdge + BottomEdge - 20) / 2;
		yield return new ExpansionSlider(ResizeMapData, id, MapSliderIcons.ExtendUp, GetConnectionCommands(connections, MapDirection.Up), centerX, int.MinValue, int.MinValue, TopEdge);
		yield return new ExpansionSlider(ResizeMapData, id + 1, MapSliderIcons.ExtendDown, GetConnectionCommands(connections, MapDirection.Down), centerX, BottomEdge);
		Action<MapDirection, int> resize = ResizeMapData;
		int id2 = id + 2;
		IEnumerable<IMenuCommand> connectionCommands = GetConnectionCommands(connections, MapDirection.Left);
		int right = LeftEdge;
		yield return new ExpansionSlider(resize, id2, MapSliderIcons.ExtendLeft, connectionCommands, int.MinValue, centerY, right);
		yield return new ExpansionSlider(ResizeMapData, id + 3, MapSliderIcons.ExtendRight, GetConnectionCommands(connections, MapDirection.Right), RightEdge, centerY);
		void Notify()
		{
			NeighborsChanged.Raise(this);
		}
	}

	private IEnumerable<IMenuCommand> GetConnectionCommands(IReadOnlyList<ConnectionModel> connections, MapDirection direction)
	{
		List<int> toRemove = new List<int>();
		ConnectionInfo info = CanConnect(direction);
		if (info != null)
		{
			if (info.Size > 3)
			{
				yield return new MenuCommand<ConnectionInfo>("Create New Map", ConnectNewMap)
				{
					Parameter = info
				};
				yield return new MenuCommand<ConnectionInfo>("Connect Existing Map", ConnectExistingMap)
				{
					Parameter = info
				};
			}
			else if (info.Offset < 0)
			{
				yield return new MenuCommand<ConnectionInfo>("Create New Map", ConnectNewMap)
				{
					Parameter = info
				};
				yield return new MenuCommand<ConnectionInfo>("Connect Existing Map", ConnectExistingMap)
				{
					Parameter = info
				};
			}
			else
			{
				yield return new MenuCommand<ConnectionInfo>("Create New Map", ConnectNewMap)
				{
					Parameter = info
				};
				yield return new MenuCommand<ConnectionInfo>("Connect Existing Map", ConnectExistingMap)
				{
					Parameter = info
				};
			}
		}
		for (int i = 0; i < connections.Count; i++)
		{
			if (connections[i].Direction == direction)
			{
				toRemove.Add(i);
			}
		}
		if (toRemove.Count > 0)
		{
			yield return new MenuCommand<IReadOnlyList<int>>("Remove Connections", RemoveConnections)
			{
				Parameter = toRemove
			};
		}
	}

	private IEnumerable<MapModel> GetAllMaps()
	{
		ModelTable banks = model.GetTableModel("data.maps.banks");
		for (int i = 0; i < banks.Count; i++)
		{
			ModelArrayElement bank = banks[i];
			if (bank == null)
			{
				continue;
			}
			ModelTable maps = bank.GetSubTable("maps");
			for (int j = 0; j < maps.Count; j++)
			{
				ModelArrayElement mapList = maps[j];
				if (mapList != null)
				{
					ModelTable mapTable = mapList.GetSubTable("map");
					if (mapTable != null)
					{
						ModelArrayElement map = mapTable[0];
						yield return new MapModel(map, i, j);
					}
				}
			}
		}
	}

	private void ResizeMapData(MapDirection direction, int amount)
	{
		waveFunctionActive?.Cancel();
		if (amount == 0)
		{
			return;
		}
		tokenFactory();
		ModelArrayElement map = GetMapModel();
		ModelArrayElement layout = GetLayout(map);
		if (layout == null || !(model.GetNextRun(layout.GetAddress("blockmap")) is BlockmapRun run))
		{
			return;
		}
		int borderWidth = (layout.HasField("borderwidth") ? layout.GetValue("borderwidth") : 2);
		int borderHeight = (layout.HasField("borderheight") ? layout.GetValue("borderheight") : 2);
		BlockmapRun newRun = run.TryChangeSize(tokenFactory, direction, amount, borderWidth, borderHeight);
		if (newRun == null)
		{
			return;
		}
		int tileSize = (int)(16.0 * spriteScale);
		if (direction == MapDirection.Left)
		{
			LeftEdge -= amount * tileSize;
		}
		if (direction == MapDirection.Up)
		{
			TopEdge -= amount * tileSize;
		}
		foreach (ConnectionModel connection in GetConnections(map, group, this.map))
		{
			switch (direction)
			{
			case MapDirection.Left:
				if (connection.Direction == MapDirection.Down || connection.Direction == MapDirection.Up)
				{
					connection.Offset += amount;
					ConnectionModel inverse2 = connection.GetInverse();
					if (inverse2 != null)
					{
						inverse2.Offset -= amount;
					}
				}
				break;
			case MapDirection.Up:
				if (connection.Direction == MapDirection.Left || connection.Direction == MapDirection.Right)
				{
					connection.Offset += amount;
					ConnectionModel inverse = connection.GetInverse();
					if (inverse != null)
					{
						inverse.Offset -= amount;
					}
				}
				break;
			}
		}
		foreach (IEventViewModel e in GetEvents())
		{
			switch (direction)
			{
			case MapDirection.Left:
				e.X += amount;
				break;
			case MapDirection.Up:
				e.Y += amount;
				break;
			}
		}
		RefreshMapSize();
		NeighborsChanged.Raise(this);
		if (newRun.Start != run.Start)
		{
			InformRepoint(new DataMovedEventArgs("Map", newRun.Start));
		}
		tutorials.Complete(Tutorial.DragConnectionButtons_ResizeMap);
	}

	public void ConnectNewMap(ConnectionInfo info)
	{
		ViewPort.ChangeHistory.ChangeCompleted();
		using (viewPort.ChangeHistory.ContinueCurrentTransaction())
		{
			ModelDelta token = tokenFactory();
			new ModelTable(model, model.GetTable("data.maps.banks").Start, tokenFactory);
			tutorials.Complete(Tutorial.RightClick_CreateConnection);
			int option = MapRepointer.GetMapBankForNewMap("Maps are organized into banks. The game doesn't care, so you can use the banks however you like." + Environment.NewLine + "Which map bank do you want to use for the new map?");
			if (option == -1)
			{
				return;
			}
			ModelArrayElement map = GetMapModel();
			int size = info.Size;
			int size2 = info.Size;
			int width = size;
			int height = size2;
			LayoutModel layoutModel = new LayoutModel(GetLayout());
			if (info.Direction.IsAny(MapDirection.Up, MapDirection.Down))
			{
				height = Math.Min(layoutModel.Height, height);
			}
			else if (info.Direction.IsAny(MapDirection.Right, MapDirection.Left))
			{
				width = Math.Min(layoutModel.Width, width);
			}
			bool isZConnection = info.Direction.IsAny(MapDirection.Dive, MapDirection.Emerge);
			if (isZConnection)
			{
				height = info.Offset;
			}
			BlockMapViewModel otherMap = CreateNewMap(token, option, width, height);
			if (otherMap == null)
			{
				if (model.GetTable("data.maps.layouts") == null)
				{
					viewPort.RaiseError("Cannot create a new map when data.maps.layouts is missing.");
				}
				else
				{
					viewPort.RaiseError("Banks cannot have more than 127 maps.");
				}
				return;
			}
			ITableRun connections = GetOrCreateConnections(map, token);
			ModelArrayElement modelArrayElement = map.GetSubTable("connections")[0];
			int originalConnectionStart = connections.Start;
			connections = model.RelocateForExpansion(token, connections, connections.Length + connections.ElementLength);
			if (connections.Start != originalConnectionStart)
			{
				InformRepoint(new DataMovedEventArgs("Connections", connections.Start));
			}
			modelArrayElement.SetValue("count", connections.ElementCount + 1);
			new ConnectionModel(new ModelTable(model, connections.Start, tokenFactory, connections)[connections.ElementCount], group, this.map)
			{
				Offset = ((!isZConnection) ? info.Offset : 0),
				Direction = info.Direction,
				Unused = 0,
				MapGroup = otherMap.group,
				MapNum = otherMap.map
			};
			info = new ConnectionInfo(info.Size, (!isZConnection) ? (-info.Offset) : 0, info.OppositeDirection);
			ConnectionModel connectionModel = otherMap.AddConnection(info);
			connectionModel.Offset = ((!isZConnection) ? info.Offset : 0);
			connectionModel.MapGroup = MapID / 1000;
			connectionModel.MapNum = MapID % 1000;
			connectionModel.Unused = 0;
			RefreshMapSize();
			NeighborsChanged.Raise(this);
		}
		viewPort.ChangeHistory.ChangeCompleted();
	}

	private BlockMapViewModel CreateNewMap(ModelDelta token, int bank, int width, int height)
	{
		if (model.GetTable("data.maps.layouts") == null)
		{
			return null;
		}
		ITableRun mapTable = MapRepointer.AddNewMapToBank(bank);
		if (mapTable == null)
		{
			return null;
		}
		MapModel newMap = MapRepointer.CreateNewMap(token);
		LayoutModel layout = MapRepointer.CreateNewLayout(token);
		model.WriteValue(token, layout.Element.Start, width);
		model.WriteValue(token, layout.Element.Start + 4, height);
		layout.Element.SetAddress(Format.BlockMap, MapRepointer.CreateNewBlockMap(token, width, height));
		newMap.Element.SetAddress(Format.Layout, layout.Element.Start);
		model.UpdateArrayPointer(token, null, null, -1, mapTable.Start + mapTable.Length - 4, newMap.Element.Start);
		BlockMapViewModel blockMapViewModel = new BlockMapViewModel(fileSystem, tutorials, viewPort, format, eventTemplate, bank, mapTable.ElementCount - 1);
		blockMapViewModel.allOverworldSprites = allOverworldSprites;
		blockMapViewModel.BerryInfo = BerryInfo;
		blockMapViewModel.UpdateLayoutID();
		return blockMapViewModel;
	}

	private void ConnectExistingMap(ConnectionInfo info)
	{
		tokenFactory();
		Dictionary<int, ConnectionInfo> options = new Dictionary<int, ConnectionInfo>();
		ITableRun table = model.GetTable("data.maps.banks");
		ModelTable mapBanks = new ModelTable(model, table.Start, tokenFactory);
		for (int group = 0; group < mapBanks.Count; group++)
		{
			ModelTable maps = mapBanks[group].GetSubTable("maps");
			for (int map = 0; map < maps.Count; map++)
			{
				BlockMapViewModel mapVM = new BlockMapViewModel(fileSystem, tutorials, viewPort, format, eventTemplate, group, map)
				{
					allOverworldSprites = allOverworldSprites,
					BerryInfo = BerryInfo
				};
				ConnectionInfo newInfo = mapVM.CanConnect(info.OppositeDirection);
				if (newInfo != null)
				{
					options[mapVM.MapID] = newInfo;
				}
			}
		}
		List<int> keys = options.Keys.ToList();
		if (keys.Count == 0)
		{
			viewPort.RaiseError("There is no map that this map can be connected to in that direction.");
			return;
		}
		EnumViewModel enumViewModel = new EnumViewModel(keys.Select((int key) => MapIDToText(model, key)).ToArray());
		tutorials.Complete(Tutorial.RightClick_CreateConnection);
		if (fileSystem.ShowOptions("Pick a map", "Which map do you want to connect to?", new EnumViewModel[1][] { new EnumViewModel[1] { enumViewModel } }, new VisualOption
		{
			Index = 1,
			Option = "OK",
			ShortDescription = "Connect Existing Map"
		}) != -1)
		{
			int choice = keys[enumViewModel.Choice];
			BlockMapViewModel otherMap = new BlockMapViewModel(fileSystem, tutorials, viewPort, format, eventTemplate, choice / 1000, choice % 1000)
			{
				allOverworldSprites = allOverworldSprites,
				BerryInfo = BerryInfo
			};
			GetBlockSize();
			(int, int) otherSize = otherMap.GetBlockSize();
			if (info.Direction.IsAny(MapDirection.Left, MapDirection.Right))
			{
				info = info with
				{
					Offset = info.Offset - (otherSize.Item2 - info.Size) / 2
				};
			}
			else if (info.Direction.IsAny(MapDirection.Up, MapDirection.Down))
			{
				info = info with
				{
					Offset = info.Offset - (otherSize.Item1 - info.Size) / 2
				};
			}
			else if (info.Direction.IsAny(MapDirection.Dive, MapDirection.Emerge))
			{
				info = info with
				{
					Offset = 0
				};
			}
			ConnectionModel newConnection = AddConnection(info);
			if (newConnection != null)
			{
				newConnection.Offset = info.Offset;
				newConnection.Direction = info.Direction;
				newConnection.MapGroup = choice / 1000;
				newConnection.MapNum = choice % 1000;
				info = options[choice] with
				{
					Offset = -info.Offset
				};
				newConnection = otherMap.AddConnection(info);
				newConnection.Offset = info.Offset;
				newConnection.MapGroup = MapID / 1000;
				newConnection.MapNum = MapID % 1000;
				RefreshMapSize();
				NeighborsChanged.Raise(this);
				viewPort.ChangeHistory.ChangeCompleted();
			}
		}
	}

	private void RemoveConnections(IReadOnlyList<int> toRemove)
	{
		ModelDelta token = tokenFactory();
		ModelArrayElement map = GetMapModel();
		IReadOnlyList<ConnectionModel> connections = GetConnections(map, group, this.map);
		Border border = GetBorderThickness();
		for (int i = 0; i < toRemove.Count; i++)
		{
			GetNeighbor(connections[toRemove[i] - i], border).RemoveMatchedConnection(token, group, this.map, connections[toRemove[i] - i].Direction.Reverse());
			for (int j = toRemove[i] - i + 1; j < connections.Count - i; j++)
			{
				connections[j - 1].Direction = connections[j].Direction;
				connections[j - 1].Offset = connections[j].Offset;
				connections[j - 1].MapGroup = connections[j].MapGroup;
				connections[j - 1].MapNum = connections[j].MapNum;
			}
			ITableRun connectionsTable = connections[0].Table;
			if (connectionsTable.ElementCount == 1)
			{
				Erase(connectionsTable, token);
				continue;
			}
			ITableRun shorterTable = connectionsTable.Append(token, -1);
			model.ObserveRunWritten(token, shorterTable);
		}
		map.GetSubTable("connections")[0].SetValue("count", connections.Count - toRemove.Count);
		RefreshMapSize();
		NeighborsChanged.Raise(this);
		viewPort.ChangeHistory.ChangeCompleted();
	}

	/// <summary>
	/// Remove only this specific connection, because it's pair is being removed.
	/// </summary>
	private void RemoveMatchedConnection(ModelDelta token, int mapGroup, int mapNum, MapDirection direction)
	{
		if (mapGroup == group && mapNum == this.map)
		{
			return;
		}
		ModelArrayElement map = GetMapModel();
		IReadOnlyList<ConnectionModel> connections = GetConnections(map, group, this.map);
		for (int i = 0; i < (connections?.Count ?? 0); i++)
		{
			if (connections[i].Direction == direction && connections[i].MapGroup == mapGroup && connections[i].MapNum == mapNum)
			{
				for (int j = i + 1; j < connections.Count; j++)
				{
					connections[j - 1].Direction = connections[j].Direction;
					connections[j - 1].Offset = connections[j].Offset;
					connections[j - 1].MapGroup = connections[j].MapGroup;
					connections[j - 1].MapNum = connections[j].MapNum;
				}
				ITableRun connectionsTable = connections[0].Table;
				if (connectionsTable.ElementCount == 1)
				{
					Erase(connectionsTable, token);
				}
				else
				{
					ITableRun shorterTable = connectionsTable.Append(token, -1);
					model.ObserveRunWritten(token, shorterTable);
				}
				map.GetSubTable("connections")[0].SetValue("count", connections.Count - 1);
				RefreshMapSize();
				NeighborsChanged.Raise(this);
				break;
			}
		}
	}

	private ConnectionModel AddConnection(ConnectionInfo info)
	{
		ModelDelta token = tokenFactory();
		ModelArrayElement map = GetMapModel();
		ITableRun connections = GetOrCreateConnections(map, token);
		if (connections == null)
		{
			return null;
		}
		int count = connections.ElementCount;
		connections = connections.Append(token, 1);
		model.ObserveRunWritten(token, connections);
		ModelTable table = new ModelTable(model, connections.Start, tokenFactory, connections);
		ConnectionModel connectionModel = new ConnectionModel(table[count], group, this.map);
		token.ChangeData(model, table[count].Start, new byte[12]);
		connectionModel.Direction = info.Direction;
		return connectionModel;
	}

	private ITableRun GetOrCreateConnections(ModelArrayElement map, ModelDelta token)
	{
		if (map == null)
		{
			return null;
		}
		ModelTable connectionsAndCountTable = map.GetSubTable("connections");
		if (connectionsAndCountTable == null || map.Model.GetNextRun(connectionsAndCountTable.Run.Start).Start != connectionsAndCountTable.Run.Start)
		{
			int newConnectionsAndCountTable = MapRepointer.CreateNewConnections(token);
			model.UpdateArrayPointer(token, null, null, -1, map.Start + 12, newConnectionsAndCountTable);
			connectionsAndCountTable = map.GetSubTable("connections");
		}
		ModelArrayElement connectionsAndCount = connectionsAndCountTable[0];
		ITableRun connections;
		if (connectionsAndCount.GetValue("count") == 0)
		{
			int newConnectionTableStart = model.FindFreeSpace(model.FreeSpaceStart, 12);
			string childContent = "direction:: offset:: mapGroup. mapNum. unused:";
			string lengthToken = "/count";
			List<ArrayRunElementSegment> childSegments = ArrayRun.ParseSegments(childContent, model);
			IStreamEndStrategy parentStrategy = TableStreamRun.ParseEndStream(model, "connections", lengthToken, childSegments, connectionsAndCountTable.Run.ElementContent);
			connections = new TableStreamRun(model, newConnectionTableStart, SortedSpan.One(connectionsAndCount.Start + 4), "[" + childContent + "]" + lengthToken, childSegments, parentStrategy, 0);
			connectionsAndCount.SetAddress("connections", newConnectionTableStart);
			InformCreate(new DataMovedEventArgs("Connection", newConnectionTableStart));
		}
		else
		{
			ModelTable connectionsTable = connectionsAndCount.GetSubTable("connections");
			if (connectionsTable == null)
			{
				return null;
			}
			connections = connectionsTable.Run;
		}
		return connections;
	}

	private ModelTable CreateEventTable(ModelArrayElement map)
	{
		ModelDelta token = tokenFactory();
		int eventAddress = MapRepointer.CreateNewEvents(token);
		model.UpdateArrayPointer(token, map.Table.ElementContent[1], map.Table.ElementContent, 0, map.Start + 4, eventAddress);
		return map.GetSubTable("events");
	}

	public bool CanEditTileset(string type)
	{
		MapModel model = new MapModel(GetMapModel(), group, map);
		int spriteAddress = model.Layout?.PrimaryBlockset?.TilesetAddress ?? (-1);
		int paletteAddress = model.Layout?.PrimaryBlockset?.PaletteAddress ?? (-1);
		if (type == "Secondary")
		{
			spriteAddress = model.Layout?.SecondaryBlockset?.TilesetAddress ?? (-1);
			paletteAddress = model.Layout?.SecondaryBlockset?.PaletteAddress ?? (-1);
		}
		if (this.model.GetNextRun(spriteAddress) is ISpriteRun sRun && sRun.Start == spriteAddress && this.model.GetNextRun(paletteAddress) is IPaletteRun pRun)
		{
			return pRun.Start == paletteAddress;
		}
		return false;
	}

	public void EditTileset(string type)
	{
		MapModel model = new MapModel(GetMapModel(), group, map);
		if (type == "Primary")
		{
			ViewPort.Tools.SpriteTool.SpriteAddress = model.Layout.PrimaryBlockset.TilesetAddress;
			ViewPort.Tools.SpriteTool.PaletteAddress = model.Layout.PrimaryBlockset.PaletteAddress;
		}
		else
		{
			ViewPort.Tools.SpriteTool.SpriteAddress = model.Layout.SecondaryBlockset.TilesetAddress;
			ViewPort.Tools.SpriteTool.PaletteAddress = model.Layout.SecondaryBlockset.PaletteAddress;
		}
		ImageEditorViewModel newTab = new ImageEditorViewModel(ViewPort.ChangeHistory, this.model, ViewPort.Tools.SpriteTool.SpriteAddress, ViewPort.Save, ViewPort.Tools.SpriteTool.PaletteAddress);
		TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(newTab);
		ViewPort.MapEditor.RaiseRequestTabChange(args);
		if (newTab.CanEditTilesetWidth)
		{
			newTab.CurrentTilesetWidth = 16.LimitToRange(newTab.MinimumTilesetWidth, newTab.MaximumTilesetWidth);
		}
	}

	public ObjectEventViewModel CreateObjectEvent(int graphics, int scriptAddress)
	{
		tokenFactory();
		ModelArrayElement map = GetMapModel();
		if (map == null)
		{
			return null;
		}
		ModelTable eventsTable = map.GetSubTable("events");
		if (eventsTable == null)
		{
			eventsTable = CreateEventTable(map);
		}
		ModelArrayElement events = eventsTable[0];
		ModelArrayElement element = AddEvent(events, tokenFactory, "objectCount", "objects");
		int targetID = 1;
		ModelTable eventTable;
		for (HashSet<int> takenIDs = (events.TryGetSubTable("objects", out eventTable) ? eventTable.Select((ModelArrayElement ev) => ev.TryGetValue("id", out var value) ? value : 0).ToHashSet() : new HashSet<int>()); targetID < element.Table.ElementCount && takenIDs.Contains(targetID); targetID++)
		{
		}
		if (allOverworldSprites == null)
		{
			allOverworldSprites = GetOverworldSpriteRenders(model);
		}
		if (defaultOverworldSprite == null)
		{
			defaultOverworldSprite = GetDefaultOW(model);
		}
		ObjectEventViewModel newEvent = new ObjectEventViewModel(this, GotoAddress, element, eventTemplate, allOverworldSprites, defaultOverworldSprite, BerryInfo)
		{
			X = 0,
			Y = 0,
			Elevation = 0,
			ObjectID = targetID,
			ScriptAddress = scriptAddress,
			Graphics = graphics,
			RangeX = 0,
			RangeY = 0,
			Flag = 0,
			MoveType = 0,
			TrainerType = 0,
			TrainerRangeOrBerryID = 0
		};
		newEvent.ClearUnused();
		SelectedEvent = newEvent;
		return newEvent;
	}

	public WarpEventViewModel CreateWarpEvent(int bank, int map)
	{
		ModelArrayElement mapModel = GetMapModel();
		if (mapModel == null)
		{
			return null;
		}
		ModelArrayElement events = mapModel.GetSubTable("events")[0];
		ModelArrayElement element = AddEvent(events, tokenFactory, "warpCount", "warps");
		return (WarpEventViewModel)(SelectedEvent = new WarpEventViewModel(element, GotoBankMap)
		{
			X = 0,
			Y = 0,
			Elevation = 0,
			Bank = bank,
			Map = map,
			WarpID = element.ArrayIndex + 1
		});
	}

	public ScriptEventViewModel CreateScriptEvent()
	{
		ModelArrayElement map = GetMapModel();
		if (map == null)
		{
			return null;
		}
		ModelArrayElement events = map.GetSubTable("events")[0];
		ModelArrayElement element = AddEvent(events, tokenFactory, "scriptCount", "scripts");
		return (ScriptEventViewModel)(SelectedEvent = new ScriptEventViewModel(GotoAddress, element, eventTemplate)
		{
			X = 0,
			Y = 0,
			Elevation = 0,
			Index = 0,
			Trigger = 0,
			ScriptAddress = -134217728
		});
	}

	public SignpostEventViewModel CreateSignpostEvent()
	{
		ModelArrayElement map = GetMapModel();
		if (map == null)
		{
			return null;
		}
		ModelArrayElement events = map.GetSubTable("events")[0];
		return (SignpostEventViewModel)(SelectedEvent = new SignpostEventViewModel(AddEvent(events, tokenFactory, "signpostCount", "signposts"), GotoAddress)
		{
			X = 0,
			Y = 0,
			Elevation = 0,
			Kind = 0,
			Pointer = -134217728
		});
	}

	public FlyEventViewModel CreateFlyEvent()
	{
		int region = GetMapModel().GetValue(Format.RegionSection);
		if (model.IsFRLG())
		{
			region -= 88;
		}
		ModelTable connections = model.GetTableModel("data.maps.fly.connections", tokenFactory);
		if (region < 0 || region >= connections.Count)
		{
			return null;
		}
		if (connections[region].GetValue("flight") != 0)
		{
			return null;
		}
		ModelTable spawns = model.GetTableModel("data.maps.fly.spawn", tokenFactory);
		int emptySpawn = -1;
		for (int i = 0; i < spawns.Count; i++)
		{
			if (spawns[i].GetValue("x") == 0 && spawns[i].GetValue("y") == 0 && spawns[i].GetValue("bank") == 0 && spawns[i].GetValue("map") == 0)
			{
				emptySpawn = i;
				break;
			}
		}
		if (emptySpawn == -1)
		{
			ITableRun newSpawns = model.RelocateForExpansion(tokenFactory(), spawns.Run, spawns.Run.Length + spawns.Run.ElementLength);
			newSpawns = newSpawns.Append(tokenFactory(), 1);
			model.ObserveRunWritten(tokenFactory(), newSpawns);
			if (newSpawns.Start != spawns.Run.Start)
			{
				InformRepoint(new DataMovedEventArgs("Fly Spawns", newSpawns.Start));
			}
			spawns = new ModelTable(model, newSpawns, tokenFactory);
			emptySpawn = spawns.Count - 1;
		}
		connections[region].SetValue("flight", emptySpawn + 1);
		connections[region].SetValue("bank", group);
		connections[region].SetValue("map", map);
		spawns[emptySpawn].SetValue("bank", group);
		spawns[emptySpawn].SetValue("map", map);
		NotifyPropertyChanged("CanCreateFlyEvent");
		return new FlyEventViewModel(spawns[emptySpawn], group, map, emptySpawn + 1);
	}

	public ModelArrayElement AddEvent(ModelArrayElement events, Func<ModelDelta> tokenFactory, string countName, string fieldName)
	{
		IDataModel model = events.Model;
		int value = events.GetValue(countName);
		ITableRun elementTable = events.GetSubTable(fieldName)?.Run;
		if (value == 0 || elementTable == null)
		{
			ArrayRunPointerSegment segment = (ArrayRunPointerSegment)events.Table.ElementContent.Single((ArrayRunElementSegment seg) => seg.Name == fieldName);
			int divider = segment.InnerFormat.LastIndexOf("/");
			int newTableStart = model.FindFreeSpace(model.FreeSpaceStart, 24);
			string childContent = segment.InnerFormat.Substring(0, divider);
			childContent = childContent.Substring(1, childContent.Length - 2);
			string lengthToken = segment.InnerFormat.Substring(divider);
			List<ArrayRunElementSegment> childSegments = ArrayRun.ParseSegments(childContent, model);
			IStreamEndStrategy parentStrategy = TableStreamRun.ParseEndStream(model, fieldName, lengthToken, childSegments, events.Table.ElementContent);
			elementTable = new TableStreamRun(model, newTableStart, SortedSpan.One(events.Table.ElementContent.Until((ArrayRunElementSegment seg) => seg.Name == fieldName).Sum((ArrayRunElementSegment seg) => seg.Length) + events.Table.Start), segment.InnerFormat, childSegments, parentStrategy, 0);
			events.SetAddress(fieldName, newTableStart);
		}
		ModelDelta token = tokenFactory();
		ITableRun newRun = elementTable.Append(token, 1);
		if (model.GetNextRun(newRun.Start + 1).Start != newRun.Start)
		{
			model.ClearFormat(token, newRun.Start + 1, newRun.Length - 1);
		}
		model.ObserveRunWritten(token, newRun);
		if (newRun.Start != elementTable.Start)
		{
			InformRepoint(new DataMovedEventArgs(fieldName, newRun.Start));
		}
		return new ModelArrayElement(model, newRun.Start, newRun.ElementCount - 1, tokenFactory, newRun);
	}

	private void Erase(ITableRun table, ModelDelta token)
	{
		foreach (int source in table.PointerSources)
		{
			model.ClearPointer(token, source, table.Start);
			model.WritePointer(token, source, -134217728);
		}
		model.ClearData(token, table.Start, table.Length);
	}

	private void UpdateLayoutID()
	{
		DataMovedEventArgs message = UpdateLayoutID(model, group, map, tokenFactory);
		if (message != null)
		{
			InformRepoint(message);
		}
	}

	public static DataMovedEventArgs UpdateLayoutID(IDataModel model, int groupID, int mapID, Func<ModelDelta> tokenFactory)
	{
		ITableRun layoutTable = model.GetTable("data.maps.layouts");
		ModelArrayElement map = GetMapModel(model, groupID, mapID, tokenFactory);
		int layoutID = map.GetValue("layoutID") - 1;
		int addressFromMap = map.GetAddress("layout");
		int addressFromTable = model.ReadPointer(layoutTable.Start + layoutTable.ElementLength * layoutID);
		if (addressFromMap == addressFromTable)
		{
			return null;
		}
		List<int> matches = (from i in layoutTable.ElementCount.Range()
			where model.ReadPointer(layoutTable.Start + layoutTable.ElementLength * i) == addressFromMap
			select i).ToList();
		ModelDelta token = tokenFactory();
		DataMovedEventArgs result = null;
		if (matches.Count == 0)
		{
			int start = layoutTable.Start;
			layoutTable = model.RelocateForExpansion(token, layoutTable, layoutTable.Length + 4);
			layoutTable = layoutTable.Append(token, 1);
			model.ObserveRunWritten(token, layoutTable);
			model.UpdateArrayPointer(token, layoutTable.ElementContent[0], layoutTable.ElementContent, -1, layoutTable.Start + layoutTable.ElementLength * (layoutTable.ElementCount - 1), addressFromMap);
			if (start != layoutTable.Start)
			{
				result = new DataMovedEventArgs("Layout Table", layoutTable.Start);
			}
			matches.Add(layoutTable.ElementCount - 1);
		}
		map.SetValue("layoutID", matches[0] + 1);
		return result;
	}

	private (int width, int height) GetBlockSize(ModelArrayElement layout = null)
	{
		Border border = GetBorderThickness(layout);
		if (border == null)
		{
			return (width: 0, height: 0);
		}
		return (width: pixelWidth / 16 - border.West - border.East, height: pixelHeight / 16 - border.North - border.South);
	}

	private BlockMapViewModel GetNeighbor(ConnectionModel connection, Border border)
	{
		BlockMapViewModel vm = new BlockMapViewModel(fileSystem, tutorials, viewPort, format, eventTemplate, connection.MapGroup, connection.MapNum)
		{
			IncludeBorders = IncludeBorders,
			SpriteScale = SpriteScale,
			allOverworldSprites = allOverworldSprites,
			BerryInfo = BerryInfo,
			CollisionHighlight = CollisionHighlight,
			ShowEvents = ShowEvents
		};
		var (n, _, _, w) = vm.GetBorderThickness();
		vm.TopEdge = TopEdge + (connection.Offset + border.North - n) * (int)(16.0 * SpriteScale);
		vm.LeftEdge = LeftEdge + (connection.Offset + border.West - w) * (int)(16.0 * SpriteScale);
		if (connection.Direction == MapDirection.Left)
		{
			vm.LeftEdge = LeftEdge - (int)((double)vm.PixelWidth * SpriteScale);
		}
		if (connection.Direction == MapDirection.Right)
		{
			vm.LeftEdge = LeftEdge + (int)((double)PixelWidth * SpriteScale);
		}
		if (connection.Direction == MapDirection.Up)
		{
			vm.TopEdge = TopEdge - (int)((double)vm.PixelHeight * SpriteScale);
		}
		if (connection.Direction == MapDirection.Down)
		{
			vm.TopEdge = TopEdge + (int)((double)PixelHeight * SpriteScale);
		}
		vm.ZIndex = ZIndex;
		if (connection.Direction.IsAny(MapDirection.Dive, MapDirection.Emerge))
		{
			vm.ZIndex = ZIndex - 1;
		}
		return vm;
	}

	private void RefreshPaletteCache(ModelArrayElement layout = null, BlocksetModel blockModel1 = null, BlocksetModel blockModel2 = null)
	{
		if (blockModel1 == null || blockModel2 == null)
		{
			if (layout == null)
			{
				layout = GetLayout();
			}
			if (blockModel1 == null)
			{
				blockModel1 = new BlocksetModel(model, layout.GetAddress(Format.PrimaryBlockset));
			}
			if (blockModel2 == null)
			{
				blockModel2 = new BlocksetModel(model, layout.GetAddress(Format.SecondaryBlockset));
			}
		}
		palettes = BlockmapRun.ReadPalettes(blockModel1, blockModel2, PrimaryPalettes);
		blockEditor?.RefreshPaletteCache(palettes);
	}

	private void RefreshTileCache(ModelArrayElement layout = null, BlocksetModel blockModel1 = null, BlocksetModel blockModel2 = null)
	{
		if (blockModel1 == null || blockModel2 == null)
		{
			if (layout == null)
			{
				layout = GetLayout();
			}
			if (blockModel1 == null)
			{
				blockModel1 = new BlocksetModel(model, layout.GetAddress("blockdata1"));
			}
			if (blockModel2 == null)
			{
				blockModel2 = new BlocksetModel(model, layout.GetAddress("blockdata2"));
			}
		}
		tiles = BlockmapRun.ReadTiles(blockModel1, blockModel2, PrimaryTiles);
		blockEditor?.RefreshTileCache(tiles);
	}

	private void RefreshBlockCache(ModelArrayElement layout = null, BlocksetModel blockModel1 = null, BlocksetModel blockModel2 = null)
	{
		if (layout == null)
		{
			layout = GetLayout();
		}
		if (blockModel1 == null || blockModel2 == null)
		{
			if (blockModel1 == null)
			{
				blockModel1 = new BlocksetModel(model, layout.GetAddress(Format.PrimaryBlockset));
			}
			if (blockModel2 == null)
			{
				blockModel2 = new BlocksetModel(model, layout.GetAddress(Format.SecondaryBlockset));
			}
		}
		if (blockModel1.Start.InRange(0, model.Count) && blockModel2.Start.InRange(0, model.Count))
		{
			int width = layout.GetValue("width");
			int height = layout.GetValue("height");
			int start = layout.GetAddress(Format.BlockMap);
			int maxUsedPrimary = BlockmapRun.GetMaxUsedBlock(model, start, width, height, PrimaryBlocks);
			int maxUsedSecondary = BlockmapRun.GetMaxUsedBlock(model, start, width, height, 1024) - PrimaryBlocks;
			blocks = BlockmapRun.ReadBlocks(maxUsedPrimary, maxUsedSecondary, blockModel1, blockModel2);
			blockEditor?.RefreshBlockCache(blocks);
		}
	}

	private void RefreshBlockAttributeCache(ModelArrayElement layout = null, BlocksetModel blockModel1 = null, BlocksetModel blockModel2 = null)
	{
		if (blockModel1 == null || blockModel2 == null)
		{
			if (layout == null)
			{
				layout = GetLayout();
			}
			if (layout == null)
			{
				return;
			}
			if (blockModel1 == null)
			{
				blockModel1 = new BlocksetModel(model, layout.GetAddress("blockdata1"));
			}
			if (blockModel2 == null)
			{
				blockModel2 = new BlocksetModel(model, layout.GetAddress("blockdata2"));
			}
		}
		if (blockModel1.Start.InRange(0, model.Count) && blockModel2.Start.InRange(0, model.Count))
		{
			int width = layout.GetValue("width");
			int height = layout.GetValue("height");
			int start = layout.GetAddress(Format.BlockMap);
			int maxUsedPrimary = BlockmapRun.GetMaxUsedBlock(model, start, width, height, PrimaryBlocks);
			int maxUsedSecondary = BlockmapRun.GetMaxUsedBlock(model, start, width, height, 1024) - PrimaryBlocks;
			blockAttributes = BlockmapRun.ReadBlockAttributes(maxUsedPrimary, maxUsedSecondary, blockModel1, blockModel2);
			blockEditor?.RefreshBlockAttributeCache(blockAttributes);
		}
	}

	private void RefreshBlockRenderCache(ModelArrayElement layout = null, BlocksetModel blockModel1 = null, BlocksetModel blockModel2 = null)
	{
		if (blocks == null || tiles == null || palettes == null || blockModel1 == null || blockModel2 == null)
		{
			if (layout == null)
			{
				layout = GetLayout();
			}
			if (layout == null)
			{
				return;
			}
			if (blockModel1 == null)
			{
				blockModel1 = new BlocksetModel(model, layout.GetAddress(Format.PrimaryBlockset));
			}
			if (blockModel2 == null)
			{
				blockModel2 = new BlocksetModel(model, layout.GetAddress(Format.SecondaryBlockset));
			}
		}
		if (!blockModel1.Start.InRange(0, model.Count) || !blockModel2.Start.InRange(0, model.Count))
		{
			return;
		}
		lock (blockRenders)
		{
			if (blocks == null)
			{
				RefreshBlockCache(layout, blockModel1, blockModel2);
			}
			if (blockAttributes == null)
			{
				RefreshBlockAttributeCache(layout, blockModel1, blockModel2);
			}
			if (tiles == null)
			{
				RefreshTileCache(layout, blockModel1, blockModel2);
			}
			if (palettes == null)
			{
				RefreshPaletteCache(layout, blockModel1, blockModel2);
			}
			blockRenders.Clear();
			if (blocks != null && tiles != null && palettes != null)
			{
				List<IPixelViewModel> list = blockRenders;
				byte[][] array = blocks;
				byte[][] array2 = blockAttributes;
				int[][,] array3 = tiles;
				IReadOnlyList<short>[] array4 = palettes;
				list.AddRange(BlockmapRun.CalculateBlockRenders(array, array2, array3, array4));
			}
		}
	}

	private void RefreshMapSize(bool clearPixels = true)
	{
		ModelArrayElement layout = GetLayout();
		if (layout != null)
		{
			int value = layout.GetValue("width");
			int value2 = layout.GetValue("height");
			int width = value;
			Border border = GetBorderThickness(layout);
			value = (width + border.West + border.East) * 16;
			int num = (value2 + border.North + border.South) * 16;
			pixelWidth = value;
			pixelHeight = num;
			if (clearPixels)
			{
				ClearPixelCache();
			}
		}
	}

	private void RefreshMapEvents(ModelArrayElement layout)
	{
		if (eventRenders != null)
		{
			return;
		}
		LayoutModel layoutModel = new LayoutModel(layout);
		List<IEventViewModel> list = new List<IEventViewModel>();
		foreach (IEventViewModel obj in GetEvents())
		{
			obj.Render(model, layoutModel);
			list.Add(obj);
		}
		eventRenders = list;
	}

	private void FillMapPixelData()
	{
		renderedGridOpacity = CollisionGridOpacity;
		ModelArrayElement layout = GetLayout();
		if (layout == null)
		{
			return;
		}
		lock (blockRenders)
		{
			if (blockRenders.Count == 0)
			{
				RefreshBlockRenderCache(layout);
			}
		}
		IPixelViewModel borderBlockCopy = borderBlock;
		if (borderBlockCopy == null)
		{
			borderBlockCopy = RefreshBorderRender();
		}
		int value = layout.GetValue("width");
		int value2 = layout.GetValue("height");
		int width = value;
		int height = value2;
		Border border = GetBorderThickness(layout);
		int start = layout.GetAddress("blockmap");
		int blockHighlight = blockEditor?.BlockIndex ?? (-1);
		IEventViewModel selectedEvent = this.selectedEvent;
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(pixelWidth, pixelHeight);
		value = borderBlockCopy.PixelWidth / 16;
		int num = borderBlockCopy.PixelHeight / 16;
		int borderWidth = value;
		int borderHeight = num;
		for (int y = 0; y < height + border.North + border.South; y++)
		{
			for (int x = 0; x < width + border.West + border.East; x++)
			{
				if ((y < border.North || x < border.West || y >= border.North + height || x >= border.West + width) && borderWidth > 0 && borderHeight > 0)
				{
					value = x - border.West - width;
					int num2 = y - border.North - height;
					int xEdge = value;
					int yEdge = num2;
					bool flag = xEdge >= 0;
					bool flag2 = yEdge >= 0;
					bool rightEdge = flag;
					bool bottomEdge = flag2;
					if (!rightEdge && !bottomEdge && x % borderWidth == 0 && y % borderHeight == 0)
					{
						canvas.Draw(borderBlockCopy, x * 16, y * 16);
					}
					if (rightEdge && !bottomEdge && xEdge % borderWidth == 0 && y % borderHeight == 0)
					{
						canvas.Draw(borderBlockCopy, x * 16, y * 16);
					}
					if ((!rightEdge & bottomEdge) && x % borderWidth == 0 && yEdge % borderHeight == 0)
					{
						canvas.Draw(borderBlockCopy, x * 16, y * 16);
					}
					if ((rightEdge & bottomEdge) && xEdge % borderWidth == 0 && yEdge % borderHeight == 0)
					{
						canvas.Draw(borderBlockCopy, x * 16, y * 16);
					}
					continue;
				}
				int dataStart = start + ((y - border.North) * width + x - border.West) * 2;
				int data = (dataStart.InRange(0, model.Count - 2) ? model.ReadMultiByteValue(dataStart, 2) : 0);
				int collision = data >> 10;
				data &= 0x3FF;
				lock (blockRenders)
				{
					if (blockRenders.Count > data)
					{
						canvas.Draw(blockRenders[data], x * 16, y * 16);
					}
				}
				if (showEvents != MapDisplayOptions.NoEvents)
				{
					if (collision == collisionHighlight)
					{
						HighlightCollision(canvas.PixelData, x * 16, y * 16);
					}
					if (collisionHighlight == -1 && selectedEvent is ObjectEventViewModel obj && obj.ShouldHighlight(x - border.West, y - border.North))
					{
						HighlightCollision(canvas.PixelData, x * 16, y * 16);
					}
					if (collisionHighlight != -1 && blockHighlight != -1 && collision != collisionHighlight && data == blockHighlight)
					{
						HighlightBlock(canvas.PixelData, x * 16, y * 16);
					}
				}
			}
		}
		short gray = UncompressedPaletteColor.Pack(6, 6, 6);
		if (selectedEvent != null && selectedEvent.X >= 0 && selectedEvent.X < width && selectedEvent.Y >= 0 && selectedEvent.Y < height)
		{
			canvas.DrawBox((selectedEvent.X + border.West) * 16, (selectedEvent.Y + border.North) * 16, 16, gray);
		}
		if (showEvents != MapDisplayOptions.NoEvents)
		{
			if (eventRenders == null)
			{
				RefreshMapEvents(layout);
			}
			if (eventRenders != null)
			{
				foreach (IEventViewModel obj2 in eventRenders)
				{
					if (obj2.EventRender != null && (obj2 is ObjectEventViewModel || showEvents == MapDisplayOptions.AllEvents))
					{
						value = (obj2.X + border.West) * 16 + obj2.LeftOffset;
						int num3 = (obj2.Y + border.North) * 16 + obj2.TopOffset;
						int x2 = value;
						int y2 = num3;
						canvas.Draw(obj2.EventRender, x2, y2);
					}
				}
			}
		}
		if (isSelected)
		{
			value = border.West + border.East;
			int num4 = border.North + border.South;
			int borderW = value;
			int borderH = num4;
			canvas.DarkenRect(border.West * 16, border.North * 16, pixelWidth - borderW * 16, pixelHeight - borderH * 16, 12);
		}
		pixelData = canvas.PixelData;
	}

	private void HighlightCollision(short[] pixelData, int x, int y)
	{
		if (CollisionHighlightStrength > 0)
		{
			new CanvasPixelViewModel(PixelWidth, PixelHeight, pixelData).DarkenRect(x, y, 16, 16, CollisionHighlightStrength.LimitToRange(1, 31));
		}
	}

	private void HighlightBlock(short[] pixelData, int x, int y)
	{
		for (int i = 0; i < 15; i++)
		{
			Transform(i, 0);
			Transform(15 - i, 15);
			Transform(0, 15 - i);
			Transform(15, i);
		}
		void Transform(int xx, int yy)
		{
			int p = (y + yy) * PixelWidth + x + xx;
			pixelData[p] = CanvasPixelViewModel.ShiftTowards(pixelData[p], (r: 31, g: 31, b: 0), 8);
		}
	}

	private void FillBlockPixelData()
	{
		ModelArrayElement layout = GetLayout();
		lock (blockRenders)
		{
			if (blockRenders.Count == 0)
			{
				RefreshBlockRenderCache(layout);
			}
		}
		int blockHeight = (int)Math.Ceiling((double)blockRenders.Count / 8.0);
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(128, blockHeight * 16)
		{
			SpriteScale = 2.0
		};
		for (int y = 0; y < blockHeight; y++)
		{
			for (int x = 0; x < 8 && blockRenders.Count > y * 8 + x; x++)
			{
				canvas.Draw(blockRenders[y * 8 + x], x * 16, y * 16);
			}
		}
		blockPixels = canvas;
	}

	private IPixelViewModel RefreshBorderRender(ModelArrayElement layout = null)
	{
		if (layout == null)
		{
			layout = GetLayout();
		}
		lock (blockRenders)
		{
			if (blockRenders.Count == 0)
			{
				RefreshBlockRenderCache(layout);
			}
		}
		int width = (layout.HasField("borderwidth") ? layout.GetValue("borderwidth") : 2);
		int height = (layout.HasField("borderheight") ? layout.GetValue("borderheight") : 2);
		int start = layout.GetAddress("borderblock");
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(width * 16, height * 16);
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				int address = start + (y * width + x);
				if (address + 2 >= model.Count || address < 0)
				{
					continue;
				}
				int data = model.ReadMultiByteValue(start + (y * width + x) * 2, 2);
				data &= 0x3FF;
				lock (blockRenders)
				{
					if (data.InRange(0, blockRenders.Count))
					{
						canvas.Draw(blockRenders[data], x * 16, y * 16);
					}
				}
			}
		}
		return BorderBlock = canvas;
	}

	public ModelArrayElement GetMapModel()
	{
		return GetMapModel(model, group, map, tokenFactory);
	}

	public static ModelArrayElement GetMapModel(IDataModel model, int group, int map, Func<ModelDelta> tokenFactory)
	{
		ITableRun table = model.GetTable("data.maps.banks");
		if (table == null)
		{
			return null;
		}
		ModelTable mapBanks = new ModelTable(model, table.Start, tokenFactory);
		if (mapBanks.Count <= group)
		{
			return null;
		}
		ModelTable bank = mapBanks[group]?.GetSubTable("maps");
		if (bank == null)
		{
			return null;
		}
		if (bank.Count <= map)
		{
			return null;
		}
		return (bank[map]?.GetSubTable("map"))?[0];
	}

	public ModelArrayElement GetLayout(ModelArrayElement map = null)
	{
		if (map == null)
		{
			map = GetMapModel();
		}
		return map?.GetSubTable("layout")?[0];
	}

	private IReadOnlyList<ConnectionModel> GetConnections()
	{
		return GetConnections(GetMapModel(model, group, map, tokenFactory), group, map);
	}

	public static IReadOnlyList<ConnectionModel> GetConnections(ModelArrayElement map, int bankNum, int mapNum)
	{
		if (map == null)
		{
			return null;
		}
		ModelTable connectionsAndCountTable = map.GetSubTable("connections");
		List<ConnectionModel> list = new List<ConnectionModel>();
		if (connectionsAndCountTable == null)
		{
			return list;
		}
		ModelArrayElement connectionsAndCount = connectionsAndCountTable[0];
		int count = connectionsAndCount.GetValue("count");
		if (count == 0)
		{
			return list;
		}
		ModelTable connections = connectionsAndCount.GetSubTable("connections");
		if (connections == null)
		{
			return new ConnectionModel[0];
		}
		for (int i = 0; i < count; i++)
		{
			list.Add(new ConnectionModel(connections[i], bankNum, mapNum));
		}
		return list;
	}

	public static IPixelViewModel GetDefaultOW(IDataModel model)
	{
		return GetPokemonIconAsSprite(model, 0) ?? new ReadonlyPixelViewModel(16, 16, null, -1);
	}

	/// <summary>The icon of a species, shaped like an overworld sprite (null if the ROM has no icon for it). Species 0 is the question mark, species 1 the first Pokemon of the Pokedex.</summary>
	public static IPixelViewModel GetPokemonIconAsSprite(IDataModel model, int species)
	{
		int defaultSpriteAddress = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "graphics.pokemon.icons.sprites" + $"/{species}/icon/");
		ISpriteRun defaultSpriteRun = model.GetNextRun(defaultSpriteAddress) as ISpriteRun;
		if (defaultSpriteRun == null)
		{
			defaultSpriteAddress = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "data.pokemon.stats" + $"/{species}/icon/");
			defaultSpriteRun = model.GetNextRun(defaultSpriteAddress) as ISpriteRun;
		}
		if (defaultSpriteRun == null)
		{
			return null;
		}
		IPixelViewModel defaultImage = model.CurrentCacheScope.GetImage(defaultSpriteRun);
		if (defaultImage.PixelHeight > 24)
		{
			CanvasPixelViewModel canvasPixelViewModel = new CanvasPixelViewModel(defaultImage.PixelWidth, 24)
			{
				Transparent = defaultImage.PixelData[0]
			};
			canvasPixelViewModel.Draw(defaultImage, 0, 24 - Math.Min(32, defaultImage.PixelHeight));
			defaultImage = canvasPixelViewModel;
		}
		return defaultImage;
	}

	/// <summary>
	/// Rendering every overworld sprite takes a noticeable amount of time, and a new map view model is created
	/// for every navigation (warps, back/forward, goto), so share the renders until the data changes.
	/// </summary>
	public static IReadOnlyList<IPixelViewModel> GetOverworldSpriteRenders(IDataModel model)
	{
		return model.CurrentCacheScope.GetOrAdd("overworld-sprite-renders:" + ObjectEventViewModel.GraphicsVariableDisplay, () => RenderOWs(model));
	}

	public static List<IPixelViewModel> RenderOWs(IDataModel model)
	{
		List<IPixelViewModel> list = new List<IPixelViewModel>();
		ITableRun run = model.GetTable("graphics.overworld.sprites");
		ModelTable ows = ((run == null) ? null : new ModelTable(model, run.Start, null, run));
		IPixelViewModel defaultImage = GetDefaultOW(model);
		for (int i = 0; i < (ows?.Count ?? 1); i++)
		{
			list.Add(ObjectEventViewModel.Render(model, ows, defaultImage, i, -1, () => -1));
		}
		return list;
	}

	private void ClearEventGroupCache()
	{
		eventGroupCache = null;
	}

	private EventGroupModel BuildEventGroup()
	{
		if (allOverworldSprites == null)
		{
			allOverworldSprites = GetOverworldSpriteRenders(model);
		}
		if (defaultOverworldSprite == null)
		{
			defaultOverworldSprite = GetDefaultOW(model);
		}
		ModelArrayElement map = GetMapModel();
		if (map == null)
		{
			return null;
		}
		ModelTable eventsTable = map.GetSubTable("events");
		if (eventsTable == null)
		{
			return null;
		}
		ModelArrayElement eventElements = eventsTable[0];
		if (eventElements == null)
		{
			return null;
		}
		EventGroupModel eventGroupModel = new EventGroupModel(this, GotoAddress, GotoBankMap, eventElements, eventTemplate, allOverworldSprites, defaultOverworldSprite, BerryInfo, group, this.map);
		eventGroupModel.DataMoved += HandleEventDataMoved;
		return eventGroupModel;
	}

	private IReadOnlyList<IEventViewModel> GetEvents()
	{
		List<IEventViewModel> results = new List<IEventViewModel>();
		EventGroupModel events = EventGroup;
		if (events == null)
		{
			return results;
		}
		results.AddRange(events.Objects);
		results.AddRange(events.Warps);
		results.AddRange(events.Scripts);
		results.AddRange(events.Signposts);
		results.AddRange(events.FlyEvents);
		return results;
	}

	public Border GetBorderThickness(ModelArrayElement layout = null)
	{
		if (!includeBorders)
		{
			return new Border(0, 0, 0, 0);
		}
		IReadOnlyList<ConnectionModel> connections = GetConnections();
		if (connections == null)
		{
			return new Border(0, 0, 0, 0);
		}
		if (layout == null)
		{
			layout = GetLayout();
		}
		int num = (layout.HasField("borderwidth") ? layout.GetValue("borderwidth") : 2);
		int height = (layout.HasField("borderheight") ? layout.GetValue("borderheight") : 2);
		int num2 = num;
		int east = num2;
		int west = num;
		num2 = height;
		int north = num2;
		int south = height;
		List<MapDirection> list = connections.Select((ConnectionModel c) => c.Direction).ToList();
		if (list.Contains(MapDirection.Down))
		{
			south = 0;
		}
		if (list.Contains(MapDirection.Up))
		{
			north = 0;
		}
		if (list.Contains(MapDirection.Left))
		{
			west = 0;
		}
		if (list.Contains(MapDirection.Right))
		{
			east = 0;
		}
		return new Border(north, east, south, west);
	}

	private ConnectionInfo CanConnect(MapDirection direction)
	{
		IReadOnlyList<ConnectionModel> connections = GetConnections();
		int num = pixelWidth / 16;
		int num2 = pixelHeight / 16;
		int width = num;
		int height = num2;
		int dimensionLength = direction switch
		{
			MapDirection.Up => width, 
			MapDirection.Down => width, 
			MapDirection.Left => height, 
			MapDirection.Right => height, 
			MapDirection.Dive => 0, 
			MapDirection.Emerge => 0, 
			_ => throw new NotImplementedException(), 
		};
		List<int> availableSpace = dimensionLength.Range().ToList();
		for (int i = 0; i < (connections?.Count ?? 0); i++)
		{
			if (connections[i].Direction != direction)
			{
				continue;
			}
			switch (direction)
			{
			case MapDirection.Down:
			case MapDirection.Up:
			{
				int count = new BlockMapViewModel(fileSystem, tutorials, viewPort, format, eventTemplate, connections[i].MapGroup, connections[i].MapNum)
				{
					allOverworldSprites = allOverworldSprites,
					BerryInfo = BerryInfo
				}.pixelWidth / 16;
				int removeOffset = connections[i].Offset;
				foreach (int j in count.Range())
				{
					availableSpace.Remove(j + removeOffset);
				}
				break;
			}
			case MapDirection.Left:
			case MapDirection.Right:
			{
				int count2 = new BlockMapViewModel(fileSystem, tutorials, viewPort, format, eventTemplate, connections[i].MapGroup, connections[i].MapNum)
				{
					allOverworldSprites = allOverworldSprites,
					BerryInfo = BerryInfo
				}.pixelHeight / 16;
				int removeOffset2 = connections[i].Offset;
				foreach (int j2 in count2.Range())
				{
					availableSpace.Remove(j2 + removeOffset2);
				}
				break;
			}
			default:
				if (direction.IsAny(MapDirection.Dive, MapDirection.Emerge) && AllMapsModel.Create(model, tokenFactory)[connections[i].MapGroup][connections[i].MapNum].Connections.Any((ConnectionModel c) => c.Direction.IsAny(MapDirection.Emerge, MapDirection.Dive)))
				{
					return null;
				}
				break;
			}
		}
		if (direction.IsAny(MapDirection.Dive, MapDirection.Emerge))
		{
			LayoutModel layout = AllMapsModel.Create(model, tokenFactory)[group][map].Layout;
			return new ConnectionInfo(layout.Width, layout.Height, direction);
		}
		int longestSpanLength = 0;
		int longestSpanStart = -1;
		int spanLength = 0;
		int spanStart = -1;
		for (int j3 = 0; j3 < availableSpace.Count; j3++)
		{
			if (spanStart == -1)
			{
				spanStart = j3;
				spanLength = 1;
				continue;
			}
			if (availableSpace[j3 - 1] + 1 == availableSpace[j3])
			{
				spanLength++;
				continue;
			}
			if (spanLength > longestSpanLength)
			{
				int num3 = spanStart;
				num = spanLength;
				longestSpanStart = num3;
				longestSpanLength = num;
			}
			spanStart = j3;
			spanLength = 1;
		}
		if (spanLength > longestSpanLength)
		{
			int num4 = spanStart;
			num = spanLength;
			longestSpanStart = num4;
			longestSpanLength = num;
		}
		if (longestSpanLength > 3)
		{
			return new ConnectionInfo(longestSpanLength, availableSpace[longestSpanStart], direction);
		}
		if (availableSpace.Contains(0))
		{
			return new ConnectionInfo(4, -3, direction);
		}
		if (availableSpace.Contains(dimensionLength - 1))
		{
			return new ConnectionInfo(4, dimensionLength - 1, direction);
		}
		return null;
	}

	private void WritePointerAndSource(ModelDelta token, int source, int destination)
	{
		model.WritePointer(token, source, destination);
		model.ObserveRunWritten(token, NoInfoRun.FromPointer(model, source));
	}

	private void GotoAddress(int address)
	{
		GotoAddress(viewPort, address);
	}

	private void GotoBankMap(int bank, int map)
	{
		viewPort.MapEditor.NavigateTo(bank, map, int.MinValue, int.MinValue);
	}

	/// <summary>
	/// Wrapper around standard viewPort.Goto that also formats the script when you do the goto.
	/// </summary>
	public static void GotoAddress(IEditableViewPort viewPort, int address)
	{
		IFormattedRun nextRun = viewPort.Model.GetNextRun(address);
		CodeTool tool = viewPort.Tools.CodeTool;
		if (nextRun.Start > address)
		{
			viewPort.Tools.SelectedTool = tool;
			tool.Mode = CodeMode.Script;
		}
		else if (nextRun.Start == address && nextRun is XSERun)
		{
			tool.ScriptParser.FormatScript<XSERun>(new NoDataChangeDeltaModel(), viewPort.Model, address);
		}
		viewPort.GotoScript(address);
	}

	private void HandleBlocksChanged(object sender, byte[][] blocks)
	{
		ModelArrayElement layout = GetLayout();
		LayoutModel layoutModel = new LayoutModel(layout);
		if (model.GetNextRun(layoutModel.BlockMap.Start) is BlockmapRun blockmapRun)
		{
			BlocksetModel blockModel1 = layoutModel.PrimaryBlockset.FullBlocksetModel;
			BlocksetModel blockModel2 = layoutModel.SecondaryBlockset.FullBlocksetModel;
			int primaryMax = BlockmapRun.GetMaxUsedBlock(model, blockmapRun.Start, blockmapRun.BlockWidth, blockmapRun.BlockHeight, blockmapRun.PrimaryBlocks);
			int secondaryMax = BlockmapRun.GetMaxUsedBlock(model, blockmapRun.Start, blockmapRun.BlockWidth, blockmapRun.BlockHeight, 1024) - blockmapRun.PrimaryBlocks;
			primaryMax = Math.Max(primaryMax, mapRepointer.EstimateBlockCount(layout, primary: true).currentCount - 1);
			secondaryMax = Math.Max(secondaryMax, mapRepointer.EstimateBlockCount(layout, primary: false).currentCount - 1);
			BlockmapRun.WriteBlocks(tokenFactory, primaryMax, secondaryMax, blockModel1, blockModel2, blocks);
		}
		viewPort.ChangeHistory.ChangeCompleted();
		RequestClearMapCaches.Raise(this);
	}

	private void HandleBorderChanged(object sender, EventArgs e)
	{
		RequestClearMapCaches.Raise(this);
	}

	private void HandleBlockAttributesChanged(object sender, byte[][] attributes)
	{
		ModelArrayElement layout = GetLayout();
		LayoutModel layoutModel = new LayoutModel(layout);
		if (model.GetNextRun(layoutModel.BlockMap.Start) is BlockmapRun blockmapRun)
		{
			BlocksetModel blockModel1 = layoutModel.PrimaryBlockset.FullBlocksetModel;
			BlocksetModel blockModel2 = layoutModel.SecondaryBlockset.FullBlocksetModel;
			int primaryMax = BlockmapRun.GetMaxUsedBlock(model, blockmapRun.Start, blockmapRun.BlockWidth, blockmapRun.BlockHeight, blockmapRun.PrimaryBlocks);
			int secondaryMax = BlockmapRun.GetMaxUsedBlock(model, blockmapRun.Start, blockmapRun.BlockWidth, blockmapRun.BlockHeight, 1024) - blockmapRun.PrimaryBlocks;
			primaryMax = Math.Max(primaryMax, mapRepointer.EstimateBlockCount(layout, primary: true).currentCount - 1);
			secondaryMax = Math.Max(secondaryMax, mapRepointer.EstimateBlockCount(layout, primary: false).currentCount - 1);
			BlockmapRun.WriteBlockAttributes(tokenFactory, primaryMax, secondaryMax, blockModel1, blockModel2, attributes);
		}
		viewPort.ChangeHistory.ChangeCompleted();
		RequestClearMapCaches.Raise(this);
	}

	private void HandleAutoscrollTiles(object sender, EventArgs e)
	{
		AutoscrollTiles.Raise(this);
	}

	private void HandleEventDataMoved(object sender, DataMovedEventArgs e)
	{
		InformRepoint(e);
	}

	public static string MapIDToText(IDataModel model, int id)
	{
		int group = id / 1000;
		int map = id % 1000;
		return MapIDToText(model, group, map);
	}

	public static string MapIDToText(IDataModel model, int group, int map)
	{
		return new MapNameLookup(model).Text(group, map);
	}

	private void LoadDynamicOverworldSprites()
	{
		if (dynamicOverworldSprites != null)
		{
			return;
		}
		dynamicOverworldSprites = new List<int>[16];
		MapScriptCollection mapScriptCollection = new MapScriptCollection(viewPort, eventTemplate);
		mapScriptCollection.Load(GetMapModel());
		HashSet<int> checkAddresses = new HashSet<int>();
		foreach (MapScriptViewModel script in mapScriptCollection.Scripts)
		{
			if (script.HasSubScripts)
			{
				foreach (MapSubScriptViewModel sub in script.SubScripts)
				{
					checkAddresses.Add(sub.ScriptAddress);
				}
			}
			else
			{
				checkAddresses.Add(script.ScriptAddress);
			}
		}
		foreach (ScriptSpot spot in Flags.GetAllScriptSpots(model, ViewPort.Tools.CodeTool.ScriptParser, checkAddresses, 22))
		{
			int graphicsSlot = model.ReadMultiByteValue(spot.Address + 1, 2) - 16400;
			if (graphicsSlot.InRange(0, dynamicOverworldSprites.Length))
			{
				List<int>[] array = dynamicOverworldSprites;
				int num = graphicsSlot;
				if (array[num] == null)
				{
					array[num] = new List<int>();
				}
				dynamicOverworldSprites[graphicsSlot].Add(model.ReadMultiByteValue(spot.Address + 3, 2));
			}
		}
	}
}
