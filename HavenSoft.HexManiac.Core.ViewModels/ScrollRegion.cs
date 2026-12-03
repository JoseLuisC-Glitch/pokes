using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class ScrollRegion : ViewModelCore
{
	public static readonly IReadOnlyDictionary<Direction, Point> DirectionToDif = new Dictionary<Direction, Point>
	{
		{
			Direction.Up,
			new Point(0, -1)
		},
		{
			Direction.Down,
			new Point(0, 1)
		},
		{
			Direction.Left,
			new Point(-1, 0)
		},
		{
			Direction.Right,
			new Point(1, 0)
		}
	};

	private readonly StubCommand scroll;

	private readonly TryGetUsefulHeader tryGetUsefulHeader;

	private readonly IRaiseErrorTab raiseErrorTab;

	private int dataIndex;

	private int width;

	private int height;

	private int scrollValue;

	private int maximumScroll;

	private int dataLength;

	private int tableStart;

	private int tableLength;

	private bool allowTableMode;

	private bool useCustomHeaders;

	private bool headerNeedsUpdate;

	private bool deferHeader;

	public bool AllowSingleTableMode
	{
		get
		{
			return allowTableMode;
		}
		set
		{
			Set(ref allowTableMode, value, (bool arg) =>
			{
				ClearTableMode();
			}, "AllowSingleTableMode");
		}
	}

	public IToolTrayViewModel Scheduler { get; set; }

	public ICommand Scroll => scroll;

	public int DataIndex
	{
		get
		{
			return dataIndex;
		}
		private set
		{
			int dif = value - dataIndex;
			if (TryUpdate(ref dataIndex, value, "DataIndex"))
			{
				ScrollChanged?.Invoke(this, dif);
				UpdateScrollRange();
			}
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
			value = value.LimitToRange(4, int.MaxValue);
			if (value != width)
			{
				int oldWidth = width;
				width = value;
				UpdateScrollRange();
				NotifyPropertyChanged(oldWidth, "Width");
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
			value = value.LimitToRange(1, int.MaxValue);
			if (value != height)
			{
				int oldHeight = height;
				height = value;
				UpdateScrollRange();
				NotifyPropertyChanged(oldHeight, "Height");
			}
		}
	}

	public int ScrollValue
	{
		get
		{
			return scrollValue;
		}
		set
		{
			value = value.LimitToRange(MinimumScroll, MaximumScroll);
			int dif = value - scrollValue;
			if (dif != 0)
			{
				DataIndex += dif * width;
				NotifyPropertyChanged(value - dif, "ScrollValue");
			}
		}
	}

	public bool IsSingleTableMode => tableLength != 0;

	public int MinimumScroll
	{
		get
		{
			if (tableLength == 0)
			{
				return 0;
			}
			return CalculateEffectiveDataLength(tableStart) / width;
		}
	}

	public int MaximumScroll
	{
		get
		{
			if (tableLength == 0)
			{
				return maximumScroll;
			}
			return Math.Max((int)Math.Ceiling((double)CalculateEffectiveDataLength(tableStart + tableLength) / (double)width) - 1, 0);
		}
		private set
		{
			TryUpdate(ref maximumScroll, value, "MaximumScroll");
		}
	}

	public bool UseCustomHeaders
	{
		get
		{
			return useCustomHeaders;
		}
		set
		{
			if (TryUpdate(ref useCustomHeaders, value, "UseCustomHeaders"))
			{
				UpdateHeaders();
			}
		}
	}

	public int DataStart
	{
		get
		{
			if (tableLength != 0)
			{
				return tableStart;
			}
			return 0;
		}
	}

	public int DataLength
	{
		get
		{
			if (tableLength == 0)
			{
				return dataLength;
			}
			return tableStart + tableLength;
		}
		set
		{
			if (TryUpdate(ref dataLength, value, "DataLength"))
			{
				UpdateScrollRange();
				if (dataLength > 33554432)
				{
					raiseErrorTab?.RaiseError("gba games cannot be longer than 0x2000000 bytes.");
				}
			}
		}
	}

	public ObservableCollection<RowHeader> Headers { get; } = new ObservableCollection<RowHeader>();

	public event EventHandler<int> ScrollChanged;

	public event EventHandler HeadersChanged;

	public static bool DefaultHeaderStrategy(int address, out string header)
	{
		header = null;
		return false;
	}

	public ScrollRegion(TryGetUsefulHeader headerStratey = null, IRaiseErrorTab raiseErrorTab = null)
	{
		tryGetUsefulHeader = headerStratey ?? new TryGetUsefulHeader(DefaultHeaderStrategy);
		width = 4;
		height = 4;
		this.raiseErrorTab = raiseErrorTab;
		scroll = new StubCommand
		{
			CanExecute = (object args) => dataLength > 0,
			Execute = (object args) =>
			{
				ScrollExecuted((Direction)args);
			}
		};
		UpdateHeaders();
	}

	public int ViewPointToDataIndex(Point p)
	{
		return p.Y * width + p.X + dataIndex;
	}

	public Point DataIndexToViewPoint(int index)
	{
		index -= dataIndex;
		if (index >= 0)
		{
			return new Point(index % width, index / width);
		}
		return new Point(width - -index % width, index / width - 1);
	}

	/// <summary>
	/// Scrolls the view, changing the ScrollValue and DataIndex, so that the provided point comes into view.
	/// If scrolling is required, the method returns true and the point argument is adjusted based on the scrolling.
	/// If scrolling is not required, the method returns false.
	/// </summary>
	public bool ScrollToPoint(ref Point point)
	{
		while (point.X < 0)
		{
			point += new Point(width, -1);
		}
		while (point.X >= width)
		{
			point -= new Point(width, -1);
		}
		if (point.Y < 0)
		{
			ScrollValue += point.Y;
			point = new Point(point.X, 0);
			return true;
		}
		if (point.Y >= height)
		{
			ScrollValue += point.Y + 1 - height;
			point = new Point(point.X, height - 1);
			return true;
		}
		return false;
	}

	public void SetTableMode(int start, int length)
	{
		if ((tableStart != start || tableLength != length) && (allowTableMode || length == 0))
		{
			tableStart = start;
			tableLength = length;
			NotifyPropertyChanged("MinimumScroll");
			NotifyPropertyChanged("MaximumScroll");
			NotifyPropertyChanged("DataLength");
			UpdateHeaders();
		}
	}

	public void ClearTableMode()
	{
		SetTableMode(0, 0);
	}

	private void ScrollExecuted(Direction direction)
	{
		Point dif = DirectionToDif[direction];
		if (dif.Y != 0)
		{
			ScrollValue += dif.Y;
			return;
		}
		DataIndex = (dataIndex + dif.X).LimitToRange(1 - width, dataLength - 1);
		ClearTableMode();
	}

	private void UpdateScrollRange()
	{
		if (width >= 1 && height >= 1 && dataLength >= 1)
		{
			int lineCount = (int)Math.Ceiling((double)CalculateEffectiveDataLength() / (double)width);
			if (tableLength != 0)
			{
				NotifyPropertyChanged("MinimumScroll");
			}
			MaximumScroll = Math.Max(lineCount - 1, 0);
			if (MinimumScroll > MaximumScroll)
			{
				throw new InvalidOperationException($"MinimumScroll({MinimumScroll}) is bigger than MaximumScroll({MaximumScroll}): TableStart={tableStart}, TableLength={tableLength}, Width={width}");
			}
			int newCurrentScroll = (int)Math.Ceiling((double)dataIndex / (double)width);
			if (newCurrentScroll < 0)
			{
				DataIndex += Width * -newCurrentScroll;
				newCurrentScroll = 0;
			}
			scrollValue = newCurrentScroll;
			if (Scheduler != null)
			{
				Scheduler.Schedule(UpdateHeaders);
			}
			else
			{
				UpdateHeaders();
			}
		}
	}

	public void DeferHeader()
	{
		deferHeader = true;
	}

	public void UpdateDeferedHeader()
	{
		deferHeader = false;
		if (headerNeedsUpdate)
		{
			UpdateHeaders();
		}
	}

	public void UpdateHeaders()
	{
		headerNeedsUpdate = deferHeader;
		if (deferHeader)
		{
			return;
		}
		while (Headers.Count > Height)
		{
			Headers.RemoveAt(Headers.Count - 1);
		}
		for (int i = 0; i < Height; i++)
		{
			int address = dataIndex + i * Width;
			if (!useCustomHeaders || !tryGetUsefulHeader(address, out var hexAddress))
			{
				hexAddress = address.ToString("X6");
				if (address < 0)
				{
					hexAddress = string.Empty;
				}
			}
			if (address >= DataLength)
			{
				hexAddress = string.Empty;
			}
			if (Headers.Count > i)
			{
				Headers[i] = hexAddress;
			}
			else
			{
				Headers.Add(hexAddress);
			}
		}
		HeadersChanged.Raise(this);
	}

	/// <summary>
	/// If the data is offset in a strange way, there may be some blank spaces we have
	/// to display at the start of the data. The 'effective data length' is the length
	/// of whatever actual data we have, plus the extra blank space on the first row.
	/// </summary>
	private int CalculateEffectiveDataLength(int virtualDataLength = -1)
	{
		if (virtualDataLength == -1)
		{
			virtualDataLength = dataLength;
		}
		int effectiveDataLength = virtualDataLength;
		int columnOffset = DataIndex % width;
		if (columnOffset != 0)
		{
			effectiveDataLength += width - columnOffset;
		}
		return effectiveDataLength;
	}
}
