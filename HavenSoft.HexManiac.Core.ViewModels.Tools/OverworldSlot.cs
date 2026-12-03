using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

/// <summary>
/// One overworld sprite slot as the table tool shows it: a row of the graphics-info table (graphics.overworld.sprites and friends)
/// whose 'sprites' pointer leads to a frame list (<see cref="T:HavenSoft.HexManiac.Core.Models.Runs.OverworldSpriteListRun" />), and whose 'paletteid' names a row of the overworld palette table.
/// Slots can share data: the 636 spare slots of CUBE all point at the same frames and the same palette as the Pikachu until the user gives them their own.
/// </summary>
public class OverworldSlot
{
	public const int NoPaletteTag = 4607;

	public IDataModel Model { get; set; }

	/// <summary>The address of the 'sprites' pointer inside the graphics-info row.</summary>
	public int SourceAddress { get; set; }

	public ITableRun InfoTable { get; set; }

	public int InfoIndex { get; set; }

	public ArrayRunPointerSegment ListSegment { get; set; }

	public string PaletteIdField { get; set; }

	public int PaletteIdAddress { get; set; }

	public int PaletteId { get; set; }

	public OverworldSpriteListRun List { get; set; }

	/// <summary>The overworld palette table, or null when this slot's palette is not stored in it (then a new palette can't be added).</summary>
	public ITableRun PaletteTable { get; set; }

	public string PaletteKeyField { get; set; }

	/// <summary>The row's reflection palette tag (0x11FF means none: the game makes the reflection from the sprite's own colors), or -1 if the table has no such field.</summary>
	public int ReflectionTag { get; set; } = -1;

	/// <summary>How many other graphics-info rows point at the same frame list.</summary>
	public int OtherRowsOnList { get; set; }

	/// <summary>True when some frame of the list is also pointed at from somewhere outside the list.</summary>
	public bool FramesUsedElsewhere { get; set; }

	/// <summary>How many other graphics-info rows use the same palette id.</summary>
	public int OtherRowsOnPalette { get; set; }

	public bool SharesPictures
	{
		get
		{
			if (OtherRowsOnList <= 0)
			{
				return FramesUsedElsewhere;
			}
			return true;
		}
	}

	public bool SharesPalette => OtherRowsOnPalette > 0;

	public bool CanCreatePalette => PaletteTable != null;

	/// <summary>Is there anything another sprite could lose by importing into this slot the usual way?</summary>
	public bool NeedsChoice
	{
		get
		{
			if (!SharesPictures)
			{
				if (SharesPalette)
				{
					return CanCreatePalette;
				}
				return false;
			}
			return true;
		}
	}
}
