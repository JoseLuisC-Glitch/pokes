namespace HavenSoft.HexManiac.Core.Models;

/// <summary>Where the player appears after the new game speech (gCubeNewGameSpawn of CUBE). The truck is map 25-40 at -1,-1.</summary>
public record CubeNewGameSpawn(int MapGroup, int MapNum, int X, int Y, bool ShakeTruck)
{
	public static CubeNewGameSpawn Original { get; } = new CubeNewGameSpawn(25, 40, -1, -1, ShakeTruck: true);

	public bool IsTruck
	{
		get
		{
			if (MapGroup == 25)
			{
				return MapNum == 40;
			}
			return false;
		}
	}

	public const int TruckGroup = 25;

	public const int TruckMap = 40;
}
