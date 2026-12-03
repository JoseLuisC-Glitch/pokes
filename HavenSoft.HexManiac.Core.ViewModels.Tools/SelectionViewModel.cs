namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class SelectionViewModel : ViewModelCore
{
	private bool selected;

	private string name;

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

	public string Name
	{
		get
		{
			return name;
		}
		set
		{
			Set(ref name, value, "Name");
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
