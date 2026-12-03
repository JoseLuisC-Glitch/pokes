using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Everything the 'Reflection Palettes' editor needs to know about a ROM, found through its metadata: the overworld palette table, the overworld sprite table, and (in the unedited games) the two tables
/// that pair a sprite's palette with its reflection palette. Nothing is hard-coded to an address. Reading is done once per version of the data (see <see cref="M:HavenSoft.HexManiac.Core.Models.ReflectionCatalog.Get(HavenSoft.HexManiac.Core.Models.IDataModel)" />).
/// </summary>
public class ReflectionCatalog
{
	private const string CacheKey = "reflection-catalog";

	/// <summary>The unedited games pair a palette with its reflection in two tables: for the player's palettes (slot 0) and for the 'special' palettes (slot 10).</summary>
	public const string PlayerPairsTable = "graphics.overworld.reflection.palettes.player";

	public const string SpecialPairsTable = "graphics.overworld.reflection.palettes.slot10";

	/// <summary>The expansion's list of which tag goes into which palette slot (one list per kind of map).</summary>
	public const string TagSetsTable = "graphics.overworld.reflection.tagsets";

	/// <summary>A metadata list with the single word 'filtered' says that the ROM's game computes its reflections. 'stored' says it loads the palettes.</summary>
	public const string ModeListName = "reflectionmode";

	public const int PlayerSlot = 0;

	public const int FirstNpcSlot = 2;

	public const int LastNpcSlot = 5;

	public const int SpecialSlot = 10;

	private readonly IDataModel model;

	private readonly List<(int index, int tag, int pointerAddress, int address)> rows = new List<(int, int, int, int)>();

	private readonly Dictionary<int, int> rowOfTag = new Dictionary<int, int>();

	private readonly List<ReflectionSprite> sprites = new List<ReflectionSprite>();

	private readonly List<ReflectionPalette> stored = new List<ReflectionPalette>();

	private readonly List<ReflectionPalette> computed = new List<ReflectionPalette>();

	public ReflectionMode Mode { get; private set; }

	public IReadOnlyList<ReflectionSprite> Sprites => sprites;

	/// <summary>The stored palettes that are reflections, in the order of the overworld palette table.</summary>
	public IReadOnlyList<ReflectionPalette> Stored => stored;

	/// <summary>The colour rules of a game that computes its reflections (empty for a game that loads palettes).</summary>
	public IReadOnlyList<ReflectionPalette> Computed => computed;

	public int PaletteRowCount => rows.Count;

	public bool HasPairTables { get; private set; }

	private ReflectionCatalog(IDataModel model)
	{
		this.model = model;
	}

	/// <summary>The catalog for the current data of the model (read again after the data changes).</summary>
	public static ReflectionCatalog Get(IDataModel model)
	{
		return model.CurrentCacheScope.GetOrAdd("reflection-catalog", () => Build(model));
	}

	/// <summary>
	/// Cheap test used by the menu: the ROM has an overworld palette table and an overworld sprite table, and either the tables that pair the palettes
	/// or at least one palette that is named as a reflection. (Nothing is read from the sprites.)
	/// </summary>
	public static bool IsSupported(IDataModel model)
	{
		if (model == null)
		{
			return false;
		}
		try
		{
			ITableRun palettes = model.GetTable("graphics.overworld.palettes");
			if (palettes == null || model.GetTable("graphics.overworld.sprites") == null)
			{
				return false;
			}
			if (model.GetTable("graphics.overworld.reflection.palettes.player") != null || model.GetTable("graphics.overworld.reflection.palettes.slot10") != null)
			{
				return true;
			}
			int idOffset = OffsetOf(palettes, "id", 4);
			for (int i = 0; i < palettes.ElementCount; i++)
			{
				int tag = Read16(model, palettes.Start + i * palettes.ElementLength + idOffset);
				if (tag >= 0 && ObjectPaletteTags.IsReflectionName(ObjectPaletteTags.Name(model, tag)))
				{
					return true;
				}
			}
		}
		catch (Exception)
		{
			return false;
		}
		return false;
	}

	public static ReflectionCatalog Build(IDataModel model)
	{
		ReflectionCatalog catalog = new ReflectionCatalog(model);
		try
		{
			catalog.ReadPaletteTable();
			catalog.ReadSprites();
			catalog.Pair();
			catalog.FindPalettes();
		}
		catch (Exception)
		{
		}
		return catalog;
	}

