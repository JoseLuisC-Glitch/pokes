using System;
using System.ComponentModel;
using System.Windows.Input;
using HavenSoft.AutoImplement.Delegation;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class StubTabContent : ITabContent, INotifyPropertyChanged
{
	public PropertyImplementation<string> Name = new PropertyImplementation<string>();

	public PropertyImplementation<bool> IsMetadataOnlyChange = new PropertyImplementation<bool>(initialValue: false);

	public PropertyImplementation<ICommand> Save = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> SaveAs = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> ExportBackup = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> Undo = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> Redo = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> Copy = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> DeepCopy = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> Clear = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> SelectAll = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> Goto = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> ResetAlignment = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> Back = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> Forward = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> Close = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> Diff = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> DiffLeft = new PropertyImplementation<ICommand>();

	public PropertyImplementation<ICommand> DiffRight = new PropertyImplementation<ICommand>();

	public PropertyImplementation<bool> CanDuplicate = new PropertyImplementation<bool>(initialValue: false);

	public EventImplementation<string> OnError = new EventImplementation<string>();

	public EventImplementation<string> OnMessage = new EventImplementation<string>();

	public EventImplementation<EventArgs> ClearMessage = new EventImplementation<EventArgs>();

	public EventImplementation<EventArgs> Closed = new EventImplementation<EventArgs>();

	public EventImplementation<TabChangeRequestedEventArgs> RequestTabChange = new EventImplementation<TabChangeRequestedEventArgs>();

	public EventImplementation<Action> RequestDelayedWork = new EventImplementation<Action>();

	public EventImplementation<EventArgs> RequestMenuClose = new EventImplementation<EventArgs>();

	public EventImplementation<Direction> RequestDiff = new EventImplementation<Direction>();

	public EventImplementation<CanDiffEventArgs> RequestCanDiff = new EventImplementation<CanDiffEventArgs>();

	public EventImplementation<CanPatchEventArgs> RequestCanCreatePatch = new EventImplementation<CanPatchEventArgs>();

	public EventImplementation<CanPatchEventArgs> RequestCreatePatch = new EventImplementation<CanPatchEventArgs>();

	public EventImplementation<PropertyChangedEventArgs> PropertyChanged = new EventImplementation<PropertyChangedEventArgs>();

	public EventImplementation<EventArgs> RequestRefreshGotoShortcuts = new EventImplementation<EventArgs>();

	public Action IpsPatchRight;

	public Action UpsPatchRight;

	public Action Duplicate { get; set; }

	public Action Refresh { get; set; }

	public Func<LoadedFile, IFileSystem, bool> TryImport { get; set; }

	string ITabContent.Name => Name.get();

	public bool SpartanMode { get; set; }

	bool ITabContent.IsMetadataOnlyChange => IsMetadataOnlyChange.get();

	ICommand ITabContent.Save => Save.get();

	ICommand ITabContent.SaveAs => SaveAs.get();

	ICommand ITabContent.ExportBackup => ExportBackup.get();

	ICommand ITabContent.Undo => Undo.get();

	ICommand ITabContent.Redo => Redo.get();

	ICommand ITabContent.Copy => Copy.get();

	ICommand ITabContent.DeepCopy => DeepCopy.get();

	ICommand ITabContent.Clear => Clear.get();

	ICommand ITabContent.SelectAll => SelectAll.get();

	ICommand ITabContent.Goto => Goto.get();

	ICommand ITabContent.ResetAlignment => ResetAlignment.get();

	ICommand ITabContent.Back => Back.get();

	ICommand ITabContent.Forward => Forward.get();

	ICommand ITabContent.Close => Close.get();

	ICommand ITabContent.Diff => Diff.get();

	ICommand ITabContent.DiffLeft => DiffLeft.get();

	ICommand ITabContent.DiffRight => DiffRight.get();

	bool ITabContent.CanDuplicate => CanDuplicate.get();

	public PropertyImplementation<bool> CanIpsPatchRight { get; } = new PropertyImplementation<bool>(initialValue: false);

	bool ITabContent.CanIpsPatchRight => CanIpsPatchRight.value;

	public PropertyImplementation<bool> CanUpsPatchRight { get; } = new PropertyImplementation<bool>(initialValue: false);

	bool ITabContent.CanUpsPatchRight => CanUpsPatchRight.value;

	event EventHandler<string> ITabContent.OnError
	{
		add
		{
			OnError.add(value.Invoke);
		}
		remove
		{
			OnError.remove(value.Invoke);
		}
	}

	event EventHandler<string> ITabContent.OnMessage
	{
		add
		{
			OnMessage.add(value.Invoke);
		}
		remove
		{
			OnMessage.remove(value.Invoke);
		}
	}

	event EventHandler ITabContent.ClearMessage
	{
		add
		{
			ClearMessage.add(value.Invoke);
		}
		remove
		{
			ClearMessage.remove(value.Invoke);
		}
	}

	event EventHandler ITabContent.Closed
	{
		add
		{
			Closed.add(value.Invoke);
		}
		remove
		{
			Closed.remove(value.Invoke);
		}
	}

	event EventHandler<TabChangeRequestedEventArgs> ITabContent.RequestTabChange
	{
		add
		{
			RequestTabChange.add(value.Invoke);
		}
		remove
		{
			RequestTabChange.remove(value.Invoke);
		}
	}

	event EventHandler<Action> ITabContent.RequestDelayedWork
	{
		add
		{
			RequestDelayedWork.add(value.Invoke);
		}
		remove
		{
			RequestDelayedWork.remove(value.Invoke);
		}
	}

	event EventHandler ITabContent.RequestMenuClose
	{
		add
		{
			RequestMenuClose.add(value.Invoke);
		}
		remove
		{
			RequestMenuClose.remove(value.Invoke);
		}
	}

	event EventHandler<Direction> ITabContent.RequestDiff
	{
		add
		{
			RequestDiff.add(value.Invoke);
		}
		remove
		{
			RequestDiff.remove(value.Invoke);
		}
	}

	event EventHandler<CanDiffEventArgs> ITabContent.RequestCanDiff
	{
		add
		{
			RequestCanDiff.add(value.Invoke);
		}
		remove
		{
			RequestCanDiff.remove(value.Invoke);
		}
	}

	event EventHandler<CanPatchEventArgs> ITabContent.RequestCanCreatePatch
	{
		add
		{
			RequestCanCreatePatch.add(value.Invoke);
		}
		remove
		{
			RequestCanCreatePatch.remove(value.Invoke);
		}
	}

	event EventHandler<CanPatchEventArgs> ITabContent.RequestCreatePatch
	{
		add
		{
			RequestCreatePatch.add(value.Invoke);
		}
		remove
		{
			RequestCreatePatch.remove(value.Invoke);
		}
	}

	event EventHandler ITabContent.RequestRefreshGotoShortcuts
	{
		add
		{
			RequestRefreshGotoShortcuts.add(value.Invoke);
		}
		remove
		{
			RequestRefreshGotoShortcuts.remove(value.Invoke);
		}
	}

	event PropertyChangedEventHandler INotifyPropertyChanged.PropertyChanged
	{
		add
		{
			PropertyChanged.add(value.Invoke);
		}
		remove
		{
			PropertyChanged.remove(value.Invoke);
		}
	}

	void ITabContent.Duplicate()
	{
		if (Duplicate != null)
		{
			Duplicate();
		}
	}

	void ITabContent.Refresh()
	{
		if (Refresh != null)
		{
			Refresh();
		}
	}

	bool ITabContent.TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		if (TryImport != null)
		{
			return TryImport(file, fileSystem);
		}
		return false;
	}

	void ITabContent.IpsPatchRight()
	{
		IpsPatchRight?.Invoke();
	}

	void ITabContent.UpsPatchRight()
	{
		UpsPatchRight?.Invoke();
	}
}
