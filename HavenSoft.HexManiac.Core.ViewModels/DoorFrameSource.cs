using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>The three frames of one animated door. They are stored in one block of tiles; each frame is shown as the picture the game draws.</summary>
public class DoorFrameSource : IImageFrameSource
{
	private readonly DoorAnimations doors;

	private readonly int index;

	private readonly int tilesetAddress;

	private readonly int tilesAddress;

	private readonly int size;

	public string Title { get; }

	public DoorEntry Entry
	{
		get
		{
			IReadOnlyList<DoorEntry> entries = doors.ReadEntries();
			if (index < 0 || index >= entries.Count)
			{
				return null;
			}
			return entries[index];
		}
	}

	public bool IsValid
	{
		get
		{
			DoorEntry entry = Entry;
			if (entry != null && entry.TilesetAddress == tilesetAddress && entry.TilesAddress == tilesAddress)
			{
				return entry.Size == size;
			}
			return false;
		}
	}

	public int FrameCount => 3;

	public bool CanChooseWidth => false;

	public int DefaultWidthTiles => DoorEntry.WidthTilesFor(size);

	public int MaxWidthTiles => DefaultWidthTiles;

	public DoorFrameSource(DoorAnimations doors, DoorEntry entry, string title)
	{
		this.doors = doors;
		int num = entry.Index;
		int num2 = entry.TilesetAddress;
		int num3 = entry.TilesAddress;
		int num4 = entry.Size;
		index = num;
		tilesetAddress = num2;
		tilesAddress = num3;
		size = num4;
		Title = title;
	}

	/// <summary>Register the door's tiles as a sprite that knows the tileset's palette. Returns false if the door's tiles are unusable.</summary>
	public bool Prepare()
	{
		DoorEntry entry = Entry;
		if (entry == null)
		{
			return false;
		}
		doors.EnsureTilesFormat(entry);
		return true;
	}

	public string FrameNote(int frame)
	{
		return string.Empty;
	}

	public int SpritePointer(int frame)
	{
		DoorEntry entry = Entry;
		if (entry != null)
		{
			return entry.EntryAddress + 12;
		}
		return -1;
	}

	public int[,] ReadFrame(int frame, int widthTiles)
	{
		DoorEntry entry = Entry;
		if (entry == null)
		{
			return new int[DoorEntry.WidthTilesFor(size) * 8, DoorEntry.HeightTilesFor(size) * 8];
		}
		return doors.ReadFramePixels(entry, frame);
	}

	public void WriteFrame(ModelDelta token, int frame, int widthTiles, int[,] pixels)
	{
		DoorEntry entry = Entry;
		if (entry != null)
		{
			doors.WriteFramePixels(token, entry, frame, pixels);
		}
	}
}
