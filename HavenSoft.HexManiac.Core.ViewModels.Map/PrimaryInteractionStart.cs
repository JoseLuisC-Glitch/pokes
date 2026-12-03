using System;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

[Flags]
public enum PrimaryInteractionStart
{
	None = 0,
	Click = 1,
	DoubleClick = 2,
	ControlClick = 4,
	ShiftClick = 8
}
