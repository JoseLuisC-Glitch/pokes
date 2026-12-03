using System;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public record JumpMapInfo(int Group, int Map, string Name, Action<ChangeMapEventArgs> JumpAction) : MapInfo(Group, Map, Name)
{
	public void GotoMap()
	{
		JumpAction(new ChangeMapEventArgs(Group, Map));
	}
}
