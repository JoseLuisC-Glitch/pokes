namespace HavenSoft.HexManiac.Core.Models.Map;

/// <summary>How the tileset's own picture of the tiles an animation covers compares with the animation's first frame.</summary>
public enum FirstFrameState
{
	/// <summary>The frame or the tileset graphics can't be read.</summary>
	Unknown,
	/// <summary>The tileset shows the first frame: the map editor's tile picker and the game (before the first tick) show the same thing.</summary>
	InSync,
	/// <summary>Every one of the tileset's tiles in that range is blank, so the animation can't be seen in the tileset (nothing to pick in the block editor).</summary>
	TilesetBlank,
	/// <summary>The tileset has a different picture there.</summary>
	Different
}
