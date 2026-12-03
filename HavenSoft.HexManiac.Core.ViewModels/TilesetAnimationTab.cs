using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Map;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The "Animated Tiles" editor: shows a map's primary and secondary tilesets side by side, lists the animations on them
/// (the game's own water/flowers/... and the ones added here), previews them live, and lets you add new ones:
/// click the tiles that should animate, choose how many frames and how fast, then draw or import the frames.
/// The tab writes the animation table and the code that plays it.
/// </summary>
public class TilesetAnimationTab : ViewModelCore, ITabContent, INotifyPropertyChanged
{
	private readonly IFileSystem fileSystem;

	private readonly ViewPort viewPort;

	private readonly IDataModel model;

	private readonly TilesetAnimations animations;

	private readonly DoorAnimations doors;

	private readonly StubCommand close = new StubCommand();

	private TilesetAnimationConstants constants;

	/// <summary>Petalburg City in Emerald: where the tab starts unless it was opened for a particular map.</summary>
	public const int DefaultGroup = 0;

	/// <summary>Petalburg City in Emerald: where the tab starts unless it was opened for a particular map.</summary>
	public const int DefaultMap = 0;

	private string status = string.Empty;

	private MapOption selectedMap;

	private TilesetPane activePane;

	private short[][] palettes;

	private double spriteScale = 2.0;

	private int firstTile;

	private int tileCount = 4;

	private int frameCount = 4;

	private int speed = 4;

	private StubCommand addAnimation;

	private int tickCount;

	private TilesetAnimationItem selectedEntry;

	private StubCommand removeEntry;

	private StubCommand importFrames;

	private StubCommand exportFrames;

	private StubCommand editFrames;

	private StubCommand gotoTable;

	private StubCommand refresh;

	private StubCommand updateTileset;

	private readonly Dictionary<string, (ImageEditorViewModel editor, IImageFrameSource source)> frameEditors = new Dictionary<string, (ImageEditorViewModel, IImageFrameSource)>();

	private DoorItem selectedDoor;

	private int newDoorMetatile;

	private int newDoorSize = 1;

	private int newDoorSound;

	private StubCommand addDoor;

	private StubCommand removeDoor;

	private StubCommand importDoorFrames;

	private StubCommand exportDoorFrames;

	private StubCommand editDoorFrames;

	private StubCommand gotoDoorTable;

	private byte[][] allBlocks;

	private byte[][] allAttributes;

	private int[][,] allTiles;

	public string Name => "Animated Tiles";

	public bool SpartanMode { get; set; }

	public IDataModel Model => model;

	public bool IsMetadataOnlyChange => false;

	public ICommand Save { get; }

	public ICommand SaveAs { get; }

	public ICommand ExportBackup { get; } = new StubCommand();

	public ICommand Undo { get; }

	public ICommand Redo { get; }

	public ICommand Copy { get; } = new StubCommand();

	public ICommand DeepCopy { get; } = new StubCommand();

	public ICommand Diff => null;

	public ICommand DiffLeft => null;

	public ICommand DiffRight => null;

	public ICommand Clear { get; } = new StubCommand();

	public ICommand SelectAll { get; } = new StubCommand();

	public ICommand Goto { get; } = new StubCommand();

	public ICommand ResetAlignment { get; } = new StubCommand();

	public ICommand Back { get; } = new StubCommand();

	public ICommand Forward { get; } = new StubCommand();

	public ICommand Close => close;

	public bool CanDuplicate => false;

	public bool CanIpsPatchRight => false;

	public bool CanUpsPatchRight => false;

	public string Status
	{
		get
		{
			return status;
		}
		private set
		{
			Set(ref status, value, "Status");
		}
	}

	public ObservableCollection<MapOption> Maps { get; } = new ObservableCollection<MapOption>();

	public MapOption SelectedMap
	{
		get
		{
			return selectedMap;
		}
		set
		{
			if (!(selectedMap == value) && !(value == null))
			{
				selectedMap = value;
				NotifyPropertyChanged("SelectedMap");
				Reload();
			}
		}
	}

	/// <summary>The map's primary and secondary tilesets: both are shown at the same time.</summary>
	public TilesetPane Primary { get; }

	public TilesetPane Secondary { get; }

	public IReadOnlyList<TilesetPane> Panes { get; }

	/// <summary>The tileset the 'new animation' and 'new door' boxes work on: the one whose tile (or animation) was clicked last.</summary>
	public TilesetPane ActivePane
	{
		get
		{
			return activePane;
		}
		set
		{
			if (value != null && activePane != value)
			{
				activePane.IsActive = false;
				activePane = value;
				activePane.IsActive = true;
				NotifyPropertyChanged("ActivePane");
				NotifyPropertyChanged("NewAnimationTitle");
				FirstTile = firstTile;
				addAnimation?.RaiseCanExecuteChanged();
				addDoor?.RaiseCanExecuteChanged();
				NotifySelectionChanged();
			}
		}
	}

	public string NewAnimationTitle => "New animation on the " + activePane.Title.ToLower();

	public double SpriteScale
	{
		get
		{
			return spriteScale;
		}
		set
		{
			Set(ref spriteScale, value.LimitToRange(1.0, 4.0), (double old) =>
			{
				foreach (TilesetAnimationItem entry in Entries)
				{
					entry.SpriteScale = spriteScale;
				}
				foreach (DoorItem door in Doors)
				{
					door.SpriteScale = spriteScale;
				}
				foreach (TilesetPane pane in Panes)
				{
					pane.SpriteScale = spriteScale;
				}
				NotifySelectionChanged();
				RefreshHighlights();
			}, "SpriteScale");
		}
	}

	public int TilesPerRow => 16;

	public int TileCountInTileset => activePane.TileCount;

	/// <summary>The first tile of the new animation (click a tileset image to pick it).</summary>
	public int FirstTile
	{
		get
		{
			return firstTile;
		}
		set
		{
			Set(ref firstTile, value.LimitToRange(0, Math.Max(0, activePane.TileCount - 1)), "FirstTile");
			NotifySelectionChanged();
		}
	}

	public int TileCount
	{
		get
		{
			return tileCount;
		}
		set
		{
			Set(ref tileCount, value.LimitToRange(1, 64), "TileCount");
			NotifySelectionChanged();
		}
	}

	public int FrameCount
	{
		get
		{
			return frameCount;
		}
		set
		{
			Set(ref frameCount, value.LimitToRange(1, 64), "FrameCount");
		}
	}

	/// <summary>The frame changes every 2^Speed game frames (4 = every 16 frames, about 4 times a second).</summary>
	public int Speed
	{
		get
		{
			return speed;
		}
		set
		{
			Set(ref speed, value.LimitToRange(0, 7), "Speed");
			NotifyPropertyChanged("SpeedText");
		}
	}

	public string SpeedText => DescribeSpeed(speed);

	public string SelectionText => $"{activePane.Title}: tiles {firstTile} to {Math.Max(firstTile, Math.Min(activePane.TileCount - 1, firstTile + tileCount - 1))}";

	public IPixelViewModel SelectionPreview => RenderTileRow(activePane, firstTile, tileCount, activePane.RawTiles, -1, Math.Max(2.0, spriteScale));

	public ICommand AddAnimation => StubCommand(ref addAnimation, ExecuteAddAnimation, () => activePane.Tiles != null && constants != null);

	/// <summary>Every animation on both tilesets: the game's own first, then the ones added with this editor.</summary>
	public ObservableCollection<TilesetAnimationItem> Entries { get; } = new ObservableCollection<TilesetAnimationItem>();

	public TilesetAnimationItem SelectedEntry
	{
		get
		{
			return selectedEntry;
		}
		set
		{
			if (selectedEntry != value)
			{
				if (selectedEntry != null)
				{
					selectedEntry.Selected = false;
				}
				selectedEntry = value;
				if (selectedEntry != null)
				{
					selectedEntry.Selected = true;
				}
				NotifyPropertyChanged("SelectedEntry");
				NotifyPropertyChanged("HasSelectedEntry");
				removeEntry?.RaiseCanExecuteChanged();
				updateTileset?.RaiseCanExecuteChanged();
				importFrames?.RaiseCanExecuteChanged();
				exportFrames?.RaiseCanExecuteChanged();
				editFrames?.RaiseCanExecuteChanged();
				RefreshHighlights();
			}
		}
	}

