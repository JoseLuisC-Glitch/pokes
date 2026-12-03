using System;
using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public interface IArrayElementViewModel : ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	string Theme { get; set; }

	bool Visible { get; set; }

	bool IsInError { get; }

	string ErrorText { get; }

	int ZIndex { get; }

	event EventHandler DataChanged;

	event EventHandler DataSelected;

	bool TryCopy(IArrayElementViewModel other);
}
