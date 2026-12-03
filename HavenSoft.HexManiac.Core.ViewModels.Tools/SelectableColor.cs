using System.Diagnostics;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

[DebuggerDisplay("{Index}:{Color}")]
public class SelectableColor : ViewModelCore
{
	private bool selected;

	private short color;

	private int index;

	public bool Selected
	{
		get
		{
			return selected;
		}
		set
		{
			Set(ref selected, value, "Selected");
		}
	}

	public short Color
	{
		get
		{
			return color;
		}
		set
		{
			Set(ref color, value, "Color");
		}
	}

	public int Index
	{
		get
		{
			return index;
		}
		set
		{
			Set(ref index, value, "Index");
		}
	}
}
