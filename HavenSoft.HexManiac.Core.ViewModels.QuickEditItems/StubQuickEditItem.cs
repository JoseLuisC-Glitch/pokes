using System;
using System.Threading.Tasks;
using HavenSoft.AutoImplement.Delegation;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

public class StubQuickEditItem : IQuickEditItem
{
	public PropertyImplementation<string> Name = new PropertyImplementation<string>();

	public PropertyImplementation<string> Description = new PropertyImplementation<string>();

	public PropertyImplementation<string> WikiLink = new PropertyImplementation<string>();

	public EventImplementation<EventArgs> CanRunChanged = new EventImplementation<EventArgs>();

	public Func<IViewPort, bool> CanRun { get; set; }

	public Func<IViewPort, Task<ErrorInfo>> Run { get; set; }

	public Action TabChanged { get; set; }

	string IQuickEditItem.Name => Name.get();

	string IQuickEditItem.Description => Description.get();

	string IQuickEditItem.WikiLink => WikiLink.get();

	event EventHandler IQuickEditItem.CanRunChanged
	{
		add
		{
			CanRunChanged.add(value.Invoke);
		}
		remove
		{
			CanRunChanged.remove(value.Invoke);
		}
	}

	bool IQuickEditItem.CanRun(IViewPort viewPort)
	{
		if (CanRun != null)
		{
			return CanRun(viewPort);
		}
		return false;
	}

	Task<ErrorInfo> IQuickEditItem.Run(IViewPort viewPort)
	{
		if (Run != null)
		{
			return Run(viewPort);
		}
		return null;
	}

	void IQuickEditItem.TabChanged()
	{
		if (TabChanged != null)
		{
			TabChanged();
		}
	}
}
