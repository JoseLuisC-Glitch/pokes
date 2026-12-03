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

public class SearchResultsViewPort : ViewModelCore, IViewPort, ITabContent, INotifyPropertyChanged, INotifyCollectionChanged
{
	private readonly StubCommand scroll;

	private readonly StubCommand close;

	private readonly List<IChildViewPort> children = new List<IChildViewPort>();

	private readonly Dictionary<IViewPort, int> firstChildToUseParent = new Dictionary<IViewPort, int>();

	private readonly List<SelectionRange> childrenSelection = new List<SelectionRange>();

	private int width;

	private int height;

	private int scrollValue;

	private int maxScrollValue;

	public int ChildViewCount => children.Count;

	public int ResultCount => children.Sum((IChildViewPort child) => (!(child is CompositeChildViewPort compositeChildViewPort)) ? 1 : compositeChildViewPort.Count);

	public HexElement this[int x, int y]
	{
		get
		{
			var (childIndex, line) = GetChildLine(y);
			if (line < 0 && x == 3 && childIndex < children.Count && firstChildToUseParent[children[childIndex].Parent] == childIndex)
			{
				return new HexElement(0, edited: false, new UnderEdit(null, "Results from " + children[childIndex].FileName, width));
			}
			if (line < 0 || childIndex >= children.Count)
			{
				return HexElement.Undefined;
			}
			return children[childIndex][x, line];
		}
	}

	public int Width
	{
		get
		{
			return width;
		}
		set
		{
			if (TryUpdate(ref width, value, "Width"))
			{
				NotifyCollectionChanged();
			}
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
			if (TryUpdate(ref height, value, "Height"))
			{
				NotifyCollectionChanged();
			}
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
			PreviewScrollChanged?.Invoke(this, EventArgs.Empty);
			value = value.LimitToRange(0, MaximumScroll);
			if (TryUpdate(ref scrollValue, value, "ScrollValue"))
			{
				NotifyCollectionChanged();
			}
		}
	}

	public int MaximumScroll
	{
		get
		{
			return maxScrollValue;
		}
		private set
		{
			TryUpdate(ref maxScrollValue, value, "MaximumScroll");
		}
	}

	public ObservableCollection<RowHeader> Headers { get; } = new ObservableCollection<RowHeader>();

	public ICommand Scroll => scroll;

	public int DataOffset
	{
		get
		{
			(int childIndex, int childLineNumber) childLine = GetChildLine(0);
			int childIndex = childLine.childIndex;
			int line = childLine.childLineNumber;
			IChildViewPort child = children[childIndex];
			return child.Width * line + child.DataOffset;
		}
	}

	public double ToolPanelWidth { get; set; } = 760.0;

	public string Name { get; }

	public string FullFileName { get; }

	public string FileName => string.Empty;

	public bool SpartanMode { get; set; }

	public bool IsMetadataOnlyChange => false;

	public byte[] FindBytes { get; set; }

	public ICommand Save { get; } = new StubCommand();

	public ICommand SaveAs { get; } = new StubCommand();

	public ICommand ExportBackup => null;

	public ICommand Undo { get; } = new StubCommand();

	public ICommand Redo { get; } = new StubCommand();

	public ICommand Copy { get; } = new StubCommand();

	public ICommand DeepCopy { get; } = new StubCommand();

	public ICommand Diff => null;

	public ICommand DiffLeft => null;

	public ICommand DiffRight => null;

	public ICommand Clear { get; } = new StubCommand();

	public ICommand SelectAll { get; } = new StubCommand();

	public ICommand Goto => null;

	public ICommand ResetAlignment { get; } = new StubCommand();

	public ICommand Back { get; } = new StubCommand();

	public ICommand Forward { get; } = new StubCommand();

	public ICommand Close => close;

	public bool CanDuplicate => false;

	public bool Base10Length { get; set; }

	public bool UpdateInProgress => false;

	public double Progress => 0.0;

	public IDataModel Model => null;

	public bool HasTools => false;

	public bool AutoAdjustDataWidth { get; set; }

	public bool StretchData { get; set; }

	public bool AllowMultipleElementsPerLine { get; set; }

	public ChangeHistory<ModelDelta> ChangeHistory { get; }

	public IToolTrayViewModel Tools { get; } = new SearchResultsTools();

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

	public ObservableCollection<ColumnHeaderRow> ColumnHeaders { get; }

	public bool CanIpsPatchRight => false;

	public bool CanUpsPatchRight => false;

	public bool CanFindFreeSpace => false;

