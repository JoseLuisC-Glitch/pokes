using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;

namespace HavenSoft.HexManiac.Core.Models;

public class CrossTableDataViewPort : ViewModelCore, IViewPort, ITabContent, INotifyPropertyChanged, INotifyCollectionChanged
{
	private readonly ViewPort parent;

	private List<CrossTableRow> rows = new List<CrossTableRow>();

	private int height;

	private int scrollValue;

	private StubCommand? scrollCommand;

	private StubCommand? copy;

	private StubCommand? deepCopy;

	private StubCommand? clear;

	private StubCommand? selectAll;

	private bool visible;

	private bool needsRefresh;

	public HexElement this[int x, int y]
	{
		get
		{
			y += scrollValue;
			if (y >= rows.Count)
			{
				return new HexElement(0, edited: false, Undefined.Instance);
			}
			CrossTableRow row = rows[y];
			return new HexElement(Model[row.Address], edited: false, row.Format);
		}
		set
		{
		}
	}

	public double ToolPanelWidth
	{
		get
		{
			return 0.0;
		}
		set
		{
		}
	}

	public string FileName => parent.FileName;

	public string FullFileName => parent.FullFileName;

	public int Width
	{
		get
		{
			return 4;
		}
		set
		{
		}
	}

	public int Height
	{
		get
		{
			return height;
		}
		set
		{
			Set(ref height, value, "Height");
		}
	}

	public bool AutoAdjustDataWidth
	{
		get
		{
			return false;
		}
		set
		{
		}
	}

	public bool StretchData
	{
		get
		{
			return false;
		}
		set
		{
		}
	}

	public bool AllowMultipleElementsPerLine
	{
		get
		{
			return false;
		}
		set
		{
		}
	}

	public bool Base10Length
	{
		get
		{
			return parent.Base10Length;
		}
		set
		{
		}
	}

	public bool UseCustomHeaders
	{
		get
		{
			return true;
		}
		set
		{
		}
	}

	public int MinimumScroll => 0;

	public int ScrollValue
	{
		get
		{
			return scrollValue;
		}
		set
		{
			Set(ref scrollValue, value, "ScrollValue");
		}
	}

	public int MaximumScroll => rows.Count - 1;

	public ObservableCollection<RowHeader> Headers { get; private set; } = new ObservableCollection<RowHeader>();

	public ObservableCollection<ColumnHeaderRow> ColumnHeaders { get; } = new ObservableCollection<ColumnHeaderRow>
	{
		new ColumnHeaderRow("data", 4)
	};

	public int DataOffset => 0;

	public ICommand Scroll
	{
		get
		{
			StubCommand stubCommand = scrollCommand;
			if (stubCommand == null)
			{
				StubCommand stubCommand2 = new StubCommand
				{
					CanExecute = CanScroll,
					Execute = ScrollExecute
				};
				StubCommand stubCommand3 = stubCommand2;
				scrollCommand = stubCommand2;
				stubCommand = stubCommand3;
			}
			return stubCommand;
		}
	}

	public double Progress => 0.0;

	public bool UpdateInProgress => false;

	public bool CanFindFreeSpace => false;

	public string SelectedAddress
	{
		get
		{
			return string.Empty;
		}
		set
		{
		}
	}

	public string SelectedBytes => string.Empty;

	public string AnchorText => string.Empty;

	public bool AnchorTextVisible => false;

	public byte[] FindBytes
	{
		get
		{
			return Array.Empty<byte>();
		}
		set
		{
		}
	}

	public IDataModel Model => parent.Model;

	public bool HasTools => false;

	public ChangeHistory<ModelDelta> ChangeHistory => parent.ChangeHistory;

	public IToolTrayViewModel Tools { get; } = new EmptyToolTray();

	public string Name => parent.Name;

	public bool IsMetadataOnlyChange => parent.IsMetadataOnlyChange;

	public ICommand Save => parent.Save;

	public ICommand SaveAs => parent.SaveAs;

	public ICommand ExportBackup => parent.ExportBackup;

	public ICommand Undo => parent.Undo;

	public ICommand Redo => parent.Redo;

