namespace HavenSoft.HexManiac.Core.Models;

/// <summary>One entry of the overworld sprite table (graphics.overworld.sprites): what decides which reflection palette it gets.</summary>
public class ReflectionSprite
{
	public int Index { get; }

	public string Name { get; }

	/// <summary>The tag of its own palette (paletteid).</summary>
	public int Tag { get; }

	/// <summary>The palette slot: 0 is the player, 2 to 5 the four NPC palettes, 10 the special palette.</summary>
	public int Slot { get; }

	/// <summary>The second tag of the graphics info (the palette for a high bridge in the unedited games, 'reflectionPaletteTag' in the expansion), or -1.</summary>
	public int SecondTag { get; }

	/// <summary>The address of its graphics info.</summary>
	public int InfoAddress { get; }

	/// <summary>The stored palette that gives its water and ice reflection (an entry of the palette table), or -1 if it has none of its own (it reuses its own colours).</summary>
	public int ReflectionTag { get; internal set; } = -1;

	/// <summary>The stored palette for standing on a high bridge, or -1.</summary>
	public int BridgeTag { get; internal set; } = -1;

	internal ReflectionSprite(int index, string name, int tag, int slot, int secondTag, int infoAddress)
	{
		Index = index;
		Name = name;
		Tag = tag;
		Slot = slot;
		SecondTag = secondTag;
		InfoAddress = infoAddress;
	}
}