	private static int OffsetOf(ITableRun table, string name, int fallback)
	{
		int offset = 0;
		foreach (ArrayRunElementSegment segment in table.ElementContent)
		{
			if (string.Equals(segment.Name, name, StringComparison.OrdinalIgnoreCase))
			{
				return offset;
			}
			offset += segment.Length;
		}
		return fallback;
	}

	private static int Read16(IDataModel model, int address)
	{
		if (address >= 0 && address + 2 <= model.Count)
		{
			return model.ReadMultiByteValue(address, 2);
		}
		return -1;
	}

	private void ReadPaletteTable()
	{
		ITableRun table = model.GetTable("graphics.overworld.palettes");
		if (table == null)
		{
			return;
		}
		int palOffset = OffsetOf(table, "pal", 0);
		int idOffset = OffsetOf(table, "id", 4);
		for (int i = 0; i < table.ElementCount; i++)
		{
			int start = table.Start + i * table.ElementLength;
			int tag = Read16(model, start + idOffset);
			if (tag >= 0)
			{
				int pointerAddress = start + palOffset;
				int address = ((pointerAddress + 4 <= model.Count) ? model.ReadPointer(pointerAddress) : (-1));
				rows.Add((i, tag, pointerAddress, address));
				if (!rowOfTag.ContainsKey(tag))
				{
					rowOfTag[tag] = rows.Count - 1;
				}
			}
		}
	}

	private void ReadSprites()
	{
		ITableRun table = model.GetTable("graphics.overworld.sprites");
		if (table == null)
		{
			return;
		}
		IReadOnlyList<string> names = model.GetOptions("graphics.overworld.sprites");
		int tagOffset = 2;
		int secondOffset = 4;
		int infoOffset = 12;
		for (int i = 0; i < table.ElementCount; i++)
		{
			int pointer = model.ReadPointer(table.Start + i * table.ElementLength);
			if (pointer >= 0 && pointer < model.Count && model.GetNextRun(pointer) is ITableRun inner && inner.Start == pointer)
			{
				tagOffset = OffsetOf(inner, "paletteid", 2);
				secondOffset = OffsetOf(inner, "reflectionPaletteTag", OffsetOf(inner, "secondid", 4));
				infoOffset = OffsetOf(inner, "info", 12);
				break;
			}
		}
		for (int j = 0; j < table.ElementCount; j++)
		{
			int pointer2 = model.ReadPointer(table.Start + j * table.ElementLength);
			if (pointer2 >= 0 && pointer2 + infoOffset + 1 <= model.Count)
			{
				int tag = Read16(model, pointer2 + tagOffset);
				int second = Read16(model, pointer2 + secondOffset);
				if (tag >= 0)
				{
					int slot = model[pointer2 + infoOffset] & 0xF;
					string name = ((names != null && j < names.Count && !string.IsNullOrEmpty(names[j])) ? names[j] : (EmeraldOverworldNames.Name(model, j, table.ElementCount) ?? $"Sprite {j}"));
					sprites.Add(new ReflectionSprite(j, name, tag, slot, (second == 4607 || second == 65535) ? (-1) : second, pointer2));
				}
			}
		}
	}

	/// <summary>tag of a palette -&gt; tag of its reflection, from one of the pairing tables of the unedited games.</summary>
	private Dictionary<int, int> ReadPairs(string tableName)
	{
		Dictionary<int, int> result = new Dictionary<int, int>();
		ITableRun table = model.GetTable(tableName);
		if (table == null)
		{
			return result;
		}
		int tagOffset = OffsetOf(table, "normalPalette", 0);
		int pointerOffset = OffsetOf(table, "pointer", 4);
		for (int i = 0; i < table.ElementCount; i++)
		{
			int start = table.Start + i * table.ElementLength;
			int tag = Read16(model, start + tagOffset);
			int pointer = ((start + pointerOffset + 4 <= model.Count) ? model.ReadPointer(start + pointerOffset) : (-1));
			int reflection = Read16(model, pointer);
			if (tag >= 0 && reflection >= 0 && !result.ContainsKey(tag))
			{
				result[tag] = reflection;
			}
		}
		return result;
	}

