using System;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class CanPatchEventArgs : EventArgs
{
	public Direction Direction { get; }

	public PatchType PatchType { get; }

	public bool Result { get; set; }

	public CanPatchEventArgs(Direction d, PatchType p)
	{
		Direction = d;
		PatchType = p;
	}
}
