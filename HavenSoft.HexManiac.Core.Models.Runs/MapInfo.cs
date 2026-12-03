using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public record MapInfo(int Group, int Map, string Name) : INotifyPropertyChanged
{
	event PropertyChangedEventHandler? INotifyPropertyChanged.PropertyChanged
	{
		add
		{
		}
		remove
		{
		}
	}
}
