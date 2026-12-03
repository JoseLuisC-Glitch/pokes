using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public interface IMultiEnabledArrayElementViewModel : IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	string Name { get; set; }
}
