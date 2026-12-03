using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models.Map;

/// <summary>
/// Reads and edits the game's door animation table (data.maps.doors).
/// </summary>
public class DoorAnimations
{
	public const string TableName = "data.maps.doors";

	public const int EntryLength = 20;

	/// <summary>The door tiles use the palettes of the tileset named by the entry's tileset pointer.</summary>
	public const string PaletteHint = "tileset/pal";

	private readonly IDataModel model;

	private readonly Func<ModelDelta> tokenFactory;

	public ITableRun Table => model.GetTable("data.maps.doors");

	public DoorAnimations(IDataModel model, Func<ModelDelta> tokenFactory)
	{
		this.model = model;
		this.tokenFactory = tokenFactory;
	}

	public static bool IsSupported(IDataModel model)
	{
		ITableRun table = model.GetTable("data.maps.doors");
		if (table != null)
		{
			return table.ElementLength == 20;
		}
		return false;
	}

	public IReadOnlyList<DoorEntry> ReadEntries()
	{
		List<DoorEntry> results = new List<DoorEntry>();
		ITableRun table = Table;
		if (table == null || table.ElementLength != 20)
		{
			return results;
		}
		for (int i = 0; i < table.ElementCount; i++)
		{
			int entry = table.Start + table.ElementLength * i;
			results.Add(new DoorEntry
			{
				Index = i,
				EntryAddress = entry,
				Metatile = model.ReadMultiByteValue(entry, 2),
				TilesetAddress = model.ReadPointer(entry + 4),
				Sound = model[entry + 8],
				Size = model[entry + 9],
				TilesAddress = model.ReadPointer(entry + 12),
				PalettesAddress = model.ReadPointer(entry + 16)
			});
		}
		return results;
	}

	/// <summary>All three frames, as raw 4bpp tiles (row-major within each frame).</summary>
	public byte[] ReadTiles(DoorEntry entry)
	{
		if (entry.TilesAddress < 0 || entry.TilesAddress + entry.TilesLength > model.Count)
		{
			return null;
		}
		byte[] data = new byte[entry.TilesLength];
		Array.Copy(model.RawData, entry.TilesAddress, data, 0, data.Length);
		return data;
	}

	public void WriteTiles(DoorEntry entry, byte[] data)
	{
		if (entry.TilesAddress < 0 || entry.TilesAddress + data.Length > model.Count)
		{
			return;
		}
		ModelDelta token = tokenFactory();
		for (int i = 0; i < data.Length && i < entry.TilesLength; i++)
		{
			if (model[entry.TilesAddress + i] != data[i])
			{
				token.ChangeData(model, entry.TilesAddress + i, data[i]);
			}
		}
	}

	/// <summary>
	/// One frame of the door as a picture of palette indices, WidthTiles x HeightTiles tiles, with the tiles in the places the game draws them
	/// (see <see cref="M:HavenSoft.HexManiac.Core.Models.Map.DoorEntry.TilePosition(System.Int32)" />). Returns a blank picture if the door's tiles are out of range.
	/// </summary>
	public int[,] ReadFramePixels(DoorEntry entry, int frame)
	{
		int[,] pixels = new int[entry.WidthTiles * 8, entry.HeightTiles * 8];
		if (entry.TilesAddress < 0 || entry.TilesAddress + entry.TilesLength > model.Count || frame < 0 || frame >= 3)
		{
			return pixels;
		}
		for (int t = 0; t < entry.TilesPerFrame; t++)
		{
			(int x, int y) tuple = entry.TilePosition(t);
			int tileX = tuple.x;
			int tileY = tuple.y;
			int start = entry.TilesAddress + (frame * entry.TilesPerFrame + t) * 32;
			for (int y = 0; y < 8; y++)
			{
				for (int x = 0; x < 8; x++)
				{
					byte b = model[start + y * 4 + x / 2];
					pixels[tileX * 8 + x, tileY * 8 + y] = ((x % 2 == 0) ? (b & 0xF) : (b >> 4));
				}
			}
		}
		return pixels;
	}

