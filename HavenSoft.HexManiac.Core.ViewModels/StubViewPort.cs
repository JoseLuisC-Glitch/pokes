using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using HavenSoft.AutoImplement.Delegation;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class StubViewPort : IViewPort, ITabContent, INotifyPropertyChanged, INotifyCollectionChanged
{
	public PropertyImplementation<double> ToolPanelWidth = new PropertyImplementation<double>(0.0);

	public PropertyImplementation<string> FileName = new PropertyImplementation<string>();

	public PropertyImplementation<string> FullFileName = new PropertyImplementation<string>();

	public PropertyImplementation<int> Width = new PropertyImplementation<int>(0);

	public PropertyImplementation<int> Height = new PropertyImplementation<int>(0);

	public PropertyImplementation<bool> AutoAdjustDataWidth = new PropertyImplementation<bool>(initialValue: false);

	public PropertyImplementation<bool> StretchData = new PropertyImplementation<bool>(initialValue: false);

	public PropertyImplementation<bool> AllowMultipleElementsPerLine = new PropertyImplementation<bool>(initialValue: false);

	public PropertyImplementation<bool> UseCustomHeaders = new PropertyImplementation<bool>(initialValue: false);

	public PropertyImplementation<int> MinimumScroll = new PropertyImplementation<int>(0);

	public PropertyImplementation<int> ScrollValue = new PropertyImplementation<int>(0);

	public PropertyImplementation<int> MaximumScroll = new PropertyImplementation<int>(0);

	public PropertyImplementation<ObservableCollection<RowHeader>> Headers = new PropertyImplementation<ObservableCollection<RowHeader>>();

	public PropertyImplementation<ObservableCollection<ColumnHeaderRow>> ColumnHeaders = new PropertyImplementation<ObservableCollection<ColumnHeaderRow>>();

	public PropertyImplementation<int> DataOffset = new PropertyImplementation<int>(0);

	public PropertyImplementation<ICommand> Scroll = new PropertyImplementation<ICommand>();

	public PropertyImplementation<double> Progress = new PropertyImplementation<double>(0.0);

	public PropertyImplementation<bool> UpdateInProgress = new PropertyImplementation<bool>(initialValue: false);

	public PropertyImplementation<bool> CanFindFreeSpace = new PropertyImplementation<bool>(initialValue: false);

	public PropertyImplementation<string> SelectedAddress = new PropertyImplementation<string>();

	public PropertyImplementation<bool> Base10Length = new PropertyImplementation<bool>(initialValue: false);

	public PropertyImplementation<string> SelectedBytes = new PropertyImplementation<string>();

	public PropertyImplementation<string> AnchorText = new PropertyImplementation<string>();

	public PropertyImplementation<bool> AnchorTextVisible = new PropertyImplementation<bool>(initialValue: false);

	public PropertyImplementation<byte[]> FindBytes = new PropertyImplementation<byte[]>();

	public Func<int, int, HexElement> get_Item = (int x, int y) => (HexElement)null;

	public PropertyImplementation<IDataModel> Model = new PropertyImplementation<IDataModel>();

	public Func<Point, IDataModel> ModelFor;

	public PropertyImplementation<bool> HasTools = new PropertyImplementation<bool>(initialValue: false);

	public PropertyImplementation<ChangeHistory<ModelDelta>> ChangeHistory = new PropertyImplementation<ChangeHistory<ModelDelta>>();

	public PropertyImplementation<IToolTrayViewModel> Tools = new PropertyImplementation<IToolTrayViewModel>();

	public EventImplementation<EventArgs> PreviewScrollChanged = new EventImplementation<EventArgs>();

	public EventImplementation<IDataModel> RequestCloseOtherViewports = new EventImplementation<IDataModel>();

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

	public EventImplementation<NotifyCollectionChangedEventArgs> CollectionChanged = new EventImplementation<NotifyCollectionChangedEventArgs>();

	public EventImplementation<EventArgs> RequestRefreshGotoShortcuts = new EventImplementation<EventArgs>();

	public Action IpsPatchRight;

	public Action UpsPatchRight;

	public Func<Point, bool> IsSelected { get; set; }

	public Func<Point, bool> IsTable { get; set; }

	public Func<string, bool, IReadOnlyList<(int, int)>> Find { get; set; }

	public Action<IFileSystem> FindFreeSpace { get; set; }

	public Func<int, int, IChildViewPort> CreateChildView { get; set; }

	public Action<int, int> FollowLink { get; set; }

	public Action<int, int> ExpandSelection { get; set; }

	public Action<IFileSystem> ConsiderReload { get; set; }

	public Action<int, int> FindAllSources { get; set; }

	public Func<Point, IReadOnlyList<IContextItem>> GetContextMenuItems { get; set; }

	double IViewPort.ToolPanelWidth
	{
		get
		{
			return ToolPanelWidth.get();
		}
		set
		{
			ToolPanelWidth.set(value);
		}
	}

	string IViewPort.FileName => FileName.get();

	string IViewPort.FullFileName => FullFileName.get();

	public bool SpartanMode { get; set; }

	int IViewPort.Width
	{
		get
		{
			return Width.get();
		}
		set
		{
			Width.set(value);
		}
	}

	int IViewPort.Height
	{
		get
		{
			return Height.get();
		}
		set
		{
			Height.set(value);
		}
	}

	bool IViewPort.AutoAdjustDataWidth
	{
		get
		{
			return AutoAdjustDataWidth.get();
		}
		set
		{
			AutoAdjustDataWidth.set(value);
		}
	}

	bool IViewPort.StretchData
	{
		get
		{
			return StretchData.get();
		}
		set
		{
			StretchData.set(value);
		}
	}

	bool IViewPort.AllowMultipleElementsPerLine
	{
		get
		{
			return AllowMultipleElementsPerLine.get();
		}
		set
		{
			AllowMultipleElementsPerLine.set(value);
		}
	}

	bool IViewPort.UseCustomHeaders
	{
		get
		{
			return UseCustomHeaders.get();
		}
		set
		{
			UseCustomHeaders.set(value);
		}
	}

	int IViewPort.MinimumScroll => MinimumScroll.get();

	int IViewPort.ScrollValue
	{
		get
		{
			return ScrollValue.get();
		}
		set
		{
			ScrollValue.set(value);
		}
	}

	int IViewPort.MaximumScroll => MaximumScroll.get();

	ObservableCollection<RowHeader> IViewPort.Headers => Headers.get();

	ObservableCollection<ColumnHeaderRow> IViewPort.ColumnHeaders => ColumnHeaders.get();

	int IViewPort.DataOffset => DataOffset.get();

	ICommand IViewPort.Scroll => Scroll.get();

	double IViewPort.Progress => Progress.get();

	bool IViewPort.UpdateInProgress => UpdateInProgress.get();

	bool IViewPort.CanFindFreeSpace => CanFindFreeSpace.get();

	bool IViewPort.Base10Length
	{
		get
		{
			return Base10Length.get();
		}
		set
		{
			Base10Length.set(value);
		}
	}

	string IViewPort.SelectedAddress
	{
		get
		{
			return SelectedAddress.get();
		}
		set
		{
			SelectedAddress.set(value);
		}
	}

	string IViewPort.SelectedBytes => SelectedBytes.get();

	string IViewPort.AnchorText => AnchorText.get();

	bool IViewPort.AnchorTextVisible => AnchorTextVisible.get();

	byte[] IViewPort.FindBytes
	{
		get
		{
			return FindBytes.get();
		}
		set
		{
			FindBytes.set(value);
		}
	}

	HexElement IViewPort.this[int x, int y] => get_Item(x, y);

	IDataModel IViewPort.Model => Model.get();

	bool IViewPort.HasTools => HasTools.get();

	ChangeHistory<ModelDelta> IViewPort.ChangeHistory => ChangeHistory.get();

	IToolTrayViewModel IViewPort.Tools => Tools.get();

	public Action Duplicate { get; set; }

	public Action Refresh { get; set; }

	public Func<LoadedFile, IFileSystem, bool> TryImport { get; set; }

	string ITabContent.Name => Name.get();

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

	event EventHandler IViewPort.PreviewScrollChanged
	{
		add
		{
			PreviewScrollChanged.add(value.Invoke);
		}
		remove
		{
			PreviewScrollChanged.remove(value.Invoke);
		}
	}

	event EventHandler<IDataModel> IViewPort.RequestCloseOtherViewports
	{
		add
		{
			RequestCloseOtherViewports.add(value.Invoke);
		}
		remove
		{
			RequestCloseOtherViewports.remove(value.Invoke);
		}
	}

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

	event NotifyCollectionChangedEventHandler INotifyCollectionChanged.CollectionChanged
	{
		add
		{
			CollectionChanged.add(value.Invoke);
		}
		remove
		{
			CollectionChanged.remove(value.Invoke);
		}
	}

	bool IViewPort.IsSelected(Point point)
	{
		if (IsSelected != null)
		{
			return IsSelected(point);
		}
		return false;
	}

	bool IViewPort.IsTable(Point point)
	{
		if (IsTable != null)
		{
			return IsTable(point);
		}
		return false;
	}

	IReadOnlyList<(int, int)> IViewPort.Find(string search, bool matchExactCase)
	{
		if (Find != null)
		{
			return Find(search, matchExactCase);
		}
		return null;
	}

	void IViewPort.FindFreeSpace(IFileSystem fileSystem)
	{
		if (FindFreeSpace != null)
		{
			FindFreeSpace(fileSystem);
		}
	}

	IChildViewPort IViewPort.CreateChildView(int startAddress, int endAddress)
	{
		if (CreateChildView != null)
		{
			return CreateChildView(startAddress, endAddress);
		}
		return null;
	}

	void IViewPort.FollowLink(int x, int y)
	{
		if (FollowLink != null)
		{
			FollowLink(x, y);
		}
	}

	void IViewPort.ExpandSelection(int x, int y)
	{
		if (ExpandSelection != null)
		{
			ExpandSelection(x, y);
		}
	}

	void IViewPort.ConsiderReload(IFileSystem fileSystem)
	{
		if (ConsiderReload != null)
		{
			ConsiderReload(fileSystem);
		}
	}

	void IViewPort.FindAllSources(int x, int y)
	{
		if (FindAllSources != null)
		{
			FindAllSources(x, y);
		}
	}

	IReadOnlyList<IContextItem> IViewPort.GetContextMenuItems(Point point, IFileSystem fileSystem)
	{
		if (GetContextMenuItems != null)
		{
			return GetContextMenuItems(point);
		}
		return null;
	}

	IDataModel IViewPort.ModelFor(Point point)
	{
		return ModelFor?.Invoke(point) ?? Model.value;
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
