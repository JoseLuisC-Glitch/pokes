using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>One dot of the frame row of an image editor that shows the frames of an animation.</summary>
public class FrameOptionViewModel : SelectionViewModel
{
	private string description;

	/// <summary>What the tooltip of the dot says, for example "Frame 2 (the same picture as frame 1)". The name is just the frame number.</summary>
	public string Description
	{
		get
		{
			return description;
		}
		set
		{
			Set(ref description, value, "Description");
		}
	}
}