	public bool HasSelectedEntry => selectedEntry != null;

	/// <summary>Open the selected animation in the image editor (all its frames are in that one tab).</summary>
	public ICommand EditFrames => StubCommand(ref editFrames, () =>
	{
		EditFrame(selectedEntry, 0);
	}, () => selectedEntry != null);

	public ICommand RemoveEntry => StubCommand(ref removeEntry, ExecuteRemoveEntry, () => selectedEntry != null && !selectedEntry.IsBuiltIn);

	/// <summary>Store frame 1 of the selected animation as the tileset's own picture of its tiles (what the map editor's tile picker and block editor show).</summary>
	public ICommand UpdateTileset => StubCommand(ref updateTileset, ExecuteUpdateTileset, () => selectedEntry != null && !selectedEntry.IsBuiltIn);

	public ICommand ImportFrames => StubCommand(ref importFrames, ExecuteImportFrames, () => selectedEntry != null);

	public ICommand ExportFrames => StubCommand(ref exportFrames, ExecuteExportFrames, () => selectedEntry != null);

	public ICommand GotoTable => StubCommand(ref gotoTable, ExecuteGotoTable, () => true);

	public ICommand Refresh => StubCommand(ref refresh, Reload, () => true);

	public bool HasDoors => DoorAnimations.IsSupported(model);

	public ObservableCollection<DoorItem> Doors { get; } = new ObservableCollection<DoorItem>();

	public ObservableCollection<string> DoorSizes { get; } = new ObservableCollection<string> { "1x1 (one block)", "1x2 (two blocks tall)", "2x2 left half", "2x2 right half" };

	public ObservableCollection<string> DoorSounds { get; } = new ObservableCollection<string> { "normal", "sliding", "arena" };

	public DoorItem SelectedDoor
	{
		get
		{
			return selectedDoor;
		}
		set
		{
			if (selectedDoor != value)
			{
				if (selectedDoor != null)
				{
					selectedDoor.Selected = false;
				}
				selectedDoor = value;
				if (selectedDoor != null)
				{
					selectedDoor.Selected = true;
				}
				NotifyPropertyChanged("SelectedDoor");
				NotifyPropertyChanged("HasSelectedDoor");
				removeDoor?.RaiseCanExecuteChanged();
				importDoorFrames?.RaiseCanExecuteChanged();
				exportDoorFrames?.RaiseCanExecuteChanged();
				editDoorFrames?.RaiseCanExecuteChanged();
			}
		}
	}

	public bool HasSelectedDoor => selectedDoor != null;

	/// <summary>The block (metatile) number the new door sits on. For a 1x2 door, the bottom block.</summary>
	public int NewDoorMetatile
	{
		get
		{
			return newDoorMetatile;
		}
		set
		{
			Set(ref newDoorMetatile, value.LimitToRange(0, 1023), "NewDoorMetatile");
			NotifyPropertyChanged("NewDoorPreview");
		}
	}

	public int NewDoorSize
	{
		get
		{
			return newDoorSize;
		}
		set
		{
			Set(ref newDoorSize, value.LimitToRange(0, 3), "NewDoorSize");
		}
	}

	public int NewDoorSound
	{
		get
		{
			return newDoorSound;
		}
		set
		{
			Set(ref newDoorSound, value.LimitToRange(0, 2), "NewDoorSound");
		}
	}

	public IPixelViewModel NewDoorPreview => RenderBlock(newDoorMetatile);

	/// <summary>Open the selected door in the image editor (its 3 frames are in that one tab).</summary>
	public ICommand EditDoorFrames => StubCommand(ref editDoorFrames, () =>
	{
		EditDoorFrame(selectedDoor, 0);
	}, () => selectedDoor != null);

	public ICommand AddDoor => StubCommand(ref addDoor, ExecuteAddDoor, () => HasDoors && activePane.Tiles != null);

	public ICommand RemoveDoor => StubCommand(ref removeDoor, ExecuteRemoveDoor, () => selectedDoor != null);

	public ICommand ImportDoorFrames => StubCommand(ref importDoorFrames, ExecuteImportDoorFrames, () => selectedDoor != null);

	public ICommand ExportDoorFrames => StubCommand(ref exportDoorFrames, ExecuteExportDoorFrames, () => selectedDoor != null);

