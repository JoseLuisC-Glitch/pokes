using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels;

public interface IRaiseMessageTab : ITabContent, INotifyPropertyChanged
{
	void RaiseMessage(string message);
}
