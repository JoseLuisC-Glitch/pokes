using System;
using System.ComponentModel;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public interface IStreamArrayElementViewModel : IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	SplitterArrayElementViewModel Parent { get; set; }

	bool ShowContent { get; }

	int UsageCount { get; }

	bool CanRepoint { get; }

	ICommand Repoint { get; }

	bool CanRepointAll { get; }

	ICommand RepointAll { get; }

	bool CanCreateNew { get; }

	ICommand CreateNew { get; }

	event EventHandler<(int originalStart, int newStart)> DataMoved;
}
