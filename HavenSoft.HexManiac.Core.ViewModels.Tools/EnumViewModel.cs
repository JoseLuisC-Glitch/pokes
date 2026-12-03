using System.Collections.ObjectModel;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class EnumViewModel : ViewModelCore
{
	private int choice;

	public ObservableCollection<string> Options { get; } = new ObservableCollection<string>();

	public int Choice
	{
		get
		{
			return choice;
		}
		set
		{
			Set(ref choice, value, "Choice");
		}
	}

	public EnumViewModel(params string[] options)
	{
		foreach (string option in options)
		{
			Options.Add(option);
		}
	}
}
