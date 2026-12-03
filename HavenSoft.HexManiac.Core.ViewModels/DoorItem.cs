using System;
using System.Collections.ObjectModel;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class DoorItem : ViewModelCore
{
	private readonly TilesetAnimationTab tab;

	private IPixelViewModel block;

	private double spriteScale = 2.0;

	private bool selected;

	private static readonly (int frame, int ticks)[] Timeline = new (int, int)[6]
	{
		(0, 45),
		(1, 4),
		(2, 4),
		(2, 40),
		(1, 4),
		(0, 4)
	};

	private int timelineStep;

	private int stepTicks;

	public TilesetPane Pane { get; }

	public DoorEntry Entry { get; private set; }

	public ObservableCollection<TilesetAnimationFrame> Frames { get; } = new ObservableCollection<TilesetAnimationFrame>();

	public string Label => $"{Pane.Title}: door on block {Entry.Metatile} ({Entry.SizeName}, {Entry.SoundName} sound)";

	public string Details => $"Frames at {Entry.TilesAddress:X6}, palettes at {Entry.PalettesAddress:X6}.";

	public IPixelViewModel Block
	{
		get
		{
			return block;
		}
		private set
		{
			block = value;
			NotifyPropertyChanged("Block");
		}
	}

	/// <summary>Set when something keeps the game from ever playing this door on the map being shown (for example the block isn't an animated door block).</summary>
	public string Warning { get; private set; } = string.Empty;

	public bool HasWarning => !string.IsNullOrEmpty(Warning);

	public int Sound
	{
		get
		{
			return Entry.Sound;
		}
		set
		{
			if (value != Entry.Sound)
			{
				tab.SetDoorSound(this, value);
			}
		}
	}

	public int Metatile
	{
		get
		{
			return Entry.Metatile;
		}
		set
		{
			if (value != Entry.Metatile)
			{
				tab.SetDoorMetatile(this, value);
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

	/// <summary>The frame the game would be showing right now as the door opens and closes (the view advances this with Tick).</summary>
	public IPixelViewModel LiveFrame
	{
		get
		{
			if (Frames.Count != 0)
			{
				return Frames[Math.Min(Timeline[timelineStep].frame, Frames.Count - 1)];
			}
			return Block;
		}
	}

	public void Tick()
	{
		if (Frames.Count != 0)
		{
			stepTicks++;
			if (stepTicks >= Timeline[timelineStep].ticks)
			{
				stepTicks = 0;
				timelineStep = (timelineStep + 1) % Timeline.Length;
				NotifyPropertyChanged("LiveFrame");
			}
		}
	}

	public DoorItem(DoorEntry entry, TilesetAnimationTab tab, TilesetPane pane)
	{
		this.tab = tab;
		Pane = pane;
		Refresh(entry, tab);
	}

	public void Refresh(DoorEntry entry, TilesetAnimationTab tab)
	{
		Entry = entry;
		Frames.Clear();
		for (int f = 0; f < 3; f++)
		{
			Frames.Add(new TilesetAnimationFrame(null, f, tab.RenderDoorFrame(entry, f))
			{
				SpriteScale = spriteScale,
				Door = this
			});
		}
		Block = tab.RenderBlock(entry.Metatile);
		Warning = tab.DescribeDoorProblem(entry) ?? string.Empty;
		NotifyPropertyChanged("Warning");
		NotifyPropertyChanged("HasWarning");
		timelineStep = 0;
		stepTicks = 0;
		NotifyPropertyChanged("LiveFrame");
		NotifyPropertyChanged("Label");
		NotifyPropertyChanged("Details");
		NotifyPropertyChanged("Sound");
		NotifyPropertyChanged("Metatile");
	}

	public void EditFrame(TilesetAnimationFrame frame)
	{
		tab.EditDoorFrame(this, frame.Index);
	}
}
