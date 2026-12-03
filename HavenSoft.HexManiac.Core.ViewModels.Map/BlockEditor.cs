using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class BlockEditor : ViewModelCore
{
	private readonly ChangeHistory<ModelDelta> history;

	private readonly MapTutorialsViewModel tutorials;

	private readonly IDataModel model;

	private short[][] palettes;

	private int[][,] tiles;

	private byte[][] blocks;

	private byte[][] blockAttributes;

	private readonly IDictionary<IPixelViewModel, int> indexForTileImage;

	private readonly CanvasPixelViewModel[] images;

	private int hoverTile;

	private int layerMode;

	private int blockIndex;

	private static readonly List<((int, int), (int, int))> bottomLayerTogether;

	private static readonly List<((int, int), (int, int))> topLayerTogether;

	private static readonly List<((int, int), (int, int))> twoSets;

	private static readonly ObservableCollection<string> movementPermissions;

	private IPixelViewModel tileRender;

	private IPixelViewModel drawTileRender;

	private static readonly string[] imageNames;

	private int flipVLeft;

	private int flipVTop;

	private int flipHLeft;

	private int flipHTop;

	private bool flipVVisible;

	private bool flipHVisible;

	private int[,] copyTiles = new int[2, 2];

	private int[,] copyPalettes = new int[2, 2];

	private bool[,] copyFlipVs = new bool[2, 2];

	private bool[,] copyFlipHs = new bool[2, 2];

	private int behavior;

	private int layer;

	private int terrain;

	private int encounter;

	private string errorText;

	private bool hasTerrainAndEncounter;

	private const int TilesPerRow = 16;

	private const int PixelPerTile = 24;

	private bool showTiles;

	private bool tileSelectionToggle;

	private int drawTile;

	private int drawPalette;

	private bool drawFlipV;

	private bool drawFlipH;

	public int LayerMode
	{
		get
		{
			return layerMode;
		}
		set
		{
			Set(ref layerMode, value, (int arg) =>
			{
				EnterTile(images[hoverTile]);
			}, "LayerMode");
		}
	}

	public int BlockIndex
	{
		get
		{
			return blockIndex;
		}
		set
		{
			Set(ref blockIndex, value.LimitToRange(0, blocks.Length - 1), UpdateBlockUI, "BlockIndex");
			if (images[0] == null)
			{
				UpdateBlockUI();
			}
		}
	}

	public ObservableCollection<string> MovementPermissions => movementPermissions;

	public IPixelViewModel TileRender => tileRender;

	public IPixelViewModel DrawTileRender => drawTileRender;

	public int DrawTileIndex => drawTile;

	public IPixelViewModel LeftTopBack => images[0];

	public IPixelViewModel RightTopBack => images[1];

	public IPixelViewModel LeftBottomBack => images[2];

	public IPixelViewModel RightBottomBack => images[3];

	public IPixelViewModel LeftTopFront => images[4];

	public IPixelViewModel RightTopFront => images[5];

	public IPixelViewModel LeftBottomFront => images[6];

	public IPixelViewModel RightBottomFront => images[7];

	public int FlipVLeft
	{
		get
		{
			return flipVLeft;
		}
		private set
		{
			Set(ref flipVLeft, value, "FlipVLeft");
		}
	}

	public int FlipVTop
	{
		get
		{
			return flipVTop;
		}
		private set
		{
			Set(ref flipVTop, value, "FlipVTop");
		}
	}

	public int FlipHLeft
	{
		get
		{
			return flipHLeft;
		}
		private set
		{
			Set(ref flipHLeft, value, "FlipHLeft");
		}
	}

	public int FlipHTop
	{
		get
		{
			return flipHTop;
		}
		private set
		{
			Set(ref flipHTop, value, "FlipHTop");
		}
	}

	public bool FlipVVisible
	{
		get
		{
			return flipVVisible;
		}
		set
		{
			Set(ref flipVVisible, value, "FlipVVisible");
		}
	}

	public bool FlipHVisible
	{
		get
		{
			return flipHVisible;
		}
		set
		{
			Set(ref flipHVisible, value, "FlipHVisible");
		}
	}

	public int Behavior
	{
		get
		{
			return behavior;
		}
		set
		{
			Set(ref behavior, value, SaveAttributes, "Behavior");
		}
	}

	public int Layer
	{
		get
		{
			return layer;
		}
		set
		{
			Set(ref layer, value, SaveAttributes, "Layer");
		}
	}

	public int Terrain
	{
		get
		{
			return terrain;
		}
		set
		{
			Set(ref terrain, value, SaveAttributes, "Terrain");
		}
	}

	public int Encounter
	{
		get
		{
			return encounter;
		}
		set
		{
			Set(ref encounter, value, SaveAttributes, "Encounter");
		}
	}

	public bool HasError => errorText != null;

	public string ErrorText => errorText;

	public FilteringComboOptions BehaviorOptions { get; } = new FilteringComboOptions();

	public ObservableCollection<string> LayerOptions { get; } = new ObservableCollection<string>();

	public ObservableCollection<string> TerrainOptions { get; } = new ObservableCollection<string>();

	public ObservableCollection<string> EncounterOptions { get; } = new ObservableCollection<string>();

	public bool HasTerrainAndEncounter
	{
		get
		{
			return hasTerrainAndEncounter;
		}
		set
		{
			Set(ref hasTerrainAndEncounter, value, "HasTerrainAndEncounter");
		}
	}

	public bool ShowTiles
	{
		get
		{
			return showTiles;
		}
		set
		{
			Set(ref showTiles, value, (bool arg) =>
			{
				if (showTiles && tileRender == null)
				{
					UpdateTileRender(drawPalette);
				}
			}, "ShowTiles");
		}
	}

	public bool TileSelectionToggle
	{
		get
		{
			return tileSelectionToggle;
		}
		set
		{
			Set(ref tileSelectionToggle, value, "TileSelectionToggle");
		}
	}

	public int TileSelectionX
	{
		get
		{
			return drawTile % 16 * 24;
		}
		set
		{
			int num = drawTile % 16;
			int num2 = drawTile / 16;
			int x = num;
			int y = num2;
			int newX = (value / 24).LimitToRange(0, 15);
			if (x != newX)
			{
				x = newX;
				drawTile = y * 16 + x;
				if (drawTile >= tiles.Length)
				{
					drawTile = tiles.Length - 1;
				}
				NotifyPropertyChanged("TileSelectionX");
				drawFlipH = (drawFlipV = false);
				tutorials.Complete(Tutorial.ClickTile_SelectTile);
				UpdateDrawTileRender();
			}
		}
	}

	public int TileSelectionY
	{
		get
		{
			return drawTile / 16 * 24;
		}
		set
		{
			int num = drawTile % 16;
			int num2 = drawTile / 16;
			int x = num;
			int y = num2;
			int newY = Math.Max(0, value / 24);
			if (y != newY)
			{
				y = newY;
				drawTile = y * 16 + x;
				if (drawTile >= tiles.Length)
				{
					drawTile = tiles.Length - 1;
					NotifyPropertiesChanged("TileSelectionX");
				}
				NotifyPropertyChanged("TileSelectionY");
				drawFlipH = (drawFlipV = false);
				history.ChangeCompleted();
				tutorials.Complete(Tutorial.ClickTile_SelectTile);
				UpdateDrawTileRender();
			}
		}
	}

	public int PaletteSelection
	{
		get
		{
			return drawPalette;
		}
		set
		{
			if (palettes == null || (value >= 0 && value < palettes.Length))
			{
				Set(ref drawPalette, value, (int arg) =>
				{
					UpdateTileRender(drawPalette);
				}, "PaletteSelection");
			}
		}
	}

	public ObservableCollection<ReadonlyPaletteCollection> Palettes { get; } = new ObservableCollection<ReadonlyPaletteCollection>();

	public event EventHandler AutoscrollTiles;

	public event EventHandler<byte[][]> BlocksChanged;

	public event EventHandler<byte[][]> BlockAttributesChanged;

	public event EventHandler<string> SendMessage;

	static BlockEditor()
	{
		movementPermissions = new ObservableCollection<string>();
		imageNames = "LeftTopBack,RightTopBack,LeftBottomBack,RightBottomBack,LeftTopFront,RightTopFront,LeftBottomFront,RightBottomFront".Split(",");
		int p0 = 0;
		int p1 = 24;
		int p2 = 48;
		int p3 = 72;
		int p4 = 96;
		int shortD = 8;
		bottomLayerTogether = new List<((int, int), (int, int))>
		{
			((p1 - shortD, p1), (p1, p1 - shortD)),
			((p3, p1), (p2, p1 - shortD)),
			((p1 - shortD, p2), (p1, p3)),
			((p3, p2), (p2, p3)),
			((p1, p0), (p0, p1)),
			((p3 - shortD, p0), (p3, p1)),
			((p1, p3), (p0, p3 - shortD)),
			((p3 - shortD, p3), (p3, p3 - shortD))
		};
		topLayerTogether = new List<((int, int), (int, int))>
		{
			((p1, p0), (p0, p1)),
			((p3 - shortD, p0), (p3, p1)),
			((p1, p3), (p0, p3 - shortD)),
			((p3 - shortD, p3), (p3, p3 - shortD)),
			((p1 - shortD, p1), (p1, p1 - shortD)),
			((p3, p1), (p2, p1 - shortD)),
			((p1 - shortD, p2), (p1, p3)),
			((p3, p2), (p2, p3))
		};
		twoSets = new List<((int, int), (int, int))>
		{
			((p2 - shortD, p2), (p2, p2 - shortD)),
			((p4, p2), (p3, p2 - shortD)),
			((p2 - shortD, p3), (p2, p4)),
			((p4, p3), (p3, p4)),
			((p0 - shortD, p0), (p0, p0 - shortD)),
			((p2, p0), (p1, p0 - shortD)),
			((p0 - shortD, p1), (p0, p2)),
			((p2, p1), (p1, p2))
		};
		movementPermissions.Add("00 - Cross Layers");
		movementPermissions.Add("01 - Wall");
		movementPermissions.Add("02");
		movementPermissions.Add("03");
		for (int i = 1; i < 14; i++)
		{
			int start = i * 4;
			movementPermissions.Add($"{start:X2} - Elevation {i} Pass");
			movementPermissions.Add($"{start + 1:X2} - Elevation {i} Wall");
			movementPermissions.Add($"{start + 2:X2} - Elevation {i} Unused");
			movementPermissions.Add($"{start + 3:X2} - Elevation {i} Unused");
		}
		movementPermissions.Add("38 - No Use");
		movementPermissions.Add("39 - No Use");
		movementPermissions.Add("3A - No Use");
		movementPermissions.Add("3B - No Use");
		movementPermissions.Add("3C - Above/Below");
		movementPermissions.Add("3D - No Use");
		movementPermissions.Add("3E - No Use");
		movementPermissions.Add("3F - No Use");
	}

	public BlockEditor(ChangeHistory<ModelDelta> history, IDataModel listSource, MapTutorialsViewModel tutorials, short[][] palettes, int[][,] tiles, byte[][] blocks, byte[][] blockAttributes)
	{
		this.history = history;
		this.tutorials = tutorials;
		model = listSource;
		this.palettes = palettes;
		this.tiles = tiles;
		this.blocks = blocks;
		this.blockAttributes = blockAttributes;
		hasTerrainAndEncounter = blockAttributes[0].Length > 2;
		images = new CanvasPixelViewModel[8];
		indexForTileImage = new Dictionary<IPixelViewModel, int>();
		if (listSource.TryGetList("MapAttributeBehaviors", out ValidationList behaviors))
		{
			BehaviorOptions.Update(behaviors.Select((string behavior, int index) => new ComboOption(behavior, index)), behavior);
		}
		BehaviorOptions.Bind("SelectedIndex", (FilteringComboOptions obj, PropertyChangedEventArgs e) =>
		{
			Behavior = BehaviorOptions.SelectedIndex;
		});
		if (listSource.TryGetList("MapLayerOptions", out ValidationList layer))
		{
			layer.ForEach(LayerOptions.Add);
		}
		if (listSource.TryGetList("MapTerrainOptions", out ValidationList terrain))
		{
			terrain.ForEach(TerrainOptions.Add);
		}
		if (listSource.TryGetList("MapEncounterOptions", out ValidationList encounters))
		{
			encounters.ForEach(EncounterOptions.Add);
		}
		for (int i = 0; i < palettes.Length; i++)
		{
			Palettes.Add(new ReadonlyPaletteCollection(palettes[i], i));
		}
	}

	public void FlipH()
	{
		(int paletteIndex, bool hFlip, bool vFlip, int tileIndex) tuple = LzTilemapRun.ReadTileData(blocks[blockIndex], hoverTile, 2);
		int pal = tuple.paletteIndex;
		bool hFlip = tuple.hFlip;
		bool vFlip = tuple.vFlip;
		int tile = tuple.tileIndex;
		hFlip = !hFlip;
		LzTilemapRun.WriteTileData(blocks[blockIndex], hoverTile, pal, hFlip, vFlip, tile);
		byte[] block = blocks[blockIndex];
		int index = hoverTile;
		int[][,] array = tiles;
		IReadOnlyList<short>[] array2 = palettes;
		IPixelViewModel newImage = BlocksetModel.Read(block, index, array, array2);
		images[hoverTile].Fill(newImage.PixelData);
		BlocksChanged?.Invoke(this, blocks);
		tutorials.Complete(Tutorial.FlipButton_FlipBlock);
	}

	public void FlipV()
	{
		(int paletteIndex, bool hFlip, bool vFlip, int tileIndex) tuple = LzTilemapRun.ReadTileData(blocks[blockIndex], hoverTile, 2);
		int pal = tuple.paletteIndex;
		bool hFlip = tuple.hFlip;
		bool vFlip = tuple.vFlip;
		int tile = tuple.tileIndex;
		vFlip = !vFlip;
		LzTilemapRun.WriteTileData(blocks[blockIndex], hoverTile, pal, hFlip, vFlip, tile);
		byte[] block = blocks[blockIndex];
		int index = hoverTile;
		int[][,] array = tiles;
		IReadOnlyList<short>[] array2 = palettes;
		IPixelViewModel newImage = BlocksetModel.Read(block, index, array, array2);
		images[hoverTile].Fill(newImage.PixelData);
		BlocksChanged?.Invoke(this, blocks);
		tutorials.Complete(Tutorial.FlipButton_FlipBlock);
	}

	public void CopyBackground()
	{
		ref int reference = ref copyPalettes[0, 0];
		ref bool reference2 = ref copyFlipHs[0, 0];
		ref bool reference3 = ref copyFlipVs[0, 0];
		ref int reference4 = ref copyTiles[0, 0];
		(int, bool, bool, int) tuple = LzTilemapRun.ReadTileData(blocks[blockIndex], 0, 2);
		reference = tuple.Item1;
		reference2 = tuple.Item2;
		reference3 = tuple.Item3;
		reference4 = tuple.Item4;
		reference = ref copyPalettes[1, 0];
		reference3 = ref copyFlipHs[1, 0];
		reference2 = ref copyFlipVs[1, 0];
		ref int reference5 = ref copyTiles[1, 0];
		tuple = LzTilemapRun.ReadTileData(blocks[blockIndex], 1, 2);
		reference = tuple.Item1;
		reference3 = tuple.Item2;
		reference2 = tuple.Item3;
		reference5 = tuple.Item4;
		reference = ref copyPalettes[0, 1];
		reference2 = ref copyFlipHs[0, 1];
		reference3 = ref copyFlipVs[0, 1];
		ref int reference6 = ref copyTiles[0, 1];
		tuple = LzTilemapRun.ReadTileData(blocks[blockIndex], 2, 2);
		reference = tuple.Item1;
		reference2 = tuple.Item2;
		reference3 = tuple.Item3;
		reference6 = tuple.Item4;
		reference = ref copyPalettes[1, 1];
		reference3 = ref copyFlipHs[1, 1];
		reference2 = ref copyFlipVs[1, 1];
		ref int reference7 = ref copyTiles[1, 1];
		(reference, reference3, reference2, reference7) = LzTilemapRun.ReadTileData(blocks[blockIndex], 3, 2);
		SendMessage.Raise(this, "Copied Block Background");
	}

	public void CopyForeground()
	{
		ref int reference = ref copyPalettes[0, 0];
		ref bool reference2 = ref copyFlipHs[0, 0];
		ref bool reference3 = ref copyFlipVs[0, 0];
		ref int reference4 = ref copyTiles[0, 0];
		(int, bool, bool, int) tuple = LzTilemapRun.ReadTileData(blocks[blockIndex], 4, 2);
		reference = tuple.Item1;
		reference2 = tuple.Item2;
		reference3 = tuple.Item3;
		reference4 = tuple.Item4;
		reference = ref copyPalettes[1, 0];
		reference3 = ref copyFlipHs[1, 0];
		reference2 = ref copyFlipVs[1, 0];
		ref int reference5 = ref copyTiles[1, 0];
		tuple = LzTilemapRun.ReadTileData(blocks[blockIndex], 5, 2);
		reference = tuple.Item1;
		reference3 = tuple.Item2;
		reference2 = tuple.Item3;
		reference5 = tuple.Item4;
		reference = ref copyPalettes[0, 1];
		reference2 = ref copyFlipHs[0, 1];
		reference3 = ref copyFlipVs[0, 1];
		ref int reference6 = ref copyTiles[0, 1];
		tuple = LzTilemapRun.ReadTileData(blocks[blockIndex], 6, 2);
		reference = tuple.Item1;
		reference2 = tuple.Item2;
		reference3 = tuple.Item3;
		reference6 = tuple.Item4;
		reference = ref copyPalettes[1, 1];
		reference3 = ref copyFlipHs[1, 1];
		reference2 = ref copyFlipVs[1, 1];
		ref int reference7 = ref copyTiles[1, 1];
		(reference, reference3, reference2, reference7) = LzTilemapRun.ReadTileData(blocks[blockIndex], 7, 2);
		SendMessage.Raise(this, "Copied Block Foreground");
	}

	public void PasteBackground()
	{
		LzTilemapRun.WriteTileData(blocks[blockIndex], 0, copyPalettes[0, 0], copyFlipHs[0, 0], copyFlipVs[0, 0], copyTiles[0, 0]);
		LzTilemapRun.WriteTileData(blocks[blockIndex], 1, copyPalettes[1, 0], copyFlipHs[1, 0], copyFlipVs[1, 0], copyTiles[1, 0]);
		LzTilemapRun.WriteTileData(blocks[blockIndex], 2, copyPalettes[0, 1], copyFlipHs[0, 1], copyFlipVs[0, 1], copyTiles[0, 1]);
		LzTilemapRun.WriteTileData(blocks[blockIndex], 3, copyPalettes[1, 1], copyFlipHs[1, 1], copyFlipVs[1, 1], copyTiles[1, 1]);
		for (int i = 0; i < 4; i++)
		{
			byte[] block = blocks[blockIndex];
			int index = i;
			int[][,] array = tiles;
			IReadOnlyList<short>[] array2 = palettes;
			IPixelViewModel newImage = BlocksetModel.Read(block, index, array, array2);
			images[i]?.Fill(newImage.PixelData);
		}
		BlocksChanged?.Invoke(this, blocks);
		tutorials.Complete(Tutorial.ClickBlock_DrawTile);
		SendMessage.Raise(this, "Pasted Block Background");
	}

	public void PasteForeground()
	{
		LzTilemapRun.WriteTileData(blocks[blockIndex], 4, copyPalettes[0, 0], copyFlipHs[0, 0], copyFlipVs[0, 0], copyTiles[0, 0]);
		LzTilemapRun.WriteTileData(blocks[blockIndex], 5, copyPalettes[1, 0], copyFlipHs[1, 0], copyFlipVs[1, 0], copyTiles[1, 0]);
		LzTilemapRun.WriteTileData(blocks[blockIndex], 6, copyPalettes[0, 1], copyFlipHs[0, 1], copyFlipVs[0, 1], copyTiles[0, 1]);
		LzTilemapRun.WriteTileData(blocks[blockIndex], 7, copyPalettes[1, 1], copyFlipHs[1, 1], copyFlipVs[1, 1], copyTiles[1, 1]);
		for (int i = 4; i < 8; i++)
		{
			byte[] block = blocks[blockIndex];
			int index = i;
			int[][,] array = tiles;
			IReadOnlyList<short>[] array2 = palettes;
			IPixelViewModel newImage = BlocksetModel.Read(block, index, array, array2);
			images[i]?.Fill(newImage.PixelData);
		}
		BlocksChanged?.Invoke(this, blocks);
		tutorials.Complete(Tutorial.ClickBlock_DrawTile);
		SendMessage.Raise(this, "Pasted Block Foreground");
	}

	public void LoadClipboard(BlockEditor other)
	{
		copyPalettes = other.copyPalettes;
		copyFlipHs = other.copyFlipHs;
		copyFlipVs = other.copyFlipVs;
		copyTiles = other.copyTiles;
	}

	public void EnterTile(IPixelViewModel tile)
	{
		FlipVVisible = true;
		FlipHVisible = true;
		if (tile != null && indexForTileImage.TryGetValue(tile, out var index))
		{
			if (layerMode == 0)
			{
				var (tuple2, tuple3) = twoSets[index];
				(FlipVLeft, FlipVTop) = tuple2;
				(FlipHLeft, FlipHTop) = tuple3;
			}
			else if (layerMode == 1)
			{
				var (tuple3, tuple2) = bottomLayerTogether[index];
				(FlipVLeft, FlipVTop) = tuple3;
				(FlipHLeft, FlipHTop) = tuple2;
			}
			else
			{
				var (tuple2, tuple3) = topLayerTogether[index];
				(FlipVLeft, FlipVTop) = tuple2;
				(FlipHLeft, FlipHTop) = tuple3;
			}
			hoverTile = indexForTileImage[tile];
		}
	}

	public void DrawOnTile(IPixelViewModel tile)
	{
		if (showTiles && tile != null)
		{
			int index = indexForTileImage[tile];
			LzTilemapRun.WriteTileData(blocks[blockIndex], index, drawPalette, drawFlipH, drawFlipV, drawTile);
			byte[] block = blocks[blockIndex];
			int[][,] array = tiles;
			IReadOnlyList<short>[] array2 = palettes;
			IPixelViewModel newImage = BlocksetModel.Read(block, index, array, array2);
			images[index].Fill(newImage.PixelData);
			BlocksChanged?.Invoke(this, blocks);
			tutorials.Complete(Tutorial.ClickBlock_DrawTile);
		}
	}

	public void GetSelectionFromTile(IPixelViewModel tileImage)
	{
		if (tileImage != null)
		{
			ShowTiles = true;
			int index = indexForTileImage[tileImage];
			(int paletteIndex, bool hFlip, bool vFlip, int tileIndex) tuple = LzTilemapRun.ReadTileData(blocks[blockIndex], index, 2);
			int pal = tuple.paletteIndex;
			bool hFlip = tuple.hFlip;
			bool vFlip = tuple.vFlip;
			int tileIndex = tuple.tileIndex;
			drawTile = tileIndex;
			bool flag = vFlip;
			bool flag2 = hFlip;
			drawFlipV = flag;
			drawFlipH = flag2;
			PaletteSelection = pal;
			NotifyPropertiesChanged("TileSelectionX", "TileSelectionY");
			AutoscrollTiles.Raise(this);
			AnimateTileSelection();
			history.ChangeCompleted();
			UpdateDrawTileRender();
		}
	}

	public void ExitTiles()
	{
		FlipVVisible = false;
		FlipHVisible = false;
	}

	private void UpdateAttributeUI()
	{
		TileAttribute attributes = TileAttribute.Create(blockAttributes[blockIndex]);
		behavior = attributes.Behavior;
		layer = attributes.Layer;
		if (attributes is AttributeFRLG fr)
		{
			terrain = fr.Terrain;
			encounter = fr.Encounter;
		}
		errorText = attributes.ErrorInfo;
		NotifyPropertiesChanged("Behavior", "Layer", "Terrain", "Encounter", "HasError", "ErrorText");
		BehaviorOptions.Update(BehaviorOptions.AllOptions, behavior);
	}

	private void SaveAttributes(int arg = 0)
	{
		TileAttribute attributes = TileAttribute.Create(blockAttributes[blockIndex]);
		attributes.Behavior = behavior;
		attributes.Layer = layer;
		if (attributes is AttributeFRLG fr)
		{
			fr.Terrain = terrain;
			fr.Encounter = encounter;
		}
		blockAttributes[blockIndex] = attributes.Serialize();
		BlockAttributesChanged?.Invoke(this, blockAttributes);
	}

	private void UpdateBlockUI(int old)
	{
		for (int i = 0; i < 8; i++)
		{
			images[i] = null;
		}
		UpdateBlockUI();
	}

	private void UpdateBlockUI()
	{
		if (blockIndex == -1)
		{
			return;
		}
		for (int i = 0; i < 8; i++)
		{
			if (images[i] == null)
			{
				byte[] block = blocks[blockIndex];
				int index = i;
				int[][,] array = tiles;
				IReadOnlyList<short>[] array2 = palettes;
				IPixelViewModel image = BlocksetModel.Read(block, index, array, array2);
				images[i] = new CanvasPixelViewModel(image.PixelWidth, image.PixelHeight, image.PixelData)
				{
					SpriteScale = 3.0
				};
				indexForTileImage[images[i]] = i;
				NotifyPropertyChanged(imageNames[i]);
			}
		}
		indexForTileImage.Clear();
		for (int j = 0; j < 8; j++)
		{
			indexForTileImage[images[j]] = j;
		}
		UpdateAttributeUI();
	}

	public void ToggleShowTiles()
	{
		ShowTiles = !ShowTiles;
		tutorials.Complete(Tutorial.BlockButton_EditBlocks);
	}

	public void HideTiles()
	{
		ShowTiles = false;
	}

	private void AnimateTileSelection()
	{
		TileSelectionToggle = !TileSelectionToggle;
	}

	private void UpdateTileRender(int paletteIndex)
	{
		int tileLines = (tiles.Length + 16 - 1) / 16;
		short[] pixelData = new short[1024 * tileLines];
		for (int i = 0; i < pixelData.Length; i++)
		{
			pixelData[i] = short.MinValue;
		}
		CanvasPixelViewModel render = new CanvasPixelViewModel(128, 512, pixelData)
		{
			SpriteScale = 3.0,
			Transparent = short.MinValue
		};
		IReadOnlyList<short> palette = SpriteTool.CreatePaletteWithUniqueTransparentColor(palettes[paletteIndex]);
		for (int y = 0; y < 64; y++)
		{
			for (int x = 0; x < 16; x++)
			{
				ReadonlyPixelViewModel tile = new ReadonlyPixelViewModel(8, 8, SpriteTool.Render(tiles[y * 16 + x], palette, 0, 0), palette[0]);
				if (tile == null || tile.PixelData.Length == 0)
				{
					break;
				}
				render.Draw(tile, x * 8, y * 8);
			}
		}
		tileRender = render;
		NotifyPropertyChanged("TileRender");
		UpdateDrawTileRender();
	}

	private void UpdateDrawTileRender()
	{
		IReadOnlyList<short> palette = SpriteTool.CreatePaletteWithUniqueTransparentColor(palettes[drawPalette]);
		drawTileRender = new CanvasPixelViewModel(8, 8, SpriteTool.Render(tiles[drawTile], palette, 0, 0))
		{
			Transparent = palette[0],
			SpriteScale = 4.0
		};
		NotifyPropertiesChanged("DrawTileRender", "DrawTileIndex");
	}

	public void RefreshPaletteCache(short[][] palette)
	{
		bool flag = !SamePalettes(palettes, palette);
		palettes = palette;
		if (flag)
		{
			RedrawTiles();
		}
	}

	public void RefreshTileCache(int[][,] tiles)
	{
		bool flag = !SameTiles(this.tiles, tiles);
		this.tiles = tiles;
		if (flag)
		{
			RedrawTiles();
		}
	}

	/// <summary>
	/// The tile picker, the tile that is picked and the eight pictures of the block being edited are drawn from the tileset's tiles and palettes when they are first needed.
	/// When the tileset changed since (a tile was drawn in the image editor, an animated tile was added to a blank spot of the tileset...) they have to be drawn again,
	/// or the picker keeps showing the old tiles until the map is closed and opened again.
	/// </summary>
	private void RedrawTiles()
	{
		if (tiles != null && palettes != null)
		{
			tileRender = null;
			if (showTiles)
			{
				UpdateTileRender(drawPalette);
			}
			else if (drawTile < tiles.Length && drawPalette < palettes.Length)
			{
				UpdateDrawTileRender();
			}
			if (blocks != null && blockIndex >= 0 && blockIndex < blocks.Length)
			{
				UpdateBlockUI(0);
			}
		}
	}

	private static bool SameTiles(int[][,] a, int[][,] b)
	{
		if (a == b)
		{
			return true;
		}
		if (a == null || b == null || a.Length != b.Length)
		{
			return false;
		}
		for (int i = 0; i < a.Length; i++)
		{
			if (a[i] == b[i])
			{
				continue;
			}
			if (a[i] == null || b[i] == null || a[i].GetLength(0) != b[i].GetLength(0) || a[i].GetLength(1) != b[i].GetLength(1))
			{
				return false;
			}
			for (int x = 0; x < a[i].GetLength(0); x++)
			{
				for (int y = 0; y < a[i].GetLength(1); y++)
				{
					if (a[i][x, y] != b[i][x, y])
					{
						return false;
					}
				}
			}
		}
		return true;
	}

	private static bool SamePalettes(short[][] a, short[][] b)
	{
		if (a == b)
		{
			return true;
		}
		if (a == null || b == null || a.Length != b.Length)
		{
			return false;
		}
		for (int i = 0; i < a.Length; i++)
		{
			if (a[i] == b[i])
			{
				continue;
			}
			if (a[i] == null || b[i] == null || a[i].Length != b[i].Length)
			{
				return false;
			}
			for (int j = 0; j < a[i].Length; j++)
			{
				if (a[i][j] != b[i][j])
				{
					return false;
				}
			}
		}
		return true;
	}

	public void RefreshBlockCache(byte[][] blocks)
	{
		this.blocks = blocks;
		BlockIndex = blockIndex;
	}

	public void RefreshBlockAttributeCache(byte[][] blockAttributes)
	{
		this.blockAttributes = blockAttributes;
	}
}
