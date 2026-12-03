using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class Selection : ViewModelCore
{
	private const int DefaultPreferredWidth = 16;

	/// <summary>
	/// Widest row the data view will align to. Tables from decomp-based ROMs (pokeemerald-expansion) have elements larger than 256 bytes.
	/// </summary>
	public const int MaxDataWidth = 1024;

	private readonly IDataModel model;

	private readonly ChangeHistory<ModelDelta> history;

	private readonly GetSelectionSpan getSpan;

	private readonly StubCommand moveSelectionStart = new StubCommand();

	private readonly StubCommand moveSelectionEnd = new StubCommand();

	private readonly StubCommand gotoCommand = new StubCommand();

	private readonly StubCommand resetAlignmentCommand = new StubCommand();

	private readonly StubCommand forward = new StubCommand();

	private readonly StubCommand backward = new StubCommand();

	private readonly Stack<JumpInfo> backStack = new Stack<JumpInfo>();

	private readonly Stack<JumpInfo> forwardStack = new Stack<JumpInfo>();

	private int preferredWidth = 16;

	private int maxWidth = 4;

	private Point rawSelectionStart;

	private Point selectionStart;

	private Point rawSelectionEnd;

	private Point selectionEnd;

	private bool autoAdjustDataWidth = true;

	private bool allowMultipleElementsPerLine;

	public Point SelectionStart
	{
		get
		{
			return selectionStart;
		}
		set
		{
			int index = Scroll.ViewPointToDataIndex(value);
			int max = (Scroll.IsSingleTableMode ? (Scroll.DataLength - 1) : Scroll.DataLength);
			value = Scroll.DataIndexToViewPoint(index.LimitToRange(Scroll.DataStart, max));
			if (!selectionStart.Equals(value))
			{
				if (!Scroll.ScrollToPoint(ref value))
				{
					PreviewSelectionStartChanged?.Invoke(this, selectionStart);
				}
				rawSelectionStart = value;
				rawSelectionEnd = value;
				var (start, end) = getSpan(rawSelectionStart);
				TryUpdate(ref selectionStart, start, "SelectionStart");
				TryUpdate(ref selectionEnd, end, "SelectionEnd");
				UpdateHeaderSelection();
			}
		}
	}

	public Point SelectionEnd
	{
		get
		{
			return selectionEnd;
		}
		set
		{
			int index = Scroll.ViewPointToDataIndex(value);
			int max = (Scroll.IsSingleTableMode ? (Scroll.DataLength - 1) : Scroll.DataLength);
			value = Scroll.DataIndexToViewPoint(index.LimitToRange(Scroll.DataStart, max));
			if (!selectionEnd.Equals(value))
			{
				Scroll.ScrollToPoint(ref value);
				rawSelectionEnd = value;
				int startIndex = Scroll.ViewPointToDataIndex(rawSelectionStart);
				int endIndex = Scroll.ViewPointToDataIndex(rawSelectionEnd);
				UpdateHeaderSelection();
				if (startIndex == endIndex)
				{
					var (start, end) = getSpan(rawSelectionStart);
					TryUpdate(ref selectionStart, start, "SelectionStart");
					TryUpdate(ref selectionEnd, end, "SelectionEnd");
				}
				else if (startIndex < endIndex)
				{
					TryUpdate(ref selectionStart, getSpan(rawSelectionStart).start, "SelectionStart");
					TryUpdate(ref selectionEnd, getSpan(rawSelectionEnd).end, "SelectionEnd");
				}
				else if (startIndex > endIndex)
				{
					TryUpdate(ref selectionEnd, getSpan(rawSelectionEnd).start, "SelectionEnd");
					TryUpdate(ref selectionStart, getSpan(rawSelectionStart).end, "SelectionStart");
				}
			}
		}
	}

	public int PreferredWidth
	{
		get
		{
			return preferredWidth;
		}
		set
		{
			if (TryUpdate(ref preferredWidth, value, "PreferredWidth"))
			{
				ChangeWidth(maxWidth);
			}
		}
	}

	public bool AutoAdjustDataWidth
	{
		get
		{
			return autoAdjustDataWidth;
		}
		set
		{
			Set(ref autoAdjustDataWidth, value, "AutoAdjustDataWidth");
		}
	}

	public bool AllowMultipleElementsPerLine
	{
		get
		{
			return allowMultipleElementsPerLine;
		}
		set
		{
			Set(ref allowMultipleElementsPerLine, value, "AllowMultipleElementsPerLine");
		}
	}

	public ICommand MoveSelectionStart => moveSelectionStart;

	public ICommand MoveSelectionEnd => moveSelectionEnd;

	public ICommand Goto => gotoCommand;

	public ICommand ResetAlignment => resetAlignmentCommand;

	public ICommand Forward => forward;

	public ICommand Back => backward;

	public ScrollRegion Scroll { get; }

	public event EventHandler<SelectionTabChangeArgs> RequestTabChanged;

	public event EventHandler<string> OnError;

	/// <summary>
	/// The owner may have something special going on with the selected point.
	/// Warn the owner before the selection changes, in case they need to do cleanup.
	/// Note that this function is expected to pass the _old_ selection value
	/// </summary>
	public event EventHandler<Point> PreviewSelectionStartChanged;

	private void UpdateHeaderSelection()
	{
		if (Scroll?.Headers != null)
		{
			for (int i = 0; i < Scroll.Headers.Count; i++)
			{
				Scroll.Headers[i].IsSelected = i == rawSelectionStart.Y && i == rawSelectionEnd.Y;
			}
		}
	}

	public Selection(ScrollRegion scrollRegion, IDataModel model, ChangeHistory<ModelDelta> history, GetSelectionSpan getSpan = null)
	{
		Selection selection = this;
		this.model = model;
		this.history = history;
		this.getSpan = getSpan ?? new GetSelectionSpan(GetDefaultSelectionSpan);
		Scroll = scrollRegion;
		Scroll.ScrollChanged += (object? sender, int e) =>
		{
			selection.ShiftSelectionFromScroll(e);
		};
		Scroll.HeadersChanged += (object? sender, EventArgs e) =>
		{
			selection.UpdateHeaderSelection();
		};
		moveSelectionStart.CanExecute = (object args) => true;
		moveSelectionStart.Execute = (object args) =>
		{
			selection.MoveSelectionStartExecuted((Direction)args);
		};
		moveSelectionEnd.CanExecute = (object args) => true;
		moveSelectionEnd.Execute = (object args) =>
		{
			selection.MoveSelectionEndExecuted((Direction)args);
		};
		resetAlignmentCommand.CanExecute = (object args) => true;
		resetAlignmentCommand.Execute = (object args) =>
		{
			selection.GotoAddressAndAlign(selection.Scroll.DataIndex, 16);
		};
		gotoCommand = new StubCommand
		{
			CanExecute = (object args) =>
			{
				if (args is string text)
				{
					string text2 = text.Replace('<'.ToString(), string.Empty).Replace('>'.ToString(), string.Empty).ToLower();
					if (text2 == "null")
					{
						return false;
					}
				}
				return true;
			},
			Execute = (object args) =>
			{
				SelectionGotoArgs selectionGotoArgs = args as SelectionGotoArgs;
				if (selectionGotoArgs != null)
				{
					args = selectionGotoArgs.Text;
				}
				if (args is int num)
				{
					args = num.ToString("X6");
				}
				string address = args.ToString().Trim();
				if (address.StartsWith('@'.ToString()))
				{
					address = address.Substring(1);
				}
				if (address.StartsWith('<'.ToString()))
				{
					address = address.Substring(1);
				}
				if (address.EndsWith('>'.ToString()))
				{
					address = address.Substring(0, address.Length - 1);
				}
				if (address.StartsWith("0x"))
				{
					address = address.Substring(2);
				}
				int result = 0;
				string[] array = address.Split("+");
				if (array != null && array.Length == 2)
				{
					address = array[0];
					int.TryParse(array[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out result);
				}
				else
				{
					string[] array2 = address.Split("-");
					if (array2 != null && array2.Length == 2 && !address.StartsWith("maps.bank") && int.TryParse(array2[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out result))
					{
						address = array2[0];
						result = -result;
					}
				}
				using (ModelCacheScope.CreateScope(selection.model))
				{
					int result2 = -1;
					if (address.Contains("(") && address.Contains(")"))
					{
						string[] array3 = address.Split(new char[2] { '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
						address = array3[0];
						if (array3.Length == 2)
						{
							int.TryParse(array3[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out result2);
						}
					}
					int addressFromAnchor = selection.model.GetAddressFromAnchor(new ModelDelta(), -1, address);
					int result3;
					if (addressFromAnchor == -134217728 && result2 > 0)
					{
						int num2 = model.FindFreeSpace(selection.model.FreeSpaceStart, result2);
						selection.model.ObserveAnchorWritten(history.CurrentChange, address, new NoInfoRun(num2));
						selection.GotoAddress(num2 + result);
					}
					else if (addressFromAnchor != -134217728)
					{
						selection.GotoAddress(addressFromAnchor + result);
					}
					else if (int.TryParse(address, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out result3))
					{
						if (result3 >= 134217728)
						{
							result3 -= 134217728;
						}
						selection.GotoAddress(result3 + result);
					}
					else
					{
						address = address.ToLower().Trim();
						IReadOnlyList<string> extendedAutocompleteOptions = model.GetExtendedAutocompleteOptions(address);
						if (extendedAutocompleteOptions.Count == 1)
						{
							addressFromAnchor = selection.model.GetAddressFromAnchor(new ModelDelta(), -1, extendedAutocompleteOptions[0]);
							selection.GotoAddress(addressFromAnchor + result);
						}
						else if (extendedAutocompleteOptions.Count > 1)
						{
							List<string> list = extendedAutocompleteOptions.Where((string option) => option.ToLower().Contains(address)).ToList();
							if (list.Count > 0)
							{
								string text = list.OrderBy((string match) => match.Split("/").Last().Length).First();
								addressFromAnchor = selection.model.GetAddressFromAnchor(new ModelDelta(), -1, text);
								if (addressFromAnchor == -134217728)
								{
									IReadOnlyList<int> matchedWords = selection.model.GetMatchedWords(text);
									if (matchedWords.Count == 1)
									{
										addressFromAnchor = matchedWords[0];
									}
									else if (matchedWords.Count > 1 && (object)selectionGotoArgs != null)
									{
										selectionGotoArgs.Container.OpenSearchResultsTab(text, matchedWords.Select((int match) => (match, match)).ToList());
										return;
									}
								}
							}
							else
							{
								addressFromAnchor = selection.model.GetAddressFromAnchor(new ModelDelta(), -1, extendedAutocompleteOptions[0]);
							}
							selection.GotoAddress(addressFromAnchor + result);
						}
						else
						{
							selection.OnError?.Invoke(selection, "Unable to goto address '" + address + "'");
						}
					}
				}
			}
		};
		backward = new StubCommand
		{
			CanExecute = (object args) => selection.backStack.Count > 0,
			Execute = (object args) =>
			{
				if (selection.backStack.Count != 0)
				{
					int num = selection.Scroll.ViewPointToDataIndex(selection.SelectionStart);
					if (num < selection.Scroll.DataIndex || num > selection.Scroll.DataIndex + selection.Scroll.Width * selection.Scroll.Height)
					{
						num = selection.Scroll.DataIndex;
					}
					JumpInfo jumpInfo = selection.backStack.Pop();
					if (selection.backStack.Count == 0)
					{
						selection.backward.CanExecuteChanged.Invoke(selection.backward, EventArgs.Empty);
					}
					if (jumpInfo.Tab != null)
					{
						selection.RequestTabChanged?.Invoke(selection, new SelectionTabChangeArgs(jumpInfo.Tab, IsBackArrow: true));
					}
					else
					{
						selection.forwardStack.Push(new JumpInfo(selection.Scroll.DataIndex, num));
						if (selection.forwardStack.Count == 1)
						{
							selection.forward.CanExecuteChanged.Invoke(selection.forward, EventArgs.Empty);
						}
						selection.GotoAddressHelper(jumpInfo.ViewStart);
						selection.SelectionStart = selection.Scroll.DataIndexToViewPoint(jumpInfo.SelectionStart);
					}
				}
			}
		};
		forward = new StubCommand
		{
			CanExecute = (object args) => selection.forwardStack.Count > 0,
			Execute = (object args) =>
			{
				if (selection.forwardStack.Count != 0)
				{
					int num = selection.Scroll.ViewPointToDataIndex(selection.SelectionStart);
					if (num < selection.Scroll.DataIndex || num > selection.Scroll.DataIndex + selection.Scroll.Width * selection.Scroll.Height)
					{
						num = selection.Scroll.DataIndex;
					}
					JumpInfo jumpInfo = selection.forwardStack.Pop();
					if (selection.forwardStack.Count == 0)
					{
						selection.forward.CanExecuteChanged.Invoke(selection.forward, EventArgs.Empty);
					}
					if (jumpInfo.Tab != null)
					{
						selection.RequestTabChanged?.Invoke(selection, new SelectionTabChangeArgs(jumpInfo.Tab, IsBackArrow: false));
					}
					else
					{
						selection.backStack.Push(new JumpInfo(selection.Scroll.DataIndex, num));
						if (selection.backStack.Count == 1)
						{
							selection.backward.CanExecuteChanged.Invoke(selection.backward, EventArgs.Empty);
						}
						selection.GotoAddressHelper(jumpInfo.ViewStart);
						selection.SelectionStart = selection.Scroll.DataIndexToViewPoint(jumpInfo.SelectionStart);
					}
				}
			}
		};
	}

	public bool IsSelected(Point point)
	{
		if (point.X < 0 || point.X >= Scroll.Width)
		{
			return false;
		}
		int val = Scroll.ViewPointToDataIndex(SelectionStart);
		int selectionEnd = Scroll.ViewPointToDataIndex(SelectionEnd);
		int middle = Scroll.ViewPointToDataIndex(point);
		int leftEdge = Math.Min(val, selectionEnd);
		int rightEdge = Math.Max(val, selectionEnd);
		if (leftEdge <= middle)
		{
			return middle <= rightEdge;
		}
		return false;
	}

	/// <summary>
	/// Changing the scrollregion's width visibly moves the selection.
	/// But if we updated the selection using SelectionStart and SelectionEnd, it would auto-scroll.
	/// </summary>
	public void ChangeWidth(int newWidth)
	{
		maxWidth = newWidth;
		int rawStart = Scroll.ViewPointToDataIndex(rawSelectionStart);
		int rawEnd = Scroll.ViewPointToDataIndex(rawSelectionEnd);
		int start = Scroll.ViewPointToDataIndex(selectionStart);
		int end = Scroll.ViewPointToDataIndex(selectionEnd);
		Scroll.Width = CoerceWidth(newWidth);
		rawSelectionStart = Scroll.DataIndexToViewPoint(rawStart);
		rawSelectionEnd = Scroll.DataIndexToViewPoint(rawEnd);
		selectionStart = Scroll.DataIndexToViewPoint(start);
		selectionEnd = Scroll.DataIndexToViewPoint(end);
	}

	public void GotoAddress(int address)
	{
		if (address >= model.Count || address < 0)
		{
			OnError?.Invoke(this, $"Address {address:X2} is not within the size of the data.");
			return;
		}
		int selectionPoint = Scroll.ViewPointToDataIndex(SelectionStart);
		if (selectionPoint < Scroll.DataIndex || selectionPoint > Scroll.DataIndex + Scroll.Width * Scroll.Height)
		{
			selectionPoint = Scroll.DataIndex;
		}
		backStack.Push(new JumpInfo(Scroll.DataIndex, selectionPoint));
		if (backStack.Count == 1)
		{
			backward.CanExecuteChanged.Invoke(backward, EventArgs.Empty);
		}
		if (forwardStack.Count > 0)
		{
			forwardStack.Clear();
			forward.CanExecuteChanged.Invoke(forward, EventArgs.Empty);
		}
		GotoAddressHelper(address);
		JumpInfo jump = backStack.Peek();
		if (Scroll.DataIndex == jump.ViewStart && Scroll.ViewPointToDataIndex(SelectionStart) == jump.SelectionStart)
		{
			backStack.Pop();
		}
	}

	public void SetJumpBackTab(ITabContent tab)
	{
		backStack.Push(new JumpInfo(-1, -1, tab));
		if (forwardStack.Count > 0)
		{
			forwardStack.Clear();
			forward.RaiseCanExecuteChanged();
		}
		if (backStack.Count == 1)
		{
			backward.RaiseCanExecuteChanged();
		}
	}

	public void SetJumpForwardTab(ITabContent tab)
	{
		forwardStack.Push(new JumpInfo(-1, -1, tab));
		if (forwardStack.Count == 1)
		{
			forward.RaiseCanExecuteChanged();
		}
	}

	public void SetJumpBackPoint(int address)
	{
		if (backStack.Count > 0)
		{
			backStack.Pop();
		}
		backStack.Push(new JumpInfo(address, address));
	}

	private static (Point start, Point end) GetDefaultSelectionSpan(Point p)
	{
		return (start: p, end: p);
	}

	private void GotoAddressHelper(int address)
	{
		ITableRun destinationRun = model.GetNextRun(address) as ITableRun;
		bool destinationIsArray = destinationRun != null && destinationRun.Start <= address;
		int preferredWidth = (destinationIsArray ? destinationRun.ElementLength : 16);
		GotoAddressAndAlign(address, preferredWidth, destinationIsArray ? destinationRun.Start : 0);
	}

	private void GotoAddressAndAlign(int address, int preferredWidth, int tableStart = 0)
	{
		if (address < Scroll.DataStart || Scroll.DataLength < address)
		{
			Scroll.ClearTableMode();
		}
		PreviewSelectionStartChanged?.Invoke(this, selectionStart);
		int startAddress = address;
		if (preferredWidth > 1)
		{
			address -= (address - tableStart) % preferredWidth;
		}
		Scroll.ScrollValue += Scroll.DataIndexToViewPoint(startAddress).Y;
		int lastScroll = int.MinValue;
		while (Scroll.DataIndex < address && Scroll.DataIndex != lastScroll)
		{
			lastScroll = Scroll.DataIndex;
			Scroll.Scroll.Execute(Direction.Right);
		}
		lastScroll = int.MinValue;
		while (Scroll.DataIndex > address && Scroll.DataIndex != lastScroll)
		{
			lastScroll = Scroll.DataIndex;
			Scroll.Scroll.Execute(Direction.Left);
		}
		if (autoAdjustDataWidth)
		{
			PreferredWidth = preferredWidth;
		}
		SelectionStart = Scroll.DataIndexToViewPoint(startAddress);
		if (model.GetNextRun(startAddress) is ITableRun tableRun && tableRun.Start <= startAddress)
		{
			Scroll.SetTableMode(tableRun.Start, tableRun.Length);
		}
		else
		{
			Scroll.ClearTableMode();
		}
	}

	/// <summary>
	/// When the scrolling changes, the selection has to move as well.
	/// This is because the selection is in terms of the viewPort, not the overall data.
	/// Nothing in this method notifies because any amount of scrolling means we already need a complete redraw.
	/// </summary>
	private void ShiftSelectionFromScroll(int distance)
	{
		int rawStart = Scroll.ViewPointToDataIndex(rawSelectionStart);
		int rawEnd = Scroll.ViewPointToDataIndex(rawSelectionEnd);
		int start = Scroll.ViewPointToDataIndex(selectionStart);
		int end = Scroll.ViewPointToDataIndex(selectionEnd);
		rawStart -= distance;
		rawEnd -= distance;
		start -= distance;
		end -= distance;
		rawSelectionStart = Scroll.DataIndexToViewPoint(rawStart);
		rawSelectionEnd = Scroll.DataIndexToViewPoint(rawEnd);
		selectionStart = Scroll.DataIndexToViewPoint(start);
		selectionEnd = Scroll.DataIndexToViewPoint(end);
	}

	private void MoveSelectionStartExecuted(Direction direction)
	{
		Point dif;
		switch (direction)
		{
		case Direction.PageUp:
			dif = new Point(0, -Scroll.Height);
			break;
		case Direction.PageDown:
			dif = new Point(0, Scroll.Height);
			break;
		case Direction.Home:
		{
			int currentStart2 = Scroll.ViewPointToDataIndex(selectionStart);
			IFormattedRun currentRun2 = model.GetNextRun(currentStart2);
			if (currentRun2.Start > currentStart2)
			{
				dif = new Point(-selectionStart.X, 0);
				break;
			}
			int newStart2 = currentRun2.Start;
			dif = Scroll.DataIndexToViewPoint(newStart2) - selectionStart;
			break;
		}
		case Direction.End:
		{
			int currentStart = Scroll.ViewPointToDataIndex(selectionStart);
			IFormattedRun currentRun = model.GetNextRun(currentStart);
			if (currentRun.Start > currentStart)
			{
				dif = new Point(Scroll.Width - 1 - selectionStart.X, 0);
				break;
			}
			int newStart = currentRun.Start + currentRun.Length - 1;
			dif = Scroll.DataIndexToViewPoint(newStart) - selectionStart;
			break;
		}
		default:
			dif = ScrollRegion.DirectionToDif[direction];
			break;
		}
		var (start, end) = getSpan(rawSelectionEnd);
		if (dif.X < 0 || dif.Y < 0 || direction == Direction.End)
		{
			SelectionStart = start + dif;
		}
		else
		{
			SelectionStart = end + dif;
		}
	}

	private void MoveSelectionEndExecuted(Direction direction)
	{
		Point dif;
		switch (direction)
		{
		case Direction.PageUp:
			dif = new Point(0, -Scroll.Height);
			break;
		case Direction.PageDown:
			dif = new Point(0, Scroll.Height);
			break;
		case Direction.Home:
		{
			int currentStart2 = Scroll.ViewPointToDataIndex(selectionEnd);
			IFormattedRun currentRun2 = model.GetNextRun(currentStart2);
			if (currentRun2.Start > currentStart2)
			{
				dif = new Point(-selectionEnd.X, 0);
				break;
			}
			int newStart2 = currentRun2.Start;
			dif = Scroll.DataIndexToViewPoint(newStart2) - selectionEnd;
			break;
		}
		case Direction.End:
		{
			int currentStart = Scroll.ViewPointToDataIndex(selectionEnd);
			IFormattedRun currentRun = model.GetNextRun(currentStart);
			if (currentRun.Start > currentStart)
			{
				dif = new Point(Scroll.Width - 1 - selectionEnd.X, 0);
				break;
			}
			int newStart = currentRun.Start + currentRun.Length - 1;
			dif = Scroll.DataIndexToViewPoint(newStart) - selectionEnd;
			break;
		}
		default:
			dif = ScrollRegion.DirectionToDif[direction];
			break;
		}
		var (start, end) = getSpan(rawSelectionEnd);
		if (dif.X > 0 || dif.Y > 0 || direction == Direction.Home)
		{
			SelectionEnd = end + dif;
		}
		else
		{
			SelectionEnd = start + dif;
		}
	}

	private int CoerceWidth(int width)
	{
		int desiredWidth = preferredWidth.LimitToRange(1, 1024);
		if (preferredWidth == -1 || preferredWidth == width)
		{
			return width;
		}
		if (!allowMultipleElementsPerLine)
		{
			return desiredWidth;
		}
		if (desiredWidth < width)
		{
			int multiple;
			for (multiple = 2; desiredWidth * multiple <= width; multiple++)
			{
			}
			return desiredWidth * (multiple - 1);
		}
		int newWidth = GetDivisors(desiredWidth).Reverse().FirstOrDefault();
		if (newWidth < 4)
		{
			return desiredWidth;
		}
		return newWidth;
	}

	private static IEnumerable<int> GetDivisors(int number)
	{
		if (number != 16)
		{
			yield break;
		}
		for (int i = 1; i <= number / 2; i++)
		{
			if (number % i == 0)
			{
				yield return i;
			}
		}
	}
}