	public ICommand Copy
	{
		get
		{
			StubCommand stubCommand = copy;
			if (stubCommand == null)
			{
				StubCommand stubCommand2 = new StubCommand
				{
					CanExecute = CanCopy,
					Execute = CopyExecute
				};
				StubCommand stubCommand3 = stubCommand2;
				copy = stubCommand2;
				stubCommand = stubCommand3;
			}
			return stubCommand;
		}
	}

	public ICommand DeepCopy
	{
		get
		{
			StubCommand stubCommand = deepCopy;
			if (stubCommand == null)
			{
				StubCommand stubCommand2 = new StubCommand
				{
					CanExecute = CanDeepCopy,
					Execute = DeepCopyExecute
				};
				StubCommand stubCommand3 = stubCommand2;
				deepCopy = stubCommand2;
				stubCommand = stubCommand3;
			}
			return stubCommand;
		}
	}

	public ICommand Clear
	{
		get
		{
			StubCommand stubCommand = clear;
			if (stubCommand == null)
			{
				StubCommand stubCommand2 = new StubCommand
				{
					CanExecute = CanClear,
					Execute = ClearExecute
				};
				StubCommand stubCommand3 = stubCommand2;
				clear = stubCommand2;
				stubCommand = stubCommand3;
			}
			return stubCommand;
		}
	}

	public ICommand SelectAll => new StubCommand();

	public ICommand Goto => new StubCommand();

	public ICommand ResetAlignment => new StubCommand();

	public ICommand Back => new StubCommand();

	public ICommand Forward => new StubCommand();

	public ICommand Close => new StubCommand();

	public ICommand Diff => new StubCommand();

	public ICommand DiffLeft => new StubCommand();

	public ICommand DiffRight => new StubCommand();

	public bool SpartanMode
	{
		get
		{
			return false;
		}
		set
		{
		}
	}

	public bool CanIpsPatchRight => false;

	public bool CanUpsPatchRight => false;

	public bool CanDuplicate => false;

	public bool Visible
	{
		get
		{
			return visible;
		}
		set
		{
			Set(ref visible, value, (bool oldValue) =>
			{
				VisibleChanged();
			}, "Visible");
		}
	}

	public event EventHandler? PreviewScrollChanged;

	public event EventHandler<IDataModel>? RequestCloseOtherViewports;

	public event EventHandler<string>? OnError;

	public event EventHandler<string>? OnMessage;

	public event EventHandler? ClearMessage;

	public event EventHandler? Closed;

	public event EventHandler<TabChangeRequestedEventArgs>? RequestTabChange;

	public event EventHandler<Action>? RequestDelayedWork;

	public event EventHandler? RequestMenuClose;

	public event EventHandler<Direction>? RequestDiff;

	public event EventHandler<CanDiffEventArgs>? RequestCanDiff;

	public event EventHandler<CanPatchEventArgs>? RequestCanCreatePatch;

	public event EventHandler<CanPatchEventArgs>? RequestCreatePatch;

	public event EventHandler? RequestRefreshGotoShortcuts;

	public new event PropertyChangedEventHandler? PropertyChanged;

	public event NotifyCollectionChangedEventHandler? CollectionChanged;

	public CrossTableDataViewPort(ViewPort parent)
	{
		this.parent = parent;
	}

	private void UpdateRowHeaders()
	{
		ObservableCollection<RowHeader> headers = new ObservableCollection<RowHeader>();
		for (int i = 0; i < Height; i++)
		{
			int y = i + scrollValue;
			if (rows[y].Address < 0 || !(Model.GetNextRun(rows[y].Address) is ITableRun table))
			{
				headers.Add(new RowHeader
				{
					Content = string.Empty
				});
			}
			else
			{
				ArrayOffset offset = table.ConvertByteOffsetToArrayOffset(rows[i].Address - table.Start);
				headers.Add(new RowHeader
				{
					Content = table.ElementContent[offset.SegmentIndex].Name
				});
			}
		}
		Headers = headers;
		NotifyPropertyChanged("Headers");
	}

	public void ConsiderReload(IFileSystem fileSystem)
	{
		parent.ConsiderReload(fileSystem);
	}

	public IChildViewPort CreateChildView(int startAddress, int endAddress)
	{
		throw new NotImplementedException();
	}

	public void Duplicate()
	{
	}

	public void ExpandSelection(int x, int y)
	{
	}

