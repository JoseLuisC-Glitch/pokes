using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;

namespace HavenSoft.HexManiac.Core.ViewModels;

public interface IViewPort : ITabContent, INotifyPropertyChanged, INotifyCollectionChanged
{
	double ToolPanelWidth { get; set; }

	string FileName { get; }

	string FullFileName { get; }

	int Width { get; set; }

	int Height { get; set; }

	bool AutoAdjustDataWidth { get; set; }

	bool StretchData { get; set; }

	bool AllowMultipleElementsPerLine { get; set; }

	bool Base10Length { get; set; }

	bool UseCustomHeaders { get; set; }

	int MinimumScroll { get; }

	int ScrollValue { get; set; }

	int MaximumScroll { get; }

	ObservableCollection<RowHeader> Headers { get; }

	ObservableCollection<ColumnHeaderRow> ColumnHeaders { get; }

	int DataOffset { get; }

	ICommand Scroll { get; }

	double Progress { get; }

	bool UpdateInProgress { get; }

	bool CanFindFreeSpace { get; }

	string SelectedAddress { get; set; }

	string SelectedBytes { get; }

	string AnchorText { get; }

	bool AnchorTextVisible { get; }

	byte[] FindBytes { get; set; }

	HexElement this[int x, int y] { get; }

	IDataModel Model { get; }

	bool HasTools { get; }

	ChangeHistory<ModelDelta> ChangeHistory { get; }

	IToolTrayViewModel Tools { get; }

	event EventHandler PreviewScrollChanged;

	event EventHandler<IDataModel> RequestCloseOtherViewports;

	IDataModel ModelFor(Point point);

	bool IsSelected(Point point);

	bool IsTable(Point point);

	IReadOnlyList<(int start, int end)> Find(string search, bool matchExactCase = false);

	void FindFreeSpace(IFileSystem fileSystem);

	IChildViewPort CreateChildView(int startAddress, int endAddress);

	void FollowLink(int x, int y);

	void ExpandSelection(int x, int y);

	void ConsiderReload(IFileSystem fileSystem);

	void FindAllSources(int x, int y);

	IReadOnlyList<IContextItem> GetContextMenuItems(Point point, IFileSystem fileSystem);
}
