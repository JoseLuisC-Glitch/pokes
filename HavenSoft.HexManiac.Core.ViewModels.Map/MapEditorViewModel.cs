using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

/// <summary>
/// Represents the entire map editor tab, with all visible controls, maps, edit boxes, etc
/// </summary>
public class MapEditorViewModel : ViewModelCore, ITabContent, INotifyPropertyChanged, IRefreshOnSelect
{
	private class ZoomPlacement
	{
		public BlockMapViewModel Map;

		public double StartLeft;

		public double StartTop;

		public double StartScale;

		public double Left;

		public double Top;
	}

	private readonly Format format;

	private readonly IFileSystem fileSystem;

	private readonly IEditableViewPort viewPort;

	private readonly IDataModel model;

	private readonly ChangeHistory<ModelDelta> history;

	private readonly Singletons singletons;

	private readonly EventTemplate templates;

	private readonly Random rnd = new Random();

	private long blockset;

	private int blockset1;

	private int blockset2;

	private BlockMapViewModel primaryMap;

	private bool showHeaderPanel;

	private IEventViewModel selectedEvent;

	private bool showTemplateSettings;

	private string hoverPoint;

	private string zoomLevel;

	private int drawBlockIndex = -10;

	private bool autoUpdateCollision = true;

	private int collisionIndex = -1;

	private StubCommand close;

	private StubCommand undo;

	private StubCommand redo;

	private StubCommand backCommand;

	private StubCommand forwardCommand;

	private long refreshedAtEdit = -1L;

	private readonly List<int> forwardStack = new List<int>();

	private readonly List<int> backStack = new List<int>();

	private double cursorX;

	private double cursorY;

	private double deltaX;

	private double deltaY;

	private bool showHighlightCursor;

	private double highlightCursorX;

	private double highlightCursorY;

	private double highlightCursorWidth;

	private double highlightCursorHeight;

	private bool showBeneath;

	private BlockMapViewModel hoverMap;

	private double hoverX;

	private double hoverY;

	private bool hideEvents;

	private static readonly object[] EmptyTooltip = new object[0];

	private PrimaryInteractionType interactionType;

	private Point drawSource;

	private Point lastDraw;

	private CancellationTokenSource? waveFunctionActive;

	private int[,] rectangleBackup;

	private bool withinEventCreationInteraction;

	private EventCreationType eventCreationType;

	private int[,] tilesToDraw;

	private Point selectDownPosition;

	private bool drawMultipleTiles;

	private bool blockEditorVisible;

	private IPixelViewModel multiTileDrawRender;

	private IEventViewModel eventContext;

	public const int TextSummaryLimit = 60;

	public const int TextCountLimit = 5;

	private readonly List<ZoomPlacement> zoomPlacements = new List<ZoomPlacement>();

	private BlockMapViewModel zoomMap;

	private double zoomAnchorX;

	private double zoomAnchorY;

	private bool zoomHidHighlight;

	private StubCommand panCommand;

	private StubCommand zoomCommand;

	private StubCommand deleteCommand;

	private StubCommand cancelCommand;

	private readonly List<int> blockBag = new List<int>();

	private bool selectionFromBlock;

	private Point blockInteractionStart;

	private bool use9Grid;

	private MapSlider shiftButton;

	private Dictionary<long, WaveNeighbors[]> waveFunctionPrimary;

	private Dictionary<long, WaveNeighbors[]> waveFunctionSecondary;

	private Dictionary<long, WaveNeighbors[]> waveFunctionMixed;

	private const int UnusedBlock = -1;

	private Dictionary<long, int[]> preferredCollisionsPrimary;

	private Dictionary<long, int[]> preferredCollisionsSecondary;

	private readonly AutoDictionary<long, AutoDictionary<int, int>> blockUsageCount = new AutoDictionary<long, AutoDictionary<int, int>>((long _) => new AutoDictionary<int, int>((int num) => 0));

	public IEditableViewPort ViewPort => viewPort;

	public IFileSystem FileSystem => fileSystem;

	public Format Format => format;

	public BlockMapViewModel PrimaryMap
	{
		get
		{
			return primaryMap;
		}
		set
		{
			if (primaryMap != value)
			{
				UpdatePrimaryMap(value);
			}
		}
	}

	public bool ShowHeaderPanel
	{
		get
		{
			return showHeaderPanel;
		}
		set
		{
			Set(ref showHeaderPanel, value, "ShowHeaderPanel");
		}
	}

	public IEventViewModel SelectedEvent
	{
		get
		{
			return selectedEvent;
		}
		set
		{
			if (selectedEvent != value)
			{
				selectedEvent = value;
				NotifyPropertyChanged("SelectedEvent");
				NotifyPropertyChanged("ShowEventPanel");
				ShowHeaderPanel = false;
				primaryMap.BlockEditor.ShowTiles = false;
				DrawBlockIndex = -1;
				CollisionIndex = -1;
				DrawMultipleTiles = false;
				BlockEditorVisible = false;
				tilesToDraw = null;
				if (selectedEvent == null)
				{
					primaryMap.DeselectEvent();
				}
			}
		}
	}

	public bool ShowTemplateSettings
	{
		get
		{
			return showTemplateSettings;
		}
		set
		{
			Set(ref showTemplateSettings, value, (bool old) =>
			{
				if (showTemplateSettings)
				{
					Tutorials.Complete(Tutorial.ToolbarTemplate_ConfigureObject);
				}
			}, "ShowTemplateSettings");
		}
	}

	public bool ShowEventPanel
	{
		get
		{
			return selectedEvent != null;
		}
		set
		{
			if (!value)
			{
				SelectedEvent = null;
			}
		}
	}

	public ObservableCollection<BlockMapViewModel> VisibleMaps { get; } = new ObservableCollection<BlockMapViewModel>();

	public ObservableCollection<MapSlider> MapButtons { get; } = new ObservableCollection<MapSlider>();

	public ObservableCollection<MenuCommand> ContextItems { get; } = new ObservableCollection<MenuCommand>();

	public EventTemplate Templates => templates;

	private int PrimaryBlocks { get; }

	private int PrimaryTiles { get; }

	public string HoverPoint
	{
		get
		{
			return hoverPoint;
		}
		set
		{
			Set(ref hoverPoint, value, "HoverPoint");
		}
	}

	public string ZoomLevel
	{
		get
		{
			return zoomLevel;
		}
		set
		{
			Set(ref zoomLevel, value, "ZoomLevel");
		}
	}

	public MapTutorialsViewModel Tutorials { get; }

	public AllMapsModel Models => AllMapsModel.Create(model, () => viewPort.ChangeHistory.CurrentChange);

	public IPixelViewModel Blocks => primaryMap?.BlockPixels;

	public int DrawBlockIndex
	{
		get
		{
			return drawBlockIndex;
		}
		set
		{
			Set(ref drawBlockIndex, value, (int old) =>
			{
				DrawMultipleTiles = false;
				if (drawBlockIndex >= 0)
				{
					BlockEditorVisible = true;
				}
				if (PrimaryMap.BlockEditor != null)
				{
					PrimaryMap.BlockEditor.BlockIndex = drawBlockIndex;
					drawBlockIndex = Math.Min(drawBlockIndex, PrimaryMap.BlockEditor.BlockIndex);
				}
				foreach (BlockMapViewModel current in VisibleMaps)
				{
					if (current.BlockEditor != null)
					{
						current.BlockEditor.BlockIndex = drawBlockIndex;
					}
					current.CollisionHighlight = collisionIndex;
				}
				selectionFromBlock = false;
				NotifyPropertiesChanged("HighlightBlockX", "HighlightBlockY", "HighlightBlockWidth", "HighlightBlockHeight");
			}, "DrawBlockIndex");
		}
	}

	public bool AutoUpdateCollision
	{
		get
		{
			return autoUpdateCollision;
		}
		set
		{
			Set(ref autoUpdateCollision, value, "AutoUpdateCollision");
		}
	}

	/// <summary>
	/// 0 to 100: how strongly the movement-permission grid is drawn over matching blocks.
	/// This is the same value as the View menu's Movement Permission Grid Opacity (see EditorViewModel.CollisionGridOpacity).
	/// </summary>
	public int CollisionGridOpacity
	{
		get
		{
			return BlockMapViewModel.CollisionGridOpacity;
		}
		set
		{
			value = value.LimitToRange(0, 100);
			if (value != BlockMapViewModel.CollisionGridOpacity)
			{
				BlockMapViewModel.CollisionGridOpacity = value;
				RefreshCollisionGrid();
			}
		}
	}

	public int CollisionIndex
	{
		get
		{
			return collisionIndex;
		}
		set
		{
			value = value.LimitToRange(-1, 63);
			Set(ref collisionIndex, value, "CollisionIndex");
			foreach (BlockMapViewModel visibleMap in VisibleMaps)
			{
				visibleMap.CollisionHighlight = value;
			}
			if (tilesToDraw == null || collisionIndex < 0)
			{
				return;
			}
			for (int x = 0; x < tilesToDraw.GetLength(0); x++)
			{
				for (int y = 0; y < tilesToDraw.GetLength(1); y++)
				{
					tilesToDraw[x, y] &= 1023;
					tilesToDraw[x, y] |= collisionIndex << 10;
				}
			}
		}
	}

	public bool IsSingleBlock
	{
		get
		{
			if (tilesToDraw != null && tilesToDraw.GetLength(0) == 1)
			{
				return tilesToDraw.GetLength(1) == 1;
			}
			return false;
		}
	}

	public int BlockUsageCount
	{
		get
		{
			if (preferredCollisionsPrimary == null)
			{
				CountCollisionForBlocks();
			}
			LayoutModel layout = new LayoutModel(primaryMap?.GetLayout());
			int? num = layout.PrimaryBlockset?.Start;
			if (num.HasValue)
			{
				int primaryAddress = num.GetValueOrDefault();
				num = layout.SecondaryBlockset?.Start;
				if (num.HasValue)
				{
					int secondaryAddress = num.GetValueOrDefault();
					if (!IsSingleBlock)
					{
						return -1;
					}
					if (drawBlockIndex < PrimaryBlocks)
					{
						return blockUsageCount[primaryAddress][drawBlockIndex];
					}
					return blockUsageCount[secondaryAddress][drawBlockIndex];
				}
				return -1;
			}
			return -1;
		}
	}

	public ObservableCollection<string> CollisionOptions { get; } = new ObservableCollection<string>();

	public bool BlockSelectionToggle { get; private set; }

	public double HighlightBlockX => (double)(drawBlockIndex % 8) * Blocks.SpriteScale * 16.0;

	public double HighlightBlockY => (double)(drawBlockIndex / 8) * Blocks.SpriteScale * 16.0;

	public double HighlightBlockWidth => 16.0 * Blocks.SpriteScale * (double)((!selectionFromBlock) ? 1 : tilesToDraw.GetLength(0)) + 2.0;

	public double HighlightBlockHeight => 16.0 * Blocks.SpriteScale * (double)((!selectionFromBlock) ? 1 : tilesToDraw.GetLength(1)) + 2.0;

	public string Name => (primaryMap?.FullName ?? "Map") + (history.HasDataChange ? "*" : string.Empty);

	public string FullFileName => viewPort.FullFileName;

	public bool SpartanMode { get; set; }

	public bool IsMetadataOnlyChange => false;

	public ICommand Save => viewPort.Save;

	public ICommand SaveAs => viewPort.SaveAs;

	public ICommand ExportBackup => viewPort.ExportBackup;

	public ICommand Undo => StubCommand(ref undo, () =>
	{
		history.Undo.Execute();
		Tutorials.Complete(Tutorial.ToolbarUndo_Undo);
		HideEvents = false;
		Refresh();
	}, () => history.Undo.CanExecute(null));

	public ICommand Redo => StubCommand(ref redo, () =>
	{
		history.Redo.Execute();
		HideEvents = false;
		Refresh();
	}, () => history.Redo.CanExecute(null));

	public ICommand Copy => null;

	public ICommand DeepCopy => null;

	public ICommand Clear => null;

	public ICommand SelectAll => null;

	public ICommand Goto => null;

	public ICommand ResetAlignment => null;

	public ICommand Back => StubCommand(ref backCommand, ExecuteBack, CanExecuteBack);

	public ICommand Forward => StubCommand(ref forwardCommand, ExecuteForward, CanExecuteForward);

	public ICommand Close => StubCommand(ref close, () =>
	{
		Closed.Raise(this);
	});

	public ICommand Diff => null;

	public ICommand DiffLeft => null;

	public ICommand DiffRight => null;

	public bool CanDuplicate => true;

	public bool CanIpsPatchRight => false;

	public bool CanUpsPatchRight => false;

	public bool IsValidState { get; private set; }

	public bool ShowHighlightCursor
	{
		get
		{
			return showHighlightCursor;
		}
		set
		{
			Set(ref showHighlightCursor, value, "ShowHighlightCursor");
		}
	}

	public double HighlightCursorX
	{
		get
		{
			return highlightCursorX;
		}
		set
		{
			Set(ref highlightCursorX, value, "HighlightCursorX");
		}
	}

	public double HighlightCursorY
	{
		get
		{
			return highlightCursorY;
		}
		set
		{
			Set(ref highlightCursorY, value, "HighlightCursorY");
		}
	}

	public double HighlightCursorWidth
	{
		get
		{
			return highlightCursorWidth;
		}
		set
		{
			Set(ref highlightCursorWidth, value, "HighlightCursorWidth");
		}
	}

