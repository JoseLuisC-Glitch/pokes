using System.Collections.Specialized;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
///  exactly replaces a ViewPort, except that it also has a known parent view
/// </summary>
public class ChildViewPort : ViewPort, IChildViewPort, IViewPort, ITabContent, INotifyPropertyChanged, INotifyCollectionChanged
{
	public IViewPort Parent { get; }

	public ChildViewPort(IViewPort viewPort, IWorkDispatcher dispatcher, Singletons singletons)
		: base(viewPort.FileName, viewPort.Model, dispatcher, singletons, null, null, null, viewPort.ChangeHistory)
	{
		ScrollRegion.DeferHeader();
		Parent = viewPort;
		Width = Parent.Width;
		viewPort.Model.ReferenceCount--;
	}

	public void RefreshHeaders()
	{
		ScrollRegion.UpdateDeferedHeader();
	}
}