	public IReadOnlyList<(int start, int end)> Find(string search, bool matchExactCase = false)
	{
		return parent.Find(search, matchExactCase);
	}

	public void FindAllSources(int x, int y)
	{
		parent.FindAllSources(x, y);
	}

	public void FindFreeSpace(IFileSystem fileSystem)
	{
		parent.FindFreeSpace(fileSystem);
	}

	public void FollowLink(int x, int y)
	{
		parent.FollowLink(x, y);
	}

	public void IpsPatchRight()
	{
	}

	public bool IsTable(Point point)
	{
		return true;
	}

	public IDataModel ModelFor(Point point)
	{
		return parent.Model;
	}

	public bool TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		return false;
	}

	public void UpsPatchRight()
	{
	}

	public IReadOnlyList<IContextItem> GetContextMenuItems(Point point, IFileSystem fileSystem)
	{
		return new List<IContextItem>();
	}

	public bool IsSelected(Point point)
	{
		return false;
	}

	private void VisibleChanged()
	{
		if (visible && needsRefresh)
		{
			Refresh();
		}
	}

	public void Refresh()
	{
		needsRefresh = true;
		if (!visible)
		{
			return;
		}
		int selectedAddress = parent.ConvertViewPointToAddress(parent.SelectionStart);
		if (!(Model.GetNextRun(selectedAddress) is ArrayRun arrayRun))
		{
			return;
		}
		string basename = Model.GetAnchorFromAddress(-1, arrayRun.Start);
		int baseElementIndex = (selectedAddress - arrayRun.Start) / arrayRun.ElementLength;
		string originalTableName = basename;
		if (!string.IsNullOrEmpty(arrayRun.LengthFromAnchor) && Model.GetMatchedWords(arrayRun.LengthFromAnchor).Count == 0)
		{
			basename = arrayRun.LengthFromAnchor;
		}
		IReadOnlyList<TableGroup> obj = Model.GetTableGroups(basename) ?? new TableGroup[1]
		{
			new TableGroup("Other", new string[1] { originalTableName })
		};
		rows.Clear();
		foreach (TableGroup item in obj)
		{
			foreach (string table in item.Tables)
			{
				ITableRun tableRun = Model.GetTable(table);
				int tableIndex = baseElementIndex;
				if (tableRun is ArrayRun array)
				{
					tableIndex -= array.ParentOffset.BeginningMargin;
				}
				int start = tableRun.Start + tableIndex * tableRun.ElementLength;
				rows.Add(new CrossTableRow(-1, new UnderEdit(Undefined.Instance, table)));
				foreach (ArrayRunElementSegment item2 in tableRun.ElementContent)
				{
					_ = item2;
					IDataFormat format = tableRun.CreateDataFormat(Model, start);
					rows.Add(new CrossTableRow(start, format));
				}
			}
			rows.Add(new CrossTableRow(-1, new UnderEdit(Undefined.Instance, string.Empty)));
		}
		needsRefresh = false;
	}

	private bool CanScroll(object? parameter)
	{
		if (!(parameter is Direction direction))
		{
			return false;
		}
		if (!direction.IsAny(Direction.Up, Direction.Down))
		{
			return false;
		}
		int dy = ((direction == Direction.Down) ? 1 : (-1));
		return (scrollValue + dy).InRange(MinimumScroll, MaximumScroll + 1);
	}

	private void ScrollExecute(object? parameter)
	{
		if (parameter is Direction direction && direction.IsAny(Direction.Up, Direction.Down))
		{
			int dy = ((direction == Direction.Down) ? 1 : (-1));
			ScrollValue += dy;
			UpdateRowHeaders();
		}
	}

	private bool CanCopy(object? parameter)
	{
		_ = parameter is IFileSystem;
		return false;
	}

	private void CopyExecute(object? parameter)
	{
		_ = parameter is IFileSystem;
	}

	private bool CanDeepCopy(object? parameter)
	{
		_ = parameter is IFileSystem;
		return false;
	}

	private void DeepCopyExecute(object? parameter)
	{
		_ = parameter is IFileSystem;
	}

	private bool CanClear(object? parameter)
	{
		_ = parameter is IFileSystem;
		return false;
	}

	private void ClearExecute(object? parameter)
	{
		_ = parameter is IFileSystem;
	}
}
