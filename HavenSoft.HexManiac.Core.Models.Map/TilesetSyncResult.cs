namespace HavenSoft.HexManiac.Core.Models.Map;

/// <summary>What <see cref="M:HavenSoft.HexManiac.Core.Models.Map.TilesetAnimations.ShowFirstFrameInTileset(HavenSoft.HexManiac.Core.Models.ModelDelta,System.Int32,HavenSoft.HexManiac.Core.Models.Map.TilesetAnimationEntry)" /> did.</summary>
/// <param name="ChangedTiles">How many tiles of the tileset now have a different picture.</param>
/// <param name="SkippedTiles">How many tiles could not be written (past what the tileset can hold, or past the end of a tileset that is not compressed).</param>
/// <param name="Failed">True if the tileset's graphics could not be read or written at all.</param>
public record TilesetSyncResult(int ChangedTiles, int SkippedTiles, bool Failed);