	/// <summary>Write an edited picture (the shape ReadFramePixels returned) back into the frame's tiles. Only the bytes that changed are written.</summary>
	public void WriteFramePixels(ModelDelta token, DoorEntry entry, int frame, int[,] pixels)
	{
		if (entry.TilesAddress < 0 || entry.TilesAddress + entry.TilesLength > model.Count || frame < 0 || frame >= 3 || pixels.GetLength(0) != entry.WidthTiles * 8 || pixels.GetLength(1) != entry.HeightTiles * 8)
		{
			return;
		}
		for (int t = 0; t < entry.TilesPerFrame; t++)
		{
			(int x, int y) tuple = entry.TilePosition(t);
			int tileX = tuple.x;
			int tileY = tuple.y;
			int start = entry.TilesAddress + (frame * entry.TilesPerFrame + t) * 32;
			for (int y = 0; y < 8; y++)
			{
				for (int x = 0; x < 8; x += 2)
				{
					byte value = (byte)((pixels[tileX * 8 + x, tileY * 8 + y] & 0xF) | ((pixels[tileX * 8 + x + 1, tileY * 8 + y] & 0xF) << 4));
					if (model[start + y * 4 + x / 2] != value)
					{
						token.ChangeData(model, start + y * 4 + x / 2, value);
					}
				}
			}
		}
	}

	/// <summary>Which of the tileset's 16 palettes each tile of a frame uses.</summary>
	public int[] ReadPaletteIndices(DoorEntry entry)
	{
		int[] result = new int[entry.TilesPerFrame];
		if (entry.PalettesAddress < 0 || entry.PalettesAddress + result.Length > model.Count)
		{
			return result;
		}
		for (int i = 0; i < result.Length; i++)
		{
			result[i] = model[entry.PalettesAddress + i] & 0xF;
		}
		return result;
	}

	public void WritePaletteIndices(DoorEntry entry, int palette)
	{
		if (entry.PalettesAddress >= 0 && entry.PalettesAddress + entry.TilesPerFrame <= model.Count)
		{
			ModelDelta token = tokenFactory();
			for (int i = 0; i < entry.TilesPerFrame; i++)
			{
				token.ChangeData(model, entry.PalettesAddress + i, (byte)(palette & 0xF));
			}
		}
	}

	/// <summary>
	/// The shape the door's tiles are registered with: two tiles wide, and tall enough for all the tiles of all three frames.
	/// That is the order the tiles are stored in (see <see cref="M:HavenSoft.HexManiac.Core.Models.Map.DoorEntry.TilePosition(System.Int32)" /> for how a frame is laid out when it is shown as a picture).
	/// </summary>
	public static SpriteFormat TilesFormat(DoorEntry entry)
	{
		return new SpriteFormat(4, 2, entry.TilesPerFrame / 2 * 3, "tileset/pal");
	}

	/// <summary>Make sure the door's tiles are registered as a sprite that knows its palette (the tileset's), so the image editor shows them in colour.</summary>
	public void EnsureTilesFormat(DoorEntry entry)
	{
		if (entry.TilesAddress < 0 || entry.TilesAddress + entry.TilesLength > model.Count)
		{
			return;
		}
		IFormattedRun existing = model.GetNextRun(entry.TilesAddress);
		SpriteFormat format = TilesFormat(entry);
		if (!(existing is ISpriteRun sprite) || sprite.Start != entry.TilesAddress || !(sprite.SpriteFormat.PaletteHint == "tileset/pal") || sprite.SpriteFormat.TileWidth != format.TileWidth || sprite.SpriteFormat.TileHeight != format.TileHeight || sprite.SpriteFormat.BitsPerPixel != 4 || sprite.PointerSources.Count <= 0)
		{
			ModelDelta token = tokenFactory();
			SortedSpan<int> sources = ((existing.Start == entry.TilesAddress && existing.PointerSources != null) ? existing.PointerSources : SortedSpan<int>.None);
			sources = sources.Add1(entry.EntryAddress + 12);
			if (existing.Start != entry.TilesAddress)
			{
				model.ClearFormat(token, entry.TilesAddress, entry.TilesLength);
			}
			else if (existing.Length < entry.TilesLength)
			{
				model.ClearFormat(token, entry.TilesAddress + existing.Length, entry.TilesLength - existing.Length);
			}
			model.ObserveRunWritten(token, new SpriteRun(model, entry.TilesAddress, format, sources));
		}
	}

