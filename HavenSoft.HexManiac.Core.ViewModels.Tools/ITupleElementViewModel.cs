using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public interface ITupleElementViewModel : ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	string Name { get; }

	int BitOffset { get; }

	int BitLength { get; }

	int Start { get; }

	bool TryCopy(ITupleElementViewModel other);
}