	public double HighlightCursorHeight
	{
		get
		{
			return highlightCursorHeight;
		}
		set
		{
			Set(ref highlightCursorHeight, value, "HighlightCursorHeight");
		}
	}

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
				PrimaryMap.ShowBeneath = ShowBeneath;
				if (showBeneath && hoverMap == PrimaryMap)
				{
					PrimaryMap.HoverPoint = ToPixelPosition(PrimaryMap, hoverX, hoverY);
				}
			}, "ShowBeneath");
		}
	}

	public bool HideEvents
	{
		get
		{
			return hideEvents;
		}
		set
		{
			Set(ref hideEvents, value, (bool old) =>
			{
				foreach (BlockMapViewModel visibleMap in VisibleMaps)
				{
					visibleMap.ShowEvents = (hideEvents ? MapDisplayOptions.NoEvents : MapDisplayOptions.AllEvents);
				}
				Tutorials.Complete(Tutorial.Ctrl_HideEvents);
			}, "HideEvents");
		}
	}

	public bool DrawMultipleTiles
	{
		get
		{
			return drawMultipleTiles;
		}
		private set
		{
			Set(ref drawMultipleTiles, value, (bool old) =>
			{
				NotifyPropertyChanged("BlockBagVisible");
			}, "DrawMultipleTiles");
			NotifyPropertiesChanged("IsSingleBlock", "BlockUsageCount");
		}
	}

	public bool BlockEditorVisible
	{
		get
		{
			return blockEditorVisible;
		}
		private set
		{
			Set(ref blockEditorVisible, value, (bool old) =>
			{
				NotifyPropertyChanged("BlockBagVisible");
			}, "BlockEditorVisible");
		}
	}

	public bool BlockBagVisible
	{
		get
		{
			if (blockEditorVisible)
			{
				return !drawMultipleTiles;
			}
			return false;
		}
	}

	public IPixelViewModel MultiTileDrawRender
	{
		get
		{
			return multiTileDrawRender;
		}
		set
		{
			multiTileDrawRender = value;
			NotifyPropertyChanged("MultiTileDrawRender");
		}
	}

	/// <summary>Zooming glides from the old scale to the new one. Replace this to change the speed (a duration of 0 zooms instantly) or the clock (in tests).</summary>
	public ZoomAnimator ZoomAnimator { get; set; } = new ZoomAnimator();

	/// <summary>True while the maps are gliding to a new zoom. The view calls AdvanceZoomAnimation once per frame until this is false again.</summary>
	public bool IsZoomAnimating => ZoomAnimator.IsAnimating;

	/// <summary>
	/// The view sets this when it can draw all the maps through one shared transform (ZoomLayer). Then a zoom doesn't move the maps frame by frame:
	/// they stay where they are, the view applies ZoomLayer to all of them (three numbers per frame, however many maps are on screen),
	/// and the maps jump to their final scale and position in the last frame. When this is false (headless, or a view that can't do it) every frame moves every map.
	/// </summary>
	public bool UseZoomLayer { get; set; }

	/// <summary>The transform the view applies to all the maps while a zoom animates (only while ZoomLayer.IsActive; otherwise it is the identity).</summary>
	public ZoomLayer ZoomLayer { get; } = new ZoomLayer();

	public ICommand PanCommand => StubCommand<MapDirection>(ref panCommand, Pan);

	public ICommand ZoomCommand => StubCommand<ZoomDirection>(ref zoomCommand, Zoom);

	public ICommand DeleteCommand => StubCommand(ref deleteCommand, Delete);

	public ICommand CancelCommand => StubCommand(ref cancelCommand, Cancel);

	public bool Use9Grid
	{
		get
		{
			return use9Grid;
		}
		set
		{
			Set(ref use9Grid, value, (bool old) =>
			{
				if (use9Grid && IsValid9GridSelection)
				{
					DrawMultipleTiles = true;
					singletons.WorkDispatcher.DispatchWork(() =>
					{
						PrimaryMap.DiscoverCornersFor9Grid(tilesToDraw);
					});
				}
				else
				{
					DrawMultipleTiles = tilesToDraw != null && (tilesToDraw.GetLength(0) > 1 || tilesToDraw.GetLength(1) > 1);
				}
			}, "Use9Grid");
		}
	}

	public bool IsValid9GridSelection
	{
		get
		{
			if (tilesToDraw != null && tilesToDraw.GetLength(0) == 3)
			{
				return tilesToDraw.GetLength(1) == 3;
			}
			return false;
		}
	}

	public IPixelViewModel BlockBag { get; private set; }

	private int TotalBlocks => 1024;

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event EventHandler ClearMessage;

	public event EventHandler Closed;

	public event EventHandler<TabChangeRequestedEventArgs> RequestTabChange;

	public event EventHandler<Action> RequestDelayedWork;

	public event EventHandler RequestMenuClose;

	public event EventHandler<Direction> RequestDiff;

	public event EventHandler<CanDiffEventArgs> RequestCanDiff;

	public event EventHandler<CanPatchEventArgs> RequestCanCreatePatch;

	public event EventHandler<CanPatchEventArgs> RequestCreatePatch;

	public event EventHandler RequestRefreshGotoShortcuts;

	public event EventHandler AutoscrollTiles;

	public event EventHandler AutoscrollBlocks;

	public void ToggleHeaderPanel()
	{
		ShowHeaderPanel = !ShowHeaderPanel;
		Tutorials.Complete(Tutorial.ToolbarButton_EditMapHeader);
	}

	/// <summary>Redraw the grid after the shared opacity changed from somewhere else (the View menu).</summary>
	public void RefreshCollisionGrid()
	{
		NotifyPropertyChanged("CollisionGridOpacity");
		foreach (BlockMapViewModel visibleMap in VisibleMaps)
		{
			visibleMap.ClearPixelCache();
		}
	}

	/// <summary>Draw the events again after the View menu changed how graphics-variable events look.</summary>
	public void RefreshEventGraphics()
	{
		foreach (BlockMapViewModel visibleMap in VisibleMaps)
		{
			visibleMap.RefreshEventGraphics();
		}
	}

	private void AnimateBlockSelection()
	{
		BlockSelectionToggle = !BlockSelectionToggle;
		NotifyPropertyChanged("BlockSelectionToggle");
	}

	public void RaiseRequestTabChange(TabChangeRequestedEventArgs e)
	{
		RequestTabChange.Raise(this, e);
	}

	public void IpsPatchRight()
	{
	}

	public void UpsPatchRight()
	{
	}

	public void LaunchFileLocation(IFileSystem fileSystem)
	{
		fileSystem.LaunchProcess("explorer.exe", "/select,\"" + FullFileName + "\"");
	}

	public void Duplicate()
	{
		Duplicate(PrimaryMap.MapID / 1000, PrimaryMap.MapID % 1000);
	}

	private void Duplicate(int bank, int map)
	{
		IEditableViewPort dup = viewPort.CreateDuplicate();
		dup.RequestTabChange += (object? sender, TabChangeRequestedEventArgs e) =>
		{
			viewPort.RaiseRequestTabChange(e.NewTab);
		};
		ViewPort.InitializationWorkload.ContinueWith((Task t) =>
		{
			dup.InitializationWorkload.ContinueWith((Task task) =>
			{
				singletons.WorkDispatcher.BlockOnUIWork(() =>
				{
					dup.MapEditor.UpdatePrimaryMap(new BlockMapViewModel(FileSystem, Tutorials, viewPort, Format, templates, bank, map));
					RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(dup.MapEditor));
				});
			}, TaskContinuationOptions.ExecuteSynchronously);
		}, TaskContinuationOptions.ExecuteSynchronously);
	}

	private void OpenScriptInNewTab(int address)
	{
		IEditableViewPort dup = viewPort.CreateDuplicate();
		dup.RequestTabChange += (object? sender, TabChangeRequestedEventArgs e) =>
		{
			viewPort.RaiseRequestTabChange(e.NewTab);
		};
		ViewPort.InitializationWorkload.ContinueWith((Task t) =>
		{
			singletons.WorkDispatcher.BlockOnUIWork(() =>
			{
				dup.Goto.Execute(address);
				RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(dup));
			});
		}, TaskContinuationOptions.ExecuteSynchronously);
	}

	public void Refresh()
	{
		format.Refresh();
		primaryMap.ClearCaches();
		UpdatePrimaryMap(primaryMap);
		foreach (BlockMapViewModel item in VisibleMaps.Except(primaryMap))
		{
			item.ClearCaches();
		}
		refreshedAtEdit = ModelEditStamp.Current;
	}

	/// <summary>
	/// The tab was selected. The maps are drawn from the model, so they can only be out of date if some model was edited since the last Refresh:
	/// if not, they are left alone (redrawing every visible map is most of the cost of selecting a map tab).
	/// </summary>
	public void RefreshOnSelect()
	{
		if (primaryMap == null || refreshedAtEdit != ModelEditStamp.Current || !viewPort.Model.InitializationWorkload.IsCompleted)
		{
			Refresh();
		}
	}

	public bool TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		return false;
	}

	private bool CanExecuteBack()
	{
		return backStack.Count > 0;
	}

	private bool CanExecuteForward()
	{
		return forwardStack.Count > 0;
	}

	private void ExecuteBack()
	{
		if (backStack.Count == 0)
		{
			return;
		}
		int previous = backStack[backStack.Count - 1];
		backStack.RemoveAt(backStack.Count - 1);
		if (previous == -1)
		{
			TabChangeRequestedEventArgs request = new TabChangeRequestedEventArgs(viewPort);
			RequestTabChange(this, request);
			if (request.RequestAccepted)
			{
				(viewPort as ViewPort).SetJumpForwardTab(this);
			}
			return;
		}
		if (primaryMap != null)
		{
			forwardStack.Add(primaryMap.MapID);
		}
		if (forwardStack.Count == 1)
		{
			forwardCommand.RaiseCanExecuteChanged();
		}
		if (backStack.Count == 0)
		{
			backCommand.RaiseCanExecuteChanged();
		}
		NavigateTo(previous, trackChange: false);
		Tutorials.Complete(Tutorial.BackButton_GoBack);
	}

	private void ExecuteForward()
	{
		if (forwardStack.Count == 0)
		{
			return;
		}
		int next = forwardStack[forwardStack.Count - 1];
		forwardStack.RemoveAt(forwardStack.Count - 1);
		if (next == -1)
		{
			TabChangeRequestedEventArgs request = new TabChangeRequestedEventArgs(viewPort);
			RequestTabChange(this, request);
			if (request.RequestAccepted)
			{
				(viewPort as ViewPort).SetJumpBackTab(this);
			}
			return;
		}
		if (primaryMap != null)
		{
			backStack.Add(primaryMap.MapID);
		}
		if (backStack.Count == 1)
		{
			backCommand.RaiseCanExecuteChanged();
		}
		if (forwardStack.Count == 0)
		{
			forwardCommand.RaiseCanExecuteChanged();
		}
		NavigateTo(next, trackChange: false);
	}

	private void NavigateTo(int mapID, bool trackChange = true)
	{
		NavigateTo(mapID / 1000, mapID % 1000, trackChange);
	}

	private void NavigateTo(int bank, int map, bool trackChange = true)
	{
		if (bank == 127 && map == 127)
		{
			ExecuteBack();
			return;
		}
		if (trackChange && primaryMap != null)
		{
			backStack.Add(primaryMap.MapID);
			if (backStack.Count == 1)
			{
				backCommand.RaiseCanExecuteChanged();
			}
			if (forwardStack.Count > 0)
			{
				forwardStack.Clear();
				forwardCommand.RaiseCanExecuteChanged();
			}
		}
		BlockMapViewModel template = VisibleMaps.FirstOrDefault((BlockMapViewModel vm) => vm.MapID == bank * 1000 + map);
		VisibleMaps.Clear();
		BlockMapViewModel newMap = new BlockMapViewModel(fileSystem, Tutorials, viewPort, format, templates, bank, map)
		{
			IncludeBorders = (primaryMap?.IncludeBorders ?? true),
			SpriteScale = (primaryMap?.SpriteScale ?? 0.5)
		};
		if (template != null)
		{
			BlockMapViewModel blockMapViewModel = newMap;
			int leftEdge = template.LeftEdge;
			int topEdge = template.TopEdge;
			int num = (newMap.LeftEdge = leftEdge);
			num = (blockMapViewModel.TopEdge = topEdge);
		}
		UpdatePrimaryMap(newMap);
	}

	public void NavigateTo(int bank, int map, int x, int y)
	{
		FinishZoomAnimation();
		viewPort.Tools?.LogTool?.LogMessages.Add($"Navigate to ({x}, {y}) in map {bank}.{map}");
		if (primaryMap != null)
		{
			backStack.Add(primaryMap.MapID);
			if (backStack.Count == 1)
			{
				backCommand.RaiseCanExecuteChanged();
			}
			if (forwardStack.Count > 0)
			{
				forwardStack.Clear();
				forwardCommand.RaiseCanExecuteChanged();
			}
		}
		VisibleMaps.Clear();
		BlockMapViewModel newMap = new BlockMapViewModel(fileSystem, Tutorials, viewPort, Format, templates, bank, map)
		{
			IncludeBorders = (primaryMap?.IncludeBorders ?? true),
			SpriteScale = (primaryMap?.SpriteScale ?? 0.5)
		};
		double num = (double)newMap.PixelWidth / newMap.SpriteScale / 16.0;
		double num2 = (double)newMap.PixelHeight / newMap.SpriteScale / 16.0;
		double width = num;
		num = width / 2.0;
		double num3 = num2 / 2.0;
		double centerX = num;
		double centerY = num3;
		if (x == int.MinValue && y == int.MinValue)
		{
			int num4 = (int)centerX;
			int num5 = (int)centerY;
			x = num4;
			y = num5;
		}
		newMap.LeftEdge += (int)((centerX - (double)x) * 16.0 * newMap.SpriteScale);
		newMap.TopEdge += (int)((centerY - (double)y) * 16.0 * newMap.SpriteScale);
		UpdatePrimaryMap(newMap);
	}

	public static bool TryCreateMapEditor(IFileSystem fileSystem, IEditableViewPort viewPort, Singletons singletons, MapTutorialsViewModel tutorials, EventTemplate templates, out MapEditorViewModel editor)
	{
		editor = null;
		if (viewPort.Model.GetTable("data.maps.banks") == null)
		{
			return false;
		}
		editor = new MapEditorViewModel(fileSystem, viewPort, singletons, tutorials, templates);
		return editor.IsValidState;
	}

	private MapEditorViewModel(IFileSystem fileSystem, IEditableViewPort viewPort, Singletons singletons, MapTutorialsViewModel tutorials, EventTemplate eventTemplate)
	{
		this.fileSystem = fileSystem;
		this.viewPort = viewPort;
		this.singletons = singletons;
		Tutorials = tutorials;
		IDataModel dataModel = viewPort.Model;
		ChangeHistory<ModelDelta> changeHistory = viewPort.ChangeHistory;
		model = dataModel;
		history = changeHistory;
		history.Undo.CanExecuteChanged += (object? sender, EventArgs e) =>
		{
			undo.RaiseCanExecuteChanged();
		};
		history.Redo.CanExecuteChanged += (object? sender, EventArgs e) =>
		{
			redo.RaiseCanExecuteChanged();
		};
		history.Bind("HasDataChange", (ChangeHistory<ModelDelta> sender, PropertyChangedEventArgs e) =>
		{
			NotifyPropertyChanged("Name");
		});
		bool isFRLG = model.IsFRLG();
		PrimaryTiles = (isFRLG ? 640 : 512);
		PrimaryBlocks = PrimaryTiles;
		format = new Format(model);
		templates = eventTemplate;
		BlockMapViewModel map = new BlockMapViewModel(fileSystem, Tutorials, viewPort, format, templates, 3, 0)
		{
			AllOverworldSprites = eventTemplate.OverworldGraphics
		};
		UpdatePrimaryMap(map);
		for (int i = 0; i < 64; i++)
		{
			CollisionOptions.Add(i.ToString("X2"));
		}
		ZoomLevel = "1x Zoom";
		FixLayoutTable();
	}

	public void SwitchToViewPortOnNextBackNavigation()
	{
		backStack.Add(-1);
		if (backStack.Count == 1)
		{
			backCommand.RaiseCanExecuteChanged();
		}
		if (forwardStack.Count > 0)
		{
			forwardStack.Clear();
			forwardCommand.RaiseCanExecuteChanged();
		}
	}

	public void AddBackNavigation(int id)
	{
		backStack.Add(id);
		if (forwardStack.Count > 0)
		{
			forwardStack.Clear();
			forwardCommand.RaiseCanExecuteChanged();
		}
		if (backStack.Count == 1)
		{
			backCommand.RaiseCanExecuteChanged();
		}
	}

	public void AddForwardNavigation(int id)
	{
		forwardStack.Add(id);
		if (backStack.Count > 0)
		{
			backStack.Clear();
			backCommand.RaiseCanExecuteChanged();
		}
		if (forwardStack.Count == 1)
		{
			forwardCommand.RaiseCanExecuteChanged();
		}
	}

	public void GotoMapNames()
	{
		ITableRun table = model.GetTable("data.maps.names");
		if (table != null)
		{
			int index = PrimaryMap.SelectedNameIndex;
			viewPort.Goto.Execute(table.Start + index * table.ElementLength);
		}
	}

	/// <summary>The most recent map in the back list that still exists (the list is cut back to it), or null.</summary>
	private BlockMapViewModel FindExistingMapInBackStack()
	{
		for (int i = backStack.Count - 1; i >= 0; i--)
		{
			if (backStack[i] >= 0)
			{
				BlockMapViewModel candidate = new BlockMapViewModel(fileSystem, Tutorials, viewPort, format, templates, backStack[i] / 1000, backStack[i] % 1000)
				{
					IncludeBorders = (primaryMap?.IncludeBorders ?? true),
					SpriteScale = (primaryMap?.SpriteScale ?? 0.5)
				};
				if (candidate.IsValidMap)
				{
					backStack.RemoveRange(i, backStack.Count - i);
					if (backStack.Count == 0)
					{
						backCommand?.RaiseCanExecuteChanged();
					}
					VisibleMaps.Clear();
					return candidate;
				}
			}
		}
		return null;
	}

	private void UpdatePrimaryMap(BlockMapViewModel map)
	{
		FinishZoomAnimation();
		if (!map.IsValidMap)
		{
			if (primaryMap != null && primaryMap.IsValidMap)
			{
				return;
			}
			map = VisibleMaps.FirstOrDefault((BlockMapViewModel vis) => vis.IsValidMap);
			if (map == null)
			{
				map = FindExistingMapInBackStack();
			}
			if (map == null)
			{
				OnError.Raise(this, "Couldn't find a valid visible map.");
				Close.Execute();
				return;
			}
		}
		if (primaryMap != null)
		{
			UpdateMapShortcut(map);
		}
		blockset = UpdateBlockset(map.MapID);
		if (blockset == -1 || blockset == -134217728)
		{
			return;
		}
		map.IsSelected = true;
		map.ZIndex = 0;
		BlockMapViewModel loadedMap = VisibleMaps.FirstOrDefault((BlockMapViewModel existing) => existing.UpdateFrom(map));
		if (loadedMap != null)
		{
			map = loadedMap;
		}
		if (primaryMap != map)
		{
			if (primaryMap != null)
			{
				primaryMap.NeighborsChanged -= PrimaryMapNeighborsChanged;
				primaryMap.PropertyChanged -= PrimaryMapPropertyChanged;
				primaryMap.CollisionHighlight = -1;
				primaryMap.AutoscrollTiles -= HandleAutoscrollTiles;
				primaryMap.HideSidePanels -= HandleHideSidePanels;
				primaryMap.RequestChangeMap -= HandleMapChangeRequest;
				primaryMap.RequestClearMapCaches -= HandleClearMapCaches;
				primaryMap.DeselectEvent();
				primaryMap.ShowBeneath = false;
				primaryMap.IsSelected = false;
			}
			primaryMap = map;
			primaryMap.BlockEditor.BlockIndex = drawBlockIndex;
			NotifyPropertyChanged("PrimaryMap");
			if (primaryMap != null)
			{
				primaryMap.NeighborsChanged += PrimaryMapNeighborsChanged;
				primaryMap.PropertyChanged += PrimaryMapPropertyChanged;
				primaryMap.CollisionHighlight = collisionIndex;
				primaryMap.AutoscrollTiles += HandleAutoscrollTiles;
				primaryMap.HideSidePanels += HandleHideSidePanels;
				primaryMap.RequestChangeMap += HandleMapChangeRequest;
				primaryMap.RequestClearMapCaches += HandleClearMapCaches;
				primaryMap.ShowBeneath = ShowBeneath;
				primaryMap.IsSelected = true;
			}
			selectedEvent = null;
			NotifyPropertiesChanged("Blocks", "Name", "ShowEventPanel");
		}
		List<BlockMapViewModel> list = VisibleMaps.ToList();
		int neighborDepth = 1;
		if (map.SpriteScale <= 0.5)
		{
			neighborDepth = 2;
		}
		if (map.SpriteScale <= 0.25)
		{
			neighborDepth = 3;
		}
		if (map.SpriteScale <= 0.125)
		{
			neighborDepth = 4;
		}
		if (map.SpriteScale <= 0.0625)
		{
			neighborDepth = 5;
		}
		List<BlockMapViewModel> newMaps = GetMapNeighbors(map, neighborDepth).ToList();
		newMaps.Add(map);
		Dictionary<int, BlockMapViewModel> mapDict = new Dictionary<int, BlockMapViewModel>();
		newMaps.ForEach((BlockMapViewModel m) =>
		{
			mapDict[m.MapID] = m;
		});
		newMaps = mapDict.Values.ToList();
		foreach (BlockMapViewModel oldM in list)
		{
			if (!newMaps.Any((BlockMapViewModel blockMapViewModel) => oldM.MapID == blockMapViewModel.MapID))
			{
				VisibleMaps.Remove(oldM);
			}
		}
		foreach (BlockMapViewModel newM in newMaps)
		{
			bool match = false;
			foreach (BlockMapViewModel visibleMap in VisibleMaps)
			{
				if (visibleMap.UpdateFrom(newM))
				{
					match = true;
					break;
				}
			}
			if (!match)
			{
				VisibleMaps.Add(newM);
			}
		}
		RefreshConnectionButtons();
		UpdateBlockBagVisual();
		IsValidState = true;
	}

	private void RefreshConnectionButtons()
	{
		List<MapSlider> newButtons = primaryMap.GetMapSliders().ToList();
		for (int i = 0; i < MapButtons.Count && i < newButtons.Count; i++)
		{
			if (!MapButtons[i].TryUpdate(newButtons[i]))
			{
				MapButtons[i] = newButtons[i];
			}
		}
		for (int j = MapButtons.Count; j < newButtons.Count; j++)
		{
			MapButtons.Add(newButtons[j]);
		}
		while (MapButtons.Count > newButtons.Count)
		{
			MapButtons.RemoveAt(MapButtons.Count - 1);
		}
	}

	private void UpdateMapShortcut(BlockMapViewModel map)
	{
		int groupIndex = map.MapID / 1000;
		int mapIndex = map.MapID % 1000;
		GotoShortcutModel shortcut = model.GotoShortcuts.FirstOrDefault((GotoShortcutModel gotoShortcutModel) => gotoShortcutModel.DisplayText == "Maps");
		int index = model.GotoShortcuts.IndexOf(shortcut);
		GotoShortcutModel newShortcut = new GotoShortcutModel($"data.maps.banks/{groupIndex}/maps/{mapIndex}/map/0/layout/0/blockmap/", $"maps.bank{groupIndex}.{map.FullName}", "Maps");
		model.UpdateGotoShortcut(index, newShortcut);
		RequestRefreshGotoShortcuts.Raise(this);
	}

	private void PrimaryMapNeighborsChanged(object? sender, EventArgs e)
	{
		UpdatePrimaryMap(primaryMap);
	}

	private void PrimaryMapPropertyChanged(object sender, PropertyChangedEventArgs e)
	{
		BlockMapViewModel map = (BlockMapViewModel)sender;
		if (e.PropertyName == "SelectedEvent")
		{
			if (map.SelectedEvent != selectedEvent)
			{
				SelectedEvent = map.SelectedEvent;
			}
		}
		else if (e.PropertyName == "FullName")
		{
			NotifyPropertyChanged("Name");
		}
		else if (e.PropertyName == "BlockPixels")
		{
			NotifyPropertyChanged("Blocks");
		}
		else if (e.PropertyName == "BlockRenders")
		{
			FillMultiTileRender();
		}
	}

	private IEnumerable<BlockMapViewModel> GetMapNeighbors(BlockMapViewModel map, int recursionLevel)
	{
		if (recursionLevel < 1)
		{
			return new BlockMapViewModel[0];
		}
		if (SpartanMode)
		{
			int centerX = (map.LeftEdge + map.RightEdge) / 2;
			int centerY = (map.TopEdge + map.BottomEdge) / 2;
			if (centerX > 0 && map.LeftEdge > map.TopEdge && map.LeftEdge > -map.BottomEdge)
			{
				return map.GetNeighbors(MapDirection.Left);
			}
			if (centerX < 0 && map.RightEdge < map.BottomEdge && map.RightEdge < -map.TopEdge)
			{
				return map.GetNeighbors(MapDirection.Right);
			}
			if (centerY > 0)
			{
				return map.GetNeighbors(MapDirection.Up);
			}
			if (centerY < 0)
			{
				return map.GetNeighbors(MapDirection.Down);
			}
			return Enumerable.Empty<BlockMapViewModel>();
		}
		List<MapDirection> source = new List<MapDirection>
		{
			MapDirection.Up,
			MapDirection.Down,
			MapDirection.Left,
			MapDirection.Right,
			MapDirection.Dive,
			MapDirection.Emerge
		};
		Dictionary<int, BlockMapViewModel> newMaps = new Dictionary<int, BlockMapViewModel>();
		foreach (BlockMapViewModel child in source.SelectMany(map.GetNeighbors))
		{
			if (!newMaps.ContainsKey(child.MapID))
			{
				newMaps.Add(child.MapID, child);
			}
		}
		if (recursionLevel > 1)
		{
			foreach (int key in newMaps.Keys.ToList())
			{
				if (newMaps[key].ZIndex < 0)
				{
					continue;
				}
				foreach (BlockMapViewModel child2 in GetMapNeighbors(newMaps[key], recursionLevel - 1))
				{
					if (!newMaps.ContainsKey(child2.MapID))
					{
						newMaps.Add(child2.MapID, child2);
					}
				}
			}
		}
		return newMaps.Values.ToList();
	}

	private IEnumerable<BlockMapViewModel> PreferLoaded(IEnumerable<BlockMapViewModel> maps)
	{
		foreach (BlockMapViewModel map in maps)
		{
			BlockMapViewModel match = VisibleMaps.FirstOrDefault((BlockMapViewModel m) => m.MapID == map.MapID);
			yield return match ?? map;
		}
	}

	public object Hover(double x, double y)
	{
		if (ZoomLayer.IsActive)
		{
			return null;
		}
		BlockMapViewModel map = MapUnderCursor(x, y);
		BlockMapViewModel blockMapViewModel = map;
		hoverMap = blockMapViewModel;
		hoverX = x;
		hoverY = y;
		if (map == null)
		{
			return EmptyTooltip;
		}
		if (use9Grid && IsValid9GridSelection)
		{
			Point p = ToBoundedMapTilePosition(map, x, y, 2, 2);
			UpdateHover(map, p.X, p.Y, 2, 2);
		}
		else
		{
			if (!drawMultipleTiles || tilesToDraw == null)
			{
				Point p2 = ToBoundedMapTilePosition(map, x, y, 1, 1);
				if (map.ShowBeneath)
				{
					map.HoverPoint = ToPixelPosition(map, x, y);
				}
				if (UpdateHover(map, p2.X, p2.Y, 1, 1))
				{
					if (!SpartanMode && interactionType == PrimaryInteractionType.None)
					{
						List<BaseEventViewModel> matches = map.EventsUnderCursor(x, y, autoSelect: false).OfType<BaseEventViewModel>().ToList();
						if (matches.Count > 0)
						{
							return ShowEventHover(map, matches);
						}
						return EmptyTooltip;
					}
					return EmptyTooltip;
				}
				return null;
			}
			Point p3 = ToBoundedMapTilePosition(map, x, y, tilesToDraw.GetLength(0), tilesToDraw.GetLength(1));
			if (interactionType == PrimaryInteractionType.Draw)
			{
				while (Math.Abs(p3.X - drawSource.X) % tilesToDraw.GetLength(0) != 0)
				{
					p3 -= new Point(1, 0);
				}
				while (Math.Abs(p3.Y - drawSource.Y) % tilesToDraw.GetLength(1) != 0)
				{
					p3 -= new Point(0, 1);
				}
			}
			UpdateHover(map, p3.X, p3.Y, tilesToDraw.GetLength(0), tilesToDraw.GetLength(1));
		}
		return EmptyTooltip;
	}

	/// <summary>
	/// returns true if the hover changed
	/// </summary>
	private bool UpdateHover(BlockMapViewModel map, int left, int top, int width, int height)
	{
		double num = highlightCursorX;
		double num2 = highlightCursorY;
		double prevX = num;
		double prevY = num2;
		num = highlightCursorWidth;
		double num3 = highlightCursorHeight;
		double prevW = num;
		double prevH = num3;
		Border border = map.GetBorderThickness();
		if (border == null)
		{
			return false;
		}
		ShowHighlightCursor = true;
		int mapWidth = map.PixelWidth / 16 - border.West - border.East;
		int mapHeight = map.PixelHeight / 16 - border.North - border.South;
		while (left + width > mapWidth && width > 1)
		{
			width--;
		}
		while (top + height > mapHeight && height > 1)
		{
			height--;
		}
		HighlightCursorX = ((double)(left + border.West) + (double)width / 2.0) * 16.0 * map.SpriteScale + (double)map.LeftEdge;
		HighlightCursorY = ((double)(top + border.North) + (double)height / 2.0) * 16.0 * map.SpriteScale + (double)map.TopEdge;
		HighlightCursorWidth = (double)(width * 16) * map.SpriteScale + 4.0;
		HighlightCursorHeight = (double)(height * 16) * map.SpriteScale + 4.0;
		HoverPoint = $"({left}, {top})";
		if (width > 1 || height > 1)
		{
			HoverPoint += $" [{width}x{height}]";
		}
		if (prevX != highlightCursorX)
		{
			return true;
		}
		if (prevY != highlightCursorY)
		{
			return true;
		}
		if (prevW != highlightCursorWidth)
		{
			return true;
		}
		return prevH != highlightCursorHeight;
	}

	public void DragDown(double x, double y)
	{
		FinishZoomAnimation();
		if (primaryMap.BlockEditor != null)
		{
			PrimaryMap.BlockEditor.ShowTiles = false;
		}
		PrimaryMap.BorderEditor.ShowBorderPanel = false;
		cursorX = x;
		cursorY = y;
		deltaX = 0.0;
		deltaY = 0.0;
	}

	public void DragMove(double x, double y, bool isMiddleClickMap)
	{
		FinishZoomAnimation();
		deltaX += x - cursorX;
		deltaY += y - cursorY;
		int num = (int)deltaX;
		int num2 = (int)deltaY;
		int intX = num;
		int intY = num2;
		deltaX -= intX;
		deltaY -= intY;
		cursorX = x;
		cursorY = y;
		Pan(intX, intY);
		if ((intX != 0 || intY != 0) & isMiddleClickMap)
		{
			Tutorials.Complete(Tutorial.MiddleClick_PanMap);
		}
		if (isMiddleClickMap)
		{
			Hover(x, y);
		}
	}

	public void DragUp(double x, double y)
	{
		BlockMapViewModel map = MapUnderCursor(x, y);
		if (map != null)
		{
			UpdatePrimaryMap(map);
		}
	}

	public void PrimaryDown(double x, double y, PrimaryInteractionStart click)
	{
		FinishZoomAnimation();
		PrimaryMap.BlockEditor.ShowTiles = false;
		PrimaryMap.BorderEditor.ShowBorderPanel = false;
		BlockMapViewModel map = MapUnderCursor(x, y);
		if (map == null)
		{
			interactionType = PrimaryInteractionType.None;
			return;
		}
		PrimaryMap = map;
		IEventViewModel prevEvent = SelectedEvent;
		IReadOnlyList<IEventViewModel> ev = map.EventsUnderCursor(x, y);
		if (ev != null && ev.Count > 0)
		{
			EventDown(ev.Last(), click);
			return;
		}
		if (prevEvent != null)
		{
			Tutorials.Complete(Tutorial.ClickMap_UnselectEvent);
		}
		SelectedEvent = null;
		ShowHeaderPanel = false;
		if (click == PrimaryInteractionStart.DoubleClick && ShowBeneath)
		{
			PrimaryMap.SurfConnection.FollowConnection();
		}
		else if (DrawDown(x, y, click))
		{
			waveFunctionActive?.Cancel();
		}
	}

	public void PrimaryMove(double x, double y)
	{
		FinishZoomAnimation();
		if (interactionType == PrimaryInteractionType.Draw)
		{
			DrawMove(x, y);
		}
		if (interactionType == PrimaryInteractionType.RectangleDraw)
		{
			RectangleDrawMove(x, y);
		}
		if (interactionType == PrimaryInteractionType.Draw9Grid)
		{
			Draw9Grid(x, y);
		}
		if (interactionType == PrimaryInteractionType.Event)
		{
			EventMove(x, y);
		}
	}

	public void PrimaryUp(double x, double y)
	{
		if (interactionType == PrimaryInteractionType.Event || withinEventCreationInteraction)
		{
			EventUp(x, y);
		}
		else if (interactionType == PrimaryInteractionType.Draw)
		{
			DrawUp(x, y);
		}
		else if (interactionType == PrimaryInteractionType.RectangleDraw)
		{
			DrawUp(x, y);
		}
		else if (interactionType == PrimaryInteractionType.Draw9Grid)
		{
			DrawUp(x, y);
		}
		interactionType = PrimaryInteractionType.None;
	}

	private bool DrawDown(double x, double y, PrimaryInteractionStart click)
	{
		bool didDraw = true;
		interactionType = PrimaryInteractionType.Draw;
		if ((click & PrimaryInteractionStart.ControlClick) != 0)
		{
			interactionType = PrimaryInteractionType.RectangleDraw;
		}
		if (use9Grid && IsValid9GridSelection)
		{
			interactionType = PrimaryInteractionType.Draw9Grid;
			primaryMap.PrepareFor9GridDraw(tilesToDraw);
		}
		BlockMapViewModel map = MapUnderCursor(x, y);
		map?.StartNewStroke();
		if ((click & PrimaryInteractionStart.DoubleClick) != 0)
		{
			if (drawBlockIndex < 0 && collisionIndex < 0)
			{
				interactionType = PrimaryInteractionType.None;
			}
			else if (map != null && !drawMultipleTiles)
			{
				if (blockBag.Contains(drawBlockIndex))
				{
					map.PaintBlockBag(history.CurrentChange, blockBag, collisionIndex, x, y);
				}
				else
				{
					map.PaintBlock(history.CurrentChange, drawBlockIndex, collisionIndex, x, y);
				}
				Tutorials.Complete(Tutorial.DoubleClick_PaintBlock);
			}
			Hover(x, y);
		}
		else
		{
			drawSource = ToBoundedMapTilePosition(map, x, y, 1, 1);
			lastDraw = drawSource;
			if (click == PrimaryInteractionStart.ControlClick)
			{
				RectangleDrawMove(x, y);
			}
			else if (interactionType == PrimaryInteractionType.Draw9Grid)
			{
				Draw9Grid(x, y);
			}
			else if (click == PrimaryInteractionStart.Click)
			{
				didDraw = DrawMove(x, y);
			}
		}
		return didDraw;
	}

	private bool DrawMove(double x, double y)
	{
		bool didDraw = false;
		BlockMapViewModel map = MapUnderCursor(x, y);
		if (map != null)
		{
			using (map.DeferPropertyNotifications())
			{
				if (drawMultipleTiles && tilesToDraw != null)
				{
					Point tilePosition = ToBoundedMapTilePosition(map, x, y, tilesToDraw.GetLength(0), tilesToDraw.GetLength(1));
					map.DrawBlocks(history.CurrentChange, tilesToDraw, drawSource, tilePosition);
					didDraw = true;
				}
				else
				{
					Point tilePosition2 = ToBoundedMapTilePosition(map, x, y, 1, 1);
					if (drawBlockIndex < 0 && collisionIndex < 0)
					{
						if (lastDraw != tilePosition2)
						{
							ResetFromRectangleBackup();
							lastDraw = tilePosition2;
							FillBackup();
							SwapBlocks(lastDraw, drawSource);
							didDraw = true;
						}
					}
					else if (blockBag.Contains(drawBlockIndex))
					{
						map.DrawBlock(history.CurrentChange, rnd.From(blockBag), collisionIndex, x, y);
						didDraw = true;
					}
					else
					{
						map.DrawBlock(history.CurrentChange, drawBlockIndex, collisionIndex, x, y);
						didDraw = true;
					}
				}
			}
		}
		Hover(x, y);
		return didDraw;
	}

	private void RectangleDrawMove(double x, double y)
	{
		BlockMapViewModel map = PrimaryMap;
		if (tilesToDraw == null && drawBlockIndex < 0 && collisionIndex < 0)
		{
			interactionType = PrimaryInteractionType.None;
		}
		else if (map != null)
		{
			ResetFromRectangleBackup();
			lastDraw = ToBoundedMapTilePosition(map, x, y, 1, 1);
			if (lastDraw != drawSource)
			{
				Tutorials.Complete(Tutorial.ControlClick_FillRect);
			}
			FillBackup();
			FillRect();
			UpdateHover(map, Math.Min(drawSource.X, lastDraw.X), Math.Min(drawSource.Y, lastDraw.Y), Math.Abs(drawSource.X - lastDraw.X) + 1, Math.Abs(drawSource.Y - lastDraw.Y) + 1);
		}
	}

	private void Draw9Grid(double x, double y)
	{
		MapUnderCursor(x, y).Draw9Grid(history.CurrentChange, tilesToDraw, x, y);
		Hover(x, y);
	}

	private void DrawUp(double x, double y)
	{
		rectangleBackup = null;
		history.ChangeCompleted();
		interactionType = PrimaryInteractionType.None;
		primaryMap.RedrawEvents();
	}

	public void EventDown(IEventViewModel ev, PrimaryInteractionStart click)
	{
		SelectedEvent = ev;
		if (SelectedEvent is WarpEventViewModel warp && click == PrimaryInteractionStart.DoubleClick)
		{
			AllMapsModel banks = AllMapsModel.Create(warp.Element.Model);
			interactionType = PrimaryInteractionType.None;
			if (warp.Bank == 127 && warp.Map == 127)
			{
				NavigateTo(warp.Bank, warp.Map);
				Tutorials.Complete(Tutorial.DoubleClick_FollowWarp);
			}
			else if (banks[warp.Bank] == null)
			{
				OnError.Raise(this, $"Could not load map bank {warp.Bank}");
			}
			else if (warp.Bank < banks.Count)
			{
				if (warp.Map >= banks[warp.Bank].Count || banks[warp.Bank][warp.Map] == null)
				{
					OnError.Raise(this, $"Could not load map {warp.Map} in bank {warp.Bank}");
				}
				else
				{
					NavigateTo(warp.Bank, warp.Map);
					Tutorials.Complete(Tutorial.DoubleClick_FollowWarp);
				}
			}
		}
		else if (click == PrimaryInteractionStart.DoubleClick && SelectedEvent is ObjectEventViewModel obj)
		{
			if (0 <= obj.ScriptAddress && obj.ScriptAddress < model.Count)
			{
				viewPort.GotoScript(obj.ScriptAddress);
			}
			else
			{
				OnError.Raise(this, "Not a valid script address.");
			}
			Tutorials.Complete(Tutorial.DoubleClickEvent_SeeScript);
		}
		else if (click == PrimaryInteractionStart.DoubleClick && SelectedEvent is ScriptEventViewModel script)
		{
			if (0 <= script.ScriptAddress && script.ScriptAddress < model.Count)
			{
				viewPort.GotoScript(script.ScriptAddress);
			}
			else
			{
				OnError.Raise(this, "Not a valid script address.");
			}
			Tutorials.Complete(Tutorial.DoubleClickEvent_SeeScript);
		}
		else if (click == PrimaryInteractionStart.DoubleClick && SelectedEvent is SignpostEventViewModel { ShowPointer: not false, Pointer: >=0 } signpost && signpost.Pointer < model.Count)
		{
			viewPort.GotoScript(signpost.Pointer);
			Tutorials.Complete(Tutorial.DoubleClickEvent_SeeScript);
		}
		else
		{
			Tutorials.Complete(Tutorial.LeftClick_SelectEvent);
			interactionType = PrimaryInteractionType.Event;
		}
	}

	private void EventMove(double x, double y)
	{
		BlockMapViewModel map = MapUnderCursor(x, y);
		if (map == primaryMap)
		{
			using (map.DeferPropertyNotifications())
			{
				CreateEventForCreationInteraction(eventCreationType);
				if (selectedEvent != null)
				{
					map.UpdateEventLocation(selectedEvent, x, y);
					Tutorials.Complete(Tutorial.DragEvent_MoveEvent);
				}
			}
		}
		Hover(x, y);
	}

	public void EventUp(double x, double y)
	{
		BlockMapViewModel map = MapUnderCursor(x, y);
		if (selectedEvent is ObjectEventViewModel objEvent)
		{
			foreach (BlockMapViewModel item in PreferLoaded(GetMapNeighbors(primaryMap, 1)))
			{
				item.UpdateClone(primaryMap, objEvent);
			}
		}
		history.ChangeCompleted();
		if (!withinEventCreationInteraction)
		{
			return;
		}
		withinEventCreationInteraction = false;
		UpdatePrimaryMap(primaryMap);
		if (eventCreationType == EventCreationType.Object)
		{
			ShowTemplateSettings = true;
			eventCreationType = EventCreationType.None;
		}
		if (eventCreationType != EventCreationType.WaveFunction)
		{
			return;
		}
		eventCreationType = EventCreationType.None;
		if (map == primaryMap)
		{
			if (waveFunctionPrimary == null)
			{
				CalculateWaveCollapseProbabilities();
			}
			waveFunctionActive = new CancellationTokenSource();
			map.PaintWaveFunction(history.CurrentChange, x, y, RunWaveFunctionCollapseWithCollision, waveFunctionActive.Token);
		}
	}

	/// <summary>
	/// Use the values of drawSource and lastDraw to fill the map from the backup
	/// </summary>
	private void ResetFromRectangleBackup()
	{
		if (rectangleBackup != null)
		{
			int x = lastDraw.X;
			int x2 = drawSource.X;
			int left = x;
			int right = x2;
			x = lastDraw.Y;
			int y = drawSource.Y;
			int top = x;
			int bottom = y;
			if (left > right)
			{
				int num = right;
				x = left;
				left = num;
				right = x;
			}
			if (top > bottom)
			{
				int num2 = bottom;
				x = top;
				top = num2;
				bottom = x;
			}
			x = right - left + 1;
			int num3 = bottom - top + 1;
			int width = x;
			int height = num3;
			primaryMap.RepeatBlocks(() => history.CurrentChange, rectangleBackup, left, top, width, height, refreshScreen: false);
		}
	}

	/// <summary>
	/// Use the values of drawSource and lastDraw to fill the backup from the current map
	/// </summary>
	private void FillBackup()
	{
		int x = lastDraw.X;
		int x2 = drawSource.X;
		int left = x;
		int right = x2;
		x = lastDraw.Y;
		int y = drawSource.Y;
		int top = x;
		int bottom = y;
		if (left > right)
		{
			int num = right;
			x = left;
			left = num;
			right = x;
		}
		if (top > bottom)
		{
			int num2 = bottom;
			x = top;
			top = num2;
			bottom = x;
		}
		x = right - left + 1;
		int num3 = bottom - top + 1;
		int width = x;
		int height = num3;
		rectangleBackup = primaryMap.ReadRectangle(left, top, width, height);
	}

	/// <summary>
	/// Fill the map from drawSource, lastDraw, drawBlockIndex, drawCollisionIndex, and tilesToDraw
	/// </summary>
	private void FillRect()
	{
		int x = lastDraw.X;
		int x2 = drawSource.X;
		int left = x;
		int right = x2;
		x = lastDraw.Y;
		int y = drawSource.Y;
		int top = x;
		int bottom = y;
		if (left > right)
		{
			int num = right;
			x = left;
			left = num;
			right = x;
		}
		if (top > bottom)
		{
			int num2 = bottom;
			x = top;
			top = num2;
			bottom = x;
		}
		x = right - left + 1;
		int num3 = bottom - top + 1;
		int width = x;
		int height = num3;
		if ((tilesToDraw == null || (tilesToDraw.GetLength(0) == 1 && tilesToDraw.GetLength(1) == 1)) && blockBag.Contains(drawBlockIndex))
		{
			primaryMap.RepeatBlock(() => history.CurrentChange, blockBag, collisionIndex, left, top, width, height, refreshScreen: true);
		}
		else if (tilesToDraw == null && drawBlockIndex >= 0 && drawBlockIndex < primaryMap.BlockRenders.Count)
		{
			primaryMap.RepeatBlock(() => history.CurrentChange, new int[1] { drawBlockIndex }, collisionIndex, left, top, width, height, refreshScreen: true);
		}
		else
		{
			primaryMap.RepeatBlocks(() => history.CurrentChange, tilesToDraw, left, top, width, height, refreshScreen: true);
		}
	}

	private void SwapBlocks(Point a, Point b)
	{
		int[,] p1 = primaryMap.ReadRectangle(a.X, a.Y, 1, 1);
		int[,] p2 = primaryMap.ReadRectangle(b.X, b.Y, 1, 1);
		primaryMap.RepeatBlocks(() => history.CurrentChange, p1, b.X, b.Y, 1, 1, refreshScreen: false);
		primaryMap.RepeatBlocks(() => history.CurrentChange, p2, a.X, a.Y, 1, 1, refreshScreen: true);
		if (a != b)
		{
			Tutorials.Complete(Tutorial.DragMap_SwapBlock);
		}
	}

	public void StartEventCreationInteraction(EventCreationType type)
	{
		interactionType = PrimaryInteractionType.Event;
		VisibleMaps.Clear();
		VisibleMaps.Add(primaryMap);
		MapButtons.Clear();
		eventCreationType = type;
		withinEventCreationInteraction = true;
	}

	private void CreateEventForCreationInteraction(EventCreationType type)
	{
		if (type == EventCreationType.None || type == EventCreationType.WaveFunction)
		{
			return;
		}
		eventCreationType = EventCreationType.None;
		switch (type)
		{
		case EventCreationType.Object:
		{
			ObjectEventViewModel objectEvent = primaryMap.CreateObjectEvent(0, -134217728);
			if (objectEvent == null)
			{
				break;
			}
			if (templates.SelectedTemplate == TemplateType.Trainer && !templates.CanCreateTrainer(out string reason))
			{
				ViewPort.RaiseError(reason);
				break;
			}
			try
			{
				templates.ApplyTemplate(objectEvent, history.CurrentChange);
			}
			catch (Exception ex) when (!(ex is OutOfMemoryException))
			{
				SelectedEvent = objectEvent;
				Delete();
				ViewPort.RaiseError($"Could not add the {templates.SelectedTemplate} template: {ex.Message}");
				break;
			}
			SelectedEvent = objectEvent;
			if (objectEvent.ScriptAddress != -134217728)
			{
				primaryMap.InformCreate(new DataMovedEventArgs("Object-Event", objectEvent.ScriptAddress));
			}
			Tutorials.Complete(Tutorial.ToolbarTemplate_CreateObject);
			break;
		}
		case EventCreationType.Warp:
		{
			(int, int) desiredMap = (primaryMap.MapID / 1000, primaryMap.MapID % 1000);
			if (backStack.Count > 0)
			{
				int last = backStack[backStack.Count - 1];
				if (last >= 0)
				{
					desiredMap = (last / 1000, last % 1000);
				}
			}
			SelectedEvent = primaryMap.CreateWarpEvent(desiredMap.Item1, desiredMap.Item2);
			if (SelectedEvent != null)
			{
				Tutorials.Complete(Tutorial.ToolbarTemplate_CreateEvent);
			}
			break;
		}
		case EventCreationType.Script:
			SelectedEvent = primaryMap.CreateScriptEvent();
			if (SelectedEvent != null)
			{
				Tutorials.Complete(Tutorial.ToolbarTemplate_CreateEvent);
			}
			break;
		case EventCreationType.Signpost:
		{
			SignpostEventViewModel signpost = primaryMap.CreateSignpostEvent();
			templates.ApplyTemplate(signpost, history.CurrentChange);
			SelectedEvent = signpost;
			if (SelectedEvent != null)
			{
				Tutorials.Complete(Tutorial.ToolbarTemplate_CreateEvent);
			}
			break;
		}
		case EventCreationType.Fly:
		{
			FlyEventViewModel flySpot = primaryMap.CreateFlyEvent();
			if (flySpot != null)
			{
				SelectedEvent = flySpot;
			}
			break;
		}
		default:
			throw new NotImplementedException();
		}
	}

	public SelectionInteractionResult SelectDown(double x, double y)
	{
		FinishZoomAnimation();
		PrimaryMap.BlockEditor.ShowTiles = false;
		PrimaryMap.BorderEditor.ShowBorderPanel = false;
		BlockMapViewModel map = MapUnderCursor(x, y);
		if (map == null)
		{
			return SelectionInteractionResult.None;
		}
		PrimaryMap = map;
		ShowHeaderPanel = false;
		(int blockIndex, int collisionIndex) block = map.GetBlock(x, y);
		int blockIndex = block.blockIndex;
		int collisionIndex = block.collisionIndex;
		SelectedEvent = null;
		selectDownPosition = ToBoundedMapTilePosition(map, x, y, 1, 1);
		UpdateHover(PrimaryMap, selectDownPosition.X, selectDownPosition.Y, 1, 1);
		IReadOnlyList<IEventViewModel> ev = map.EventsUnderCursor(x, y);
		if (ev != null && ev.Count > 0)
		{
			ShowEventContextMenu(ev.Last());
			return SelectionInteractionResult.ShowMenu;
		}
		if (blockIndex >= 0)
		{
			DrawBlockIndex = blockIndex;
			AutoscrollBlocks.Raise(this);
		}
		if (collisionIndex >= 0)
		{
			CollisionIndex = collisionIndex;
		}
		return SelectionInteractionResult.None;
	}

	public void SelectMove(double x, double y)
	{
		FinishZoomAnimation();
		BlockMapViewModel map = MapUnderCursor(x, y);
		if (map == primaryMap && !(x < (double)map.LeftEdge) && !(x > (double)map.LeftEdge + (double)map.PixelWidth * map.SpriteScale) && !(y < (double)map.TopEdge) && !(y > (double)map.TopEdge + (double)map.PixelHeight * map.SpriteScale))
		{
			Point selectMovePosition = ToBoundedMapTilePosition(map, x, y, 1, 1);
			int left = Math.Min(selectDownPosition.X, selectMovePosition.X);
			int top = Math.Min(selectDownPosition.Y, selectMovePosition.Y);
			int width = Math.Abs(selectDownPosition.X - selectMovePosition.X) + 1;
			int height = Math.Abs(selectDownPosition.Y - selectMovePosition.Y) + 1;
			UpdateHover(map, left, top, width, height);
		}
	}

	public void SelectUp(double x, double y)
	{
		interactionType = PrimaryInteractionType.None;
		BlockMapViewModel map = MapUnderCursor(x, y);
		if (map != primaryMap || x < (double)map.LeftEdge || x > (double)map.LeftEdge + (double)map.PixelWidth * map.SpriteScale || y < (double)map.TopEdge || y > (double)map.TopEdge + (double)map.PixelHeight * map.SpriteScale)
		{
			return;
		}
		Point selectMovePosition = ToBoundedMapTilePosition(map, x, y, 1, 1);
		int left = Math.Min(selectDownPosition.X, selectMovePosition.X);
		int top = Math.Min(selectDownPosition.Y, selectMovePosition.Y);
		int width = Math.Abs(selectDownPosition.X - selectMovePosition.X) + 1;
		int height = Math.Abs(selectDownPosition.Y - selectMovePosition.Y) + 1;
		tilesToDraw = new int[width, height];
		if (width == 1 && height == 1)
		{
			SelectSingleBlock();
			UpdateHover(map, left, top, 1, 1);
			Tutorials.Complete(Tutorial.RightClickMap_SelectBlock);
			return;
		}
		bool fillError = false;
		for (int xx = 0; xx < width; xx++)
		{
			for (int yy = 0; yy < height; yy++)
			{
				(double x, double y) tuple = ToMapPosition(map, left + xx, top + yy);
				double tX = tuple.x;
				double tY = tuple.y;
				(int, int) block = map.GetBlock(tX, tY);
				if (block.Item1 == -1 || block.Item2 == -1)
				{
					fillError = true;
					break;
				}
				tilesToDraw[xx, yy] = (block.Item2 << 10) | block.Item1;
			}
		}
		if (fillError)
		{
			DrawMultipleTiles = false;
			tilesToDraw = null;
			UpdateHover(map, selectMovePosition.X, selectMovePosition.Y, 1, 1);
			return;
		}
		Tutorials.Complete(Tutorial.RightDragMap_SelectBlocks);
		FillMultiTileRender();
		if (use9Grid && IsValid9GridSelection)
		{
			DrawMultipleTiles = false;
			width = (height = 1);
		}
		else
		{
			DrawMultipleTiles = true;
		}
		BlockEditorVisible = false;
		PrimaryMap.BlockEditor.ShowTiles = false;
		UpdateHover(map, left, top, width, height);
	}

	private void SelectSingleBlock()
	{
		DrawMultipleTiles = false;
		BlockEditorVisible = true;
		if (tilesToDraw == null)
		{
			tilesToDraw = new int[1, 1];
		}
		tilesToDraw[0, 0] = drawBlockIndex | (Math.Max(collisionIndex, 0) << 10);
		FillMultiTileRender();
		AnimateBlockSelection();
	}

	private void FillMultiTileRender()
	{
		NotifyPropertiesChanged("IsValid9GridSelection");
		if (tilesToDraw == null)
		{
			return;
		}
		int[,] localCopy = tilesToDraw;
		if (IsValid9GridSelection && use9Grid)
		{
			singletons.WorkDispatcher.DispatchWork(() =>
			{
				PrimaryMap.DiscoverCornersFor9Grid(localCopy);
			});
		}
		IReadOnlyList<IPixelViewModel> localRenders = primaryMap.BlockRenders;
		if (localRenders.Count == 0)
		{
			return;
		}
		int length = localCopy.GetLength(0);
		int length2 = localCopy.GetLength(1);
		int width = length;
		int height = length2;
		int scale = ((width >= 4 || height >= 4) ? 1 : 2);
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(width * 16, height * 16)
		{
			SpriteScale = scale
		};
		for (int xx = 0; xx < localCopy.GetLength(0); xx++)
		{
			for (int yy = 0; yy < localCopy.GetLength(1); yy++)
			{
				int index = localCopy[xx, yy] & 0x3FF;
				if (index >= localRenders.Count)
				{
					index = 0;
				}
				canvas.Draw(localRenders[index], xx * 16, yy * 16);
			}
		}
		MultiTileDrawRender = canvas;
	}

	private Point ToTilePosition(double x, double y)
	{
		double num = (x - (double)primaryMap.LeftEdge) / primaryMap.SpriteScale / 16.0;
		double num2 = (y - (double)primaryMap.TopEdge) / primaryMap.SpriteScale / 16.0;
		x = num;
		y = num2;
		Border borders = primaryMap.GetBorderThickness();
		return new Point((int)Math.Floor(x) - borders.West, (int)Math.Floor(y) - borders.North);
	}

	private Point ToBoundedMapTilePosition(BlockMapViewModel map, double x, double y, int selectionWidth, int selectionHeight)
	{
		double num = (x - (double)map.LeftEdge) / map.SpriteScale / 16.0;
		double num2 = (y - (double)map.TopEdge) / map.SpriteScale / 16.0;
		x = num;
		y = num2;
		Border borders = map.GetBorderThickness();
		if (borders == null)
		{
			return new Point(0, 0);
		}
		Point position = new Point((int)Math.Floor(x) - borders.West, (int)Math.Floor(y) - borders.North);
		int width = map.PixelWidth / 16 - borders.West - borders.East;
		int height = map.PixelHeight / 16 - borders.North - borders.South;
		return new Point(position.X.LimitToRange(0, width - 1), position.Y.LimitToRange(0, height - 1));
	}

	private ImageLocation ToPixelPosition(BlockMapViewModel map, double x, double y)
	{
		double num = (x - (double)map.LeftEdge) / map.SpriteScale;
		double num2 = (y - (double)map.TopEdge) / map.SpriteScale;
		x = num;
		y = num2;
		return new ImageLocation(x / (double)map.PixelWidth, y / (double)map.PixelHeight);
	}

	public (double x, double y) ToMapPosition(BlockMapViewModel map, int x, int y)
	{
		Border borders = map.GetBorderThickness();
		double item = (double)((x + borders.West) * 16) * map.SpriteScale + (double)map.LeftEdge;
		double pY = (double)((y + borders.North) * 16) * map.SpriteScale + (double)map.TopEdge;
		return (x: item, y: pY);
	}

	private void ShowEventContextMenu(IEventViewModel ev)
	{
		interactionType = PrimaryInteractionType.None;
		eventContext = ev;
		ContextItems.Clear();
		ObjectEventViewModel objEvent = ev as ObjectEventViewModel;
		if (objEvent != null)
		{
			ContextItems.Add(new MenuCommand("Delete Object", DeleteCurrentEvent));
			ContextItems.Add(new MenuCommand("Open in New Tab", () =>
			{
				OpenScriptInNewTab(objEvent.ScriptAddress);
			}));
			return;
		}
		WarpEventViewModel warp = ev as WarpEventViewModel;
		if (warp != null)
		{
			ContextItems.Add(new MenuCommand("Create New Map", CreateMapForWarp));
			ContextItems.Add(new MenuCommand("Open in New Tab", () =>
			{
				Duplicate(warp.Bank, warp.Map);
			}));
			ContextItems.Add(new MenuCommand("Delete Warp", DeleteCurrentEvent));
			return;
		}
		ScriptEventViewModel script = ev as ScriptEventViewModel;
		if (script != null)
		{
			ContextItems.Add(new MenuCommand("Delete Script", DeleteCurrentEvent));
			ContextItems.Add(new MenuCommand("Open in New Tab", () =>
			{
				OpenScriptInNewTab(script.ScriptAddress);
			}));
			return;
		}
		SignpostEventViewModel signpost = ev as SignpostEventViewModel;
		if (signpost != null)
		{
			ContextItems.Add(new MenuCommand("Delete Signpost", DeleteCurrentEvent));
			if (signpost.ShowPointer && signpost.CanGotoScript)
			{
				ContextItems.Add(new MenuCommand("Open in New Tab", () =>
				{
					OpenScriptInNewTab(signpost.Pointer);
				}));
			}
		}
		else if (ev is FlyEventViewModel)
		{
			ContextItems.Add(new MenuCommand("Delete Fly Spot", DeleteCurrentEvent));
		}
	}

	private object[] ShowEventHover(BlockMapViewModel map, IReadOnlyList<BaseEventViewModel> matches)
	{
		if (matches == null || matches.Count == 0)
		{
			return null;
		}
		List<object> tips = new List<object>();
		if (matches.Count > 1)
		{
			tips.Add($"{matches.Count} events in this cell:");
		}
		foreach (BaseEventViewModel ev in matches)
		{
			if (tips.Count > 0)
			{
				tips.Add("---------------");
			}
			if (ev is WarpEventViewModel warp)
			{
				if (!warp.WarpIsOnWarpableBlock(model, new LayoutModel(map.GetLayout())))
				{
					tips.Add("(This block's Behavior doesn't allow warping.)");
				}
				tips.Add(warp.TargetMapName);
				AllMapsModel banks = AllMapsModel.Create(warp.Element.Model);
				if (banks[warp.Bank] == null)
				{
					return tips.ToArray();
				}
				if (warp.Bank >= banks.Count || warp.Map >= banks[warp.Bank].Count)
				{
					continue;
				}
				WarpEventModel targetWarp = warp.WarpModel.TargetWarp;
				if (targetWarp != null)
				{
					ReadonlyPixelViewModel image = GetMapPreview(warp.Bank, warp.Map, targetWarp.X, targetWarp.Y);
					if (image != null)
					{
						tips.Add(new ReadonlyPixelViewModel(image.PixelWidth, image.PixelHeight, image.PixelData, -1));
					}
				}
			}
			else if (ev is ObjectEventViewModel obj)
			{
				tips.AddRange(SummarizeScript(obj.ScriptAddress));
			}
			else if (ev is ScriptEventViewModel script)
			{
				tips.AddRange(SummarizeScript(script.ScriptAddress));
			}
			else
			{
				if (!(ev is SignpostEventViewModel signpost))
				{
					continue;
				}
				if (signpost.CanGotoScript)
				{
					tips.AddRange(SummarizeScript(signpost.Pointer));
				}
				if (!signpost.ShowHiddenItemProperties)
				{
					continue;
				}
				IReadOnlyList<string> options = model.GetOptions("data.items.stats");
				int item = signpost.ItemID;
				if (item <= 0 || item >= options.Count)
				{
					continue;
				}
				tips.Add(options[item]);
				ModelTable itemSprites = model.GetTableModel("graphics.items.sprites");
				if (itemSprites != null)
				{
					ReadonlyPixelViewModel render = itemSprites[item]?.Render("sprite");
					if (render != null)
					{
						tips.Add(render);
					}
				}
			}
		}
		return tips.ToArray();
	}

	/// <param name="desiredBlockWidth">If you pass null, no scaling will be performed.</param>
	public ReadonlyPixelViewModel GetMapPreview(int bank, int map, int? desiredBlockWidth)
	{
		BlockMapViewModel blockmap = new BlockMapViewModel(FileSystem, Tutorials, viewPort, format, templates, bank, map)
		{
			AllOverworldSprites = primaryMap.AllOverworldSprites,
			IncludeBorders = false
		};
		if (desiredBlockWidth.HasValue)
		{
			int desiredBlockSize = desiredBlockWidth.GetValueOrDefault();
			double dimension = Math.Max((double)blockmap.PixelWidth / 16.0 / (double)desiredBlockSize, (double)blockmap.PixelHeight / 16.0 / (double)desiredBlockSize);
			double scale = 1.0;
			while (dimension > 1.0)
			{
				dimension /= 2.0;
				scale /= 2.0;
			}
			return new ReadonlyPixelViewModel(blockmap.PixelWidth, blockmap.PixelHeight, blockmap.PixelData, -1)
			{
				SpriteScale = scale
			};
		}
		return new ReadonlyPixelViewModel(blockmap.PixelWidth, blockmap.PixelHeight, blockmap.PixelData, -1);
	}

	public ReadonlyPixelViewModel GetMapPreview(int bank, int map, int x, int y)
	{
		BlockMapViewModel blockmap = new BlockMapViewModel(FileSystem, Tutorials, viewPort, format, templates, bank, map)
		{
			AllOverworldSprites = primaryMap.AllOverworldSprites,
			IncludeBorders = false
		};
		if (!blockmap.PixelWidth.InRange(16, 4096))
		{
			return null;
		}
		if (!blockmap.PixelHeight.InRange(16, 4096))
		{
			return null;
		}
		IPixelViewModel image = blockmap.AutoCrop(x, y);
		if (image != null)
		{
			return new ReadonlyPixelViewModel(image.PixelWidth, image.PixelHeight, image.PixelData, -1);
		}
		return null;
	}

	private IEnumerable<object> SummarizeScript(int address)
	{
		HashSet<int> renderedAddresses = new HashSet<int>();
		ScriptParser scriptParser = viewPort.Tools.CodeTool.ScriptParser;
		int[] array = new int[1] { address };
		ScriptParser parser = scriptParser;
		int[] startPoints = array;
		IEnumerable<ScriptSpot> allScriptSpots = Flags.GetAllScriptSpots(model, parser, startPoints, 15, 103, 26, 92, 134, 182, 68, 121);
		List<object> tips = new List<object>();
		int textIncluded = 0;
		ModelTable trainerTable = model.GetTableModel("data.trainers.stats");
		ModelTable icons = model.GetTableModel("graphics.pokemon.icons.sprites");
		ModelTable fronts = model.GetTableModel("graphics.pokemon.sprites.front");
		ModelTable trainerSprites = model.GetTableModel("graphics.trainers.sprites.front");
		ModelTable itemSprites = model.GetTableModel("graphics.items.sprites");
		ModelTable itemStats = model.GetTableModel("data.items.stats");
		TradeEventContent tradeContent = EventTemplate.GetTradeContent(model, parser, address);
		if (tradeContent != null && fronts != null && icons != null)
		{
			int tradeIndex = model.ReadMultiByteValue(tradeContent.TradeAddress, 2);
			ModelTable tradeTable = model.GetTableModel("data.pokemon.trades");
			if (tradeTable != null)
			{
				int give = tradeTable[tradeIndex].GetValue("give");
				int receive = tradeTable[tradeIndex].GetValue("receive");
				ReadonlyPixelViewModel giveSprite = icons[give].Render("icon");
				ReadonlyPixelViewModel receiveSprite = fronts[receive].Render("sprite");
				giveSprite = ReadonlyPixelViewModel.Crop(giveSprite, 0, 0, 32, 32);
				tips.Add(ReadonlyPixelViewModel.Render(receiveSprite, giveSprite, 32, 32));
			}
		}
		foreach (ScriptSpot spot in allScriptSpots)
		{
			if (renderedAddresses.Contains(spot.Address))
			{
				continue;
			}
			if (model[spot.Address] == 15)
			{
				int textStart = model.ReadPointer(spot.Address + 2);
				if (0 <= textStart && textStart < model.Count && textIncluded < 5)
				{
					string text = model.TextConverter.Convert(model, textStart, 60);
					if (text.Length >= 60)
					{
						text += "...";
					}
					tips.Add(text);
					textIncluded++;
					renderedAddresses.Add(spot.Address);
				}
			}
			else if (model[spot.Address] == 103)
			{
				int textStart2 = model.ReadPointer(spot.Address + 1);
				if (0 <= textStart2 && textStart2 < model.Count && textIncluded < 5)
				{
					string text2 = model.TextConverter.Convert(model, textStart2, 60);
					if (text2.Length >= 60)
					{
						text2 += "...";
					}
					tips.Add(text2);
					textIncluded++;
					renderedAddresses.Add(spot.Address);
				}
			}
			else if (model[spot.Address] == 26 && model[spot.Address + 1] == 0 && model[spot.Address + 2] == 128 && itemStats != null && itemSprites != null)
			{
				int itemAddress = spot.Address + 3;
				int itemID = model.ReadMultiByteValue(itemAddress, 2);
				if (itemID >= 0 && itemID < itemStats.Count && itemStats[0].HasField("name"))
				{
					tips.Add(itemStats[itemID].GetStringValue("name"));
					renderedAddresses.Add(spot.Address);
					ReadonlyPixelViewModel item = itemSprites[itemID].Render("sprite");
					if (item != null)
					{
						tips.Add(item);
					}
				}
			}
			else if (model[spot.Address] == 92 && trainerTable != null && trainerTable[0].HasField("sprite") && trainerSprites != null && icons != null && icons[0].HasField("icon") && trainerSprites[0].HasField("sprite"))
			{
				if (spot.Address + 1 != 3)
				{
					int textStart3 = model.ReadPointer(spot.Address + 6);
					string text3 = model.TextConverter.Convert(model, textStart3, 60);
					if (text3.Length >= 60)
					{
						text3 += "...";
					}
					tips.Add(text3);
					textIncluded++;
					renderedAddresses.Add(spot.Address);
				}
				int trainerID = model.ReadMultiByteValue(spot.Address + 2, 2);
				List<IPixelViewModel> pokemon = new List<IPixelViewModel>();
				List<IPixelViewModel> items = new List<IPixelViewModel>();
				IPixelViewModel trainer = AggregateTrainerImages(trainerID, pokemon, items);
				if (trainer == null)
				{
					continue;
				}
				tips.Add(BuildTrainerSummaryImage(trainer, pokemon, items));
				renderedAddresses.Add(spot.Address);
				if (spot.Address + 1 == 3)
				{
					int textStart4 = model.ReadPointer(spot.Address + 6);
					if (textStart4 >= 0 && textStart4 < model.Count && textIncluded < 5)
					{
						string text4 = model.TextConverter.Convert(model, textStart4, 60);
						if (text4.Length >= 60)
						{
							text4 += "...";
						}
						tips.Add(text4 + Environment.NewLine);
						textIncluded++;
						renderedAddresses.Add(spot.Address);
					}
					continue;
				}
				int textStart5 = model.ReadPointer(spot.Address + 10);
				if (textStart5 >= 0 && textStart5 < model.Count && textIncluded < 5)
				{
					string text5 = model.TextConverter.Convert(model, textStart5, 60);
					if (text5.Length >= 60)
					{
						text5 += "...";
					}
					tips.Add(text5 + Environment.NewLine);
					textIncluded++;
					renderedAddresses.Add(spot.Address);
				}
			}
			else if (model[spot.Address] == 134 && itemStats != null)
			{
				if (!(model.GetNextRun(model.ReadPointer(spot.Address + 1)) is ITableRun tableRun))
				{
					continue;
				}
				ModelTable modelTable = new ModelTable(model, tableRun);
				int itemCount = 0;
				foreach (ModelArrayElement item2 in modelTable)
				{
					if (itemCount == 5)
					{
						tips.Add("...");
						break;
					}
					int id = item2.GetValue(0);
					if (id >= 0 && id < itemStats.Count)
					{
						string name = itemStats[id].GetStringValue("name");
						tips.Add(name);
						renderedAddresses.Add(spot.Address);
						itemCount++;
					}
				}
			}
			else if (model[spot.Address] == 182 || model[spot.Address] == 121)
			{
				int pokemonID = model.ReadMultiByteValue(spot.Address + 1, 2);
				if (fronts != null && fronts.Count > pokemonID)
				{
					ReadonlyPixelViewModel pokemon2 = fronts[pokemonID].Render("sprite");
					if (pokemon2 != null)
					{
						tips.Add(pokemon2);
					}
				}
			}
			else if (model[spot.Address] == 68 && itemSprites != null)
			{
				int itemID2 = model.ReadMultiByteValue(spot.Address + 1, 2);
				ReadonlyPixelViewModel item3 = itemSprites[itemID2].Render("sprite");
				if (item3 != null)
				{
					tips.Add(item3);
				}
			}
		}
		if (address == -134217728)
		{
			tips.Add("(no script)");
		}
		return tips;
	}

	private IPixelViewModel AggregateTrainerImages(int trainerID, IList<IPixelViewModel> pokemon, IList<IPixelViewModel> items)
	{
		ModelTable trainerTable = model.GetTableModel("data.trainers.stats");
		ModelTable pokemonSprites = model.GetTableModel("graphics.pokemon.icons.sprites");
		ModelTable trainerSprites = model.GetTableModel("graphics.trainers.sprites.front");
		ModelTable itemSprites = model.GetTableModel("graphics.items.sprites");
		if (trainerTable == null || pokemonSprites == null || trainerSprites == null || itemSprites == null)
		{
			return null;
		}
		if (trainerID < 0 || trainerID >= trainerTable.Count)
		{
			return null;
		}
		int trainerSpriteID = trainerTable[trainerID].GetValue("sprite");
		int trainerSpriteStart = trainerSprites[trainerSpriteID].GetAddress("sprite");
		if (!(model.GetNextRun(trainerSpriteStart) is ISpriteRun trainerSpriteRun))
		{
			return null;
		}
		ReadonlyPixelViewModel trainerSprite = ReadonlyPixelViewModel.Create(model, trainerSpriteRun, useTransparency: true);
		ModelTable pokemonData = trainerTable[trainerID].GetSubTable("pokemon");
		if (pokemonData != null)
		{
			foreach (ModelArrayElement item2 in pokemonData)
			{
				if (item2.TryGetValue("mon", out var species) && species >= 0 && species < pokemonSprites.Count)
				{
					int iconStart = pokemonSprites[species].GetAddress("icon");
					if (model.GetNextRun(iconStart) is ISpriteRun iconRun)
					{
						ReadonlyPixelViewModel p = ReadonlyPixelViewModel.Create(model, iconRun, useTransparency: true);
						p = ReadonlyPixelViewModel.Crop(p, 0, 0, 32, 32);
						pokemon.Add(p);
					}
				}
			}
		}
		if (itemSprites != null && itemSprites[0].HasField("sprite"))
		{
			List<int> itemIDs = new List<int>();
			if (trainerTable[trainerID].TryGetValue("item1", out var itemID) && itemID > 0)
			{
				itemIDs.Add(itemID);
			}
			if (trainerTable[trainerID].TryGetValue("item2", out itemID) && itemID > 0)
			{
				itemIDs.Add(itemID);
			}
			if (trainerTable[trainerID].TryGetValue("item3", out itemID) && itemID > 0)
			{
				itemIDs.Add(itemID);
			}
			if (trainerTable[trainerID].TryGetValue("item4", out itemID) && itemID > 0)
			{
				itemIDs.Add(itemID);
			}
			foreach (int item in itemIDs)
			{
				if (itemSprites.Count > item)
				{
					int itemStart = itemSprites[item].GetAddress("sprite");
					if (model.GetNextRun(itemStart) is ISpriteRun itemRun)
					{
						ReadonlyPixelViewModel p2 = ReadonlyPixelViewModel.Create(model, itemRun, useTransparency: true);
						items.Add(p2);
					}
				}
			}
		}
		return trainerSprite;
	}

	private ReadonlyPixelViewModel BuildTrainerSummaryImage(IPixelViewModel trainer, IReadOnlyList<IPixelViewModel> pokemon, IReadOnlyList<IPixelViewModel> items)
	{
		int pokemonColumns = ((pokemon.Count <= 2) ? 1 : 2);
		int width = 64 + pokemonColumns * 32;
		int height = 64;
		int itemOffset = ((items.Count > 0) ? (40 / items.Count) : 0);
		int pokeOffset1 = ((pokemon.Count > 4) ? 16 : 32);
		int pokeOffset2 = ((pokemon.Count > 5) ? 16 : 32);
		int pokeCount2 = ((pokemon.Count > 2) ? (pokemon.Count / 2) : 0);
		int pokeCount3 = pokemon.Count - pokeCount2;
		short[] data = new short[width * height];
		for (int i = 0; i < data.Length; i++)
		{
			data[i] = -2;
		}
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(width, height, data)
		{
			Transparent = -2
		};
		canvas.Draw(trainer, 0, 0);
		for (int j = 0; j < items.Count; j++)
		{
			canvas.Draw(items[j], j * itemOffset, 40);
		}
		for (int k = 0; k < pokeCount3; k++)
		{
			canvas.Draw(pokemon[k], 64, k * pokeOffset1);
		}
		for (int l = 0; l < pokeCount2; l++)
		{
			canvas.Draw(pokemon[l + pokeCount3], 96, l * pokeOffset2);
		}
		return new ReadonlyPixelViewModel(width, height, canvas.PixelData, canvas.Transparent);
	}

	public void CreateMapForWarp()
	{
		if (eventContext is WarpEventViewModel warpContext)
		{
			eventContext = null;
			CreateMapForWarp(warpContext);
		}
	}

	public void CreateMapForWarp(WarpEventViewModel warpContext)
	{
		Tutorials.Complete(Tutorial.RightClick_WarpNewMap);
		BlockMapViewModel newMap = primaryMap.CreateMapForWarp(warpContext);
		if (newMap != null)
		{
			NavigateTo(newMap.MapID);
			history.ChangeCompleted();
		}
	}

	public void DeleteCurrentEvent()
	{
		selectedEvent = eventContext;
		eventContext = null;
		Delete();
	}

	/// <summary>
	/// Zoom one step in or out around the point (x, y) of the map view.
	/// Every step goes from the scale the zoom is heading for, so a quick series of steps ends up exactly where the same number of instant steps would.
	/// </summary>
	public void Zoom(double x, double y, bool enlarge)
	{
		Zoom(x, y, enlarge, animate: true);
	}

	private void Zoom(double x, double y, bool enlarge, bool animate)
	{
		BlockMapViewModel map = MapUnderCursor(x, y);
		if (map == null)
		{
			map = primaryMap;
		}
		bool isAnimating = ZoomAnimator.IsAnimating;
		double current = (isAnimating ? ZoomAnimator.Target : map.SpriteScale);
		double target = BlockMapViewModel.NextScale(current, enlarge);
		Tutorials.Complete(Tutorial.Wheel_ZoomMap);
		if (!(animate & isAnimating) || target != current)
		{
			if (animate && target != current)
			{
				BeginZoom(map, x, y, target);
				return;
			}
			FinishZoomAnimation();
			map.Scale(x, y, enlarge);
			map.IncludeBorders = map.SpriteScale <= 3.0;
			UpdatePrimaryMap(map);
			UpdateZoomLevel(map.SpriteScale);
		}
	}

	private void BeginZoom(BlockMapViewModel map, double x, double y, double target)
	{
		if (ZoomLayer.IsActive || (UseZoomLayer && VisibleMaps.All((BlockMapViewModel blockMapViewModel2) => blockMapViewModel2.SpriteScale == map.SpriteScale)))
		{
			BeginLayeredZoom(map, x, y, target);
			return;
		}
		Dictionary<BlockMapViewModel, ZoomPlacement> previous = zoomPlacements.ToDictionary((ZoomPlacement zoomPlacement4) => zoomPlacement4.Map);
		zoomPlacements.Clear();
		bool includeBorders = target <= 3.0;
		BlockMapViewModel blockMapViewModel;
		double top2;
		double left3;
		foreach (BlockMapViewModel visible in VisibleMaps)
		{
			ZoomPlacement placement = new ZoomPlacement
			{
				Map = visible,
				StartScale = visible.SpriteScale
			};
			double left;
			double top;
			double num2;
			if (!previous.TryGetValue(visible, out var old))
			{
				double num = visible.LeftEdge;
				num2 = visible.TopEdge;
				left = num;
				top = num2;
			}
			else
			{
				double left2 = old.Left;
				num2 = old.Top;
				left = left2;
				top = num2;
			}
			if (visible.IncludeBorders != includeBorders)
			{
				int pixelWidth = visible.PixelWidth;
				int pixelHeight = visible.PixelHeight;
				int width = pixelWidth;
				int height = pixelHeight;
				visible.IncludeBorders = includeBorders;
				left -= (double)(visible.PixelWidth - width) / 2.0 * visible.SpriteScale;
				top -= (double)(visible.PixelHeight - height) / 2.0 * visible.SpriteScale;
				blockMapViewModel = visible;
				pixelWidth = (int)Math.Round(left);
				int num3 = (int)Math.Round(top);
				int num4 = (visible.LeftEdge = pixelWidth);
				num4 = (blockMapViewModel.TopEdge = num3);
			}
			ZoomPlacement zoomPlacement = placement;
			ZoomPlacement zoomPlacement2 = placement;
			ZoomPlacement zoomPlacement3 = placement;
			num2 = left;
			double startTop = top;
			left3 = left;
			top2 = top;
			placement.StartLeft = num2;
			zoomPlacement.StartTop = startTop;
			zoomPlacement2.Left = left3;
			zoomPlacement3.Top = top2;
			zoomPlacements.Add(placement);
		}
		blockMapViewModel = map;
		top2 = x;
		left3 = y;
		zoomMap = blockMapViewModel;
		zoomAnchorX = top2;
		zoomAnchorY = left3;
		if (ZoomAnimator.IsAnimating)
		{
			ZoomAnimator.Retarget(target);
		}
		else
		{
			ZoomAnimator.Start(map.SpriteScale, target);
		}
		UpdateZoomLevel(target);
		if (ZoomAnimator.IsAnimating)
		{
			NotifyPropertyChanged("IsZoomAnimating");
		}
		else
		{
			FinishZoom(target);
		}
	}

	private void BeginLayeredZoom(BlockMapViewModel map, double x, double y, double target)
	{
		bool isAnimating = ZoomAnimator.IsAnimating;
		bool includeBorders = target <= 3.0;
		if (ShowHighlightCursor)
		{
			ShowHighlightCursor = false;
			zoomHidHighlight = true;
		}
		BlockMapViewModel blockMapViewModel;
		double num;
		foreach (BlockMapViewModel visible in VisibleMaps)
		{
			if (visible.IncludeBorders != includeBorders)
			{
				int pixelWidth = visible.PixelWidth;
				int pixelHeight = visible.PixelHeight;
				int width = pixelWidth;
				int height = pixelHeight;
				num = visible.LeftEdge;
				double num2 = visible.TopEdge;
				double left = num;
				double top = num2;
				visible.IncludeBorders = includeBorders;
				left -= (double)(visible.PixelWidth - width) / 2.0 * visible.SpriteScale;
				top -= (double)(visible.PixelHeight - height) / 2.0 * visible.SpriteScale;
				blockMapViewModel = visible;
				pixelWidth = (int)Math.Round(left);
				int num3 = (int)Math.Round(top);
				int num4 = (visible.LeftEdge = pixelWidth);
				num4 = (blockMapViewModel.TopEdge = num3);
			}
		}
		ZoomLayer.Begin(map.SpriteScale, isAnimating ? ZoomAnimator.Current : map.SpriteScale, x, y);
		zoomPlacements.Clear();
		foreach (BlockMapViewModel visible2 in VisibleMaps)
		{
			var (left2, top2) = ZoomLayer.LegStartPosition(visible2.LeftEdge, visible2.TopEdge);
			zoomPlacements.Add(new ZoomPlacement
			{
				Map = visible2,
				StartScale = ZoomLayer.LegStartScale,
				StartLeft = left2,
				StartTop = top2,
				Left = left2,
				Top = top2
			});
		}
		blockMapViewModel = map;
		num = x;
		zoomMap = blockMapViewModel;
		zoomAnchorX = num;
		zoomAnchorY = y;
		if (isAnimating)
		{
			ZoomAnimator.Retarget(target);
		}
		else
		{
			ZoomAnimator.Start(map.SpriteScale, target);
		}
		UpdateZoomLevel(target);
		if (ZoomAnimator.IsAnimating)
		{
			NotifyPropertyChanged("IsZoomAnimating");
		}
		else
		{
			FinishZoom(target);
		}
	}

	/// <summary>
	/// Move the maps one frame along the zoom animation. Returns true while there are more frames to come.
	/// The view calls this every time the display refreshes while IsZoomAnimating is true, and every call draws a frame: there is no limit on the frame rate (60 per second on a 60 Hz display, 144 on a 144 Hz display).
	/// With UseZoomLayer a frame is three numbers for the view to apply to all the maps (ZoomLayer); without it every frame moves every map,
	/// and if the frames can't keep up the zoom skips to its end instead of crawling there.
	/// </summary>
	public bool AdvanceZoomAnimation()
	{
		if (!ZoomAnimator.IsAnimating)
		{
			return false;
		}
		if (!ZoomLayer.IsActive && ZoomAnimator.IsFallingBehind)
		{
			FinishZoomAnimation();
			return false;
		}
		if (!ZoomAnimator.IsFrameDue)
		{
			return true;
		}
		double scale = ZoomAnimator.Update();
		if (ZoomAnimator.IsAnimating)
		{
			if (ZoomLayer.IsActive)
			{
				ZoomLayer.Update(scale);
			}
			else
			{
				PlaceMapsForZoom(scale);
			}
			return true;
		}
		FinishZoom(scale);
		return false;
	}

	/// <summary>Jump to the end of a zoom that's still gliding. Anything that moves or replaces the maps needs them to be where they're going.</summary>
	public void FinishZoomAnimation()
	{
		if (ZoomAnimator.IsAnimating)
		{
			double target = ZoomAnimator.Target;
			ZoomAnimator.Snap(target);
			FinishZoom(target);
		}
	}

	private void PlaceMapsForZoom(double scale)
	{
		foreach (ZoomPlacement placement in zoomPlacements)
		{
			if (VisibleMaps.Contains(placement.Map))
			{
				(placement.Left, placement.Top) = placement.Map.ZoomFrame(placement.StartLeft, placement.StartTop, placement.StartScale, zoomAnchorX, zoomAnchorY, scale);
			}
		}
	}

	private void FinishZoom(double scale)
	{
		PlaceMapsForZoom(scale);
		ZoomLayer.Reset();
		BlockMapViewModel map = zoomMap;
		zoomPlacements.Clear();
		zoomMap = null;
		if (map != null)
		{
			map.IncludeBorders = map.SpriteScale <= 3.0;
			UpdatePrimaryMap(map);
			UpdateZoomLevel(map.SpriteScale);
		}
		NotifyPropertyChanged("IsZoomAnimating");
		if (zoomHidHighlight)
		{
			zoomHidHighlight = false;
			Hover(zoomAnchorX, zoomAnchorY);
		}
	}

	private void UpdateZoomLevel(double scale)
	{
		if (scale >= 1.0)
		{
			ZoomLevel = $"{(int)scale}x Zoom";
		}
		else
		{
			ZoomLevel = $"1/{(int)Math.Round(1.0 / scale)}x Zoom";
		}
	}

	public void ResetZoom()
	{
		FinishZoomAnimation();
		while (primaryMap.SpriteScale > 1.0)
		{
			Zoom(0.0, 0.0, enlarge: false, animate: false);
		}
		while (primaryMap.SpriteScale < 1.0)
		{
			Zoom(0.0, 0.0, enlarge: true, animate: false);
		}
	}

	public void Pan(MapDirection direction)
	{
		int intX = 0;
		int intY = 0;
		if (direction == MapDirection.Left)
		{
			intX = -1;
		}
		if (direction == MapDirection.Right)
		{
			intX = 1;
		}
		if (direction == MapDirection.Up)
		{
			intY = -1;
		}
		if (direction == MapDirection.Down)
		{
			intY = 1;
		}
		Pan(intX * -32, intY * -32);
		BlockMapViewModel map = MapUnderCursor(0.0, 0.0);
		Tutorials.Complete(Tutorial.ArrowKeys_PanMap);
		if (map != null)
		{
			UpdatePrimaryMap(map);
		}
	}

	public void Zoom(ZoomDirection direction)
	{
		Zoom(0.0, 0.0, direction == ZoomDirection.Enlarge);
	}

	public void Delete()
	{
		if (selectedEvent == null)
		{
			return;
		}
		if (selectedEvent.Delete())
		{
			if (selectedEvent is ObjectEventViewModel objEvent)
			{
				foreach (BlockMapViewModel item in PreferLoaded(GetMapNeighbors(primaryMap, 1)))
				{
					item.UpdateClone(primaryMap, objEvent, deleted: true);
				}
			}
			SelectedEvent = null;
			primaryMap.RedrawEvents();
		}
		else
		{
			OnError?.Raise(this, "Event is hard-coded.");
		}
		history.ChangeCompleted();
	}

	public void Cancel()
	{
		SelectedEvent = null;
		DrawMultipleTiles = false;
		BlockEditorVisible = false;
		tilesToDraw = null;
		if (DrawBlockIndex != -1)
		{
			Tutorials.Complete(Tutorial.EscapeKey_UnselectBlock);
		}
		DrawBlockIndex = -1;
		CollisionIndex = -1;
		ShowHeaderPanel = false;
		HighlightCursorX -= (HighlightCursorWidth - (16.0 * primaryMap.SpriteScale + 4.0)) / 2.0;
		HighlightCursorY -= (HighlightCursorHeight - (16.0 * primaryMap.SpriteScale + 4.0)) / 2.0;
		HighlightCursorWidth = 16.0 * primaryMap.SpriteScale + 4.0;
		HighlightCursorHeight = 16.0 * primaryMap.SpriteScale + 4.0;
	}

	public void ClearSelection()
	{
		ShowHeaderPanel = false;
		DrawBlockIndex = -1;
		CollisionIndex = -1;
		SelectedEvent = null;
		DrawMultipleTiles = false;
		BlockEditorVisible = false;
		tilesToDraw = null;
		if (primaryMap != null)
		{
			if (primaryMap.BlockEditor != null)
			{
				primaryMap.BlockEditor.ShowTiles = false;
			}
			primaryMap.BorderEditor.ShowBorderPanel = false;
		}
	}

	private void Pan(int intX, int intY)
	{
		FinishZoomAnimation();
		foreach (BlockMapViewModel visibleMap in VisibleMaps)
		{
			visibleMap.LeftEdge += intX;
			visibleMap.TopEdge += intY;
		}
		foreach (MapSlider button in MapButtons)
		{
			button.AnchorPositionX += (button.AnchorLeftEdge ? intX : (-intX));
			button.AnchorPositionY += (button.AnchorTopEdge ? intY : (-intY));
		}
	}

	private BlockMapViewModel MapUnderCursor(double x, double y)
	{
		(double x, double y) tuple = ZoomLayer.ToCommitted(x, y);
		x = tuple.x;
		y = tuple.y;
		BlockMapViewModel closestMap = null;
		double closestDistance = 2147483647.0;
		foreach (BlockMapViewModel map in VisibleMaps)
		{
			if (map.ZIndex >= 0)
			{
				double dx = x.LimitToRange(map.LeftEdge, (double)map.LeftEdge + (double)map.PixelWidth * map.SpriteScale);
				double dy = y.LimitToRange(map.TopEdge, (double)map.TopEdge + (double)map.PixelHeight * map.SpriteScale);
				double distance = (x - dx) * (x - dx) + (y - dy) * (y - dy);
				if (distance == 0.0)
				{
					return map;
				}
				if (!(distance > closestDistance))
				{
					closestDistance = distance;
					closestMap = map;
				}
			}
		}
		return closestMap;
	}

	public void SelectBlock(int x, int y)
	{
		while (y * 8 + x > PrimaryMap.BlockRenders.Count)
		{
			y--;
		}
		blockInteractionStart = new Point(x, y);
		selectionFromBlock = false;
		drawBlockIndex = y * 8 + x;
		NotifyPropertiesChanged("HighlightBlockX", "HighlightBlockY", "HighlightBlockWidth", "HighlightBlockHeight");
		Tutorials.Complete(Tutorial.LeftClickBlock_SelectBlock);
	}

	public void DragBlock(int x, int y)
	{
		selectionFromBlock = true;
		while (y * 8 + x > PrimaryMap.BlockRenders.Count)
		{
			y--;
		}
		int num = x;
		int x2 = blockInteractionStart.X;
		int xx = num;
		int right = x2;
		if (xx > right)
		{
			int num2 = right;
			num = xx;
			xx = num2;
			right = num;
		}
		num = y;
		int y2 = blockInteractionStart.Y;
		int yy = num;
		int bottom = y2;
		if (yy > bottom)
		{
			int num3 = bottom;
			num = yy;
			yy = num3;
			bottom = num;
		}
		if (bottom * 8 + right > PrimaryMap.BlockRenders.Count)
		{
			return;
		}
		num = right - xx + 1;
		int num4 = bottom - yy + 1;
		int width = num;
		int height = num4;
		tilesToDraw = new int[width, height];
		for (int dx = 0; dx < width; dx++)
		{
			for (int dy = 0; dy < height; dy++)
			{
				tilesToDraw[dx, dy] = (yy + dy) * 8 + xx + dx;
				int preferredCollision = Math.Max(collisionIndex, 0);
				if (autoUpdateCollision)
				{
					preferredCollision = GetPreferredCollision(tilesToDraw[dx, dy]);
				}
				tilesToDraw[dx, dy] |= preferredCollision << 10;
			}
		}
		drawBlockIndex = yy * 8 + xx;
		NotifyPropertiesChanged("HighlightBlockX", "HighlightBlockY", "HighlightBlockWidth", "HighlightBlockHeight");
		Tutorials.Complete(Tutorial.DragBlocks_SelectBlocks);
	}

	public void ReleaseBlock(int x, int y)
	{
		int num = x;
		int x2 = blockInteractionStart.X;
		int xx = num;
		int right = x2;
		if (xx > right)
		{
			int num2 = right;
			num = xx;
			xx = num2;
			right = num;
		}
		num = y;
		int y2 = blockInteractionStart.Y;
		int yy = num;
		int bottom = y2;
		if (yy > bottom)
		{
			int num3 = bottom;
			num = yy;
			yy = num3;
			bottom = num;
		}
		if (bottom * 8 + right > PrimaryMap.BlockRenders.Count)
		{
			return;
		}
		num = right - xx + 1;
		int num4 = bottom - yy + 1;
		int width = num;
		int height = num4;
		if (width == 1 && height == 1)
		{
			DrawMultipleTiles = false;
			BlockEditorVisible = true;
			drawBlockIndex = -1;
			DrawBlockIndex = y * 8 + x;
			tilesToDraw = new int[width, height];
			tilesToDraw[0, 0] = drawBlockIndex;
			FillMultiTileRender();
			if (autoUpdateCollision)
			{
				int prefferredCollision = GetPreferredCollision(DrawBlockIndex);
				if (prefferredCollision >= 0)
				{
					CollisionIndex = prefferredCollision;
				}
			}
			if (collisionIndex >= 0)
			{
				tilesToDraw[0, 0] |= collisionIndex << 10;
			}
		}
		else
		{
			PrimaryMap.BlockEditor.ShowTiles = false;
			FillMultiTileRender();
			if (use9Grid && IsValid9GridSelection)
			{
				DrawMultipleTiles = false;
			}
			else
			{
				DrawMultipleTiles = true;
			}
			BlockEditorVisible = false;
		}
	}

	public void ToggleBlockInBag(int x, int y)
	{
		while (y * 8 + x > PrimaryMap.BlockRenders.Count)
		{
			y--;
		}
		int blockIndex = y * 8 + x;
		if (blockBag.Contains(blockIndex))
		{
			blockBag.Remove(blockIndex);
		}
		else
		{
			blockBag.Add(blockIndex);
		}
		UpdateBlockBagVisual();
	}

	public void ClearBlockBag()
	{
		blockBag.Clear();
		UpdateBlockBagVisual();
	}

	private void UpdateBlockBagVisual()
	{
		blockBag.Where((int num) => num >= PrimaryMap.BlockRenders.Count).ToList().ForEach((int item) =>
		{
			blockBag.Remove(item);
		});
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(16 * blockBag.Count, 16);
		int offset = 0;
		foreach (int block in blockBag)
		{
			IPixelViewModel render = PrimaryMap.BlockRenders[block];
			canvas.Draw(render, offset, 0);
			offset += 16;
		}
		BlockBag = canvas;
		NotifyPropertyChanged("BlockBag");
	}

	public void ShiftDown(double x, double y)
	{
		FinishZoomAnimation();
		double num = y;
		cursorX = x;
		cursorY = num;
		deltaX = 0.0;
		deltaY = 0.0;
		shiftButton = ButtonUnderCursor(x, y);
		num = (HighlightCursorHeight = 0.0);
		HighlightCursorWidth = num;
		ModelArrayElement layout = primaryMap.GetLayout();
		(model.GetNextRun(layout.GetAddress("blockmap")) as BlockmapRun)?.StoreContentBackupForSizeChange();
	}

	public void ShiftMove(double x, double y)
	{
		if (shiftButton != null)
		{
			deltaX += x - cursorX;
			deltaY += y - cursorY;
			int blockSize = (int)(16.0 * primaryMap.SpriteScale);
			int num = (int)deltaX / blockSize;
			int num2 = (int)deltaY / blockSize;
			int intX = num;
			int intY = num2;
			deltaX -= intX * blockSize;
			deltaY -= intY * blockSize;
			cursorX = x;
			cursorY = y;
			shiftButton.Move(intX, intY);
		}
	}

	public void ShiftUp(double x, double y)
	{
		history.ChangeCompleted();
	}

	private MapSlider ButtonUnderCursor(double x, double y)
	{
		foreach (MapSlider button in MapButtons)
		{
			int left;
			int right;
			if (button.AnchorLeftEdge)
			{
				left = button.AnchorPositionX;
				right = left + 20;
			}
			else
			{
				right = -button.AnchorPositionX;
				left = right - 20;
			}
			int top;
			int bottom;
			if (button.AnchorTopEdge)
			{
				top = button.AnchorPositionY;
				bottom = top + 20;
			}
			else
			{
				bottom = -button.AnchorPositionY;
				top = bottom - 20;
			}
			if ((double)left <= x && x < (double)right && (double)top <= y && y < (double)bottom)
			{
				return button;
			}
		}
		return null;
	}

	public void DrawBorder(double x, double y)
	{
		if (!PrimaryMap.BorderEditor.ShowBorderPanel)
		{
			return;
		}
		if (DrawMultipleTiles)
		{
			if (tilesToDraw != null)
			{
				PrimaryMap.BorderEditor.Draw(tilesToDraw, x, y);
			}
		}
		else if (drawBlockIndex != -1)
		{
			PrimaryMap.BorderEditor.Draw(DrawBlockIndex, x, y);
		}
	}

	public void CompleteBorderDraw()
	{
		PrimaryMap.ViewPort.ChangeHistory.ChangeCompleted();
	}

	public void ReadBorderBlock(double x, double y)
	{
		DrawBlockIndex = PrimaryMap.BorderEditor.GetBlock(x, y);
		tilesToDraw = new int[1, 1];
		AutoscrollBlocks.Raise(this);
		SelectSingleBlock();
	}

	private void CalculateWaveCollapseProbabilities()
	{
		waveFunctionPrimary = new Dictionary<long, WaveNeighbors[]>();
		waveFunctionSecondary = new Dictionary<long, WaveNeighbors[]>();
		waveFunctionMixed = new Dictionary<long, WaveNeighbors[]>();
		foreach (MapBankModel item in AllMapsModel.Create(model, () => history.CurrentChange))
		{
			foreach (MapModel map in item)
			{
				if (map == null || map.Layout == null || map.Blocks == null || map.Layout.PrimaryBlockset == null || map.Layout.SecondaryBlockset == null)
				{
					continue;
				}
				BlockCells cells = map.Blocks;
				int primary = map.Layout.PrimaryBlockset.Start;
				int secondary = map.Layout.SecondaryBlockset.Start;
				long mixed = ((long)primary << 32) + secondary;
				WaveNeighbors[] primaryWaveNeighbors = waveFunctionPrimary.Ensure(primary, () => new WaveNeighbors[PrimaryBlocks]);
				WaveNeighbors[] secondaryWaveNeighbors = waveFunctionSecondary.Ensure(secondary, () => new WaveNeighbors[TotalBlocks - PrimaryBlocks]);
				WaveNeighbors[] mixedWaveNeighbors = waveFunctionMixed.Ensure(mixed, () => new WaveNeighbors[TotalBlocks]);
				for (int x = 0; x < cells.Width; x++)
				{
					for (int y = 0; y < cells.Height; y++)
					{
						BlockCell center = cells[x, y];
						if (IsPrimaryBlock(center))
						{
							CheckPrimary(cells, x - 1, y, center, primaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.Left);
							CheckPrimary(cells, x + 1, y, center, primaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.Right);
							CheckPrimary(cells, x, y - 1, center, primaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.Up);
							CheckPrimary(cells, x, y + 1, center, primaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.Down);
							CheckPrimary(cells, x - 1, y - 1, center, primaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.UpLeft);
							CheckPrimary(cells, x + 1, y - 1, center, primaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.UpRight);
							CheckPrimary(cells, x - 1, y + 1, center, primaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.DownLeft);
							CheckPrimary(cells, x + 1, y + 1, center, primaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.DownRight);
						}
						else
						{
							CheckSecondary(cells, x - 1, y, center, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.Left);
							CheckSecondary(cells, x + 1, y, center, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.Right);
							CheckSecondary(cells, x, y - 1, center, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.Up);
							CheckSecondary(cells, x, y + 1, center, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.Down);
							CheckSecondary(cells, x - 1, y - 1, center, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.UpLeft);
							CheckSecondary(cells, x + 1, y - 1, center, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.UpRight);
							CheckSecondary(cells, x - 1, y + 1, center, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.DownLeft);
							CheckSecondary(cells, x + 1, y + 1, center, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wn) => wn.DownRight);
						}
					}
				}
			}
		}
	}

	private WaveCell RunWaveFunctionCollapseWithCollision(int xx, int yy)
	{
		return new WaveCell(RunWaveFunctionCollapse(xx, yy), GetPreferredCollision);
	}

	private IList<CollapseProbability> RunWaveFunctionCollapse(int xx, int yy)
	{
		LayoutModel layoutModel = new LayoutModel(PrimaryMap.GetLayout());
		int primary = layoutModel.PrimaryBlockset.Start;
		int secondary = layoutModel.SecondaryBlockset.Start;
		long mixed = ((long)primary << 32) + secondary;
		WaveNeighbors[] primaryWaveNeighbors = waveFunctionPrimary.Ensure(primary, () => new WaveNeighbors[PrimaryBlocks]);
		WaveNeighbors[] secondaryWaveNeighbors = waveFunctionSecondary.Ensure(secondary, () => new WaveNeighbors[TotalBlocks - PrimaryBlocks]);
		WaveNeighbors[] mixedWaveNeighbors = waveFunctionMixed.Ensure(mixed, () => new WaveNeighbors[TotalBlocks]);
		BlockCells cells = layoutModel.BlockMap;
		List<List<CollapseProbability>> probabilities = new List<List<CollapseProbability>>();
		AddProbabilities(probabilities, cells, xx - 1, yy, primaryWaveNeighbors, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wv) => wv.Right);
		AddProbabilities(probabilities, cells, xx + 1, yy, primaryWaveNeighbors, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wv) => wv.Left);
		AddProbabilities(probabilities, cells, xx, yy - 1, primaryWaveNeighbors, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wv) => wv.Down);
		AddProbabilities(probabilities, cells, xx, yy + 1, primaryWaveNeighbors, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wv) => wv.Up);
		AddProbabilities(probabilities, cells, xx - 1, yy - 1, primaryWaveNeighbors, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wv) => wv.DownRight);
		AddProbabilities(probabilities, cells, xx + 1, yy - 1, primaryWaveNeighbors, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wv) => wv.DownLeft);
		AddProbabilities(probabilities, cells, xx - 1, yy + 1, primaryWaveNeighbors, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wv) => wv.UpRight);
		AddProbabilities(probabilities, cells, xx + 1, yy + 1, primaryWaveNeighbors, secondaryWaveNeighbors, mixedWaveNeighbors, (WaveNeighbors wv) => wv.UpLeft);
		if (probabilities.Count == 0)
		{
			return null;
		}
		while (probabilities.Count > 1)
		{
			List<CollapseProbability> list = probabilities[probabilities.Count - 1];
			List<CollapseProbability> next = probabilities[probabilities.Count - 2];
			probabilities.RemoveAt(probabilities.Count - 1);
			probabilities.RemoveAt(probabilities.Count - 1);
			List<CollapseProbability> merged = new List<CollapseProbability>();
			foreach (CollapseProbability cp1 in list)
			{
				CollapseProbability cp2 = next.FirstOrDefault((CollapseProbability match) => match.Block == cp1.Block);
				if (!(cp2 == null))
				{
					merged.Add(new CollapseProbability(cp1.Block)
					{
						Count = cp1.Count + cp2.Count
					});
				}
			}
			if (merged.Count != 0)
			{
				probabilities.Add(merged);
			}
		}
		if (probabilities.Count == 0)
		{
			return new List<CollapseProbability>();
		}
		return probabilities[0];
	}

	private void AddProbabilities(List<List<CollapseProbability>> probabilities, BlockCells cells, int xx, int yy, WaveNeighbors[] primaryWaveNeighbors, WaveNeighbors[] secondaryWaveNeighbors, WaveNeighbors[] mixedWaveNeighbors, Func<WaveNeighbors, List<CollapseProbability>> reverse)
	{
		if (xx < 0 || yy < 0 || xx >= cells.Width || yy >= cells.Height)
		{
			return;
		}
		int edge = cells[xx, yy].Tile;
		if (edge == 0)
		{
			return;
		}
		if (IsPrimaryBlock(cells[xx, yy]))
		{
			List<CollapseProbability> mergedProbabilities = new List<CollapseProbability>();
			if (primaryWaveNeighbors[edge] != null)
			{
				mergedProbabilities.AddRange(reverse(primaryWaveNeighbors[edge]));
			}
			if (mixedWaveNeighbors[edge] != null)
			{
				mergedProbabilities.AddRange(reverse(mixedWaveNeighbors[edge]));
			}
			probabilities.Add(mergedProbabilities);
		}
		else
		{
			List<CollapseProbability> mergedProbabilities2 = new List<CollapseProbability>();
			if (secondaryWaveNeighbors[edge - PrimaryBlocks] != null)
			{
				mergedProbabilities2.AddRange(reverse(secondaryWaveNeighbors[edge - PrimaryBlocks]));
			}
			if (mixedWaveNeighbors[edge] != null)
			{
				mergedProbabilities2.AddRange(reverse(mixedWaveNeighbors[edge]));
			}
			probabilities.Add(mergedProbabilities2);
		}
	}

	private void CheckPrimary(BlockCells cells, int x, int y, BlockCell center, WaveNeighbors[] primaryWaveNeighbors, WaveNeighbors[] mixedWaveNeighbors, Func<WaveNeighbors, List<CollapseProbability>> direction)
	{
		WaveNeighbors primaryElement = primaryWaveNeighbors[center.Tile];
		WaveNeighbors mixedElement = mixedWaveNeighbors[center.Tile];
		if (x < 0 || x >= cells.Width || y < 0 || y >= cells.Height)
		{
			return;
		}
		BlockCell edge = cells[x, y];
		if (IsPrimaryBlock(edge))
		{
			if (primaryElement == null)
			{
				primaryElement = (primaryWaveNeighbors[center.Tile] = new WaveNeighbors(new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>()));
			}
			direction(primaryElement).Ensure((CollapseProbability cp) => cp.Block == edge.Tile, new CollapseProbability(edge.Tile)).Count++;
		}
		else
		{
			if (mixedElement == null)
			{
				mixedElement = (mixedWaveNeighbors[center.Tile] = new WaveNeighbors(new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>()));
			}
			direction(mixedElement).Ensure((CollapseProbability cp) => cp.Block == edge.Tile, new CollapseProbability(edge.Tile)).Count++;
		}
	}

	private void CheckSecondary(BlockCells cells, int x, int y, BlockCell center, WaveNeighbors[] secondaryWaveNeighbors, WaveNeighbors[] mixedWaveNeighbors, Func<WaveNeighbors, List<CollapseProbability>> direction)
	{
		WaveNeighbors secondaryElement = secondaryWaveNeighbors[center.Tile - PrimaryBlocks];
		WaveNeighbors mixedElement = mixedWaveNeighbors[center.Tile];
		if (x < 0 || x >= cells.Width || y < 0 || y >= cells.Height)
		{
			return;
		}
		BlockCell edge = cells[x, y];
		if (IsPrimaryBlock(edge))
		{
			if (mixedElement == null)
			{
				mixedElement = (mixedWaveNeighbors[center.Tile] = new WaveNeighbors(new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>()));
			}
			direction(mixedElement).Ensure((CollapseProbability cp) => cp.Block == edge.Tile, new CollapseProbability(edge.Tile)).Count++;
		}
		else
		{
			if (secondaryElement == null)
			{
				secondaryElement = (secondaryWaveNeighbors[center.Tile - PrimaryBlocks] = new WaveNeighbors(new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>(), new List<CollapseProbability>()));
			}
			direction(secondaryElement).Ensure((CollapseProbability cp) => cp.Block == edge.Tile, new CollapseProbability(edge.Tile)).Count++;
		}
	}

	private bool IsPrimaryBlock(BlockCell cell)
	{
		return cell.Tile < PrimaryBlocks;
	}

	public void FixLayoutTable()
	{
		NoDataChangeDeltaModel token = new NoDataChangeDeltaModel();
		if (!(model.GetTable("data.maps.layouts") is ArrayRun layouts))
		{
			return;
		}
		string layoutFormat = ((layouts.ElementContent[0] is ArrayRunPointerSegment pSeg) ? pSeg.InnerFormat : null);
		if (layoutFormat == null)
		{
			return;
		}
		int excess = 0;
		while (true)
		{
			int start = layouts.Start + layouts.Length + 4 * excess;
			if (!(model.GetNextRun(start) is PointerRun pRun) || pRun.Start != start)
			{
				break;
			}
			int destination = model.ReadPointer(start);
			if (!destination.InRange(0, model.Count) || !(model.GetNextRun(destination) is ITableRun tRun) || tRun.FormatString != layoutFormat)
			{
				break;
			}
			excess++;
		}
		model.ClearFormat(token, layouts.Start + layouts.Length, excess * 4);
		model.ObserveRunWritten(token, layouts.ResizeMetadata(layouts.ElementCount + excess));
	}

	private void CountCollisionForBlocks()
	{
		preferredCollisionsPrimary = new Dictionary<long, int[]>();
		preferredCollisionsSecondary = new Dictionary<long, int[]>();
		blockUsageCount.Clear();
		ITableRun banksTable = model.GetTable("data.maps.banks");
		ModelTable modelTable = new ModelTable(model, banksTable.Start, null, banksTable);
		Dictionary<long, Dictionary<int, int>[]> blocksetHistogram1 = new Dictionary<long, Dictionary<int, int>[]>();
		Dictionary<long, Dictionary<int, int>[]> blocksetHistogram2 = new Dictionary<long, Dictionary<int, int>[]>();
		int value;
		foreach (ModelArrayElement item in modelTable)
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
				ModelArrayElement map = mapTable[0];
				if (map == null)
				{
					continue;
				}
				ModelTable layoutTable = map.GetSubTable("layout");
				if (layoutTable == null)
				{
					continue;
				}
				ModelArrayElement layout = layoutTable[0];
				if (layout == null)
				{
					continue;
				}
				int address1 = layout.GetAddress("blockdata1");
				int address2 = layout.GetAddress("blockdata2");
				if (!blocksetHistogram1.TryGetValue(address1, out var blocks1))
				{
					blocks1 = new Dictionary<int, int>[1024];
					for (int i = 0; i < blocks1.Length; i++)
					{
						blocks1[i] = new Dictionary<int, int>();
					}
					blocksetHistogram1[address1] = blocks1;
				}
				if (!blocksetHistogram2.TryGetValue(address2, out var blocks2))
				{
					blocks2 = new Dictionary<int, int>[1024];
					for (int j = 0; j < blocks2.Length; j++)
					{
						blocks2[j] = new Dictionary<int, int>();
					}
					blocksetHistogram2[address2] = blocks2;
				}
				int size = layout.GetValue("width") * layout.GetValue("height");
				int start = layout.GetAddress("blockmap");
				if (start < 0 || start > model.Count - size * 2)
				{
					continue;
				}
				for (int k = 0; k < size; k++)
				{
					int num = model.ReadMultiByteValue(start + k * 2, 2);
					int collision = num >> 10;
					int tile = num & 0x3FF;
					if (tile < PrimaryTiles)
					{
						AutoDictionary<int, int> autoDictionary = blockUsageCount[address1];
						value = tile;
						autoDictionary[value]++;
						if (!blocks1[tile].TryGetValue(collision, out var value2))
						{
							value2 = 0;
						}
						blocks1[tile][collision] = value2 + 1;
					}
					else
					{
						AutoDictionary<int, int> autoDictionary = blockUsageCount[address2];
						value = tile;
						autoDictionary[value]++;
						if (!blocks2[tile].TryGetValue(collision, out var value3))
						{
							value3 = 0;
						}
						blocks2[tile][collision] = value3 + 1;
					}
				}
			}
		}
		int key;
		foreach (long blockset in blocksetHistogram1.Keys)
		{
			Dictionary<int, int>[] histogram = blocksetHistogram1[blockset];
			int[] preference = new int[1024];
			for (int l = 0; l < preference.Length; l++)
			{
				int mostUsedCollision = -1;
				int useAmount = -1;
				foreach (KeyValuePair<int, int> item3 in histogram[l])
				{
					item3.Deconstruct(out value, out key);
					int tile2 = value;
					int amount = key;
					if (amount > useAmount)
					{
						key = amount;
						mostUsedCollision = tile2;
						useAmount = key;
					}
				}
				preference[l] = ((mostUsedCollision < 0) ? (-1) : mostUsedCollision.LimitToRange(0, 63));
			}
			preferredCollisionsPrimary[blockset] = preference;
		}
		foreach (long blockset2 in blocksetHistogram2.Keys)
		{
			Dictionary<int, int>[] histogram2 = blocksetHistogram2[blockset2];
			int[] preference2 = new int[1024];
			for (int m = 0; m < preference2.Length; m++)
			{
				int mostUsedCollision2 = -1;
				int useAmount2 = -1;
				foreach (KeyValuePair<int, int> item4 in histogram2[m])
				{
					item4.Deconstruct(out key, out value);
					int tile3 = key;
					int amount2 = value;
					if (amount2 > useAmount2)
					{
						value = amount2;
						mostUsedCollision2 = tile3;
						useAmount2 = value;
					}
				}
				preference2[m] = ((mostUsedCollision2 < 0) ? (-1) : mostUsedCollision2.LimitToRange(0, 63));
			}
			preferredCollisionsSecondary[blockset2] = preference2;
		}
	}

	private long UpdateBlockset(int mapID)
	{
		ITableRun banksTable = model.GetTable("data.maps.banks");
		ModelArrayElement bank = new ModelTable(model, banksTable.Start, null, banksTable)[mapID / 1000];
		if (bank == null)
		{
			return -1L;
		}
		ModelTable maps = bank.GetSubTable("maps");
		if (maps == null)
		{
			return -1L;
		}
		ModelArrayElement mapsElement = maps[mapID % 1000];
		if (mapsElement == null)
		{
			return -1L;
		}
		ModelTable map = mapsElement.GetSubTable("map");
		if (map == null)
		{
			return -1L;
		}
		ModelArrayElement mapElement = map[0];
		if (mapElement == null)
		{
			return -1L;
		}
		ModelTable layoutTable = mapElement.GetSubTable(HavenSoft.HexManiac.Core.Models.Map.Format.Layout);
		if (layoutTable == null)
		{
			return -1L;
		}
		ModelArrayElement modelArrayElement = layoutTable[0];
		int address1 = modelArrayElement.GetAddress(HavenSoft.HexManiac.Core.Models.Map.Format.PrimaryBlockset);
		int address2 = modelArrayElement.GetAddress(HavenSoft.HexManiac.Core.Models.Map.Format.SecondaryBlockset);
		if (address1 == -134217728 || address2 == -134217728)
		{
			return -134217728L;
		}
		int combined = (address1 << 25) | address2;
		int num = address1;
		int num2 = address2;
		blockset1 = num;
		blockset2 = num2;
		return combined;
	}

	private void HandleAutoscrollTiles(object sender, EventArgs e)
	{
		AutoscrollTiles.Raise(this);
	}

	private void HandleHideSidePanels(object sender, EventArgs e)
	{
		SelectedEvent = null;
		ShowHeaderPanel = false;
	}

	private void HandleMapChangeRequest(object sender, ChangeMapEventArgs e)
	{
		NavigateTo(e.Bank, e.Map);
	}

	private void HandleClearMapCaches(object sender, EventArgs e)
	{
		foreach (BlockMapViewModel visibleMap in VisibleMaps)
		{
			visibleMap.ClearCaches();
		}
	}

	/// <summary>
	/// The movement permission to give a block when it is chosen for painting: the one most of its uses in the maps have.
	/// A block that no map uses gets 0, except the sideways stairs (see <see cref="T:HavenSoft.HexManiac.Core.Models.Map.BlockCollisionDefaults" />), or -1 if the block's blockset isn't known.
	/// </summary>
	private int GetPreferredCollision(int tile)
	{
		if (preferredCollisionsPrimary == null)
		{
			CountCollisionForBlocks();
		}
		int[] preference;
		if (tile < PrimaryTiles)
		{
			if (preferredCollisionsPrimary.TryGetValue(blockset1, out preference))
			{
				if (preference[tile] == -1)
				{
					return BlockCollisionDefaults.ForUnusedBlock(model, blockset1, tile);
				}
				return preference[tile];
			}
		}
		else if (preferredCollisionsSecondary.TryGetValue(blockset2, out preference))
		{
			if (preference[tile] == -1)
			{
				return BlockCollisionDefaults.ForUnusedBlock(model, blockset2, tile - PrimaryTiles);
			}
			return preference[tile];
		}
		return -1;
	}

	public void ExportAllMapImagesNoEvents()
	{
		ExportMapImage(includeAllMaps: true, MapDisplayOptions.NoEvents);
	}

	public void ExportAllMapImagesObjectEvents()
	{
		ExportMapImage(includeAllMaps: true, MapDisplayOptions.ObjectEvents);
	}

	public void ExportAllMapImagesAllEvents()
	{
		ExportMapImage(includeAllMaps: true, MapDisplayOptions.AllEvents);
	}

	public void ExportMapImageNoEvents()
	{
		ExportMapImage(includeAllMaps: false, MapDisplayOptions.NoEvents);
	}

	public void ExportMapImageObjectEvents()
	{
		ExportMapImage(includeAllMaps: false, MapDisplayOptions.ObjectEvents);
	}

	public void ExportMapImageAllEvents()
	{
		ExportMapImage(includeAllMaps: false, MapDisplayOptions.AllEvents);
	}

	public void ExportMapImage(bool includeAllMaps, MapDisplayOptions options)
	{
		bool savePrimarySelected = primaryMap.IsSelected;
		MapDisplayOptions savePrimaryShowEvents = primaryMap.ShowEvents;
		primaryMap.IsSelected = false;
		primaryMap.ShowEvents = options;
		List<BlockMapViewModel> maps = new List<BlockMapViewModel>(new BlockMapViewModel[1] { primaryMap });
		MapDirection[] directions = new MapDirection[4]
		{
			MapDirection.Left,
			MapDirection.Up,
			MapDirection.Right,
			MapDirection.Down
		};
		for (int i = 0; (i < maps.Count) & includeAllMaps; i++)
		{
			foreach (BlockMapViewModel n in directions.SelectMany(maps[i].GetNeighbors))
			{
				if (!maps.Any((BlockMapViewModel m) => m.MapID == n.MapID))
				{
					maps.Add(n);
				}
			}
		}
		double left = (double)maps.Min((BlockMapViewModel blockMapViewModel) => blockMapViewModel.LeftEdge) / primaryMap.SpriteScale;
		double num = (double)maps.Max((BlockMapViewModel blockMapViewModel) => blockMapViewModel.RightEdge) / primaryMap.SpriteScale;
		double top = (double)maps.Min((BlockMapViewModel blockMapViewModel) => blockMapViewModel.TopEdge) / primaryMap.SpriteScale;
		double bottom = (double)maps.Max((BlockMapViewModel blockMapViewModel) => blockMapViewModel.BottomEdge) / primaryMap.SpriteScale;
		int width = (int)Math.Round(num - left);
		int height = (int)Math.Round(bottom - top);
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(width, height);
		foreach (BlockMapViewModel map in maps)
		{
			canvas.Draw(map, (int)((double)map.LeftEdge / map.SpriteScale - left), (int)((double)map.TopEdge / map.SpriteScale - top));
		}
		fileSystem.CopyImage = (image: canvas.PixelData, width: canvas.PixelWidth);
		ViewPort.RaiseMessage("Map copied to clipboard");
		primaryMap.IsSelected = savePrimarySelected;
		primaryMap.ShowEvents = savePrimaryShowEvents;
	}
}
