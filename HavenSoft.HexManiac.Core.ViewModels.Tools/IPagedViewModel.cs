using System.ComponentModel;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public interface IPagedViewModel : IStreamArrayElementViewModel, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	bool ShowPageControls { get; }

	int Pages { get; }

	int CurrentPage { get; set; }

	ICommand AddPage { get; }

	ICommand DeletePage { get; }

	bool CanMovePrevious { get; }

	bool CanMoveNext { get; }

	void MovePrevious();

	void MoveNext();
}
