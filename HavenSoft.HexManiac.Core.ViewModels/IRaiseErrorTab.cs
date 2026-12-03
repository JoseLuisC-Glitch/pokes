using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels;

public interface IRaiseErrorTab : ITabContent, INotifyPropertyChanged
{
	void RaiseError(string message);
}
