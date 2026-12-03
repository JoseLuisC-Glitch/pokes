using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class StubTool : IToolViewModel, INotifyPropertyChanged
{
	public string Name { get; }

	event PropertyChangedEventHandler INotifyPropertyChanged.PropertyChanged
	{
		add
		{
		}
		remove
		{
		}
	}

	public StubTool(string name)
	{
		Name = name;
	}

	public void DataForCurrentRunChanged()
	{
	}
}