	/// <summary>The reflection tag of each NPC palette slot (2 to 5) from the expansion's tag sets, or an empty list.</summary>
	private Dictionary<int, int> ReadNpcTagSet()
	{
		Dictionary<int, int> result = new Dictionary<int, int>();
		ITableRun table = model.GetTable("graphics.overworld.reflection.tagsets");
		if (table == null || table.ElementCount == 0)
		{
			return result;
		}
		int setAddress = model.ReadPointer(table.Start);
		if (setAddress < 0 || setAddress >= model.Count)
		{
			return result;
		}
		string[] names = new string[4] { "npc1Reflection", "npc2Reflection", "npc3Reflection", "npc4Reflection" };
		ITableRun inner = model.GetNextRun(setAddress) as ITableRun;
		for (int k = 0; k < 4; k++)
		{
			int offset = ((inner != null && inner.Start == setAddress) ? OffsetOf(inner, names[k], 2 * (6 + k)) : (2 * (6 + k)));
			int tag = Read16(model, setAddress + offset);
			if (tag >= 0)
			{
				result[2 + k] = tag;
			}
		}
		return result;
	}

	private bool ExistsInTable(int tag)
	{
		return rowOfTag.ContainsKey(tag);
	}

	private int PartnerByName(int tag)
	{
		string name = ObjectPaletteTags.Name(model, tag);
		if (name == null || ObjectPaletteTags.IsReflectionName(name))
		{
			return -1;
		}
		foreach (var row in rows)
		{
			string other = ObjectPaletteTags.Name(model, row.tag);
			if (other != null && string.Equals(other, name + " reflection", StringComparison.OrdinalIgnoreCase))
			{
				return row.tag;
			}
		}
		return -1;
	}

	private void Pair()
	{
		Dictionary<int, int> player = ReadPairs("graphics.overworld.reflection.palettes.player");
		Dictionary<int, int> special = ReadPairs("graphics.overworld.reflection.palettes.slot10");
		HasPairTables = player.Count + special.Count > 0;
		Dictionary<int, int> npcSlots = ReadNpcTagSet();
		string listMode = ((model.TryGetList("reflectionmode", out ValidationList modeList) && modeList != null && modeList.Count > 0) ? modeList[0] : null);
		if (listMode != null)
		{
			Mode = (listMode.Trim().Equals("filtered", StringComparison.OrdinalIgnoreCase) ? ReflectionMode.Computed : ReflectionMode.Stored);
		}
		else
		{
			Mode = ((!HasPairTables && model.GetTable("graphics.overworld.reflection.tagsets") != null) ? ReflectionMode.Computed : ReflectionMode.Stored);
		}
		foreach (ReflectionSprite sprite in sprites)
		{
			int reflection = -1;
			int s;
			int n;
			if (sprite.Slot == 0 && player.TryGetValue(sprite.Tag, out var p))
			{
				reflection = p;
			}
			else if (sprite.Slot == 10 && special.TryGetValue(sprite.Tag, out s))
			{
				reflection = s;
			}
			else if (sprite.Slot >= 2 && sprite.Slot <= 5 && npcSlots.TryGetValue(sprite.Slot, out n))
			{
				reflection = n;
			}
			else
			{
				reflection = PartnerByName(sprite.Tag);
				if (reflection < 0 && sprite.Slot >= 2 && sprite.Slot <= 5 && sprite.Tag >= 4355 && sprite.Tag <= 4358)
				{
					reflection = sprite.Tag + 4;
				}
			}
			if (reflection == sprite.Tag || !ExistsInTable(reflection))
			{
				reflection = -1;
			}
			sprite.ReflectionTag = reflection;
			sprite.BridgeTag = ((Mode == ReflectionMode.Stored && sprite.SecondTag >= 0 && sprite.SecondTag != sprite.Tag && ExistsInTable(sprite.SecondTag)) ? sprite.SecondTag : (-1));
		}
	}

	private void FindPalettes()
	{
		SortedSet<int> tags = new SortedSet<int>();
		foreach (ReflectionSprite sprite in sprites)
		{
			if (sprite.ReflectionTag >= 0)
			{
				tags.Add(sprite.ReflectionTag);
			}
			if (sprite.BridgeTag >= 0)
			{
				tags.Add(sprite.BridgeTag);
			}
		}
		foreach (var row in rows)
		{
			if (ObjectPaletteTags.IsReflectionName(ObjectPaletteTags.Name(model, row.tag)))
			{
				tags.Add(row.tag);
			}
		}
		foreach (var row2 in rows)
		{
			if (tags.Remove(row2.tag) && rowOfTag[row2.tag] == rows.IndexOf(row2))
			{
				string name = ObjectPaletteTags.Name(model, row2.tag) ?? $"Reflection palette {row2.tag:X4}";
				stored.Add(new ReflectionPalette($"tag:{row2.tag:X4}", ReflectionPaletteKind.Stored, row2.tag, name, row2.index, row2.pointerAddress, row2.address));
			}
		}
		if (Mode == ReflectionMode.Computed)
		{
			computed.Add(new ReflectionPalette("water", ReflectionPaletteKind.Water, -1, "Water and puddles", -1, -1, -1));
			computed.Add(new ReflectionPalette("ice", ReflectionPaletteKind.Ice, -1, "Ice", -1, -1, -1));
			computed.Add(new ReflectionPalette("bridge", ReflectionPaletteKind.Bridge, -1, "Under a high bridge", -1, -1, -1));
		}
	}

