namespace HavenSoft.HexManiac.Core.Models;

/// <summary>One thing in the list of reflection palettes: a stored palette, or one of the colour rules the game applies by itself.</summary>
public class ReflectionPalette
{
	/// <summary>Identifies the entry even when the data around it moves: "tag:1101" for a stored palette, "water" / "ice" / "bridge" for the others.</summary>
	public string Key { get; }

	public ReflectionPaletteKind Kind { get; }

	/// <summary>The tag in the overworld palette table, or -1 for something the game computes.</summary>
	public int Tag { get; }

	public string Name { get; }

	/// <summary>Which row of the overworld palette table it is (-1 for the computed ones).</summary>
	public int RowIndex { get; }

	/// <summary>The address of the pointer to the colours (the 'pal' cell of its row), or -1.</summary>
	public int PointerAddress { get; }

	/// <summary>The address of the 16 colours, or -1.</summary>
	public int Address { get; }

	public bool IsStored => Kind == ReflectionPaletteKind.Stored;

	internal ReflectionPalette(string key, ReflectionPaletteKind kind, int tag, string name, int rowIndex, int pointerAddress, int address)
	{
		Key = key;
		Kind = kind;
		Tag = tag;
		Name = name;
		RowIndex = rowIndex;
		PointerAddress = pointerAddress;
		Address = address;
	}
}
