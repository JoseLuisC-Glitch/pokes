using System;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public static class MapDirectionExtensions
{
	public static MapDirection Reverse(this MapDirection direction)
	{
		return direction switch
		{
			MapDirection.Up => MapDirection.Down, 
			MapDirection.Down => MapDirection.Up, 
			MapDirection.Left => MapDirection.Right, 
			MapDirection.Right => MapDirection.Left, 
			MapDirection.Dive => MapDirection.Emerge, 
			MapDirection.Emerge => MapDirection.Dive, 
			_ => throw new NotImplementedException(), 
		};
	}
}
