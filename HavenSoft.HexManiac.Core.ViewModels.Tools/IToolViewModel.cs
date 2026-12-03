using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public interface IToolViewModel : INotifyPropertyChanged
{
	string Name { get; }

	void DataForCurrentRunChanged();
}