	public bool UseCustomHeaders
	{
		get
		{
			return children.FirstOrDefault()?.UseCustomHeaders ?? false;
		}
		set
		{
			children.ForEach((IChildViewPort child) =>
			{
				child.UseCustomHeaders = value;
			});
			UpdateHeaders();
		}
	}

	public event EventHandler PreviewScrollChanged;

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event EventHandler ClearMessage;

	public event EventHandler Closed;

	public event NotifyCollectionChangedEventHandler CollectionChanged;

	public event EventHandler<TabChangeRequestedEventArgs> RequestTabChange;

	public event EventHandler<IDataModel> RequestCloseOtherViewports;

	public event EventHandler<Action> RequestDelayedWork;

	public event EventHandler RequestMenuClose;

	public event EventHandler<Direction> RequestDiff;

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

	public event EventHandler<CanDiffEventArgs> RequestCanDiff;

	event EventHandler ITabContent.RequestRefreshGotoShortcuts
	{
		add
		{
		}
		remove
		{
		}
	}

	public void Duplicate()
	{
	}

	public IDataModel ModelFor(Point p)
	{
		var (childIndex, line) = GetChildLine(p.Y);
		if (line == -1 || childIndex >= children.Count)
		{
			return null;
		}
		return children[childIndex].ModelFor(new Point(p.X, line));
	}

	public void IpsPatchRight()
	{
	}

	public void UpsPatchRight()
	{
	}

