namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class EventSelector : ViewModelCore
{
	private bool isSelected;

	private int index;

	public bool IsSelected
	{
		get
		{
			return isSelected;
		}
		set
		{
			Set(ref isSelected, value, "IsSelected");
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

	public void Select()
	{
		IsSelected = true;
	}
}
