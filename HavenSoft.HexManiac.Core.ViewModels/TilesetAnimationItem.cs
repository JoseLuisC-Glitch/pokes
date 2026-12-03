using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class TilesetAnimationItem : ViewModelCore
{
	private readonly TilesetAnimationTab tab;

	private List<byte[]> rawFrames = new List<byte[]>();

	private FirstFrameState tilesetState = FirstFrameState.InSync;

	private IPixelViewModel baseTiles;

	private double spriteScale = 2.0;

	private bool selected;

	private int liveIndex;

	public TilesetPane Pane { get; }

	public TilesetAnimationEntry Entry { get; private set; }

	public ObservableCollection<TilesetAnimationFrame> Frames { get; } = new ObservableCollection<TilesetAnimationFrame>();

	public bool IsBuiltIn => Entry.IsBuiltIn;

	/// <summary>The speed and the number of frames of the game's own animations are decided by its code.</summary>
	public bool IsEditable => !Entry.IsBuiltIn;

	public string Header => Pane.Title + " - " + (IsBuiltIn ? "built into the game" : "added with HexManiac");

	public string Label
	{
		get
		{
			if (IsBuiltIn)
			{
				return $"{Entry.Name}: tiles {Entry.FirstTile}-{Entry.FirstTile + Entry.TileCount - 1}, {Entry.FrameCount} frame{((Entry.FrameCount == 1) ? "" : "s")}";
			}
			return $"#{Entry.Index + 1}: tiles {Entry.FirstTile}-{Entry.FirstTile + Entry.TileCount - 1}, {Entry.FrameCount} frame{((Entry.FrameCount == 1) ? "" : "s")}";
		}
	}

	public string Details => $"Changes {TilesetAnimationTab.DescribeSpeed(Entry.Timer)}. Frames at {Entry.FramesAddress:X6}." + (IsBuiltIn ? " Speed and frame count are set by the game's code." : string.Empty) + TilesetNote;

	/// <summary>True when the tileset's own picture of these tiles is not frame 1 (so the map editor's tile picker shows something else than the animation).</summary>
	public bool TilesetDiffers
	{
		get
		{
			if (tilesetState != FirstFrameState.Different)
			{
				return tilesetState == FirstFrameState.TilesetBlank;
			}
			return true;
		}
	}

	private string TilesetNote
	{
		get
		{
			if (TilesetDiffers)
			{
				if (tilesetState != FirstFrameState.TilesetBlank)
				{
					return " The tileset shows a different picture of these tiles than frame 1 (the game replaces it with the animation): press Update tileset to use frame 1.";
				}
				return " The tileset's tiles are still blank, so there is nothing to pick in the map editor: press Update tileset.";
			}
			return string.Empty;
		}
	}

	/// <summary>What these tiles look like in the tileset itself (frame 0 of the animation replaces them in game).</summary>
	public IPixelViewModel BaseTiles
	{
		get
		{
			return baseTiles;
		}
		private set
		{
			baseTiles = value;
			NotifyPropertyChanged("BaseTiles");
		}
	}

	public int Speed
	{
		get
		{
			return Entry.Timer;
		}
		set
		{
			if (IsEditable && value != Entry.Timer)
			{
				tab.SetEntrySpeed(this, value);
			}
		}
	}

	public string SpeedText => TilesetAnimationTab.DescribeSpeed(Entry.Timer);

	public int FrameCount
	{
		get
		{
			return Entry.FrameCount;
		}
		set
		{
			if (IsEditable && value != Entry.FrameCount)
			{
				tab.SetEntryFrameCount(this, value);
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
			Set(ref spriteScale, value, "SpriteScale");
			foreach (TilesetAnimationFrame frame in Frames)
			{
				frame.SpriteScale = value;
			}
			if (baseTiles is TilesetAnimationFrame wrapped)
			{
				wrapped.SpriteScale = value;
			}
			NotifyPropertyChanged("LiveFrame");
		}
	}

	public bool Selected
	{
		get
		{
			return selected;
		}
		set
		{
			TryUpdate(ref selected, value, "Selected");
		}
	}

	/// <summary>The frame the game would be showing right now (the view advances this with Tick).</summary>
	public IPixelViewModel LiveFrame
	{
		get
		{
			if (Frames.Count != 0)
			{
				return Frames[Math.Min(liveIndex, Frames.Count - 1)];
			}
			return BaseTiles;
		}
	}

	/// <summary>The raw 4bpp tiles of the frame being shown.</summary>
	public byte[] LiveData
	{
		get
		{
			if (liveIndex >= rawFrames.Count)
			{
				return null;
			}
			return rawFrames[liveIndex];
		}
	}

	/// <summary>Returns true when the animation moved on to its next frame.</summary>
	public bool Tick(int tick)
	{
		if (Frames.Count < 2)
		{
			return false;
		}
		if ((tick & ((1 << Entry.Timer) - 1)) != 0)
		{
			return false;
		}
		liveIndex = (liveIndex + 1) % Frames.Count;
		NotifyPropertyChanged("LiveFrame");
		return true;
	}

	public TilesetAnimationItem(TilesetAnimationEntry entry, TilesetAnimationTab tab, TilesetPane pane)
	{
		this.tab = tab;
		Pane = pane;
		Refresh(entry, tab);
	}

	public void Refresh(TilesetAnimationEntry entry, TilesetAnimationTab tab)
	{
		Entry = entry;
		Frames.Clear();
		rawFrames = new List<byte[]>();
		for (int f = 0; f < entry.FrameCount; f++)
		{
			Frames.Add(new TilesetAnimationFrame(this, f, tab.RenderFrame(Pane, entry, f))
			{
				SpriteScale = spriteScale
			});
			rawFrames.Add(tab.ReadRawFrame(entry, f));
		}
		BaseTiles = new TilesetAnimationFrame(this, -1, tab.RenderTileRow(Pane, entry.FirstTile, entry.TileCount, Pane.RawTiles))
		{
			SpriteScale = spriteScale
		};
		tilesetState = tab.CompareFirstFrame(Pane, entry);
		NotifyPropertyChanged("TilesetDiffers");
		liveIndex = ((Frames.Count != 0) ? (entry.Phase % Frames.Count) : 0);
		NotifyPropertyChanged("LiveFrame");
		NotifyPropertyChanged("Label");
		NotifyPropertyChanged("Details");
		NotifyPropertyChanged("Speed");
		NotifyPropertyChanged("SpeedText");
		NotifyPropertyChanged("FrameCount");
	}

	public void EditFrame(TilesetAnimationFrame frame)
	{
		tab.EditFrame(this, frame.Index);
	}
}
