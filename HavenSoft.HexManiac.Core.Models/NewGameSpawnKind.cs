namespace HavenSoft.HexManiac.Core.Models;

/// <summary>How a ROM can say where a new game starts.</summary>
public enum NewGameSpawnKind
{
	/// <summary>Nothing was found: the card can't change anything.</summary>
	None,
	/// <summary>CUBE: a small table that the game reads (<see cref="T:HavenSoft.HexManiac.Core.Models.CubeNewGameSpawnTable" />). It also says whether the truck shakes.</summary>
	CubeTable,
	/// <summary>Emerald and the games made from it: the game's own start code is changed (<see cref="T:HavenSoft.HexManiac.Core.Models.EmeraldSpawnPatch" />).</summary>
	CodePatch
}