	/// <summary>The entry (stored or computed) with this key, or null.</summary>
	public ReflectionPalette Find(string key)
	{
		return stored.Concat(computed).FirstOrDefault((ReflectionPalette entry) => entry.Key == key);
	}

	/// <summary>The sprites that a stored palette is the reflection of (for a game that computes its reflections: the sprites it would be the reflection of).</summary>
	public IReadOnlyList<ReflectionSprite> SpritesFor(ReflectionPalette palette)
	{
		if (palette == null || !palette.IsStored)
		{
			return Array.Empty<ReflectionSprite>();
		}
		return sprites.Where((ReflectionSprite sprite) => sprite.ReflectionTag == palette.Tag || sprite.BridgeTag == palette.Tag).ToList();
	}

	/// <summary>
	/// One sprite for each palette that is drawn with a reflection (the player first), up to the limit: what the colour rules of a game that computes its reflections are shown on.
	/// </summary>
	public IReadOnlyList<ReflectionSprite> Examples(int limit = 24)
	{
		HashSet<int> seen = new HashSet<int>();
		List<ReflectionSprite> result = new List<ReflectionSprite>();
		foreach (ReflectionSprite sprite in from reflectionSprite in sprites
			orderby (reflectionSprite.Slot != 0) ? 1 : 0, reflectionSprite.Index
			select reflectionSprite)
		{
			if (sprite.Slot <= 10 && (sprite.ReflectionTag >= 0 || sprite.BridgeTag >= 0 || HasOwnPalette(sprite.Tag)) && HasOwnPalette(sprite.Tag) && seen.Add(sprite.Tag))
			{
				result.Add(sprite);
				if (result.Count >= limit)
				{
					break;
				}
			}
		}
		return result;
	}

	/// <summary>True if the overworld palette table has an entry with the tag.</summary>
	public bool HasOwnPalette(int tag)
	{
		return rowOfTag.ContainsKey(tag);
	}

	/// <summary>The address of the colours of the first entry with this tag (what the game finds), or -1.</summary>
	public int AddressOfTag(int tag)
	{
		if (!rowOfTag.TryGetValue(tag, out var row))
		{
			return -1;
		}
		return rows[row].address;
	}

	/// <summary>The address of the pointer to the colours of the first entry with this tag, or -1.</summary>
	public int PointerOfTag(int tag)
	{
		if (!rowOfTag.TryGetValue(tag, out var row))
		{
			return -1;
		}
		return rows[row].pointerAddress;
	}

	/// <summary>The 16 colours of the first palette-table entry with this tag, as a picture draws them. Null if it can't be read.</summary>
	public IReadOnlyList<short> ColorsOfTag(int tag)
	{
		return ReadColors(model, AddressOfTag(tag));
	}

	public IReadOnlyList<short> ColorsOf(ReflectionPalette palette)
	{
		if (palette != null && palette.Address >= 0)
		{
			return ReadColors(model, palette.Address);
		}
		return null;
	}

	/// <summary>16 colours at an address (a palette run if there is one, otherwise the raw bytes), as a picture draws them. Null if the address isn't readable.</summary>
	public static IReadOnlyList<short> ReadColors(IDataModel model, int address)
	{
		if (address < 0 || address + 32 > model.Count)
		{
			return null;
		}
		if (model.GetNextRun(address) is IPaletteRun run && run.Start == address && run.PaletteFormat.Bits == 4)
		{
			IReadOnlyList<short> colors = run.GetPalette(model, 0);
			if (colors != null && colors.Count == 16)
			{
				return colors;
			}
		}
		short[] raw = new short[16];
		for (int i = 0; i < 16; i++)
		{
			raw[i] = GbaColor.ToDisplay((ushort)model.ReadMultiByteValue(address + 2 * i, 2));
		}
		return raw;
	}
}