	public ICommand GotoDoorTable => StubCommand(ref gotoDoorTable, () =>
	{
		ITableRun table = doors.Table;
		if (table != null)
		{
			viewPort.Goto.Execute(table.Start);
			RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(viewPort));
		}
	}, () => HasDoors);

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event EventHandler Closed;

	public event EventHandler<TabChangeRequestedEventArgs> RequestTabChange;

	event EventHandler ITabContent.ClearMessage
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<Action> ITabContent.RequestDelayedWork
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler ITabContent.RequestMenuClose
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<Direction> ITabContent.RequestDiff
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<CanDiffEventArgs> ITabContent.RequestCanDiff
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<CanPatchEventArgs> ITabContent.RequestCanCreatePatch
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<CanPatchEventArgs> ITabContent.RequestCreatePatch
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler ITabContent.RequestRefreshGotoShortcuts
	{
		add
		{
		}
		remove
		{
		}
	}

	public void Duplicate()
	{
	}

	public void IpsPatchRight()
	{
	}

	public void UpsPatchRight()
	{
	}

	void ITabContent.Refresh()
	{
		Reload();
	}

	public bool TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		return false;
	}

	public static bool IsSupported(IDataModel model)
	{
		if (TilesetAnimations.IsSupported(model))
		{
			return model.GetTable("data.maps.banks") != null;
		}
		return false;
	}

	public TilesetAnimationTab(IFileSystem fileSystem, ViewPort viewPort, int group, int map, bool secondary)
	{
		TilesetAnimationTab tilesetAnimationTab = this;
		this.fileSystem = fileSystem;
		this.viewPort = viewPort;
		model = viewPort.Model;
		Save = viewPort.Save;
		SaveAs = viewPort.SaveAs;
		Undo = viewPort.Undo;
		Redo = viewPort.Redo;
		close.CanExecute = (object arg) => true;
		close.Execute = (object arg) =>
		{
			tilesetAnimationTab.Closed?.Invoke(tilesetAnimationTab, EventArgs.Empty);
		};
		animations = new TilesetAnimations(model, () => viewPort.CurrentChange, viewPort.Tools.CodeTool.Parser);
		doors = new DoorAnimations(model, () => viewPort.CurrentChange);
		TilesetAnimationConstants.TryRead(model, out constants);
		Primary = new TilesetPane(this, isSecondary: false);
		Secondary = new TilesetPane(this, isSecondary: true);
		Panes = new TilesetPane[2] { Primary, Secondary };
		activePane = (secondary ? Secondary : Primary);
		activePane.IsActive = true;
		LoadMaps();
		selectedMap = Maps.FirstOrDefault((MapOption option) => option.Group == group && option.Map == map) ?? Maps.FirstOrDefault((MapOption option) => option.Group == 0 && option.Map == 0) ?? Maps.FirstOrDefault();
		Reload();
	}

	private MiniBlocksetModel GetBlockset(bool secondary)
	{
		if (selectedMap == null)
		{
			return null;
		}
		LayoutModel layout = (AllMapsModel.Create(model, () => viewPort.CurrentChange)[selectedMap.Group]?[selectedMap.Map])?.Layout;
		if (layout == null)
		{
			return null;
		}
		if (!secondary)
		{
			return layout.PrimaryBlockset;
		}
		return layout.SecondaryBlockset;
	}

	private void LoadMaps()
	{
		Maps.Clear();
		try
		{
			AllMapsModel all = AllMapsModel.Create(model);
			for (int g = 0; g < all.Count; g++)
			{
				MapBankModel bank = all[g];
				if (!(bank == null))
				{
					for (int m = 0; m < bank.Count; m++)
					{
						Maps.Add(new MapOption(g, m, BlockMapViewModel.MapIDToText(model, g, m)));
					}
				}
			}
		}
		catch (Exception)
		{
		}
	}

	private void LoadPane(TilesetPane pane)
	{
		pane.Clear();
		MiniBlocksetModel blockset = (pane.Blockset = GetBlockset(pane.IsSecondary));
		if (blockset == null || blockset.Start < 0 || blockset.Start >= model.Count)
		{
			pane.Description = "This map has no " + pane.Title.ToLower() + ".";
			return;
		}
		BlocksetModel full = blockset.FullBlocksetModel;
		pane.Tiles = full.ReadTiles();
		pane.TileCount = pane.Tiles?.Length ?? 0;
		pane.RawTiles = ReadRawTiles(full, pane.TileCount);
		GuessTilePalettes(pane, full);
		pane.SetImage(RenderTileset(pane), spriteScale);
		pane.Description = $"At {blockset.Start:X6}: {pane.TileCount} tiles. {animations.DescribeCallback(blockset.Start)}";
	}

	private static byte[] ReadRawTiles(BlocksetModel blockset, int tileCount)
	{
		byte[] data = new byte[tileCount * 32];
		int[][,] tiles = blockset.ReadTiles();
		for (int t = 0; t < tileCount; t++)
		{
			for (int y = 0; y < 8; y++)
			{
				for (int x = 0; x < 8; x += 2)
				{
					data[t * 32 + y * 4 + x / 2] = (byte)((tiles[t][x, y] & 0xF) | ((tiles[t][x + 1, y] & 0xF) << 4));
				}
			}
		}
		return data;
	}

	private void LoadPalettes()
	{
		palettes = null;
		if (!(selectedMap == null))
		{
			LayoutModel layout = AllMapsModel.Create(model)[selectedMap.Group]?[selectedMap.Map]?.Layout;
			if (!(layout?.PrimaryBlockset == null) && !(layout.SecondaryBlockset == null))
			{
				palettes = BlockmapRun.ReadPalettes(layout.PrimaryBlockset.FullBlocksetModel, layout.SecondaryBlockset.FullBlocksetModel, model.IsFRLG() ? 7 : 6);
			}
		}
	}

	/// <summary>
	/// Tiles don't store which palette they use: the blocks do. Count which palette each tile is drawn with, and use the most common one.
	/// </summary>
	private void GuessTilePalettes(TilesetPane pane, BlocksetModel blockset)
	{
		int[] tilePalette = new int[Math.Max(1, pane.TileCount)];
		Dictionary<int, int[]> counts = new Dictionary<int, int[]>();
		int tileBase = (pane.IsSecondary ? constants.PrimaryTiles : 0);
		try
		{
			byte[][] array = blockset.ReadBlocks(-1);
			foreach (byte[] block in array)
			{
				for (int j = 0; j < 8; j++)
				{
					int num = block[j * 2] | (block[j * 2 + 1] << 8);
					int tile = (num & 0x3FF) - tileBase;
					int palette = num >> 12;
					if (tile >= 0 && tile < tilePalette.Length)
					{
						if (!counts.TryGetValue(tile, out var tally))
						{
							tally = (counts[tile] = new int[16]);
						}
						tally[palette]++;
					}
				}
			}
		}
		catch (Exception)
		{
		}
		int defaultPalette = (pane.IsSecondary ? (model.IsFRLG() ? 7 : 6) : 0);
		for (int t = 0; t < tilePalette.Length; t++)
		{
			tilePalette[t] = defaultPalette;
			if (!counts.TryGetValue(t, out var tally2))
			{
				continue;
			}
			int best = 0;
			for (int p = 1; p < 16; p++)
			{
				if (tally2[p] > tally2[best])
				{
					best = p;
				}
			}
			if (tally2[best] > 0)
			{
				tilePalette[t] = best;
			}
		}
		pane.TilePalette = tilePalette;
	}

	public IReadOnlyList<short> PaletteFor(TilesetPane pane, int tile)
	{
		int index = ((pane?.TilePalette != null && tile >= 0 && tile < pane.TilePalette.Length) ? pane.TilePalette[tile] : 0);
		if (palettes != null && index < palettes.Length && palettes[index] != null)
		{
			return palettes[index];
		}
		return (from i in Enumerable.Range(0, 16)
			select (short)(i * 1057 * 2)).ToList();
	}

	private IPixelViewModel RenderTileset(TilesetPane pane)
	{
		int rows = (pane.TileCount + TilesPerRow - 1) / TilesPerRow;
		CanvasPixelViewModel canvas = new CanvasPixelViewModel(TilesPerRow * 8, Math.Max(8, rows * 8))
		{
			SpriteScale = spriteScale
		};
		short[] pixels = new short[canvas.PixelWidth * canvas.PixelHeight];
		for (int t = 0; t < pane.TileCount; t++)
		{
			IReadOnlyList<short> palette = PaletteFor(pane, t);
			int tx = t % TilesPerRow * 8;
			int ty = t / TilesPerRow * 8;
			for (int y = 0; y < 8; y++)
			{
				for (int x = 0; x < 8; x++)
				{
					pixels[(ty + y) * canvas.PixelWidth + tx + x] = palette[pane.Tiles[t][x, y] & 0xF];
				}
			}
		}
		canvas.Fill(pixels);
		return canvas;
	}

	/// <summary>
	/// Render 'count' tiles from raw 4bpp data as one row (used for the selection preview and each animation frame).
	/// </summary>
	public IPixelViewModel RenderTileRow(TilesetPane pane, int firstTile, int count, byte[] data, int dataTileOffset = -1, double scale = 1.0)
	{
		count = Math.Max(1, count);
		short[] pixels = new short[count * 8 * 8];
		if (data != null)
		{
			IReadOnlyList<short> palette = PaletteFor(pane, firstTile);
			for (int t = 0; t < count; t++)
			{
				int sourceTile = ((dataTileOffset < 0) ? (firstTile + t) : (dataTileOffset + t));
				if (sourceTile < 0 || (sourceTile + 1) * 32 > data.Length)
				{
					break;
				}
				for (int y = 0; y < 8; y++)
				{
					for (int x = 0; x < 8; x++)
					{
						byte b = data[sourceTile * 32 + y * 4 + x / 2];
						int index = ((x % 2 == 0) ? (b & 0xF) : (b >> 4));
						pixels[y * count * 8 + t * 8 + x] = palette[index];
					}
				}
			}
		}
		return new ReadonlyPixelViewModel(count * 8, 8, pixels, -1)
		{
			SpriteScale = scale
		};
	}

	public IPixelViewModel RenderFrame(TilesetPane pane, TilesetAnimationEntry entry, int frame)
	{
		byte[] data = animations.ReadFrame(entry, frame);
		return RenderTileRow(pane, entry.FirstTile, entry.TileCount, data, 0);
	}

	public byte[] ReadRawFrame(TilesetAnimationEntry entry, int frame)
	{
		return animations.ReadFrame(entry, frame);
	}

	private void NotifySelectionChanged()
	{
		NotifyPropertyChanged("SelectionPreview");
		NotifyPropertyChanged("SelectionText");
		foreach (TilesetPane pane in Panes)
		{
			pane.SetSelection((pane == activePane) ? firstTile : (-1), tileCount, spriteScale);
		}
	}

	public static string DescribeSpeed(int timer)
	{
		int frames = 1 << timer;
		return $"every {frames} game frame{((frames == 1) ? "" : "s")} ({60.0 / (double)frames:0.#} changes per second)";
	}

	/// <summary>Called by the view when the user clicks a tile in a tileset image (pixel coordinates, unscaled).</summary>
	public void PickTile(TilesetPane pane, int x, int y)
	{
		if (pane?.Tiles == null || x < 0 || y < 0 || x / 8 >= TilesPerRow)
		{
			return;
		}
		int tile = y / 8 * TilesPerRow + x / 8;
		if (tile >= 0 && tile < pane.TileCount)
		{
			ActivePane = pane;
			FirstTile = tile;
			TilesetAnimationItem covering = Entries.FirstOrDefault((TilesetAnimationItem item) => item.Pane == pane && tile >= item.Entry.FirstTile && tile < item.Entry.FirstTile + item.Entry.TileCount);
			if (covering != null && covering != selectedEntry)
			{
				SelectedEntry = covering;
			}
		}
	}

	/// <summary>How many tiles the game has room for in the tileset's half of video memory (512 for Emerald's primary tileset and 512 for the secondary one).</summary>
	private int VideoTileLimit(TilesetPane pane)
	{
		int primaryTiles = constants?.PrimaryTiles ?? (model.IsFRLG() ? 640 : 512);
		if (!pane.IsSecondary)
		{
			return primaryTiles;
		}
		return Math.Max(1, 1024 - primaryTiles);
	}

	private void ExecuteAddAnimation()
	{
		TilesetPane pane = activePane;
		MiniBlocksetModel blockset = pane.Blockset;
		if (blockset == null || constants == null)
		{
			return;
		}
		try
		{
			int count = Math.Min(tileCount, VideoTileLimit(pane) - firstTile);
			if (count < 1)
			{
				OnError?.Invoke(this, "Pick a tile inside the tileset first.");
				return;
			}
			ITableRun table = animations.EnsureTable(blockset.Start, pane.IsSecondary, constants, out string _);
			TilesetAnimationEntry added = animations.AddEntry(table, firstTile, count, frameCount, speed, pane.IsSecondary, constants, pane.RawTiles);
			animations.ShowFirstFrameInTileset(viewPort.CurrentChange, blockset.Start, added);
			viewPort.ChangeHistory.ChangeCompleted();
			viewPort.Refresh();
			Reload();
			SelectedEntry = Entries.LastOrDefault((TilesetAnimationItem item) => item.Pane == pane && !item.IsBuiltIn);
			OnMessage?.Invoke(this, $"Added an animation for tiles {firstTile}-{firstTile + count - 1} with {frameCount} frames." + ((count < tileCount) ? $" (Only {count} tiles fit: an animation can't run into the other tileset's tiles.)" : string.Empty) + " Every frame starts as a copy of the tiles: edit or import the frames to make it move. Frame 1 is also the picture of these tiles in the tileset, so you can pick them in the map editor to build blocks.");
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, "Could not add the animation: " + ex.Message);
		}
	}

	/// <summary>Called by the view about 60 times a second (once per game frame): advance every live preview the way the game would.</summary>
	public void Tick()
	{
		tickCount++;
		foreach (TilesetAnimationItem entry in Entries)
		{
			if (entry.Tick(tickCount))
			{
				entry.Pane.PaintLive(this, entry);
			}
		}
		foreach (TilesetPane pane in Panes)
		{
			pane.FlushLive();
		}
		foreach (DoorItem door in Doors)
		{
			door.Tick();
		}
	}

	private void ExecuteUpdateTileset()
	{
		if (selectedEntry == null || selectedEntry.IsBuiltIn)
		{
			return;
		}
		TilesetAnimationItem item = selectedEntry;
		MiniBlocksetModel blockset = item.Pane.Blockset;
		if (blockset == null)
		{
			return;
		}
		try
		{
			TilesetSyncResult result = animations.ShowFirstFrameInTileset(viewPort.CurrentChange, blockset.Start, item.Entry);
			viewPort.ChangeHistory.ChangeCompleted();
			viewPort.Refresh();
			TilesetPane pane = item.Pane;
			int index = item.Entry.Index;
			TilesetPane pane2 = pane;
			int index2 = index;
			Reload();
			SelectedEntry = Entries.FirstOrDefault((TilesetAnimationItem other) => other.Pane == pane2 && !other.IsBuiltIn && other.Entry.Index == index2);
			if (result.Failed)
			{
				OnError?.Invoke(this, "Could not read or write this tileset's tiles.");
				return;
			}
			if (result.ChangedTiles == 0 && result.SkippedTiles == 0)
			{
				OnMessage?.Invoke(this, "The tileset already shows frame 1 of this animation.");
				return;
			}
			OnMessage?.Invoke(this, $"Frame 1 is now the tileset's picture of tiles {item.Entry.FirstTile}-{item.Entry.FirstTile + item.Entry.TileCount - 1} ({result.ChangedTiles} tile{((result.ChangedTiles == 1) ? "" : "s")} changed)." + ((result.SkippedTiles > 0) ? $" {result.SkippedTiles} tile{((result.SkippedTiles == 1) ? " doesn't" : "s don't")} fit in this tileset's graphics." : string.Empty));
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, "Could not update the tileset: " + ex.Message);
		}
	}

	/// <summary>How the tileset's picture of an animation's tiles compares with the animation's first frame.</summary>
	public FirstFrameState CompareFirstFrame(TilesetPane pane, TilesetAnimationEntry entry)
	{
		if (!entry.IsBuiltIn && pane?.RawTiles != null)
		{
			return animations.CompareFirstFrame(pane.RawTiles, entry);
		}
		return FirstFrameState.InSync;
	}

	private void ExecuteRemoveEntry()
	{
		if (selectedEntry == null || selectedEntry.IsBuiltIn)
		{
			return;
		}
		MiniBlocksetModel blockset = selectedEntry.Pane.Blockset;
		if (!(blockset == null) && animations.TryGetTable(blockset.Start, out ITableRun table, out string _))
		{
			TilesetPane removedPane = selectedEntry.Pane;
			CloseFrameEditors((string key) => key.StartsWith($"anim:{removedPane.IsSecondary}:False:"));
			animations.RemoveEntry(table, selectedEntry.Entry.Index);
			viewPort.ChangeHistory.ChangeCompleted();
			viewPort.Refresh();
			Reload();
			OnMessage?.Invoke(this, "Removed the animation. The tiles keep frame 1 as their picture in the tileset, so blocks that use them still look the same (they just stop moving).");
		}
	}

	public void SetEntrySpeed(TilesetAnimationItem item, int timer)
	{
		if (item != null && !item.IsBuiltIn)
		{
			MiniBlocksetModel blockset = item.Pane.Blockset;
			if (!(blockset == null) && animations.TryGetTable(blockset.Start, out ITableRun table, out string _))
			{
				animations.SetTimer(table, item.Entry.Index, timer);
				viewPort.ChangeHistory.ChangeCompleted();
				item.Refresh(animations.ReadEntries(table, item.Pane.IsSecondary, constants)[item.Entry.Index], this);
			}
		}
	}

	public void SetEntryFrameCount(TilesetAnimationItem item, int count)
	{
		if (item == null || item.IsBuiltIn)
		{
			return;
		}
		MiniBlocksetModel blockset = item.Pane.Blockset;
		if (!(blockset == null) && animations.TryGetTable(blockset.Start, out ITableRun table, out string _))
		{
			animations.SetFrameCount(table, item.Entry.Index, count);
			viewPort.ChangeHistory.ChangeCompleted();
			viewPort.Refresh();
			TilesetPane pane = item.Pane;
			int index = item.Entry.Index;
			Reload();
			SelectedEntry = Entries.FirstOrDefault((TilesetAnimationItem entry) => entry.Pane == pane && !entry.IsBuiltIn && entry.Entry.Index == index);
		}
	}

	private static string AnimationKey(TilesetAnimationItem item)
	{
		return $"anim:{item.Pane.IsSecondary}:{item.IsBuiltIn}:{item.Entry.Index}";
	}

	private static string DoorKey(int doorIndex)
	{
		return $"door:{doorIndex}";
	}

	private TilesetAnimationEntry ResolveEntry(int tilesetStart, bool secondary, bool builtIn, int index)
	{
		if (constants == null)
		{
			return null;
		}
		if (builtIn)
		{
			return animations.ReadBuiltInEntries(tilesetStart, secondary, constants).FirstOrDefault((TilesetAnimationEntry entry) => entry.Index == index);
		}
		if (!animations.TryGetTable(tilesetStart, out ITableRun table, out string _))
		{
			return null;
		}
		IReadOnlyList<TilesetAnimationEntry> entries = animations.ReadEntries(table, secondary, constants);
		if (index < 0 || index >= entries.Count)
		{
			return null;
		}
		return entries[index];
	}

	/// <summary>The palette (0-15) most of the given tiles are drawn with, which is where the image editor starts.</summary>
	private static int MostCommonPalette(IEnumerable<int> palettes, int fallback)
	{
		int[] counts = new int[16];
		foreach (int palette in palettes)
		{
			counts[palette & 0xF]++;
		}
		int best = -1;
		for (int p = 0; p < 16; p++)
		{
			if (counts[p] > 0 && (best < 0 || counts[p] > counts[best]))
			{
				best = p;
			}
		}
		if (best >= 0)
		{
			return best;
		}
		return fallback;
	}

	/// <summary>
	/// The image editor for an animation, showing the given frame: the one already open for this animation if there is one (it is brought up on that frame),
	/// otherwise a new one. Returns null if the frames can't be edited as pictures.
	/// </summary>
	public ImageEditorViewModel GetFrameEditor(TilesetAnimationItem item, int frame)
	{
		if (item == null || frame < 0 || frame >= item.Entry.FrameCount)
		{
			return null;
		}
		MiniBlocksetModel blockset = item.Pane.Blockset;
		if (blockset == null)
		{
			return null;
		}
		string key = AnimationKey(item);
		if (TryReuseFrameEditor(key, frame, out ImageEditorViewModel existing))
		{
			return existing;
		}
		int start = blockset.Start;
		bool isSecondary = item.Pane.IsSecondary;
		bool isBuiltIn = item.IsBuiltIn;
		int index = item.Entry.Index;
		int tilesetStart = start;
		bool secondary = isSecondary;
		bool builtIn = isBuiltIn;
		int index2 = index;
		string title = (builtIn ? ("Anim: " + item.Entry.Name) : $"Anim #{index2 + 1} ({(secondary ? "secondary" : "primary")})");
		AnimationFrameSource source = new AnimationFrameSource(model, animations, tilesetStart, item.Entry, title, () => ResolveEntry(tilesetStart, secondary, builtIn, index2));
		if (!source.Prepare())
		{
			return null;
		}
		int[] tilePalette = item.Pane.TilePalette;
		int page = MostCommonPalette((tilePalette == null) ? Enumerable.Empty<int>() : (from tile in Enumerable.Range(item.Entry.FirstTile, item.Entry.TileCount)
			where tile >= 0 && tile < tilePalette.Length
			select tilePalette[tile]), secondary ? (model.IsFRLG() ? 7 : 6) : 0);
		return CreateFrameEditor(key, source, model.ReadPointer(source.SpritePointer(frame)), page, frame);
	}

	/// <summary>Open the animation's frames in the image editor tab (with the palette these tiles use), where each frame can be drawn on or imported over.</summary>
	public void EditFrame(TilesetAnimationItem item, int frame)
	{
		if (item == null || frame < 0 || frame >= item.Entry.FrameCount)
		{
			return;
		}
		ImageEditorViewModel editor = GetFrameEditor(item, frame);
		if (editor == null || !ShowEditor(editor))
		{
			int frameAddress = animations.FrameAddress(item.Entry, frame);
			if (frameAddress >= 0)
			{
				viewPort.Goto.Execute(frameAddress);
				RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(viewPort));
			}
		}
	}

	private bool ShowEditor(ImageEditorViewModel editor)
	{
		TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(editor);
		RequestTabChange?.Invoke(this, args);
		return args.RequestAccepted;
	}

	private bool TryReuseFrameEditor(string key, int frame, out ImageEditorViewModel editor)
	{
		editor = null;
		if (!frameEditors.TryGetValue(key, out (ImageEditorViewModel, IImageFrameSource) existing))
		{
			return false;
		}
		existing.Item1.Frame = frame;
		if (!frameEditors.TryGetValue(key, out existing))
		{
			return false;
		}
		(editor, _) = existing;
		return true;
	}

	private ImageEditorViewModel CreateFrameEditor(string key, IImageFrameSource source, int address, int palettePage, int frame)
	{
		viewPort.ChangeHistory.ChangeCompleted();
		ImageEditorViewModel editor;
		try
		{
			editor = viewPort.CreateImageEditor(address, 0, palettePage);
		}
		catch (ImageEditorViewModelCreationException ex)
		{
			OnError?.Invoke(this, ex.Message);
			return null;
		}
		editor.SetFrameSource(source, frame);
		frameEditors[key] = (editor, source);
		editor.Closed += (object? sender, EventArgs e) =>
		{
			if (frameEditors.TryGetValue(key, out (ImageEditorViewModel, IImageFrameSource) value) && value.Item1 == editor)
			{
				frameEditors.Remove(key);
			}
		};
		return editor;
	}

	/// <summary>Close the editors whose animation or door is about to move or disappear (the lists shift when one is removed).</summary>
	private void CloseFrameEditors(Func<string, bool> which)
	{
		foreach (string key in frameEditors.Keys.Where(which).ToList())
		{
			if (frameEditors.TryGetValue(key, out (ImageEditorViewModel, IImageFrameSource) info))
			{
				info.Item1.Close.Execute(null);
			}
			frameEditors.Remove(key);
		}
	}

	/// <summary>Frames can have been added since an editor opened: make sure every frame of every open editor is a registered sprite.</summary>
	private void PrepareFrameEditors()
	{
		if (frameEditors.Count == 0)
		{
			return;
		}
		foreach (var info in frameEditors.Values.ToList())
		{
			if (info.source is AnimationFrameSource animation)
			{
				animation.Prepare();
			}
			else if (info.source is DoorFrameSource door)
			{
				door.Prepare();
			}
		}
		viewPort.ChangeHistory.ChangeCompleted();
	}

	private void ExecuteGotoTable()
	{
		int address = -1;
		TilesetPane pane = selectedEntry?.Pane ?? activePane;
		ITableRun table;
		string baseName;
		if (selectedEntry != null && selectedEntry.IsBuiltIn)
		{
			address = selectedEntry.Entry.EntryAddress;
		}
		else if (pane.Blockset != null && animations.TryGetTable(pane.Blockset.Start, out table, out baseName))
		{
			address = table.Start;
		}
		if (address < 0)
		{
			OnMessage?.Invoke(this, "The " + pane.Title.ToLower() + " has no animation table of its own yet: add an animation first.");
			return;
		}
		viewPort.Goto.Execute(address);
		RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(viewPort));
	}

	/// <summary>
	/// Import frames from an image: each frame is (tiles*8) pixels wide and 8 pixels tall; frames are stacked top to bottom (or side by side if the image is 8 pixels tall).
	/// Colors are matched to the palette the tiles use in this tileset.
	/// </summary>
	private void ExecuteImportFrames()
	{
		if (selectedEntry == null)
		{
			return;
		}
		TilesetAnimationItem item = selectedEntry;
		TilesetPane pane = item.Pane;
		TilesetAnimationEntry entry = item.Entry;
		(short[], int) loaded;
		try
		{
			loaded = fileSystem.LoadImage();
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, "Could not load the image: " + ex.Message);
			return;
		}
		if (loaded.Item1 == null || loaded.Item2 <= 0)
		{
			return;
		}
		int height = loaded.Item1.Length / loaded.Item2;
		int frameWidth = entry.TileCount * 8;
		int frames;
		bool horizontal;
		if (loaded.Item2 == frameWidth && height % 8 == 0)
		{
			frames = height / 8;
			horizontal = false;
		}
		else
		{
			if (height != 8 || loaded.Item2 % frameWidth != 0)
			{
				OnError?.Invoke(this, $"Expected an image {frameWidth} pixels wide with the frames stacked (8 pixels per frame), or 8 pixels tall with the frames side by side. This image is {loaded.Item2}x{height}.");
				return;
			}
			frames = loaded.Item2 / frameWidth;
			horizontal = true;
		}
		if (frames < 1 || frames > 64)
		{
			OnError?.Invoke(this, "Frame count must be between 1 and 64.");
			return;
		}
		MiniBlocksetModel blockset = pane.Blockset;
		if (blockset == null)
		{
			return;
		}
		if (entry.IsBuiltIn)
		{
			if (frames != entry.FrameCount)
			{
				OnError?.Invoke(this, $"{entry.Name} always plays {entry.FrameCount} frames, but this image has {frames}.");
				return;
			}
		}
		else
		{
			if (!animations.TryGetTable(blockset.Start, out ITableRun table, out string _))
			{
				return;
			}
			if (frames != entry.FrameCount)
			{
				animations.SetFrameCount(table, entry.Index, frames);
			}
			entry = animations.ReadEntries(table, pane.IsSecondary, constants)[entry.Index];
		}
		IReadOnlyList<short> palette = PaletteFor(pane, entry.FirstTile);
		for (int f = 0; f < frames; f++)
		{
			byte[] data = new byte[32 * entry.TileCount];
			for (int t = 0; t < entry.TileCount; t++)
			{
				for (int y = 0; y < 8; y++)
				{
					for (int x = 0; x < 8; x++)
					{
						int px = (horizontal ? (f * frameWidth + t * 8 + x) : (t * 8 + x));
						int py = (horizontal ? y : (f * 8 + y));
						short color = loaded.Item1[py * loaded.Item2 + px];
						int index = NearestColor(palette, color);
						int offset = t * 32 + y * 4 + x / 2;
						if (x % 2 == 0)
						{
							data[offset] = (byte)((data[offset] & 0xF0) | index);
						}
						else
						{
							data[offset] = (byte)((data[offset] & 0xF) | (index << 4));
						}
					}
				}
			}
			animations.WriteFrame(entry, f, data);
		}
		if (!entry.IsBuiltIn)
		{
			animations.ShowFirstFrameInTileset(viewPort.CurrentChange, blockset.Start, entry);
		}
		viewPort.ChangeHistory.ChangeCompleted();
		viewPort.Refresh();
		bool builtIn = entry.IsBuiltIn;
		int selected = entry.Index;
		Reload();
		SelectedEntry = Entries.FirstOrDefault((TilesetAnimationItem other) => other.Pane == pane && other.IsBuiltIn == builtIn && other.Entry.Index == selected);
		OnMessage?.Invoke(this, $"Imported {frames} frame{((frames == 1) ? "" : "s")}.");
	}

	private void ExecuteExportFrames()
	{
		if (selectedEntry == null)
		{
			return;
		}
		TilesetAnimationEntry entry = selectedEntry.Entry;
		int frameWidth = entry.TileCount * 8;
		short[] image = new short[frameWidth * 8 * entry.FrameCount];
		IReadOnlyList<short> palette = PaletteFor(selectedEntry.Pane, entry.FirstTile);
		for (int f = 0; f < entry.FrameCount; f++)
		{
			byte[] data = animations.ReadFrame(entry, f);
			if (data == null)
			{
				continue;
			}
			for (int t = 0; t < entry.TileCount; t++)
			{
				for (int y = 0; y < 8; y++)
				{
					for (int x = 0; x < 8; x++)
					{
						byte b = data[t * 32 + y * 4 + x / 2];
						int index = ((x % 2 == 0) ? (b & 0xF) : (b >> 4));
						image[(f * 8 + y) * frameWidth + t * 8 + x] = palette[index];
					}
				}
			}
		}
		try
		{
			fileSystem.SaveImage(image, frameWidth);
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, "Could not save the image: " + ex.Message);
		}
	}

	private static int NearestColor(IReadOnlyList<short> palette, short color)
	{
		int best = 0;
		int bestDistance = int.MaxValue;
		int r = color & 0x1F;
		int g = (color >> 5) & 0x1F;
		int b = (color >> 10) & 0x1F;
		for (int i = 0; i < palette.Count; i++)
		{
			int pr = palette[i] & 0x1F;
			int pg = (palette[i] >> 5) & 0x1F;
			int pb = (palette[i] >> 10) & 0x1F;
			int distance = (r - pr) * (r - pr) + (g - pg) * (g - pg) + (b - pb) * (b - pb);
			if (distance < bestDistance)
			{
				bestDistance = distance;
				best = i;
			}
		}
		return best;
	}

	/// <summary>Outline every animated range on the tileset images, and the selected animation more strongly.</summary>
	private void RefreshHighlights()
	{
		foreach (TilesetPane pane in Panes)
		{
			pane.SetHighlights(Entries.Where((TilesetAnimationItem item) => item.Pane == pane).ToList(), selectedEntry, spriteScale);
		}
	}

	private void LoadDoors(TilesetPane pane)
	{
		if (!HasDoors || pane.Blockset == null)
		{
			return;
		}
		foreach (DoorEntry entry in doors.ReadEntries())
		{
			if (entry.TilesetAddress == pane.Blockset.Start)
			{
				Doors.Add(new DoorItem(entry, this, pane)
				{
					SpriteScale = spriteScale
				});
			}
		}
	}

	private void EnsureBlocks()
	{
		if (allBlocks != null || selectedMap == null)
		{
			return;
		}
		try
		{
			LayoutModel layout = AllMapsModel.Create(model)[selectedMap.Group]?[selectedMap.Map]?.Layout;
			if (layout?.PrimaryBlockset == null || layout.SecondaryBlockset == null)
			{
				return;
			}
			BlocksetModel primary = layout.PrimaryBlockset.FullBlocksetModel;
			BlocksetModel secondary = layout.SecondaryBlockset.FullBlocksetModel;
			allTiles = BlockmapRun.ReadTiles(primary, secondary, constants?.PrimaryTiles ?? 512);
			int maxPrimary = -1;
			int maxSecondary = -1;
			foreach (DoorEntry entry in doors.ReadEntries())
			{
				if (entry.TilesetAddress == primary.Start)
				{
					maxPrimary = Math.Max(maxPrimary, Math.Min(entry.Metatile, primary.PrimaryBlocks - 1));
				}
				if (entry.TilesetAddress == secondary.Start && entry.Metatile >= primary.PrimaryBlocks)
				{
					maxSecondary = Math.Max(maxSecondary, entry.Metatile - primary.PrimaryBlocks);
				}
			}
			maxSecondary = Math.Min(maxSecondary, 1023 - primary.PrimaryBlocks);
			try
			{
				allBlocks = BlockmapRun.ReadBlocks(maxPrimary, maxSecondary, primary, secondary);
			}
			catch (Exception)
			{
				allBlocks = BlockmapRun.ReadAllBlocks(primary, secondary);
			}
			try
			{
				allAttributes = BlockmapRun.ReadBlockAttributes(maxPrimary, maxSecondary, primary, secondary);
			}
			catch (Exception)
			{
				try
				{
					allAttributes = BlockmapRun.ReadAllBlockAttributes(primary, secondary);
				}
				catch (Exception)
				{
					allAttributes = null;
				}
			}
		}
		catch (Exception)
		{
			allBlocks = null;
			allAttributes = null;
			allTiles = null;
		}
	}

	/// <summary>The metatile behavior of a block of the current map, or -1 if it can't be read.</summary>
	public int BlockBehavior(int metatile)
	{
		EnsureBlocks();
		if (allAttributes == null || metatile < 0 || metatile >= allAttributes.Length)
		{
			return -1;
		}
		byte[] attribute = allAttributes[metatile];
		if (attribute == null || attribute.Length == 0)
		{
			return -1;
		}
		if (!model.IsFRLG() || attribute.Length < 2)
		{
			return attribute[0];
		}
		return attribute[0] | ((attribute[1] & 1) << 8);
	}

	/// <summary>Why the game would never play this door on the current map (null if nothing seems wrong).</summary>
	public string DescribeDoorProblem(DoorEntry entry)
	{
		EnsureBlocks();
		if (allBlocks == null)
		{
			return null;
		}
		if (entry.Metatile >= allBlocks.Length)
		{
			return $"Block {entry.Metatile} doesn't exist in this map's tilesets (they have {allBlocks.Length} blocks).";
		}
		int behavior = BlockBehavior(entry.Metatile);
		if (DoorAnimations.IsDoorBehavior(model, behavior) == false)
		{
			return $"Block {entry.Metatile} has the behavior {DoorAnimations.BehaviorName(model, behavior)}, so the game won't play this door on it. Give the block the ANIMATED_DOOR behavior in the map editor.";
		}
		return null;
	}

	/// <summary>Render one 16x16 block of the current map (for door previews).</summary>
	public IPixelViewModel RenderBlock(int metatile)
	{
		EnsureBlocks();
		if (allBlocks == null || allTiles == null || palettes == null || metatile < 0 || metatile >= allBlocks.Length)
		{
			return new ReadonlyPixelViewModel(16, 16, null, -1);
		}
		try
		{
			IReadOnlyList<short>[] paletteList = ((IEnumerable<short[]>)palettes).Select((Func<short[], IReadOnlyList<short>>)((short[] p) => p ?? new short[16])).ToArray();
			return BlocksetModel.RenderBlock(metatile, allBlocks, null, allTiles, paletteList);
		}
		catch (Exception)
		{
			return new ReadonlyPixelViewModel(16, 16, null, -1);
		}
	}

	/// <summary>Render one frame of a door using the tileset palettes the door's palette table names.</summary>
	public IPixelViewModel RenderDoorFrame(DoorEntry entry, int frame)
	{
		byte[] data = doors.ReadTiles(entry);
		int[] paletteIndices = doors.ReadPaletteIndices(entry);
		int width = entry.WidthTiles * 8;
		int height = entry.HeightTiles * 8;
		short[] pixels = new short[width * height];
		if (data == null)
		{
			return new ReadonlyPixelViewModel(width, height, pixels, -1);
		}
		short[][] tilesetPalettes = ReadTilesetPalettes(entry.TilesetAddress);
		for (int t = 0; t < entry.TilesPerFrame; t++)
		{
			short[] palette = tilesetPalettes[paletteIndices[t] & 0xF];
			(int x, int y) tuple = entry.TilePosition(t);
			int tileX = tuple.x;
			int item = tuple.y;
			int tx = tileX * 8;
			int ty = item * 8;
			int offset = (frame * entry.TilesPerFrame + t) * 32;
			for (int y = 0; y < 8; y++)
			{
				for (int x = 0; x < 8; x++)
				{
					byte b = data[offset + y * 4 + x / 2];
					int index = ((x % 2 == 0) ? (b & 0xF) : (b >> 4));
					pixels[(ty + y) * width + tx + x] = palette[index];
				}
			}
		}
		return new ReadonlyPixelViewModel(width, height, pixels, -1);
	}

	private short[][] ReadTilesetPalettes(int tilesetAddress)
	{
		short[][] result = new short[16][];
		int start = ((tilesetAddress >= 0 && tilesetAddress + 12 <= model.Count) ? model.ReadPointer(tilesetAddress + 8) : (-1));
		for (int p = 0; p < 16; p++)
		{
			result[p] = new short[16];
			if (start >= 0 && start + 512 <= model.Count)
			{
				for (int c = 0; c < 16; c++)
				{
					result[p][c] = PaletteRun.FlipColorChannels((short)model.ReadMultiByteValue(start + p * 32 + c * 2, 2));
				}
				if (palettes != null && p < palettes.Length && palettes[p] != null && Enumerable.All(result[p], (short color) => color == 0))
				{
					result[p] = palettes[p];
				}
			}
		}
		return result;
	}

	private void ExecuteAddDoor()
	{
		TilesetPane pane = activePane;
		MiniBlocksetModel blockset = pane.Blockset;
		if (blockset == null)
		{
			return;
		}
		try
		{
			int[] tilePalette = pane.TilePalette;
			int palette = ((tilePalette != null && tilePalette.Length != 0) ? tilePalette[Math.Min(tilePalette.Length - 1, firstTile)] : (pane.IsSecondary ? 6 : 0));
			DoorEntry entry = doors.AddDoor(blockset.Start, newDoorMetatile, newDoorSize, newDoorSound, palette);
			viewPort.ChangeHistory.ChangeCompleted();
			viewPort.Refresh();
			Reload();
			SelectedDoor = Doors.FirstOrDefault((DoorItem door) => door.Entry.Index == entry.Index);
			OnMessage?.Invoke(this, $"Added a {entry.SizeName} door on block {entry.Metatile}. Its frames are blank: import a picture ({entry.WidthTiles * 8}x{entry.HeightTiles * 8 * 3}, the 3 opening stages stacked) or click a frame to draw it.");
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, "Could not add the door: " + ex.Message);
		}
	}

	private void ExecuteRemoveDoor()
	{
		if (selectedDoor != null)
		{
			int removedIndex = selectedDoor.Entry.Index;
			CloseFrameEditors((string key) => key.StartsWith("door:") && int.Parse(key.Substring("door:".Length)) >= removedIndex);
			doors.RemoveDoor(selectedDoor.Entry.Index);
			viewPort.ChangeHistory.ChangeCompleted();
			viewPort.Refresh();
			Reload();
		}
	}

	/// <summary>The image editor for a door, showing the given frame: the one already open for this door if there is one, otherwise a new one.</summary>
	public ImageEditorViewModel GetDoorEditor(DoorItem item, int frame)
	{
		if (item == null || frame < 0 || frame >= 3)
		{
			return null;
		}
		DoorEntry entry = item.Entry;
		if (entry.TilesAddress < 0 || entry.TilesAddress + entry.TilesLength > model.Count)
		{
			return null;
		}
		string key = DoorKey(entry.Index);
		if (TryReuseFrameEditor(key, frame, out ImageEditorViewModel existing))
		{
			return existing;
		}
		DoorFrameSource source = new DoorFrameSource(doors, entry, $"Door: block {entry.Metatile}");
		if (!source.Prepare())
		{
			return null;
		}
		int page = MostCommonPalette(doors.ReadPaletteIndices(entry), item.Pane.IsSecondary ? (model.IsFRLG() ? 7 : 6) : 0);
		return CreateFrameEditor(key, source, entry.TilesAddress, page, frame);
	}

	/// <summary>Open the door's frames in the image editor tab, using the palette the door's tiles use.</summary>
	public void EditDoorFrame(DoorItem item, int frame)
	{
		if (item == null)
		{
			return;
		}
		DoorEntry entry = item.Entry;
		if (entry.TilesAddress >= 0 && entry.TilesAddress + entry.TilesLength <= model.Count)
		{
			ImageEditorViewModel editor = GetDoorEditor(item, frame);
			if (editor == null || !ShowEditor(editor))
			{
				viewPort.Goto.Execute(entry.TilesAddress);
				RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(viewPort));
			}
		}
	}

	public void SetDoorSound(DoorItem item, int sound)
	{
		if (item != null)
		{
			doors.SetSound(item.Entry, sound);
			viewPort.ChangeHistory.ChangeCompleted();
			item.Refresh(doors.ReadEntries()[item.Entry.Index], this);
		}
	}

	public void SetDoorMetatile(DoorItem item, int metatile)
	{
		if (item != null)
		{
			doors.SetMetatile(item.Entry, metatile);
			viewPort.ChangeHistory.ChangeCompleted();
			item.Refresh(doors.ReadEntries()[item.Entry.Index], this);
		}
	}

	/// <summary>Import all 3 frames from one picture: (width x 8) by (height x 8 x 3) pixels, frames stacked top to bottom.</summary>
	private void ExecuteImportDoorFrames()
	{
		if (selectedDoor == null)
		{
			return;
		}
		DoorEntry entry = selectedDoor.Entry;
		(short[], int) loaded;
		try
		{
			loaded = fileSystem.LoadImage();
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, "Could not load the image: " + ex.Message);
			return;
		}
		if (loaded.Item1 == null || loaded.Item2 <= 0)
		{
			return;
		}
		int height = loaded.Item1.Length / loaded.Item2;
		int expectedWidth = entry.WidthTiles * 8;
		int expectedHeight = entry.HeightTiles * 8 * 3;
		if (loaded.Item2 != expectedWidth || height != expectedHeight)
		{
			OnError?.Invoke(this, $"A {entry.SizeName} door's picture must be {expectedWidth}x{expectedHeight} pixels (the 3 frames stacked top to bottom). This image is {loaded.Item2}x{height}.");
			return;
		}
		int[] paletteIndices = doors.ReadPaletteIndices(entry);
		short[][] tilesetPalettes = ReadTilesetPalettes(entry.TilesetAddress);
		byte[] data = new byte[entry.TilesLength];
		for (int f = 0; f < 3; f++)
		{
			for (int t = 0; t < entry.TilesPerFrame; t++)
			{
				short[] palette = tilesetPalettes[paletteIndices[t] & 0xF];
				(int x, int y) tuple = entry.TilePosition(t);
				int tileX = tuple.x;
				int tileY = tuple.y;
				int tx = tileX * 8;
				int ty = f * entry.HeightTiles * 8 + tileY * 8;
				int offset = (f * entry.TilesPerFrame + t) * 32;
				for (int y = 0; y < 8; y++)
				{
					for (int x = 0; x < 8; x++)
					{
						int colorIndex = NearestColor(palette, loaded.Item1[(ty + y) * loaded.Item2 + tx + x]);
						int o = offset + y * 4 + x / 2;
						if (x % 2 == 0)
						{
							data[o] = (byte)((data[o] & 0xF0) | colorIndex);
						}
						else
						{
							data[o] = (byte)((data[o] & 0xF) | (colorIndex << 4));
						}
					}
				}
			}
		}
		doors.WriteTiles(entry, data);
		viewPort.ChangeHistory.ChangeCompleted();
		viewPort.Refresh();
		int index = entry.Index;
		Reload();
		SelectedDoor = Doors.FirstOrDefault((DoorItem door) => door.Entry.Index == index);
		OnMessage?.Invoke(this, "Imported the door's frames.");
	}

	private void ExecuteExportDoorFrames()
	{
		if (selectedDoor == null)
		{
			return;
		}
		DoorEntry entry = selectedDoor.Entry;
		int width = entry.WidthTiles * 8;
		int frameHeight = entry.HeightTiles * 8;
		short[] image = new short[width * frameHeight * 3];
		for (int f = 0; f < 3; f++)
		{
			Array.Copy(RenderDoorFrame(entry, f).PixelData, 0, image, f * width * frameHeight, width * frameHeight);
		}
		try
		{
			fileSystem.SaveImage(image, width);
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, "Could not save the image: " + ex.Message);
		}
	}

	/// <summary>
	/// Animations added before the tileset showed their first frame (or whose first frame was drawn in the main tab's sprite view) leave the tileset's tiles blank,
	/// so there is nothing to pick in the map editor's block editor. Where the tileset has nothing at all under an animation, store frame 1 there (undoable).
	/// A tileset that has some other picture there is never overwritten on its own: the animation's 'Update tileset' button does that when you ask for it.
	/// </summary>
	private int HealBlankTilesetTiles()
	{
		int healed = 0;
		foreach (TilesetPane pane in Panes)
		{
			MiniBlocksetModel blockset = GetBlockset(pane.IsSecondary);
			if (!(blockset == null) && blockset.Start >= 0 && blockset.Start + 24 <= model.Count)
			{
				healed += animations.ShowFirstFramesInBlankTiles(viewPort.CurrentChange, blockset.Start, pane.IsSecondary, constants);
			}
		}
		if (healed > 0)
		{
			viewPort.ChangeHistory.ChangeCompleted();
			viewPort.Refresh();
		}
		return healed;
	}

	public void Reload()
	{
		var keepEntry = ((selectedEntry == null) ? null : new
		{
			selectedEntry.Pane,
			selectedEntry.IsBuiltIn,
			selectedEntry.Entry.Index
		});
		var keepDoor = ((selectedDoor == null) ? null : new
		{
			selectedDoor.Pane,
			selectedDoor.Entry.Index
		});
		selectedEntry = null;
		selectedDoor = null;
		Entries.Clear();
		Doors.Clear();
		allBlocks = null;
		allTiles = null;
		foreach (TilesetPane pane2 in Panes)
		{
			pane2.Clear();
		}
		NotifyPropertyChanged("SelectedEntry");
		NotifyPropertyChanged("HasSelectedEntry");
		NotifyPropertyChanged("SelectedDoor");
		NotifyPropertyChanged("HasSelectedDoor");
		if (constants == null)
		{
			Status = "This ROM's metadata doesn't say where the tileset animation engine keeps its data (tilesetanim.* constants), so animations can't be installed.";
			return;
		}
		if (selectedMap == null)
		{
			Status = "Pick a map to edit its tileset animations.";
			return;
		}
		List<string> problems = new List<string>();
		int healed = 0;
		try
		{
			healed = HealBlankTilesetTiles();
		}
		catch (Exception ex)
		{
			problems.Add("tileset tiles: " + ex.Message);
		}
		try
		{
			LoadPalettes();
		}
		catch (Exception ex2)
		{
			problems.Add("palettes: " + ex2.Message);
		}
		foreach (TilesetPane pane in Panes)
		{
			try
			{
				LoadPane(pane);
				if (pane.Blockset == null)
				{
					continue;
				}
				foreach (TilesetAnimationEntry entry in animations.ReadBuiltInEntries(pane.Blockset.Start, pane.IsSecondary, constants))
				{
					Entries.Add(new TilesetAnimationItem(entry, this, pane)
					{
						SpriteScale = spriteScale
					});
				}
				if (animations.TryGetTable(pane.Blockset.Start, out ITableRun table, out string _))
				{
					foreach (TilesetAnimationEntry entry2 in animations.ReadEntries(table, pane.IsSecondary, constants))
					{
						Entries.Add(new TilesetAnimationItem(entry2, this, pane)
						{
							SpriteScale = spriteScale
						});
					}
				}
				LoadDoors(pane);
			}
			catch (Exception ex3)
			{
				problems.Add(pane.Title + ": " + ex3.Message);
			}
		}
		NotifyPropertyChanged("ActivePane");
		NotifyPropertyChanged("NewAnimationTitle");
		FirstTile = Math.Min(firstTile, Math.Max(0, activePane.TileCount - 1));
		NotifySelectionChanged();
		NotifyPropertyChanged("TileCountInTileset");
		NotifyPropertyChanged("NewDoorPreview");
		if (keepEntry != null)
		{
			SelectedEntry = Entries.FirstOrDefault((TilesetAnimationItem item) => item.Pane == keepEntry.Pane && item.IsBuiltIn == keepEntry.IsBuiltIn && item.Entry.Index == keepEntry.Index);
		}
		else
		{
			RefreshHighlights();
		}
		if (keepDoor != null)
		{
			SelectedDoor = Doors.FirstOrDefault((DoorItem door) => door.Pane == keepDoor.Pane && door.Entry.Index == keepDoor.Index);
		}
		int builtIn = Enumerable.Count(Entries, (TilesetAnimationItem item) => item.IsBuiltIn);
		int custom = Entries.Count - builtIn;
		Status = ((problems.Count > 0) ? ("Could not read everything: " + string.Join("; ", problems)) : ($"{builtIn} animation{((builtIn == 1) ? "" : "s")} built into the game, {custom} added with HexManiac, and {Doors.Count} door{((Doors.Count == 1) ? "" : "s")} on these tilesets." + (animations.HasBuiltInTable ? string.Empty : " (This ROM doesn't list the game's own animations.)") + ((healed > 0) ? $" Frame 1 of {healed} animation{((healed == 1) ? "" : "s")} was copied into blank tileset tiles, so the tiles show up in the map editor." : string.Empty)));
		if (healed > 0)
		{
			OnMessage?.Invoke(this, (healed == 1) ? "The tileset's tiles under one of your animations were still blank, so its frame 1 was copied into them: the animated tiles now show up in the tileset and in the map editor's tile picker." : $"The tileset's tiles under {healed} of your animations were still blank, so their frame 1 was copied into them: the animated tiles now show up in the tileset and in the map editor's tile picker.");
		}
		addAnimation?.RaiseCanExecuteChanged();
		addDoor?.RaiseCanExecuteChanged();
		removeEntry?.RaiseCanExecuteChanged();
		updateTileset?.RaiseCanExecuteChanged();
		importFrames?.RaiseCanExecuteChanged();
		exportFrames?.RaiseCanExecuteChanged();
		editFrames?.RaiseCanExecuteChanged();
		editDoorFrames?.RaiseCanExecuteChanged();
		PrepareFrameEditors();
	}
}
