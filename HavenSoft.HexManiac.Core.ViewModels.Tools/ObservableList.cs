using System.Collections.Generic;
using System.Collections.Specialized;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class ObservableList<T> : List<T>, INotifyCollectionChanged
{
	public event NotifyCollectionChangedEventHandler? CollectionChanged;

	public ObservableList()
	{
	}

	public ObservableList(IEnumerable<T> items)
		: base(items)
	{
	}

	public void RaiseRefresh()
	{
		CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
	}
}
