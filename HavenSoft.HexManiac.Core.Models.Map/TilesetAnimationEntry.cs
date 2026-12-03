namespace HavenSoft.HexManiac.Core.Models.Map;

/// <summary>
/// One animated group of tiles: 'tiles' consecutive tiles starting at 'tileOffset' are replaced every (1 shl timer) frames with the next frame's graphics.
/// </summary>
public class TilesetAnimationEntry
{
	public int Index { get; init; }

	public int FirstTile { get; init; }

	public int TileCount { get; init; }

	public int FrameCount { get; init; }

	public int Timer { get; init; }

	public int FramesAddress { get; init; }

	public int EntryAddress { get; init; }

	public int FrameDelay => 1 << Timer;

	/// <summary>True for the game's own (code driven) animations: water, flowers... Their speed and frame count are fixed by the game code, but their frames can be edited.</summary>
	public bool IsBuiltIn { get; init; }

	public string Name { get; init; }

	/// <summary>How many frames this animation is ahead by (the second steam plume of Lavaridge runs 2 frames ahead of the first).</summary>
	public int Phase { get; init; }
}
