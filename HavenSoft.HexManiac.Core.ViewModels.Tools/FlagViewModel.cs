namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class FlagViewModel : ViewModelCore
{
	private string name;

	private bool isSet;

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

	public bool IsSet
	{
		get
		{
			return isSet;
		}
		set
		{
			Set(ref isSet, value, "IsSet");
		}
	}

	public FlagViewModel(string name)
	{
		string text = (Name = name);
		bool flag = (IsSet = true);
	}
}
