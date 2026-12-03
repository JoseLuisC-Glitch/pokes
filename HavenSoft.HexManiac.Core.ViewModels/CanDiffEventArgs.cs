using System;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class CanDiffEventArgs : EventArgs
{
	public Direction Direction { get; }

	public bool Result { get; set; }

	public CanDiffEventArgs(Direction d)
	{
		Direction = d;
	}
}
