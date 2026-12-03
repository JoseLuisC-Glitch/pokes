using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>One of the two tilesets (primary or secondary) of the chosen map: its picture, and the outlines drawn over it.</summary>
public class TilesetPane : ViewModelCore
{
	private readonly TilesetAnimationTab tab;

	private const int TilesPerRow = 16;

	private IPixelViewModel image = new ReadonlyPixelViewModel(128, 256, null, -1);

	private string description = string.Empty;

	private bool isActive;

	private double spriteScale = 2.0;

	private CanvasPixelViewModel live;

	private bool liveDirty;

	public bool IsSecondary { get; }

	public string Title
	{
		get
		{
			if (!IsSecondary)
			{
				return "Primary tileset";
			}
			return "Secondary tileset";
		}
	}

	internal MiniBlocksetModel Blockset { get; set; }

	internal int[][,] Tiles { get; set; }

	internal byte[] RawTiles { get; set; }

	internal int[] TilePalette { get; set; }

	public int TileCount { get; internal set; }

	public IPixelViewModel Image
	{
		get
		{
			return image;
		}
		private set
		{
			image = value;
			NotifyPropertyChanged("Image");
		}
	}

	public string Description
	{
		get
		{
			return description;
		}
		internal set
		{
			Set(ref description, value, "Description");
		}
	}

	/// <summary>True for the tileset the 'new animation' box currently works on.</summary>
	public bool IsActive
	{
		get
		{
			return isActive;
		}
		internal set
		{
			Set(ref isActive, value, "IsActive");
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
			spriteScale = value;
			if (image is CanvasPixelViewModel canvas)
			{
				canvas.SpriteScale = value;
			}
		}
	}

	/// <summary>An outline around each animated range (the selected animation stands out).</summary>
	public ObservableCollection<TileHighlight> Highlights { get; } = new ObservableCollection<TileHighlight>();

	/// <summary>The tiles the 'new animation' box is set to.</summary>
	public ObservableCollection<TileHighlight> SelectionRects { get; } = new ObservableCollection<TileHighlight>();

	public TilesetPane(TilesetAnimationTab tab, bool isSecondary)
	{
		bool flag = isSecondary;
		this.tab = tab;
		IsSecondary = flag;
	}

	internal void Clear()
	{
		Blockset = null;
		Tiles = null;
		RawTiles = null;
		TilePalette = null;
		TileCount = 0;
		live = null;
		liveDirty = false;
		Image = new ReadonlyPixelViewModel(128, 256, null, -1);
		Description = string.Empty;
		Highlights.Clear();
		SelectionRects.Clear();
	}

	internal void SetImage(IPixelViewModel picture, double scale)
	{
		spriteScale = scale;
		live = picture as CanvasPixelViewModel;
		Image = picture;
	}

	/// <summary>Draw the animation's current frame into the tileset picture, the way the game does in video memory.</summary>
	internal void PaintLive(TilesetAnimationTab owner, TilesetAnimationItem item)
	{
		if (live == null)
		{
			return;
		}
		byte[] data = item.LiveData;
		if (data == null)
		{
			return;
		}
		TilesetAnimationEntry entry = item.Entry;
		short[] pixels = live.PixelData;
		for (int t = 0; t < entry.TileCount; t++)
		{
			int tile = entry.FirstTile + t;
			if (tile < 0 || tile >= TileCount || (t + 1) * 32 > data.Length)
			{
				continue;
			}
			IReadOnlyList<short> palette = owner.PaletteFor(this, tile);
			int tx = tile % 16 * 8;
			int ty = tile / 16 * 8;
			for (int y = 0; y < 8; y++)
			{
				for (int x = 0; x < 8; x++)
				{
					byte b = data[t * 32 + y * 4 + x / 2];
					int index = ((x % 2 == 0) ? (b & 0xF) : (b >> 4));
					pixels[(ty + y) * live.PixelWidth + tx + x] = palette[index];
				}
			}
		}
		liveDirty = true;
	}

	internal void FlushLive()
	{
		if (liveDirty && live != null)
		{
			liveDirty = false;
			live.Fill(live.PixelData);
		}
	}

	/// <summary>Rectangles (one per tileset row) covering 'count' consecutive tiles.</summary>
	internal static IEnumerable<(double x, double y, double width, double height)> Segments(int first, int count, int tileCount, double scale)
	{
		int tile = first;
		int remaining = count;
		while (remaining > 0 && tile < tileCount)
		{
			if (tile < 0)
			{
				remaining += tile;
				tile = 0;
				continue;
			}
			int column = tile % 16;
			int inRow = Math.Min(Math.Min(remaining, 16 - column), tileCount - tile);
			yield return (x: (double)(column * 8) * scale, y: (double)(tile / 16 * 8) * scale, width: (double)(inRow * 8) * scale, height: 8.0 * scale);
			tile += inRow;
			remaining -= inRow;
		}
	}

	internal void SetHighlights(IReadOnlyList<TilesetAnimationItem> items, TilesetAnimationItem selected, double scale)
	{
		Highlights.Clear();
		foreach (TilesetAnimationItem item in items)
		{
			if (item == selected)
			{
				continue;
			}
			foreach (var (x, y, width, height) in Segments(item.Entry.FirstTile, item.Entry.TileCount, TileCount, scale))
			{
				Highlights.Add(new TileHighlight(x, y, width, height, Selected: false));
			}
		}
		if (selected == null || !items.Contains(selected))
		{
			return;
		}
		foreach (var (x2, y2, width2, height2) in Segments(selected.Entry.FirstTile, selected.Entry.TileCount, TileCount, scale))
		{
			Highlights.Add(new TileHighlight(x2, y2, width2, height2, Selected: true));
		}
	}

	internal void SetSelection(int first, int count, double scale)
	{
		SelectionRects.Clear();
		if (first < 0)
		{
			return;
		}
		foreach (var (x, y, width, height) in Segments(first, count, TileCount, scale))
		{
			SelectionRects.Add(new TileHighlight(x, y, width, height, Selected: true));
		}
	}
}