	/// <summary>
	/// Does this metatile behavior make the game play a door animation? True or false if the ROM's behavior names say, null if they can't be read.
	/// The game only animates blocks with the ANIMATED_DOOR behavior (and the Petalburg gym door).
	/// </summary>
	public static bool? IsDoorBehavior(IDataModel model, int behavior)
	{
		if (behavior < 0 || !model.TryGetList("MapAttributeBehaviors", out ValidationList list) || behavior >= list.Count)
		{
			return null;
		}
		if (list[behavior] == null)
		{
			return false;
		}
		string name = list[behavior].ToUpperInvariant().Replace(" ", "_");
		if (name.StartsWith("MB_"))
		{
			name = name.Substring(3);
		}
		return name == "ANIMATED_DOOR" || name == "PETALBURG_GYM_DOOR";
	}

	public static string BehaviorName(IDataModel model, int behavior)
	{
		if (behavior >= 0 && model.TryGetList("MapAttributeBehaviors", out ValidationList list) && behavior < list.Count && list[behavior] != null)
		{
			return list[behavior];
		}
		return behavior.ToString();
	}

	public void SetSound(DoorEntry entry, int sound)
	{
		tokenFactory().ChangeData(model, entry.EntryAddress + 8, (byte)sound.LimitToRange(0, 2));
	}

	public void SetMetatile(DoorEntry entry, int metatile)
	{
		model.WriteMultiByteValue(entry.EntryAddress, 2, tokenFactory(), metatile.LimitToRange(0, 1023));
	}

	/// <summary>
	/// Add a door whose frames start as copies of the given tiles (or blank when null), and return it.
	/// </summary>
	public DoorEntry AddDoor(int tilesetAddress, int metatile, int size, int sound, int palette, byte[] initialTiles = null)
	{
		ModelDelta token = tokenFactory();
		ITableRun table = Table;
		if (table == null)
		{
			throw new InvalidOperationException("This ROM has no data.maps.doors table.");
		}
		size = size.LimitToRange(0, 3);
		int num = DoorEntry.WidthTilesFor(size);
		int height = DoorEntry.HeightTilesFor(size);
		int tilesPerFrame = num * height;
		int tilesLength = tilesPerFrame * 32 * 3;
		SpriteFormat tilesFormat = new SpriteFormat(4, 2, tilesPerFrame / 2 * 3, "tileset/pal");
		int index = TerminatorIndex(table);
		table = model.RelocateForExpansion(token, table, table.Length + table.ElementLength);
		table = table.Append(token, 1);
		model.ObserveRunWritten(token, table);
		for (int i = table.ElementCount - 1; i > index; i--)
		{
			MoveEntry(token, table, i - 1, i);
		}
		int entry = table.Start + table.ElementLength * index;
		for (int b = 0; b < table.ElementLength; b++)
		{
			token.ChangeData(model, entry + b, 0);
		}
		int palettesAddress = model.FindFreeSpace(model.FreeSpaceStart, tilesPerFrame + 4);
		if (palettesAddress < 0)
		{
			palettesAddress = model.Count;
			model.ExpandData(token, model.Count + tilesPerFrame + 16);
		}
		for (int j = 0; j < tilesPerFrame; j++)
		{
			token.ChangeData(model, palettesAddress + j, (byte)(palette & 0xF));
		}
		for (int k = tilesPerFrame; k < (tilesPerFrame + 3) / 4 * 4; k++)
		{
			token.ChangeData(model, palettesAddress + k, 0);
		}
		model.ObserveRunWritten(token, new NoInfoRun(palettesAddress, SortedSpan.One(entry + 16)));
		int tilesAddress = model.FindFreeSpace(model.FreeSpaceStart, tilesLength);
		if (tilesAddress < 0)
		{
			tilesAddress = model.Count;
			model.ExpandData(token, model.Count + tilesLength + 16);
		}
		for (int l = 0; l < tilesLength; l++)
		{
			token.ChangeData(model, tilesAddress + l, (byte)((initialTiles != null && l < initialTiles.Length) ? initialTiles[l] : 0));
		}
		model.ObserveRunWritten(token, new SpriteRun(model, tilesAddress, tilesFormat, SortedSpan.One(entry + 12)));
		model.WriteMultiByteValue(entry, 2, token, metatile.LimitToRange(0, 1023));
		model.WriteMultiByteValue(entry + 2, 2, token, 0);
		model.WritePointer(token, entry + 4, tilesetAddress);
		token.ChangeData(model, entry + 8, (byte)sound.LimitToRange(0, 2));
		token.ChangeData(model, entry + 9, (byte)size);
		model.WriteMultiByteValue(entry + 10, 2, token, 0);
		ModelArrayElement modelArrayElement = new ModelArrayElement(model, table.Start, index, tokenFactory, table);
		modelArrayElement.SetAddress("tileset", tilesetAddress);
		modelArrayElement.SetAddress("palettes", palettesAddress);
		modelArrayElement.SetAddress("tiles", tilesAddress, writeDestinationFormat: false);
		if (!(model.GetNextRun(tilesAddress) is ISpriteRun))
		{
			model.ObserveRunWritten(token, new SpriteRun(model, tilesAddress, tilesFormat, SortedSpan.One(entry + 12)));
		}
		return ReadEntries()[index];
	}

