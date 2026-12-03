using System;
using HavenSoft.HexManiac.Core.Models.Map;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>The one place the Intro Manager asks about the new game spawn: the CUBE table if the ROM has it, otherwise the code of Emerald.</summary>
public static class NewGameSpawn
{
	public static NewGameSpawnKind Kind(IDataModel model)
	{
		if (CubeNewGameSpawnTable.IsAvailable(model))
		{
			return NewGameSpawnKind.CubeTable;
		}
		if (EmeraldSpawnPatch.Find(model) == null)
		{
			return NewGameSpawnKind.None;
		}
		return NewGameSpawnKind.CodePatch;
	}

	public static CubeNewGameSpawn Read(IDataModel model)
	{
		return Kind(model) switch
		{
			NewGameSpawnKind.CubeTable => CubeNewGameSpawnTable.Read(model), 
			NewGameSpawnKind.CodePatch => EmeraldSpawnPatch.Read(model), 
			_ => null, 
		};
	}

	/// <summary>Writes the spawn (the caller closes the undo step). Returns false, changing nothing, if the ROM has no way to hold it.</summary>
	public static bool Write(IDataModel model, ModelDelta token, CubeNewGameSpawn spawn)
	{
		return Kind(model) switch
		{
			NewGameSpawnKind.CubeTable => CubeNewGameSpawnTable.Write(model, token, spawn), 
			NewGameSpawnKind.CodePatch => EmeraldSpawnPatch.Write(model, token, spawn), 
			_ => false, 
		};
	}

	/// <summary>Where the data of the spawn is, for the 'Show in the main tab' button, or -1.</summary>
	public static int Address(IDataModel model)
	{
		return Kind(model) switch
		{
			NewGameSpawnKind.CubeTable => CubeNewGameSpawnTable.Find(model), 
			NewGameSpawnKind.CodePatch => EmeraldSpawnPatch.Find(model)?.Warp ?? (-1), 
			_ => -1, 
		};
	}

	/// <summary>False if the spawn is shown but this ROM's code can't be rewritten (an Emerald hack whose start code was changed more than the position).</summary>
	public static bool CanWrite(IDataModel model)
	{
		return Kind(model) switch
		{
			NewGameSpawnKind.CubeTable => true, 
			NewGameSpawnKind.CodePatch => EmeraldSpawnPatch.CanWrite(model), 
			_ => false, 
		};
	}

	/// <summary>FireRed and LeafGreen: no truck, the game starts in the player's room.</summary>
	public static bool HasTruck(IDataModel model)
	{
		if (Kind(model) == NewGameSpawnKind.CodePatch)
		{
			return !EmeraldSpawnPatch.IsSimple(model);
		}
		return true;
	}

	/// <summary>What 'Back to the original' writes: the truck of Emerald and CUBE, the room of FireRed and LeafGreen (4.1 at 6,6).</summary>
	public static CubeNewGameSpawn Original(IDataModel model)
	{
		if (!HasTruck(model))
		{
			return new CubeNewGameSpawn(4, 1, 6, 6, ShakeTruck: true);
		}
		return CubeNewGameSpawn.Original;
	}

	/// <summary>The tile that the game uses for X and Y of -1, -1: the middle of the map. Null if the map's size can't be read.</summary>
	public static (int x, int y)? CenterOf(IDataModel model, int group, int map)
	{
		try
		{
			LayoutModel layout = AllMapsModel.Create(model)[group]?[map]?.Layout;
			if (layout == null || layout.Width <= 0 || layout.Height <= 0)
			{
				return null;
			}
			return (layout.Width / 2, layout.Height / 2);
		}
		catch (Exception)
		{
			return null;
		}
	}
}
