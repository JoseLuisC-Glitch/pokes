using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class CompositeChildViewPort : List<IChildViewPort>, IChildViewPort, IViewPort, ITabContent, INotifyPropertyChanged, INotifyCollectionChanged
{
	public HexElement this[int x, int y] => base[0][x, y];

	public IViewPort Parent => base[0].Parent;

	public double ToolPanelWidth { get; set; } = 760.0;

	public string FileName => base[0].FileName;

	public string FullFileName => base[0].FullFileName;

	public bool SpartanMode { get; set; }

	public int PreferredWidth
	{
		get
		{
			return base[0].PreferredWidth;
		}
		set
		{
			ForEach((IChildViewPort child) =>
			{
				child.PreferredWidth = value;
			});
		}
	}

	public int Width
	{
		get
		{
			return base[0].Width;
		}
		set
		{
			ForEach((IChildViewPort child) =>
			{
				child.Width = value;
			});
		}
	}

	public int Height
	{
		get
		{
			return base[0].Height;
		}
		set
		{
			base[0].Height = value;
		}
	}

	public bool AutoAdjustDataWidth
	{
		get
		{
			return base[0].AutoAdjustDataWidth;
		}
		set
		{
			ForEach((IChildViewPort child) =>
			{
				child.AutoAdjustDataWidth = value;
			});
		}
	}

	public bool StretchData
	{
		get
		{
			return base[0].StretchData;
		}
		set
		{
			ForEach((IChildViewPort child) =>
			{
				child.StretchData = value;
			});
		}
	}

	public bool AllowMultipleElementsPerLine
	{
		get
		{
			return base[0].AllowMultipleElementsPerLine;
		}
		set
		{
			ForEach((IChildViewPort child) =>
			{
				child.AllowMultipleElementsPerLine = value;
			});
		}
	}

	public bool UseCustomHeaders
	{
		get
		{
			return base[0].UseCustomHeaders;
		}
		set
		{
			ForEach((IChildViewPort child) =>
			{
				child.UseCustomHeaders = value;
			});
		}
	}

	public bool Base10Length
	{
		get
		{
			return base[0].Base10Length;
		}
		set
		{
			ForEach((IChildViewPort child) =>
			{
				child.Base10Length = value;
			});
		}
	}

	public int MinimumScroll => base[0].MinimumScroll;

	public int ScrollValue
	{
		get
		{
			return base[0].ScrollValue;
		}
		set
		{
			ForEach((IChildViewPort child) =>
			{
				child.ScrollValue = value;
			});
		}
	}

	public int MaximumScroll => base[0].MaximumScroll;

	public ObservableCollection<RowHeader> Headers => base[0].Headers;

	public ObservableCollection<ColumnHeaderRow> ColumnHeaders => base[0].ColumnHeaders;

	public int DataOffset => base[0].DataOffset;

	public ICommand Scroll => base[0].Scroll;

	public double Progress => base[0].Progress;

	public bool UpdateInProgress => base[0].UpdateInProgress;

	public string SelectedAddress
	{
		get
		{
			return base[0].SelectedAddress;
		}
		set
		{
			base[0].SelectedAddress = value;
		}
	}

	public string SelectedBytes => base[0].SelectedBytes;

	public string AnchorText => base[0].AnchorText;

	public bool AnchorTextVisible => base[0].AnchorTextVisible;

	public IDataModel Model => base[0].Model;

	public bool HasTools => base[0].HasTools;

	public ChangeHistory<ModelDelta> ChangeHistory => base[0].ChangeHistory;

	public IToolTrayViewModel Tools => base[0].Tools;

	public string Name => base[0].Name;

	public bool IsMetadataOnlyChange => false;

	public byte[] FindBytes { get; set; }

	public ICommand Save => base[0].Save;

	public ICommand SaveAs => base[0].SaveAs;

	public ICommand ExportBackup => base[0].ExportBackup;

	public ICommand Undo => base[0].Undo;

	public ICommand Redo => base[0].Redo;

	public ICommand Copy => base[0].Copy;

	public ICommand DeepCopy => base[0].DeepCopy;

	public ICommand Diff => base[0].Diff;

	public ICommand DiffLeft => base[0].DiffLeft;

	public ICommand DiffRight => base[0].DiffRight;

	public ICommand SelectAll => base[0].SelectAll;

	public ICommand Goto => base[0].Goto;

	public ICommand ResetAlignment => base[0].ResetAlignment;

	public ICommand Back => base[0].Back;

	public ICommand Forward => base[0].Forward;

	public ICommand Close => base[0].Close;

	ICommand ITabContent.Clear => base[0].Clear;

	public bool CanDuplicate => false;

	public bool CanIpsPatchRight => false;

	public bool CanUpsPatchRight => false;

	public bool CanFindFreeSpace => false;

	public event EventHandler PreviewScrollChanged
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.PreviewScrollChanged += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.PreviewScrollChanged -= value;
			});
		}
	}

	public event EventHandler<string> OnError
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.OnError += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.OnError -= value;
			});
		}
	}

	public event EventHandler<string> OnMessage
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.OnMessage += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.OnMessage -= value;
			});
		}
	}

	public event EventHandler ClearMessage
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.ClearMessage += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.ClearMessage -= value;
			});
		}
	}

	public event EventHandler Closed
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.Closed += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.Closed -= value;
			});
		}
	}

	public event EventHandler<TabChangeRequestedEventArgs> RequestTabChange
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestTabChange += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestTabChange -= value;
			});
		}
	}

	public event EventHandler<IDataModel> RequestCloseOtherViewports
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestCloseOtherViewports += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestCloseOtherViewports -= value;
			});
		}
	}

	public event EventHandler<Action> RequestDelayedWork
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestDelayedWork += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestDelayedWork -= value;
			});
		}
	}

	public event EventHandler RequestMenuClose
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestMenuClose += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestMenuClose -= value;
			});
		}
	}

	public event EventHandler<Direction> RequestDiff
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestDiff += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestDiff -= value;
			});
		}
	}

	public event EventHandler<CanDiffEventArgs> RequestCanDiff
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestCanDiff += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestCanDiff -= value;
			});
		}
	}

	event EventHandler<CanPatchEventArgs> ITabContent.RequestCanCreatePatch
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<CanPatchEventArgs> ITabContent.RequestCreatePatch
	{
		add
		{
		}
		remove
		{
		}
	}

	public event PropertyChangedEventHandler PropertyChanged
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.PropertyChanged += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.PropertyChanged -= value;
			});
		}
	}

	public event NotifyCollectionChangedEventHandler CollectionChanged
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.CollectionChanged += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.CollectionChanged -= value;
			});
		}
	}

	public event EventHandler RequestRefreshGotoShortcuts
	{
		add
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestRefreshGotoShortcuts += value;
			});
		}
		remove
		{
			ForEach((IChildViewPort child) =>
			{
				child.RequestRefreshGotoShortcuts -= value;
			});
		}
	}

	public static bool TryCombine(IChildViewPort a, IChildViewPort b, out CompositeChildViewPort result)
	{
		result = null;
		if (b is CompositeChildViewPort)
		{
			return false;
		}
		result = ((a is CompositeChildViewPort composite) ? composite : new CompositeChildViewPort { a });
		if (a.Parent != b.Parent)
		{
			return false;
		}
		if (a.Width != b.Width)
		{
			return false;
		}
		if (b.DataOffset < a.DataOffset)
		{
			return false;
		}
		if ((b.DataOffset - a.DataOffset) % b.Width != 0)
		{
			return false;
		}
		int num = (GetFirstVisibleSelectedAddress(b) - a.DataOffset) / b.Width;
		int aSelectionLine = (GetLastVisibleSelectedAddress(a) - a.DataOffset) / b.Width;
		int lineDif = num - aSelectionLine;
		if (lineDif > 3)
		{
			return false;
		}
		a.Height += lineDif;
		b.ScrollValue -= (b.DataOffset - a.DataOffset) / b.Width;
		b.Height = a.Height;
		result.Add(b);
		return true;
	}

	public void RefreshHeaders()
	{
		base[0].RefreshHeaders();
	}

	public static int GetFirstVisibleSelectedAddress(IViewPort viewPort)
	{
		for (int y = 0; y < viewPort.Height; y++)
		{
			for (int x = 0; x < viewPort.Width; x++)
			{
				if (viewPort.IsSelected(new Point(x, y)))
				{
					return viewPort.DataOffset + y * viewPort.Width + x;
				}
			}
		}
		return -1;
	}

	public static int GetLastVisibleSelectedAddress(IViewPort viewPort)
	{
		for (int y = viewPort.Height - 1; y >= 0; y--)
		{
			for (int x = viewPort.Width - 1; x >= 0; x--)
			{
				if (viewPort.IsSelected(new Point(x, y)))
				{
					return viewPort.DataOffset + y * viewPort.Width + x;
				}
			}
		}
		return -1;
	}

	public IDataModel ModelFor(Point p)
	{
		return base[0].ModelFor(p);
	}

	public void Duplicate()
	{
	}

	public void IpsPatchRight()
	{
	}

	public void UpsPatchRight()
	{
	}

	public void ConsiderReload(IFileSystem fileSystem)
	{
		throw new NotImplementedException();
	}

	public IChildViewPort CreateChildView(int startAddress, int endAddress)
	{
		throw new NotImplementedException();
	}

	public void ExpandSelection(int x, int y)
	{
		ForEach((IChildViewPort child) =>
		{
			child.ExpandSelection(x, y);
		});
	}

	public IReadOnlyList<(int start, int end)> Find(string search, bool matchExactCase = false)
	{
		return new (int, int)[0];
	}

	public void FindFreeSpace(IFileSystem fs)
	{
	}

	public void FindAllSources(int x, int y)
	{
	}

	public void FollowLink(int x, int y)
	{
	}

	public IReadOnlyList<IContextItem> GetContextMenuItems(Point point, IFileSystem fileSystem)
	{
		return new IContextItem[0];
	}

	public bool IsSelected(Point point)
	{
		return this.Any((IChildViewPort child) => child.IsSelected(point));
	}

	public bool IsTable(Point point)
	{
		return base[0].IsTable(point);
	}

	public void Refresh()
	{
		ForEach((IChildViewPort child) =>
		{
			child.Refresh();
		});
	}

	public bool TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		return false;
	}
}