	public void RemoveDoor(int index)
	{
		ModelDelta token = tokenFactory();
		ITableRun table = Table;
		if (table != null && index >= 0 && index < table.ElementCount)
		{
			IReadOnlyList<DoorEntry> entries = ReadEntries();
			DoorEntry entry = entries[index];
			if (entry.TilesAddress >= 0 && entry.TilesAddress + entry.TilesLength <= model.Count && Enumerable.Count(entries, (DoorEntry e) => e.TilesAddress == entry.TilesAddress) == 1)
			{
				model.ClearPointer(token, entry.EntryAddress + 12, entry.TilesAddress);
				model.ClearFormatAndData(token, entry.TilesAddress, entry.TilesLength);
			}
			if (entry.PalettesAddress >= 0 && entry.PalettesAddress + entry.TilesPerFrame <= model.Count && Enumerable.Count(entries, (DoorEntry e) => e.PalettesAddress == entry.PalettesAddress) == 1)
			{
				model.ClearPointer(token, entry.EntryAddress + 16, entry.PalettesAddress);
				model.ClearFormatAndData(token, entry.PalettesAddress, entry.TilesPerFrame);
			}
			for (int i = index + 1; i < table.ElementCount; i++)
			{
				MoveEntry(token, table, i, i - 1);
			}
			ITableRun shorter = table.Append(token, -1);
			model.ObserveRunWritten(token, shorter);
		}
	}

	/// <summary>The index of the first entry with no tiles (the game stops reading there), or the element count if there is none.</summary>
	public int TerminatorIndex(ITableRun table)
	{
		for (int i = 0; i < table.ElementCount; i++)
		{
			int tiles = model.ReadPointer(table.Start + table.ElementLength * i + 12);
			if (tiles < 0 || tiles >= model.Count)
			{
				return i;
			}
		}
		return table.ElementCount;
	}

	/// <summary>Copy one entry over another, keeping the pointer bookkeeping straight.</summary>
	private void MoveEntry(ModelDelta token, ITableRun table, int fromIndex, int toIndex)
	{
		int from = table.Start + table.ElementLength * fromIndex;
		int to = table.Start + table.ElementLength * toIndex;
		int[] pointers = new int[3] { 4, 12, 16 }.Select((int num2) => model.ReadPointer(from + num2)).ToArray();
		int[] array = new int[3] { 4, 12, 16 };
		foreach (int offset in array)
		{
			model.ClearPointer(token, from + offset, model.ReadPointer(from + offset));
		}
		array = new int[3] { 4, 12, 16 };
		foreach (int offset2 in array)
		{
			model.ClearPointer(token, to + offset2, model.ReadPointer(to + offset2));
		}
		for (int b = 0; b < table.ElementLength; b++)
		{
			if (b == 4 || b == 12 || b == 16)
			{
				b += 3;
			}
			else
			{
				token.ChangeData(model, to + b, model[from + b]);
			}
		}
		model.WritePointer(token, to + 4, pointers[0]);
		model.WritePointer(token, to + 12, pointers[1]);
		model.WritePointer(token, to + 16, pointers[2]);
	}
}
