using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class DiffViewPort : ViewModelCore, IViewPort, ITabContent, INotifyPropertyChanged, INotifyCollectionChanged
{
	public const int MaxInnerTabWidth = 32;

	private readonly IList<IChildViewPort> left;

	private readonly IList<IChildViewPort> right;

	private readonly int leftWidth;

	private readonly int rightWidth;

	private readonly List<int> startOfNextSegment;

	private HexElement[,] cell;

	private int height;

	private int scrollValue;

	private StubCommand scrollCommand;

	private StubCommand close;

	public int ChildCount => left.Count;

	public HexElement this[int x, int y]
	{
		get
		{
			if (x < 0 || y < 0 || x >= cell.GetLength(0) || y >= cell.GetLength(1))
			{
				return new HexElement(0, edited: false, Undefined.Instance);
			}
			return cell[x, y];
		}
	}

	public double ToolPanelWidth { get; set; } = 760.0;

	public string FileName => string.Empty;

	public string FullFileName => Name;

	public bool SpartanMode { get; set; }

	public int Width
	{
		get
		{
			return leftWidth + rightWidth + 1;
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
			Set(ref height, value, Refresh, "Height");
		}
	}

	public bool AutoAdjustDataWidth { get; set; }

	public bool StretchData { get; set; }

	public bool AllowMultipleElementsPerLine { get; set; }

	public bool UseCustomHeaders { get; set; }

	public int MinimumScroll => 0;

	public int ScrollValue
	{
		get
		{
			return scrollValue;
		}
		set
		{
			Set(ref scrollValue, value.LimitToRange(MinimumScroll, MaximumScroll), Refresh, "ScrollValue");
		}
	}

	public int MaximumScroll => startOfNextSegment[startOfNextSegment.Count - 1] - 1;

	public ObservableCollection<RowHeader> Headers { get; } = new ObservableCollection<RowHeader>();

	public ObservableCollection<ColumnHeaderRow> ColumnHeaders => null;

	public int DataOffset => 0;

	public ICommand Scroll => StubCommand<Direction>(ref scrollCommand, ExecuteScroll);

	public double Progress => 0.0;

	public bool UpdateInProgress => false;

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

	public string AnchorText { get; set; }

	public bool AnchorTextVisible => false;

	public IDataModel Model => null;

	public bool HasTools => false;

	public bool Base10Length { get; set; }

	public ChangeHistory<ModelDelta> ChangeHistory { get; }

	public IToolTrayViewModel Tools => null;

	public byte[] FindBytes
	{
		get
		{
			return left[0].FindBytes;
		}
		set
		{
			foreach (IChildViewPort item in left.Concat(right))
			{
				item.FindBytes = value;
			}
			NotifyPropertyChanged("FindBytes");
			Refresh();
		}
	}

	public string Name => left[0].Parent.Name.Trim('*') + " -> " + right[0].Parent.Name.Trim('*');

	public bool IsMetadataOnlyChange => false;

	public ICommand Save { get; } = new StubCommand();

	public ICommand SaveAs => null;

	public ICommand ExportBackup => null;

	public ICommand Undo => null;

	public ICommand Redo => null;

	public ICommand Copy => null;

	public ICommand DeepCopy => null;

	public ICommand Clear => null;

	public ICommand SelectAll => null;

	public ICommand Goto => null;

	public ICommand ResetAlignment => null;

	public ICommand Back => null;

	public ICommand Forward => null;

	public ICommand Close => StubCommand(ref close, () =>
	{
		Closed?.Invoke(this, EventArgs.Empty);
	});

	public ICommand Diff => null;

	public ICommand DiffLeft => null;

	public ICommand DiffRight => null;

	public bool CanDuplicate => false;

	public bool CanIpsPatchRight => false;

	public bool CanUpsPatchRight => false;

	public bool CanFindFreeSpace => false;

	public event EventHandler PreviewScrollChanged;

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event EventHandler ClearMessage;

	public event EventHandler Closed;

	public event EventHandler<TabChangeRequestedEventArgs> RequestTabChange;

	public event EventHandler<IDataModel> RequestCloseOtherViewports;

	public event EventHandler<Action> RequestDelayedWork;

	public event EventHandler RequestMenuClose;

	public event EventHandler<Direction> RequestDiff;

	public event EventHandler<CanDiffEventArgs> RequestCanDiff;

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

	public new event PropertyChangedEventHandler PropertyChanged;

	public event NotifyCollectionChangedEventHandler CollectionChanged;

	event EventHandler ITabContent.RequestRefreshGotoShortcuts
	{
		add
		{
		}
		remove
		{
		}
	}

	public DiffViewPort(IEnumerable<IChildViewPort> leftChildren, IEnumerable<IChildViewPort> rightChildren)
	{
		left = leftChildren.ToList();
		right = rightChildren.ToList();
		EqualizeScroll(left, right);
		for (int i = 0; i < left.Count - 1; i++)
		{
			if (CompositeChildViewPort.TryCombine(left[i], left[i + 1], out CompositeChildViewPort leftResult) && CompositeChildViewPort.TryCombine(right[i], right[i + 1], out CompositeChildViewPort rightResult))
			{
				left[i] = leftResult;
				right[i] = rightResult;
				left.RemoveAt(i + 1);
				right.RemoveAt(i + 1);
				i--;
			}
		}
		leftWidth = ((left.Count == 0) ? 16 : Math.Min(32, left.Max((IChildViewPort child) => child.Width)));
		rightWidth = ((right.Count == 0) ? 16 : Math.Min(32, right.Max((IChildViewPort child) => child.Width)));
		startOfNextSegment = new List<int>();
		startOfNextSegment.Add(0);
		for (int i2 = 0; i2 < Math.Min(left.Count, right.Count); i2++)
		{
			startOfNextSegment.Add(startOfNextSegment[i2] + 1 + Math.Max(left[i2].Height, right[i2].Height));
		}
		foreach (IChildViewPort item in left)
		{
			item.RefreshHeaders();
		}
		foreach (IChildViewPort item2 in right)
		{
			item2.RefreshHeaders();
		}
	}

	public int LeftHeight(int index)
	{
		return left[index].Height;
	}

	public int RightHeight(int index)
	{
		return right[index].Height;
	}

	private void ExecuteScroll(Direction direction)
	{
		if (direction == Direction.Up)
		{
			ScrollValue--;
		}
		if (direction == Direction.Up)
		{
			ScrollValue++;
		}
		if (direction == Direction.PageUp)
		{
			ScrollValue -= height;
		}
		if (direction == Direction.PageDown)
		{
			ScrollValue += height;
		}
	}

	public IDataModel ModelFor(Point p)
	{
		var (childIndex, childLine) = ConvertLine(0);
		if (p.X == leftWidth)
		{
			return null;
		}
		if (p.X < leftWidth)
		{
			return left[childIndex].ModelFor(new Point(p.X, childLine));
		}
		return right[childIndex].ModelFor(new Point(p.X - leftWidth - 1, childLine));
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
		if (x < leftWidth)
		{
			RequestTabChange(this, new TabChangeRequestedEventArgs(left[0].Parent));
			(int childIndex, int childLine) tuple = ConvertLine(y);
			int childIndex = tuple.childIndex;
			int childLine = tuple.childLine;
			IChildViewPort child = left[childIndex];
			int targetAddress = child.DataOffset + child.Width * childLine;
			left[0].Parent.Goto.Execute(targetAddress + x);
		}
		else if (x > leftWidth + 1)
		{
			RequestTabChange(this, new TabChangeRequestedEventArgs(right[0].Parent));
			(int childIndex, int childLine) tuple2 = ConvertLine(y);
			int childIndex2 = tuple2.childIndex;
			int childLine2 = tuple2.childLine;
			IChildViewPort child2 = right[childIndex2];
			int targetAddress2 = child2.DataOffset + child2.Width * childLine2;
			right[0].Parent.Goto.Execute(targetAddress2 + x - leftWidth - 1);
		}
	}

	public IReadOnlyList<(int start, int end)> Find(string search, bool matchExactCase = false)
	{
		return Array.Empty<(int, int)>();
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
		return new List<IContextItem>
		{
			new ContextItem("Copy Address", (object arg) =>
			{
				IFileSystem fileSystem2 = (IFileSystem)arg;
				(int childIndex, int childLine) tuple = ConvertLine(point.Y);
				int item = tuple.childIndex;
				int item2 = tuple.childLine;
				int address = left[item].DataOffset + item2 * left[item].Width + point.X;
				if (point.X > leftWidth)
				{
					address = right[item].DataOffset + item2 * right[item].Width + point.X - leftWidth - 1;
				}
				fileSystem2.CopyText = address.ToAddress();
			})
		};
	}

	public bool IsSelected(Point point)
	{
		var (childIndex, childLine) = ConvertLine(point.Y);
		if (childIndex >= left.Count)
		{
			return false;
		}
		if (point.X < leftWidth)
		{
			return left[childIndex].IsSelected(new Point(point.X, childLine));
		}
		return right[childIndex].IsSelected(new Point(point.X - leftWidth - 1, childLine));
	}

	public bool IsTable(Point point)
	{
		return false;
	}

	private void Refresh(int unused)
	{
		FillCells();
	}

	public void Refresh()
	{
		FillCells();
	}

	public bool TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		return false;
	}

	private void EqualizeScroll(IList<IChildViewPort> left, IList<IChildViewPort> right)
	{
		for (int i = 0; i < left.Count; i++)
		{
			IFormattedRun leftRun = left[i].Model.GetNextRun(left[i].DataOffset);
			IFormattedRun rightRun = right[i].Model.GetNextRun(right[i].DataOffset);
			bool num = leftRun.Start <= left[i].DataOffset && (leftRun is ITableRun || leftRun is IStreamRun);
			bool rightIsFormatted = rightRun.Start <= right[i].DataOffset && (rightRun is ITableRun || rightRun is IStreamRun);
			if (!num & rightIsFormatted)
			{
				EqualizeScroll(right[i], left[i]);
			}
			else
			{
				EqualizeScroll(left[i], right[i]);
			}
		}
	}

	private void EqualizeScroll(IChildViewPort example, IChildViewPort change)
	{
		while (change.DataOffset > example.DataOffset)
		{
			change.Scroll.Execute(Direction.Left);
		}
		while (change.DataOffset < example.DataOffset)
		{
			change.Scroll.Execute(Direction.Right);
		}
		change.AutoAdjustDataWidth = false;
		change.PreferredWidth = example.PreferredWidth;
		change.Width = example.Width;
		change.Height = example.Height;
	}

	private (int childIndex, int childLine) ConvertLine(int parentLine)
	{
		int scrollLine = parentLine + scrollValue;
		if (scrollLine < 0)
		{
			return (childIndex: 0, childLine: scrollLine);
		}
		int index = startOfNextSegment.BinarySearch(scrollLine);
		if (index >= 0)
		{
			return (childIndex: index, childLine: 0);
		}
		index = ~index - 1;
		return (childIndex: index, childLine: scrollLine - startOfNextSegment[index]);
	}

	private void FillCells()
	{
		Headers.Clear();
		if (Width < 0 || Height < 0)
		{
			return;
		}
		cell = new HexElement[Width, Height];
		HexElement defaultCell = new HexElement(0, edited: false, Undefined.Instance);
		(int childIndex, int childLine) tuple = ConvertLine(0);
		int childIndex = tuple.childIndex;
		int childLine = tuple.childLine;
		for (int y = 0; y < Height; y++)
		{
			bool childIsValid = childIndex < left.Count;
			for (int x = 0; x < leftWidth; x++)
			{
				cell[x, y] = (childIsValid ? left[childIndex][x, childLine] : defaultCell);
			}
			cell[leftWidth, y] = defaultCell;
			for (int i = 0; i < rightWidth; i++)
			{
				cell[leftWidth + 1 + i, y] = (childIsValid ? right[childIndex][i, childLine] : defaultCell);
			}
			bool hasHeader = childIsValid && left[childIndex].Headers.Count > childLine;
			Headers.Add(hasHeader ? left[childIndex].Headers[childLine] : ((RowHeader)string.Empty));
			childLine++;
			if (childIsValid && y + scrollValue == startOfNextSegment[childIndex + 1] - 1)
			{
				childIndex++;
				childLine = 0;
			}
		}
		CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
	}
}
