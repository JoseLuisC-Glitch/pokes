using System.Collections.Specialized;
using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels;

public interface IChildViewPort : IViewPort, ITabContent, INotifyPropertyChanged, INotifyCollectionChanged
{
	int PreferredWidth { get; set; }

	IViewPort Parent { get; }

	void RefreshHeaders();
}