	public SearchResultsViewPort(string searchTerm)
	{
		FullFileName = "Results for " + searchTerm;
		Name = ((searchTerm.Length > 24) ? (searchTerm.Substring(0, 23) + "…") : searchTerm);
		width = 4;
		height = 4;
		scroll = new StubCommand
		{
			CanExecute = (object arg) => (Direction)arg != Direction.Left && (Direction)arg != Direction.Right,
			Execute = (object arg) =>
			{
				Direction direction = (Direction)arg;
				if (direction == Direction.Up)
				{
					ScrollValue--;
				}
				if (direction == Direction.Down)
				{
					ScrollValue++;
				}
			}
		};
		close = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				Closed?.Invoke(this, EventArgs.Empty);
			}
		};
	}

	public void Add(IChildViewPort child, int start, int end)
	{
		SelectionRange range = new SelectionRange
		{
			Start = start,
			End = end
		};
		if (children.Count > 0)
		{
			int previousHeight = children.Last().Height;
			if (CompositeChildViewPort.TryCombine(children.Last(), child, out CompositeChildViewPort combo))
			{
				children[children.Count - 1] = combo;
				if (childrenSelection[children.Count - 1] is SelectionRangeGroup group)
				{
					group.Add(range);
				}
				else
				{
					childrenSelection[children.Count - 1] = new SelectionRangeGroup
					{
						childrenSelection[children.Count - 1],
						range
					};
				}
				maxScrollValue += combo.Height - previousHeight;
				combo.RefreshHeaders();
				NotifyCollectionChanged();
				return;
			}
		}
		child.RefreshHeaders();
		children.Add(child);
		childrenSelection.Add(range);
		maxScrollValue += child.Height;
		width = Math.Max(width, child.Width);
		if (children.Count > 1)
		{
			maxScrollValue++;
		}
		if (!firstChildToUseParent.ContainsKey(child.Parent))
		{
			firstChildToUseParent.Add(child.Parent, children.Count - 1);
		}
		NotifyCollectionChanged();
	}

	public IChildViewPort CreateChildView(int startAddress, int endAddress)
	{
		throw new NotImplementedException();
	}

	public IReadOnlyList<(int, int)> Find(string search, bool matchExactCase = false)
	{
		return new (int, int)[0];
	}

	public void FindFreeSpace(IFileSystem fs)
	{
	}

	public bool IsSelected(Point point)
	{
		int x = point.X;
		int y = point.Y;
		int x2 = x;
		int y2 = y;
		if (y2 < 0 || y2 > height || x2 < 0 || x2 > width)
		{
			return false;
		}
		var (childIndex, line) = GetChildLine(y2);
		if (line == -1 || childIndex >= children.Count)
		{
			return false;
		}
		return children[childIndex].IsSelected(new Point(x2, line));
	}

	public bool IsTable(Point point)
	{
		return false;
	}

	public void FollowLink(int x, int y)
	{
		if (y < 0 || y > height || x < 0 || x > width)
		{
			return;
		}
		var (childIndex, line) = GetChildLine(y);
		if (line == -1 || childIndex >= children.Count)
		{
			return;
		}
		IChildViewPort child = children[childIndex];
		IViewPort parent = child.Parent;
		RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(parent));
		var (compositeChildIndex, compositeLine) = GetChildLineFromComposite(child, line);
		if (compositeChildIndex >= 0)
		{
			child = ((CompositeChildViewPort)child)[compositeChildIndex];
		}
		if (compositeLine >= 0)
		{
			line = compositeLine;
		}
		SelectionRange range = childrenSelection[childIndex];
		if (compositeChildIndex == -1 && range is SelectionRangeGroup)
		{
			return;
		}
		if (range is SelectionRangeGroup group)
		{
			range = group[compositeChildIndex];
		}
		if (child.Model.GetNextRun(child.DataOffset) is ITableRun)
		{
			if (child is ChildViewPort)
			{
				parent.Goto.Execute(range.Start);
				parent.ScrollValue -= y;
			}
			else
			{
				parent.Goto.Execute(child.DataOffset);
				parent.ScrollValue += line - y;
			}
			if (parent.Height == Height)
			{
				parent.ScrollValue += 3;
			}
		}
		else
		{
			int dataOffset = Math.Max(0, child.DataOffset);
			parent.Goto.Execute(dataOffset.ToString("X6"));
			parent.ScrollValue += line - y;
		}
		if (parent is ViewPort viewPort)
		{
			SelectRange(viewPort, range);
		}
	}

	public static void SelectRange(ViewPort viewPort, SelectionRange range)
	{
		viewPort.SelectionStart = viewPort.ConvertAddressToViewPoint(range.Start);
		viewPort.SelectionEnd = viewPort.ConvertAddressToViewPoint(range.End);
	}

	public void ExpandSelection(int x, int y)
	{
		FollowLink(x, y);
	}

	public void ConsiderReload(IFileSystem fileSystem)
	{
	}

	public void FindAllSources(int x, int y)
	{
		if (y >= 0 && y <= height && x >= 0 && x <= width)
		{
			(int childIndex, int childLineNumber) childLine = GetChildLine(y);
			var (childIndex, _) = childLine;
			if (childLine.childLineNumber != -1 && childIndex < children.Count)
			{
				children[childIndex].FindAllSources(x, y);
			}
		}
	}

	public IReadOnlyList<IContextItem> GetContextMenuItems(Point selectionPoint, IFileSystem fileSystem)
	{
		return new ContextItem[1]
		{
			new ContextItem("Open in Main Tab", (object arg) =>
			{
				FollowLink(selectionPoint.X, selectionPoint.Y);
				RequestMenuClose?.Invoke(this, EventArgs.Empty);
			})
			{
				ShortcutText = "Ctrl+Click"
			}
		};
	}

	public void Refresh()
	{
		children.ForEach((IChildViewPort child) =>
		{
			child.Refresh();
		});
	}

	public bool TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		return false;
	}

	private void NotifyCollectionChanged()
	{
		if (children.Count != 0)
		{
			UpdateHeaders();
			CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
		}
	}

	private void UpdateHeaders()
	{
		Headers.Clear();
		for (int i = 0; i < height; i++)
		{
			var (childIndex, line) = GetChildLine(i);
			if (line == -1 || childIndex >= children.Count)
			{
				Headers.Add(new RowHeader
				{
					Content = string.Empty
				});
			}
			else
			{
				Headers.Add(children[childIndex].Headers[line]);
			}
		}
	}

	/// <param name="y">0 is the first line in the view</param>
	/// <returns>
	/// Which child (and which line of that child) should be used to represent the y-line in the view,
	/// based on scrolling in the overall search results and within each individual result.
	/// </returns>
	private (int childIndex, int childLineNumber) GetChildLine(int y)
	{
		int line = y + scrollValue - 1;
		int childIndex;
		for (childIndex = 0; childIndex < children.Count && children[childIndex].Height <= line; childIndex++)
		{
			line -= children[childIndex].Height + 1;
		}
		return (childIndex: childIndex, childLineNumber: line);
	}

	private (int childIndex, int childLineNumber) GetChildLineFromComposite(IChildViewPort viewPort, int line)
	{
		if (!(viewPort is CompositeChildViewPort composite))
		{
			return (childIndex: -1, childLineNumber: -1);
		}
		for (int i = composite.Count - 1; i >= 0; i--)
		{
			ChildViewPort child = (ChildViewPort)composite[i];
			if (child.SelectionStart.Y <= line)
			{
				return (childIndex: i, childLineNumber: child.SelectionStart.Y);
			}
		}
		return (childIndex: -1, childLineNumber: -1);
	}
}
