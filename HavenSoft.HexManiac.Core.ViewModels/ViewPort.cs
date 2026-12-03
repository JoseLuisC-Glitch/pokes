using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Factory;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Map;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// A range of visible data that should be displayed.
/// </summary>
public class ViewPort : ViewModelCore, IEditableViewPort, IViewPort, ITabContent, INotifyPropertyChanged, INotifyCollectionChanged, IRaiseMessageTab, IRaiseErrorTab, IRefreshOnSelect
{
	public const string AllHexCharacters = "0123456789ABCDEFabcdef";

	public const char GotoMarker = '@';

	public const char DirectiveMarker = '.';

	public const char CommandMarker = '!';

	public const char CommentStart = '#';

	private static readonly NotifyCollectionChangedEventArgs ResetArgs = new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset);

	private readonly StubCommand undoWrapper = new StubCommand();

	private readonly StubCommand redoWrapper = new StubCommand();

	private readonly StubCommand clear = new StubCommand();

	private readonly StubCommand selectAll = new StubCommand();

	private readonly StubCommand copy = new StubCommand();

	private readonly StubCommand copyAddress = new StubCommand();

	private readonly StubCommand copyBytes = new StubCommand();

	private readonly StubCommand deepCopy = new StubCommand();

	private readonly StubCommand isText = new StubCommand();

	private readonly object threadlock = new object();

	private readonly IFileSystem fs;

	private MapEditorViewModel mapper;

	private bool distractionFreeMode;

	private HexElement[,] currentView;

	private bool exitEditEarly;

	private bool withinComment;

	private bool skipToNextGameCode;

	/// <summary>Wide enough for three columns of fields, so dropdowns in the table tool aren't squeezed.</summary>
	public const double DefaultToolPanelWidth = 760.0;

	private double toolPanelWidth = 760.0;

	private string fileName;

	private string fullFileName;

	private bool spartanMode;

	private readonly ScrollRegion scroll;

	private readonly Selection selection;

	private bool stretchData;

	private readonly StubCommand moveSelectionStart = new StubCommand();

	private readonly StubCommand moveSelectionEnd = new StubCommand();

	private StubCommand gotoCommand;

	private string selectedAddress;

	private string selectedLength;

	private string selectedElementName;

	private bool base10SelectionLength;

	private string selectedBytes;

	private readonly ChangeHistory<ModelDelta> history;

	private readonly StubCommand save = new StubCommand();

	private readonly StubCommand saveAs = new StubCommand();

	private readonly StubCommand exportBackup = new StubCommand();

	private readonly StubCommand close = new StubCommand();

	private readonly IWorkDispatcher dispatcher;

	private double progress;

	private IDisposable holdWorkHistory;

	private bool updateInProgress;

	private int initialWorkLoad;

	private int postEditWork;

	private readonly List<IDisposable> CurrentProgressScopes = new List<IDisposable>();

	private StubCommand diff;

	private StubCommand diffLeft;

	private StubCommand diffRight;

	private StubCommand gotoFreeSpaceStart;

	private IReadOnlyList<DocLabel> docs;

	private readonly ToolTray tools;

	private bool anchorTextVisible;

	private string anchorText;

	private int anchorTextSelectionStart;

	private int anchorTextSelectionLength;

	private bool isFocused;

	private bool ownsHistory;

	private bool ignoreFurtherCommands;

	private long refreshedAtEdit = -1L;

	private string pathContext;

	private string deferredMessage;

	private bool inPythonScript;

	private const int DefaultChunkSize = 200;

	private byte[] findBytes;

	/// <summary>
	/// Goto targets starting with this prefix open an editor tab instead of navigating to data: 'editor:sound', 'editor:sprites', 'editor:customization', and, in the overworld sprites view,
	/// 'editor:reflections' (the Reflection Palettes section) and 'editor:fieldeffects' (the Field Effects section).
	/// </summary>
	public const string EditorGotoPrefix = "editor:";

	public const string OverworldSecondaryUnsupportedMessage = "This ROM has no overworld sprite table together with field effects or reflection palettes that the editors can read, so there is nothing to show here.";

	private List<ViewPort> RecentDuplicates = new List<ViewPort>();

	public bool HasValidMapper => mapper?.IsValidState ?? false;

	public MapEditorViewModel MapEditor
	{
		get
		{
			if (!HasValidMapper)
			{
				return null;
			}
			return mapper;
		}
	}

	public Singletons Singletons { get; }

	public PythonTool PythonTool { get; }

	public Task InitializationWorkload { get; private set; }

	public bool DistractionFreeMode
	{
		get
		{
			return distractionFreeMode;
		}
		set
		{
			Set(ref distractionFreeMode, value, "DistractionFreeMode");
		}
	}

	public string Name
	{
		get
		{
			string name = Path.GetFileNameWithoutExtension(FileName);
			if (string.IsNullOrEmpty(name))
			{
				name = "Untitled";
			}
			if (history.HasDataChange)
			{
				name += "*";
			}
			return name;
		}
	}

	public double ToolPanelWidth
	{
		get
		{
			return toolPanelWidth;
		}
		set
		{
			Set(ref toolPanelWidth, value, "ToolPanelWidth");
		}
	}

	public string FileName
	{
		get
		{
			return fileName;
		}
		private set
		{
			if (TryUpdate(ref fileName, value, "FileName") && !string.IsNullOrEmpty(fileName))
			{
				FullFileName = Path.GetFullPath(fileName);
				NotifyPropertyChanged("Name");
			}
		}
	}

	public string FullFileName
	{
		get
		{
			return fullFileName;
		}
		private set
		{
			TryUpdate(ref fullFileName, value, "FullFileName");
		}
	}

	public bool SpartanMode
	{
		get
		{
			return spartanMode;
		}
		set
		{
			Set(ref spartanMode, value, (bool arg) =>
			{
				Model.SpartanMode = spartanMode;
			}, "SpartanMode");
		}
	}

	protected ScrollRegion ScrollRegion => scroll;

	public int DataStart => scroll.DataStart;

	public int DataLength => scroll.DataLength - scroll.DataStart;

	public int Width
	{
		get
		{
			return scroll.Width;
		}
		set
		{
			using (ModelCacheScope.CreateScope(Model))
			{
				selection.ChangeWidth(value);
			}
		}
	}

	public int Height
	{
		get
		{
			return scroll.Height;
		}
		set
		{
			scroll.Height = value;
		}
	}

	public int MinimumScroll => scroll.MinimumScroll;

	public int ScrollValue
	{
		get
		{
			return scroll.ScrollValue;
		}
		set
		{
			PreviewScrollChanged?.Invoke(this, EventArgs.Empty);
			using (ModelCacheScope.CreateScope(Model))
			{
				scroll.ScrollValue = value;
			}
		}
	}

	public int MaximumScroll => scroll.MaximumScroll;

	public ObservableCollection<RowHeader> Headers => scroll.Headers;

	public ObservableCollection<ColumnHeaderRow> ColumnHeaders { get; }

	public int DataOffset => scroll.DataIndex;

	public ICommand Scroll => scroll.Scroll;

	public bool UseCustomHeaders
	{
		get
		{
			return scroll.UseCustomHeaders;
		}
		set
		{
			using (ModelCacheScope.CreateScope(Model))
			{
				scroll.UseCustomHeaders = value;
			}
		}
	}

	public bool AllowSingleTableMode
	{
		get
		{
			return scroll.AllowSingleTableMode;
		}
		set
		{
			scroll.AllowSingleTableMode = value;
		}
	}

	public bool StretchData
	{
		get
		{
			return stretchData;
		}
		set
		{
			Set(ref stretchData, value, "StretchData");
		}
	}

	public bool AutoAdjustDataWidth
	{
		get
		{
			return selection.AutoAdjustDataWidth;
		}
		set
		{
			selection.AutoAdjustDataWidth = value;
		}
	}

	public bool AllowMultipleElementsPerLine
	{
		get
		{
			return selection.AllowMultipleElementsPerLine;
		}
		set
		{
			selection.AllowMultipleElementsPerLine = value;
		}
	}

	public Point SelectionStart
	{
		get
		{
			return selection.SelectionStart;
		}
		set
		{
			selection.SelectionStart = value;
		}
	}

	public Point SelectionEnd
	{
		get
		{
			return selection.SelectionEnd;
		}
		set
		{
			selection.SelectionEnd = value;
		}
	}

	public int PreferredWidth
	{
		get
		{
			return selection.PreferredWidth;
		}
		set
		{
			selection.PreferredWidth = value;
		}
	}

	public ICommand MoveSelectionStart => moveSelectionStart;

	public ICommand MoveSelectionEnd => moveSelectionEnd;

	public ICommand Goto => StubCommand<object>(ref gotoCommand, ExecuteGoto, selection.Goto.CanExecute);

	public ICommand Back => selection.Back;

	public ICommand Forward => selection.Forward;

	public ICommand ResetAlignment => selection.ResetAlignment;

	public ICommand SelectAll => selectAll;

	public string SelectedAddress
	{
		get
		{
			return selectedAddress;
		}
		set
		{
			Set(ref selectedAddress, value, SelectedAddressChanged, "SelectedAddress");
		}
	}

	public string SelectedLength
	{
		get
		{
			return selectedLength;
		}
		set
		{
			Set(ref selectedLength, value, SelectedLengthChanged, "SelectedLength");
		}
	}

	public bool Base10SelectionLength
	{
		get
		{
			return base10SelectionLength;
		}
		set
		{
			Set(ref base10SelectionLength, value, (bool arg) =>
			{
				UpdateSelectedAddress();
				NotifyPropertyChanged("Base10Length");
			}, "Base10SelectionLength");
		}
	}

	public bool Base10Length
	{
		get
		{
			return base10SelectionLength;
		}
		set
		{
			Base10SelectionLength = value;
		}
	}

	public string SelectedElementName => selectedElementName;

	public string SelectedBytes
	{
		get
		{
			if (selectedBytes != null)
			{
				return selectedBytes;
			}
			string bytes = GetSelectedByteContents(16);
			selectedBytes = "Selected Bytes: " + bytes;
			return selectedBytes;
		}
		private set
		{
			TryUpdate(ref selectedBytes, value, "SelectedBytes");
		}
	}

	public ChangeHistory<ModelDelta> ChangeHistory => history;

	public ModelDelta CurrentChange => history.CurrentChange;

	public ICommand Undo => undoWrapper;

	public ICommand Redo => redoWrapper;

	public bool IsMetadataOnlyChange
	{
		get
		{
			if (!history.IsSaved)
			{
				return !ChangeHistory.HasDataChange;
			}
			return false;
		}
	}

	public ICommand Save => save;

	public ICommand SaveAs => saveAs;

	public ICommand ExportBackup => exportBackup;

	public ICommand Close => close;

	private GameReferenceTables RefTable
	{
		get
		{
			if (!Singletons.GameReferenceTables.TryGetValue(Model.GetGameCode(), out GameReferenceTables refTable))
			{
				return null;
			}
			return refTable;
		}
	}

	public double Progress
	{
		get
		{
			return progress;
		}
		set
		{
			Set(ref progress, value, "Progress");
		}
	}

	public bool UpdateInProgress
	{
		get
		{
			return updateInProgress;
		}
		set
		{
			Set(ref updateInProgress, value, "UpdateInProgress");
		}
	}

	public int MaxDiffSegmentCount { get; set; }

	public bool HideDiffPointerChanges { get; set; }

	public ICommand Diff => StubCommand<object>(ref diff, ExecuteDiff);

	public ICommand DiffLeft => StubCommand(ref diffLeft, ExecuteDiffLeft, CanExecuteDiffLeft);

	public ICommand DiffRight => StubCommand(ref diffRight, ExecuteDiffRight, CanExecuteDiffRight);

	public bool CanDuplicate => true;

	public bool CanIpsPatchRight
	{
		get
		{
			CanPatchEventArgs args = new CanPatchEventArgs(Direction.Right, PatchType.Ips);
			RequestCanCreatePatch?.Invoke(this, args);
			return args.Result;
		}
	}

	public bool CanUpsPatchRight
	{
		get
		{
			CanPatchEventArgs args = new CanPatchEventArgs(Direction.Right, PatchType.Ups);
			RequestCanCreatePatch?.Invoke(this, args);
			return args.Result;
		}
	}

	public int FreeSpaceStart
	{
		get
		{
			return Model.FreeSpaceStart;
		}
		set
		{
			if (Model.FreeSpaceStart != value)
			{
				Model.FreeSpaceStart = value;
				NotifyPropertyChanged("FreeSpaceStart");
			}
		}
	}

	public ICommand GotoFreeSpaceStart => StubCommand(ref gotoFreeSpaceStart, () =>
	{
		Goto.Execute(Model.FreeSpaceStart);
	});

	public bool CanFindFreeSpace => true;

	public bool HasTools => tools != null;

	public IToolTrayViewModel Tools => tools;

	public bool AnchorTextVisible
	{
		get
		{
			return anchorTextVisible;
		}
		set
		{
			Set(ref anchorTextVisible, value, "AnchorTextVisible");
		}
	}

	public string AnchorText
	{
		get
		{
			return anchorText;
		}
		set
		{
			if (value == null)
			{
				value = string.Empty;
			}
			if (!value.StartsWith('^'.ToString()))
			{
				value = "^" + value;
			}
			if (!TryUpdate(ref anchorText, value, "AnchorText"))
			{
				return;
			}
			int index = scroll.ViewPointToDataIndex(SelectionStart);
			IFormattedRun run = Model.GetNextRun(index);
			bool hasAnchor = (run.PointerSources != null && run.PointerSources.Count > 0) || !string.IsNullOrEmpty(Model.GetAnchorFromAddress(-1, run.Start));
			if (run is PointerRun && !hasAnchor)
			{
				index = Model.ReadPointer(run.Start);
				run = Model.GetNextRun(index);
			}
			Log("Attempting to Update Anchor at address " + run.Start.ToAddress() + ": " + anchorText);
			if (run.Start > index)
			{
				return;
			}
			NoDataChangeDeltaModel token = new NoDataChangeDeltaModel();
			ErrorInfo errorInfo = ErrorInfo.NoError;
			if (AnchorText == '^'.ToString() && run.PointerSources.Count == 0)
			{
				errorInfo = new ErrorInfo("An anchor with nothing pointing to it must have a name.");
			}
			if (errorInfo == ErrorInfo.NoError)
			{
				errorInfo = PokemonModel.ApplyAnchor(Model, token, run.Start, AnchorText);
			}
			if (errorInfo == ErrorInfo.NoError)
			{
				RaiseError(string.Empty);
				IFormattedRun nextRun = Model.GetNextRun(index);
				if (AnchorText == '^'.ToString())
				{
					Model.ClearFormat(token, run.Start, 1);
				}
				if (nextRun is ArrayRun array)
				{
					if (!(run is ArrayRun array2) || !array.HasSameSegments(array2))
					{
						selection.PropertyChanged -= SelectionPropertyChanged;
						Goto.Execute(index);
						selection.PropertyChanged += SelectionPropertyChanged;
						NotifyPropertyChanged("PreferredWidth");
					}
					UpdateColumnHeaders();
				}
				Tools.RefreshContent();
				RefreshBackingData();
			}
			else
			{
				RaiseError(errorInfo.ErrorMessage);
			}
			if (token.HasAnyChange)
			{
				history.InsertCustomChange(token);
			}
		}
	}

	public int AnchorTextSelectionStart
	{
		get
		{
			return anchorTextSelectionStart;
		}
		set
		{
			Set(ref anchorTextSelectionStart, value, "AnchorTextSelectionStart");
		}
	}

	public int AnchorTextSelectionLength
	{
		get
		{
			return anchorTextSelectionLength;
		}
		set
		{
			Set(ref anchorTextSelectionLength, value, "AnchorTextSelectionLength");
		}
	}

	public bool IsFocused
	{
		get
		{
			return isFocused;
		}
		set
		{
			Set(ref isFocused, value, "IsFocused");
		}
	}

	public ICommand Copy => copy;

	public ICommand CopyAddress => copyAddress;

	public ICommand CopyBytes => copyBytes;

	public ICommand DeepCopy => deepCopy;

	public ICommand Clear => clear;

	public ICommand IsText => isText;

	public HexElement this[Point p] => this[p.X, p.Y];

	public HexElement this[int x, int y]
	{
		get
		{
			if (x < 0 || x >= Width || x >= currentView.GetLength(0))
			{
				return HexElement.Undefined;
			}
			if (y < 0 || y >= Height || y >= currentView.GetLength(1))
			{
				return HexElement.Undefined;
			}
			if (currentView[x, y] != null)
			{
				return currentView[x, y];
			}
			if (x == 0 && y == 0)
			{
				RefreshBackingDataFull();
				return currentView[x, y];
			}
			using (ModelCacheScope.CreateScope(Model))
			{
				RefreshBackingData(new Point(x, y));
			}
			return currentView[x, y];
		}
	}

	public ModelTable this[string name] => Model.GetTableModel(name, () => CurrentChange);

	public IDataModel Model { get; }

	public AllMapsModel Maps => AllMapsModel.Create(Model, () => CurrentChange);

	public bool FormattedDataIsSelected
	{
		get
		{
			int num = scroll.ViewPointToDataIndex(SelectionStart);
			int num2 = scroll.ViewPointToDataIndex(SelectionEnd);
			int left = num;
			int right = num2;
			if (left > right)
			{
				int num3 = right;
				num = left;
				left = num3;
				right = num;
			}
			return Model.GetNextRun(left).Start <= right;
		}
	}

	public Shortcuts Shortcuts { get; }

	public byte[] FindBytes
	{
		get
		{
			return findBytes;
		}
		set
		{
			findBytes = value;
			NotifyPropertyChanged("FindBytes");
			RefreshBackingDataFull();
		}
	}

	/// <summary>Which section of the secondary overworld panel (next to the overworld sprites) is shown: it stays the way the person left it.</summary>
	public OverworldSecondarySection SecondarySection { get; set; }

	public event EventHandler PreviewScrollChanged;

	public event EventHandler Closed;

	public event EventHandler<CanDiffEventArgs> RequestCanDiff;

	public event EventHandler<Direction> RequestDiff;

	public event EventHandler<CanPatchEventArgs> RequestCanCreatePatch;

	public event EventHandler<CanPatchEventArgs> RequestCreatePatch;

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event EventHandler ClearMessage;

	public event NotifyCollectionChangedEventHandler CollectionChanged;

	public event EventHandler<IDataModel> RequestCloseOtherViewports;

	public event EventHandler<TabChangeRequestedEventArgs> RequestTabChange;

	public event EventHandler<Action> RequestDelayedWork;

	public event EventHandler RequestMenuClose;

	public event EventHandler FocusToolPanel;

	public event EventHandler RequestRefreshGotoShortcuts;

	/// <summary>Makes the left tool panel at least this wide (it is never made narrower: that is for the person to do).</summary>
	public void EnsureToolPanelWidth(double width)
	{
		if (ToolPanelWidth < width)
		{
			ToolPanelWidth = width;
		}
	}

	private void ScrollPropertyChanged(object sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == "DataIndex")
		{
			ClearActiveEditBeforeSelectionChanges(selection, selection.SelectionStart);
			RefreshBackingData();
			if (e is ExtendedPropertyChangedEventArgs<int> { OldValue: var previous } && Math.Abs(scroll.DataIndex - previous) % Width != 0)
			{
				UpdateColumnHeaders();
			}
		}
		else if (e.PropertyName != "DataLength")
		{
			NotifyPropertyChanged(e);
		}
		if (e.PropertyName == "Width" || e.PropertyName == "Height" || e.PropertyName == "AllowSingleTableMode")
		{
			dispatcher.BlockOnUIWork(RefreshBackingData);
		}
		if (e.PropertyName == "Width")
		{
			UpdateColumnHeaders();
			NotifyPropertyChanged("ScrollValue");
		}
		if (e.PropertyName == "MinimumScroll")
		{
			NotifyPropertyChanged("MinimumScroll");
		}
		if (e.PropertyName == "MaximumScroll")
		{
			NotifyPropertyChanged("MaximumScroll");
		}
		if (e.PropertyName == "AllowSingleTableMode")
		{
			NotifyPropertyChanged("AllowSingleTableMode");
		}
		if (e.PropertyName == "DataLength")
		{
			dispatcher.BlockOnUIWork(RefreshBackingData);
		}
	}

	private void ExecuteGoto(object arg)
	{
		InitializationWorkload.ContinueWith((Task task) =>
		{
			dispatcher.BlockOnUIWork(() =>
			{
				if (arg is string name)
				{
					int num = GotoAliases.FindAddress(Model, name);
					if (num != -134217728)
					{
						arg = num;
					}
				}
				string str = arg as string;
				TabChangeRequestedEventArgs e;
				if (str != null)
				{
					Log("Attempting to Goto Token: " + str);
					if (str.StartsWith("editor:", StringComparison.OrdinalIgnoreCase))
					{
						OpenEditorTab(str.Substring("editor:".Length).Trim());
						return;
					}
					IReadOnlyList<string> extendedAutocompleteOptions = Model.GetExtendedAutocompleteOptions(str);
					if (extendedAutocompleteOptions.Count == 1)
					{
						str = extendedAutocompleteOptions[0];
					}
					else if (extendedAutocompleteOptions.Count > 1 && extendedAutocompleteOptions.All((string match) => Model.GetMatchedWords(match).Any()))
					{
						str = extendedAutocompleteOptions[0];
					}
					if (Model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, str) == -134217728)
					{
						List<int> list = Model.GetMatchedWords(str).ToList();
						if (list.Count == 1)
						{
							selection.Goto.Execute(list[0]);
							e = new TabChangeRequestedEventArgs(this);
							RequestTabChange?.Invoke(mapper, e);
							return;
						}
						if (list.Count > 1)
						{
							OpenSearchResultsTab(str, list.Select((int word) => (word, word)).ToList());
							return;
						}
					}
					List<MapInfo> maps = Model.GetMatchingMaps(str);
					MapInfo mapInfo = null;
					if (str.Contains("-") && str.StartsWith("maps.") && mapper != null)
					{
						List<MapInfo> list2 = maps.Where((MapInfo info) => info.Name.Contains(str)).ToList();
						if (list2.Count == 1)
						{
							mapInfo = list2[0];
						}
					}
					if (maps.Count >= 1 && maps.All((MapInfo m) => maps[0].Name.Contains(ExtractShortName(m))) && mapper != null && !str.TryParseHex(out var _))
					{
						mapInfo = maps[0];
					}
					else if (str.Contains("(") && str.Contains(")"))
					{
						foreach (MapInfo current in maps)
						{
							if (current.Name.SkipCount(str) == 0)
							{
								mapInfo = current;
								break;
							}
						}
					}
					if (mapInfo != null)
					{
						BlockMapViewModel primaryMap = mapper.PrimaryMap;
						mapper.PrimaryMap = new BlockMapViewModel(mapper.FileSystem, mapper.Tutorials, this, mapper.Format, mapper.Templates, maps[0].Group, maps[0].Map);
						e = new TabChangeRequestedEventArgs(mapper);
						RequestTabChange?.Invoke(this, e);
						if (e.RequestAccepted)
						{
							mapper.SwitchToViewPortOnNextBackNavigation();
						}
						else
						{
							mapper.AddBackNavigation(primaryMap.MapID);
						}
						return;
					}
					string[] array = new string[2] { "scripting.overworld.reference.commands", "scripting.overworld.reference.specials" };
					if (str.Contains("/"))
					{
						string[] array2 = str.Split("/");
						if (array2.Length == 2 && array2[0].Length > 0 && array2[1].Length > 0)
						{
							string group = array2[0].ToLower();
							string token = array2[1].ToLower();
							List<DocLabel> list3 = docs.Where((DocLabel doc) => doc.Label.ToLower().EndsWith(token) && doc.Label.Contains(group)).ToList();
							if (list3.Count == 1 && extendedAutocompleteOptions.Aggregate(int.MaxValue, (int acc, string full) => Math.Min(acc, full.SkipCount(str))) > list3[0].Label.SkipCount(str))
							{
								OpenLink(list3[0].Url);
								return;
							}
						}
					}
					else
					{
						List<DocLabel> list4 = docs.Where((DocLabel doc) => doc.Label.Equals(str, StringComparison.InvariantCultureIgnoreCase)).ToList();
						string[] array3 = array;
						foreach (string prefix in array3)
						{
							if (list4.Count != 1)
							{
								list4 = docs.Where((DocLabel doc) => doc.Label.Equals("documentation." + prefix + "." + str, StringComparison.InvariantCultureIgnoreCase)).ToList();
							}
						}
						if (list4.Count == 1 && extendedAutocompleteOptions.Aggregate(int.MaxValue, (int acc, string full) => Math.Min(acc, full.SkipCount(str))) > list4[0].Label.SkipCount(str))
						{
							OpenLink(list4[0].Url);
							return;
						}
					}
				}
				if (arg is int)
				{
					int num2 = (int)arg;
					Log("Attempting to Goto Address: " + num2);
				}
				if (arg is string text)
				{
					selection.Goto.Execute(new SelectionGotoArgs(text, this));
				}
				else
				{
					selection.Goto.Execute(arg);
				}
				e = new TabChangeRequestedEventArgs(this);
				RequestTabChange?.Invoke(mapper, e);
				if (!e.RequestAccepted)
				{
					mapper?.RaiseRequestTabChange(e);
				}
				if (e.RequestAccepted)
				{
					selection.SetJumpBackTab(mapper);
					FocusToolPanel.Raise(this);
				}
			});
		}, TaskContinuationOptions.ExecuteSynchronously);
		static string ExtractShortName(MapInfo map)
		{
			List<string> parts = map.Name.Split(".").ToList();
			parts.RemoveAt(parts.Count - 1);
			return ".".Join(parts.Skip(2));
		}
	}

	public void SetJumpBackTab(ITabContent tab)
	{
		selection.SetJumpBackTab(tab);
	}

	public void SetJumpForwardTab(ITabContent tab)
	{
		selection.SetJumpForwardTab(tab);
	}

	private void ClearActiveEditBeforeSelectionChanges(object sender, Point location)
	{
		if (location.X < 0 || location.X >= scroll.Width || location.Y < 0 || location.Y >= scroll.Height)
		{
			return;
		}
		HexElement element = this[location.X, location.Y];
		if (!(element.Format is UnderEdit underEdit))
		{
			return;
		}
		using (ModelCacheScope.CreateScope(Model))
		{
			if (underEdit.CurrentText == string.Empty)
			{
				int index = scroll.ViewPointToDataIndex(location);
				DataClear operation = new DataClear(Model, history.CurrentChange, index);
				underEdit.OriginalFormat.Visit(operation, Model[index]);
				ClearEdits(location);
				return;
			}
			string endEdit = " ";
			if (underEdit.CurrentText.Count((char c) => c == '"') % 2 == 1)
			{
				endEdit = '"'.ToString();
			}
			IDataFormat originalFormat;
			for (originalFormat = underEdit.OriginalFormat; originalFormat is IDataFormatDecorator decorator; originalFormat = decorator.OriginalFormat)
			{
			}
			if (underEdit.CurrentText.StartsWith("[") && (originalFormat is EggSection || originalFormat is EggItem))
			{
				endEdit = "]";
			}
			currentView[location.X, location.Y] = new HexElement(element.Value, element.Edited, underEdit.Edit(endEdit));
			if (!TryCompleteEdit(location))
			{
				ClearEdits(location);
			}
		}
	}

	private void SelectionPropertyChanged(object sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == "SelectionEnd")
		{
			history.ChangeCompleted();
			UpdateColumnHeaderSelection();
		}
		NotifyPropertyChanged(e.PropertyName);
		int dataIndex = scroll.ViewPointToDataIndex(SelectionStart);
		using (ModelCacheScope.CreateScope(Model))
		{
			UpdateToolsFromSelection(dataIndex);
			UpdateSelectedAddress();
			UpdateSelectedBytes();
		}
	}

	private void UpdateToolsFromSelection()
	{
		UpdateToolsFromSelection(ConvertViewPointToAddress(SelectionStart));
	}

	public void UpdateToolsFromSelection(int dataIndex)
	{
		IFormattedRun run = Model.GetNextRun(dataIndex);
		if (run.Start > dataIndex)
		{
			AnchorTextVisible = false;
			return;
		}
		if (run is PointerRun && string.IsNullOrEmpty(Model.GetAnchorFromAddress(-1, run.Start)))
		{
			int destination = Model.ReadPointer(run.Start);
			run = Model.GetNextRun(destination);
			dataIndex = destination;
		}
		if (tools != null && tools.SelectedIndex != -1 && (tools.SelectedTool != tools.CodeTool || tools.CodeTool.Mode != CodeMode.Raw))
		{
			using (ModelCacheScope.CreateScope(Model))
			{
				if (run is ITableRun array)
				{
					ArrayOffset offsets = array.ConvertByteOffsetToArrayOffset(dataIndex);
					Tools.StringTool.Address = offsets.SegmentStart - offsets.ElementIndex * array.ElementLength;
					Tools.TableTool.Address = array.Start + array.ElementLength * offsets.ElementIndex;
					if ((!(run is IStreamRun) && array.ElementContent[offsets.SegmentIndex].Type != ElementContentType.PCS) || tools.SelectedTool != tools.StringTool)
					{
						tools.SelectedIndex = tools.IndexOf(tools.TableTool);
					}
				}
				if (run is ISpriteRun spriteRun)
				{
					SpriteTool tool = tools.SpriteTool;
					if (tool.SpriteAddress != run.Start)
					{
						tool.SpriteAddress = run.Start;
					}
					else
					{
						tool.UpdateSpriteProperties();
						tool.PaletteAddress = SpriteTool.FindMatchingPalette(Model, spriteRun, tool.PaletteAddress);
					}
					if (tools.SelectedIndex != tools.IndexOf(tools.TableTool) || !(run is ITableRun))
					{
						tools.SelectedIndex = tools.IndexOf(tools.SpriteTool);
					}
				}
				else if (run is IPaletteRun)
				{
					tools.SpriteTool.PaletteAddress = run.Start;
					tools.SelectedIndex = tools.IndexOf(tools.SpriteTool);
				}
				else if (run is IStreamRun)
				{
					Tools.StringTool.Address = run.Start;
					if (tools.SelectedIndex != tools.IndexOf(tools.TableTool) || !(run is ITableRun))
					{
						tools.SelectedIndex = tools.IndexOf(tools.StringTool);
					}
				}
				else if (run is IScriptStartRun)
				{
					tools.SelectedIndex = tools.IndexOf(tools.CodeTool);
					if (run is XSERun)
					{
						tools.CodeTool.Mode = CodeMode.Script;
					}
					if (run is BSERun)
					{
						tools.CodeTool.Mode = CodeMode.BattleScript;
					}
					if (run is ASERun)
					{
						tools.CodeTool.Mode = CodeMode.AnimationScript;
					}
					if (run is TSERun)
					{
						tools.CodeTool.Mode = CodeMode.TrainerAiScript;
					}
				}
			}
		}
		UpdateAnchorText(dataIndex);
		RequestMenuClose.Raise(this);
	}

	private void UpdateAnchorText(int dataIndex)
	{
		IFormattedRun run = Model.GetNextRun(dataIndex);
		if (this[SelectionStart].Format is Anchor anchor)
		{
			TryUpdate(ref anchorText, "^" + anchor.Name + anchor.Format, "AnchorText");
			AnchorTextVisible = true;
		}
		else if (run.Start <= dataIndex && run.PointerSources != null)
		{
			string name = Model.GetAnchorFromAddress(-1, run.Start);
			TryUpdate(ref anchorText, "^" + name + run.FormatString, "AnchorText");
			AnchorTextVisible = true;
		}
		else
		{
			AnchorTextVisible = false;
		}
	}

	private void UpdateSelectedAddress()
	{
		int num = scroll.ViewPointToDataIndex(SelectionStart);
		int dataIndex2 = scroll.ViewPointToDataIndex(SelectionEnd);
		int left = Math.Min(num, dataIndex2);
		Set(ref selectedAddress, left.ToAddress(), "SelectedAddress");
		Set(value: BuildElementName(Model, left) ?? string.Empty, field: ref selectedElementName, propertyName: "SelectedElementName");
		int length = Math.Abs(num - dataIndex2) + 1;
		string lengthText = (base10SelectionLength ? length.ToString() : length.ToString("X1"));
		Set(ref selectedLength, lengthText, "SelectedLength");
	}

	private void SelectedAddressChanged(string old)
	{
		if (selectedAddress.TryParseHex(out var address))
		{
			SelectionStart = ConvertAddressToViewPoint(address);
		}
	}

	private void SelectedLengthChanged(string old)
	{
		int length;
		if (base10SelectionLength)
		{
			if (!int.TryParse(selectedLength, out length))
			{
				return;
			}
		}
		else if (!selectedLength.TryParseHex(out length))
		{
			return;
		}
		int left = Math.Min(ConvertViewPointToAddress(SelectionStart), ConvertViewPointToAddress(SelectionEnd));
		SelectionStart = ConvertAddressToViewPoint(left);
		SelectionEnd = ConvertAddressToViewPoint(left + length - 1);
	}

	public static string BuildElementName(IDataModel model, int address)
	{
		IFormattedRun run = model.GetNextRun(address);
		if (run is ITableRun array1 && array1.Start <= address)
		{
			int index = array1.ConvertByteOffsetToArrayOffset(address).ElementIndex;
			string basename = model.GetAnchorFromAddress(-1, array1.Start);
			if (array1.ElementNames.Count > index)
			{
				return basename + "/" + array1.ElementNames[index];
			}
			return $"{basename}/{index}";
		}
		if (run.PointerSources != null && run.PointerSources.Count > 0 && string.IsNullOrEmpty(model.GetAnchorFromAddress(-1, run.Start)) && model.GetNextRun(run.PointerSources[0]) is ITableRun array2)
		{
			ArrayOffset offset = array2.ConvertByteOffsetToArrayOffset(run.PointerSources[0]);
			int index2 = offset.ElementIndex;
			if (index2 >= 0)
			{
				ArrayRunElementSegment segment = array2.ElementContent[offset.SegmentIndex];
				string basename2 = model.GetAnchorFromAddress(-1, array2.Start);
				if (array2.ElementNames.Count <= index2)
				{
					return $"{basename2}/{index2}/{segment.Name}";
				}
				return $"{basename2}/{array2.ElementNames[index2]}/{segment.Name}";
			}
		}
		return string.Empty;
	}

	private void UpdateSelectedBytes()
	{
		SelectedBytes = null;
	}

	private string GetSelectedByteContents(int maxByteCount = int.MaxValue)
	{
		int num = scroll.ViewPointToDataIndex(SelectionStart);
		int dataIndex2 = scroll.ViewPointToDataIndex(SelectionEnd);
		int left = Math.Min(num, dataIndex2);
		int length = Math.Abs(num - dataIndex2) + 1;
		if (left < 0)
		{
			length += left;
			left = 0;
		}
		if (left + length > Model.Count)
		{
			length = Model.Count - left;
		}
		StringBuilder result = new StringBuilder();
		for (int i = 0; i < length && i < maxByteCount; i++)
		{
			string token = Model[left + i].ToHexString();
			result.Append(token);
			result.Append(" ");
		}
		if (maxByteCount < length)
		{
			result.Append("...");
		}
		return result.ToString();
	}

	private void SelectAllExecuted()
	{
		if (scroll.IsSingleTableMode)
		{
			SelectionStart = scroll.DataIndexToViewPoint(scroll.DataStart);
			SelectionEnd = scroll.DataIndexToViewPoint(scroll.DataStart + scroll.DataLength);
		}
		else
		{
			Goto.Execute(0);
			SelectionStart = new Point(0, 0);
			SelectionEnd = scroll.DataIndexToViewPoint(Model.Count - 1);
		}
	}

	private ModelDelta RevertChanges(ModelDelta changes)
	{
		ModelDelta result = changes.Revert(Model);
		RefreshBackingData();
		scroll.UpdateHeaders();
		return result;
	}

	private void HistoryPropertyChanged(object sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == "IsSaved")
		{
			save.RaiseCanExecuteChanged();
			exportBackup.RaiseCanExecuteChanged();
			if (history.IsSaved)
			{
				Model.ResetChanges();
				RefreshBackingData();
			}
			NotifyPropertyChanged("IsMetadataOnlyChange");
		}
		if (e.PropertyName == "HasDataChange")
		{
			NotifyPropertyChanged("IsMetadataOnlyChange");
			NotifyPropertyChanged("Name");
		}
	}

	private void SaveExecuted(IFileSystem fileSystem)
	{
		if (history.IsSaved)
		{
			return;
		}
		if (string.IsNullOrEmpty(FileName))
		{
			SaveAsExecuted(fileSystem);
			return;
		}
		StoredMetadata metadata = Model.ExportMetadata(RefTable, Singletons.MetadataInfo);
		if (fileSystem.Save(new LoadedFile(FileName, Model.RawData)))
		{
			fileSystem.SaveMetadata(FileName, metadata?.Serialize());
			history.TagAsSaved();
			Model.ResetChanges();
		}
	}

	private void SaveAsExecuted(IFileSystem fileSystem)
	{
		string newName = fileSystem.RequestNewName(FileName, "Game Boy Advance", "gba");
		if (newName != null)
		{
			StoredMetadata metadata = Model.ExportMetadata(RefTable, Singletons.MetadataInfo);
			if (fileSystem.Save(new LoadedFile(newName, Model.RawData)))
			{
				FileName = newName;
				fileSystem.SaveMetadata(FileName, metadata?.Serialize());
				history.TagAsSaved();
				Model.ResetChanges();
				RequestCloseOtherViewports?.Invoke(this, Model);
			}
		}
	}

	private void ExportBackupExecuted(IFileSystem fileSystem)
	{
		string changeDescription = fileSystem.RequestText("Export Summary", "What was your most recent change?");
		if (changeDescription != null)
		{
			changeDescription = new string(changeDescription.Select((char letter) => (!char.IsLetterOrDigit(letter)) ? '_' : letter).ToArray());
			int exportID = Model.NextExportID;
			Model.NextExportID++;
			StoredMetadata metadata = Model.ExportMetadata(RefTable, Singletons.MetadataInfo);
			string fileName = Path.GetFileNameWithoutExtension(FullFileName);
			fileName = fileName.Split("_backup")[0];
			string extension = Path.GetExtension(FullFileName);
			string directory = Path.GetDirectoryName(FullFileName);
			if (!string.IsNullOrEmpty(directory))
			{
				directory += Path.DirectorySeparatorChar;
			}
			string exportName = $"{directory}backups{Path.DirectorySeparatorChar}{fileName}_backup{exportID}__{changeDescription}{extension}";
			if (fileSystem.Save(new LoadedFile(exportName, Model.RawData)))
			{
				fileSystem.SaveMetadata(exportName, metadata?.Serialize());
				fileSystem.SaveMetadata(FileName, metadata?.Serialize());
			}
		}
	}

	private void CloseExecuted(IFileSystem fileSystem)
	{
		if (!history.IsSaved && Model.ReferenceCount == 1)
		{
			StoredMetadata metadata = Model.ExportMetadata(RefTable, Singletons.MetadataInfo);
			bool? result = fileSystem.TrySavePrompt(new LoadedFile(FileName, Model.RawData));
			if (!result.HasValue)
			{
				return;
			}
			if (result == true)
			{
				fileSystem.SaveMetadata(FileName, metadata?.Serialize());
				history.TagAsSaved();
			}
		}
		Model.ReferenceCount--;
		Closed.Raise(this);
	}

	public InlineDispatch UpdateProgress(double value)
	{
		UpdateInProgress = true;
		Progress = value;
		return new InlineDispatch(dispatcher);
	}

	public void ClearProgress()
	{
		UpdateInProgress = false;
	}

	private void ExecuteDiff(object data)
	{
		ViewPort otherTab = data as ViewPort;
		int maxSegments = MaxDiffSegmentCount;
		if (otherTab == null)
		{
			SearchResultsViewPort resultsTab = new SearchResultsViewPort("Changes");
			int firstResultStart = 0;
			int firstResultLength = 0;
			for (int i = 0; i < Model.Count; i++)
			{
				if (Model.HasChanged(i))
				{
					int length = 1;
					for (int j = i + 1; j < Model.Count && Model.HasChanged(j); j++)
					{
						length++;
					}
					resultsTab.Add(CreateChildView(i, i + length - 1), i, i + length - 1);
					if (resultsTab.ResultCount >= maxSegments)
					{
						break;
					}
					if (firstResultLength == 0)
					{
						int num = i;
						int num2 = length;
						firstResultStart = num;
						firstResultLength = num2;
					}
					i += length;
				}
			}
			int changeCount = resultsTab.ResultCount;
			string changeCountText = changeCount.ToString();
			if (changeCount >= maxSegments)
			{
				changeCountText += "+";
			}
			RaiseMessage(changeCountText + " changes found.");
			if (changeCount == 1)
			{
				Goto.Execute(firstResultStart);
				SelectionEnd = ConvertAddressToViewPoint(firstResultStart + firstResultLength - 1);
			}
			else if (changeCount > 1)
			{
				RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(resultsTab));
			}
			return;
		}
		IEditableViewPort otherViewPort = otherTab;
		if (otherViewPort != null)
		{
			IDataModel modelA = Model;
			IDataModel modelB = otherViewPort.Model;
			if (modelA.Count != modelB.Count)
			{
				RaiseError("Cannot diff files of different length.");
				return;
			}
			List<IChildViewPort> resultsTabA = new List<IChildViewPort>();
			List<IChildViewPort> resultsTabB = new List<IChildViewPort>();
			for (int k = 0; k < modelA.Count && k < modelB.Count; k++)
			{
				if (modelA[k] == modelB[k])
				{
					continue;
				}
				int lastDiff = k;
				for (int l = k + 1; l < Model.Count && l < otherViewPort.Model.Count; l++)
				{
					if (modelA[l] != modelB[l])
					{
						lastDiff = l;
					}
					if (lastDiff == l - 4)
					{
						break;
					}
				}
				if (!HideDiffPointerChanges || !IsDiffPointerChange(k, lastDiff, modelB))
				{
					resultsTabA.Add(CreateChildView(k, lastDiff));
					resultsTabB.Add(otherViewPort.CreateChildView(k, lastDiff));
					k = lastDiff + 1;
					if (resultsTabA.Count >= maxSegments)
					{
						break;
					}
				}
			}
			DiffViewPort diffTab = new DiffViewPort(resultsTabA, resultsTabB)
			{
				Height = Height
			};
			int changeCount2 = resultsTabA.Count;
			string changeCountText2 = changeCount2.ToString();
			if (changeCount2 >= maxSegments)
			{
				changeCountText2 += "+";
			}
			RaiseMessage(changeCountText2 + " changes found.");
			if (changeCount2 > 0)
			{
				TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(diffTab);
				RequestTabChange?.Invoke(this, args);
				if (!args.RequestAccepted)
				{
					otherTab?.RaiseRequestTabChange(args);
				}
			}
			return;
		}
		throw new NotImplementedException();
	}

	private bool IsDiffPointerChange(int start, int end, IDataModel other)
	{
		while (start % 4 != 0)
		{
			start--;
		}
		while (end % 4 != 3)
		{
			end++;
		}
		if (end - start != 3)
		{
			return false;
		}
		if (Model.GetNextRun(start) is PointerRun pRun1 && pRun1.Start == start)
		{
			return true;
		}
		if (other.GetNextRun(start) is PointerRun pRun2 && pRun2.Start == start)
		{
			return true;
		}
		return false;
	}

	private void ExecuteDiffLeft()
	{
		RequestDiff?.Invoke(this, Direction.Left);
	}

	private bool CanExecuteDiffLeft()
	{
		CanDiffEventArgs args = new CanDiffEventArgs(Direction.Left);
		RequestCanDiff?.Invoke(this, args);
		return args.Result;
	}

	private void ExecuteDiffRight()
	{
		RequestDiff?.Invoke(this, Direction.Right);
	}

	private bool CanExecuteDiffRight()
	{
		CanDiffEventArgs args = new CanDiffEventArgs(Direction.Right);
		RequestCanDiff?.Invoke(this, args);
		return args.Result;
	}

	public void RefreshTabCommands()
	{
		diffLeft?.RaiseCanExecuteChanged();
		diffRight?.RaiseCanExecuteChanged();
		NotifyPropertiesChanged("CanIpsPatchRight", "CanUpsPatchRight");
	}

	public void LaunchFileLocation(IFileSystem fileSystem)
	{
		fileSystem.LaunchProcess("explorer.exe", "/select,\"" + FullFileName + "\"");
	}

	IEditableViewPort IEditableViewPort.CreateDuplicate()
	{
		return CreateDuplicate();
	}

	public ViewPort CreateDuplicate()
	{
		ViewPort viewPort = new ViewPort(FileName, Model, dispatcher, Singletons, mapper?.Tutorials, mapper?.FileSystem, PythonTool, history, mapper?.Templates);
		viewPort.selection.GotoAddress(scroll.DataIndex);
		return viewPort;
	}

	public void Duplicate()
	{
		OpenInNewTab(scroll.DataIndex);
	}

	public void IpsPatchRight()
	{
		RequestCreatePatch?.Invoke(this, new CanPatchEventArgs(Direction.Right, PatchType.Ips));
	}

	public void UpsPatchRight()
	{
		RequestCreatePatch?.Invoke(this, new CanPatchEventArgs(Direction.Right, PatchType.Ups));
	}

	public void FindFreeSpace(IFileSystem fileSystem)
	{
		string sizeText = fileSystem.RequestText("Free Space Finder", "How many bytes of freespace do you want to find?");
		if (sizeText != null)
		{
			if (!int.TryParse(sizeText, out var size))
			{
				RaiseError("Could not parse " + sizeText + " as a number");
				return;
			}
			if (size < 1)
			{
				RaiseError("Try a number bigger than zero.");
				return;
			}
			int start = Model.FindFreeSpace(FreeSpaceStart, size);
			Goto.Execute(start);
			SelectionEnd = ConvertAddressToViewPoint(start + size - 1);
		}
	}

	public IDataModel ModelFor(Point p)
	{
		return Model;
	}

	public ViewPort()
		: this(new LoadedFile(string.Empty, new byte[0]))
	{
	}

	public ViewPort(string fileName, IDataModel model, IWorkDispatcher dispatcher, Singletons singletons = null, MapTutorialsViewModel tutorials = null, IFileSystem fs = null, PythonTool pythonTool = null, ChangeHistory<ModelDelta> changeHistory = null, EventTemplate eventTemplate = null)
	{
		ViewPort viewPort = this;
		Singletons = singletons ?? new Singletons();
		this.fs = fs;
		this.docs = new List<DocLabel>();
		if (model.Count >= 256 && Singletons.DocReference.TryGetValue(model.GetGameCode().Substring(4), out IReadOnlyList<DocLabel> docs))
		{
			this.docs = docs;
		}
		PythonTool = pythonTool;
		ownsHistory = changeHistory == null;
		model.ReferenceCount++;
		history = changeHistory ?? new ChangeHistory<ModelDelta>(RevertChanges);
		history.PropertyChanged += HistoryPropertyChanged;
		this.dispatcher = dispatcher ?? InstantDispatch.Instance;
		Model = model;
		FileName = fileName;
		ColumnHeaders = new ObservableCollection<ColumnHeaderRow>();
		scroll = new ScrollRegion(model.TryGetUsefulHeader)
		{
			DataLength = Model.Count
		};
		scroll.PropertyChanged += ScrollPropertyChanged;
		selection = new Selection(scroll, Model, history, GetSelectionSpan);
		selection.PropertyChanged += SelectionPropertyChanged;
		selection.PreviewSelectionStartChanged += ClearActiveEditBeforeSelectionChanges;
		selection.OnError += (object? sender, string e) =>
		{
			viewPort.RaiseError(e);
		};
		selection.RequestTabChanged += (object? sender, SelectionTabChangeArgs e) =>
		{
			TabChangeRequestedEventArgs e2 = new TabChangeRequestedEventArgs(e.Tab);
			viewPort.RequestTabChange?.Invoke(viewPort, e2);
			if (e2.RequestAccepted && e2.NewTab == viewPort.mapper)
			{
				if (e.IsBackArrow)
				{
					viewPort.mapper.AddForwardNavigation(-1);
				}
				else
				{
					viewPort.mapper.AddBackNavigation(-1);
				}
			}
		};
		if (!(this is ChildViewPort))
		{
			tools = new ToolTray(Singletons, Model, selection, history, this);
			Log($"Start of session {Name} - {DateTime.Now}");
			Tools.OnError += (object? sender, string e) =>
			{
				viewPort.RaiseError(e);
			};
			Tools.OnMessage += (object? sender, string e) =>
			{
				viewPort.RaiseMessage(e);
			};
			tools.RequestMenuClose += (object? sender, EventArgs e) =>
			{
				viewPort.RequestMenuClose?.Invoke(viewPort, e);
			};
			Tools.StringTool.ModelDataChanged += ModelChangedByTool;
			Tools.StringTool.ModelDataMoved += ModelDataMovedByTool;
			Tools.TableTool.ModelDataChanged += ModelChangedByTool;
			Tools.TableTool.ModelDataMoved += ModelDataMovedByTool;
			Tools.CodeTool.ModelDataChanged += ModelChangedByCodeTool;
			Tools.CodeTool.ModelDataMoved += ModelDataMovedByTool;
			model.LogMessage += (object? sender, string e) =>
			{
				viewPort.Log(e);
			};
			scroll.Scheduler = tools;
		}
		ImplementCommands();
		RefreshBackingData();
		Shortcuts = new Shortcuts(this);
		InitializationWorkload = model.InitializationWorkload.ContinueWith((Task task) =>
		{
			if (changeHistory == null)
			{
				GraphicsVariableSprites.RegisterParser(viewPort.Model, viewPort.Tools.CodeTool.ScriptParser);
				if (eventTemplate == null)
				{
					eventTemplate = new EventTemplate(singletons?.WorkDispatcher ?? InstantDispatch.Instance, viewPort.Model, viewPort.Tools.CodeTool.ScriptParser, BlockMapViewModel.GetOverworldSpriteRenders(viewPort.Model));
				}
				viewPort.CascadeScripts();
				viewPort.ValidateMatchedWords();
			}
			dispatcher.DispatchWork(viewPort.RefreshBackingData);
			if (fs != null)
			{
				if (MapEditorViewModel.TryCreateMapEditor(fs, viewPort, singletons, tutorials, eventTemplate, out viewPort.mapper))
				{
					viewPort.Tools.CodeTool.Investigator = viewPort.mapper.Templates;
				}
				else
				{
					viewPort.mapper = null;
				}
			}
			if (model is BaseModel baseModel)
			{
				viewPort.docs = viewPort.docs.Concat(baseModel.GenerateDocumentationLabels(viewPort.Singletons.ScriptLines)).ToList();
			}
		}, TaskContinuationOptions.ExecuteSynchronously);
	}

	public ViewPort(LoadedFile file)
		: this(file.Name, new BasicModel(file.Contents), InstantDispatch.Instance)
	{
	}

	private void ImplementCommands()
	{
		undoWrapper.CanExecute = history.Undo.CanExecute;
		undoWrapper.Execute = (object arg) =>
		{
			history.Undo.Execute(arg);
			if (!ownsHistory)
			{
				RefreshBackingData();
			}
			tools.RefreshContent();
		};
		history.Undo.CanExecuteChanged += (object? sender, EventArgs e) =>
		{
			undoWrapper.CanExecuteChanged.Invoke(undoWrapper, e);
		};
		redoWrapper.CanExecute = history.Redo.CanExecute;
		redoWrapper.Execute = (object arg) =>
		{
			history.Redo.Execute(arg);
			if (!ownsHistory)
			{
				RefreshBackingData();
			}
			tools.RefreshContent();
		};
		history.Redo.CanExecuteChanged += (object? sender, EventArgs e) =>
		{
			redoWrapper.CanExecuteChanged.Invoke(redoWrapper, e);
		};
		clear.CanExecute = ICommandExtensions.CanAlwaysExecute;
		clear.Execute = (object arg) =>
		{
			int val = scroll.ViewPointToDataIndex(selection.SelectionStart);
			int val2 = scroll.ViewPointToDataIndex(selection.SelectionEnd);
			int num = Math.Min(val, val2);
			int num2 = Math.Max(val, val2);
			int num3 = num2 - num + 1;
			IFormattedRun nextRun = Model.GetNextRun(num);
			IFormattedRun nextRun2 = Model.GetNextRun(num2);
			if (!ThumbParser.IsThumbSelection(Model, num, num3) || num3 < 12 || !ThumbParser.TryWriteUniversalBranchLink(Model, history.CurrentChange, num, num3))
			{
				if (nextRun == nextRun2 && nextRun.Start <= num && (nextRun.Start < num || nextRun.Start + nextRun.Length - 1 > num2) && nextRun is ITableRun tableRun)
				{
					for (int i = 0; i < tableRun.ElementCount; i++)
					{
						int num4 = tableRun.Start + tableRun.ElementLength * i;
						if (num4 + tableRun.ElementLength > num)
						{
							if (num4 > num2)
							{
								break;
							}
							List<ArrayRunElementSegment> list = new List<ArrayRunElementSegment>();
							int num5 = num4;
							foreach (ArrayRunElementSegment current in tableRun.ElementContent)
							{
								list.Add((current is ArrayRunRecordSegment arrayRunRecordSegment) ? arrayRunRecordSegment.CreateConcrete(Model, tableRun, num5) : current);
								num5 += current.Length;
							}
							for (int j = 0; j < tableRun.ElementContent.Count; j++)
							{
								num4 = tableRun.Start + tableRun.ElementLength * i + tableRun.ElementContent.Take(j).Sum((ArrayRunElementSegment seg) => seg.Length);
								if (num4 + tableRun.ElementContent[j].Length > num)
								{
									if (num4 > num2)
									{
										break;
									}
									if (list[j].Type == ElementContentType.Pointer)
									{
										Model.UpdateArrayPointer(history.CurrentChange, list[j], tableRun.ElementContent, i, num4, -134217728);
										for (int num6 = 0; num6 < tableRun.ElementContent[j].Length; num6++)
										{
											history.CurrentChange.ChangeData(Model, num4 + num6, 0);
										}
									}
									else
									{
										for (int num7 = 0; num7 < tableRun.ElementContent[j].Length; num7++)
										{
											history.CurrentChange.ChangeData(Model, num4 + num7, byte.MaxValue);
										}
									}
								}
							}
						}
					}
				}
				else if (nextRun == nextRun2 && (nextRun.Start < num || nextRun.Start + nextRun.Length > num2 + 1))
				{
					Model.ClearData(history.CurrentChange, num, num2 - num + 1);
				}
				else if (num < Model.Count)
				{
					Model.ClearFormatAndData(history.CurrentChange, num, num2 - num + 1);
				}
			}
			tools?.StringTool.DataForCurrentRunChanged();
			RefreshBackingData();
			scroll.UpdateHeaders();
		};
		copy.CanExecute = ICommandExtensions.CanAlwaysExecute;
		copy.Execute = (object arg) =>
		{
			IFileSystem filesystem = (IFileSystem)arg;
			CopyExecute(filesystem, allowModelChanges: false);
		};
		copyAddress.CanExecute = ICommandExtensions.CanAlwaysExecute;
		copyAddress.Execute = (object arg) =>
		{
			IFileSystem fileSystem = (IFileSystem)arg;
			CopyAddressExecute(fileSystem);
		};
		copyBytes.CanExecute = ICommandExtensions.CanAlwaysExecute;
		copyBytes.Execute = (object arg) =>
		{
			IFileSystem fileSystem = (IFileSystem)arg;
			CopyBytesExecute(fileSystem);
		};
		deepCopy.CanExecute = ICommandExtensions.CanAlwaysExecute;
		deepCopy.Execute = (object arg) =>
		{
			IFileSystem fileSystem = (IFileSystem)arg;
			DeepCopyExecute(fileSystem);
		};
		moveSelectionStart.CanExecute = selection.MoveSelectionStart.CanExecute;
		moveSelectionStart.Execute = async (object arg) =>
		{
			if (ignoreFurtherCommands)
			{
				return;
			}
			using (ViewModelCore.Scope(ref ignoreFurtherCommands, value: true, (bool value) =>
			{
				ignoreFurtherCommands = value;
			}))
			{
				await dispatcher.WaitForRenderingAsync();
				Direction direction = (Direction)arg;
				MoveSelectionStartExecuted(arg, direction);
			}
		};
		selection.MoveSelectionStart.CanExecuteChanged += (object? sender, EventArgs e) =>
		{
			moveSelectionStart.CanExecuteChanged.Invoke(this, e);
		};
		moveSelectionEnd.CanExecute = selection.MoveSelectionEnd.CanExecute;
		moveSelectionEnd.Execute = (object arg) =>
		{
			using (ModelCacheScope.CreateScope(Model))
			{
				selection.MoveSelectionEnd.Execute(arg);
			}
		};
		selection.MoveSelectionEnd.CanExecuteChanged += (object? sender, EventArgs e) =>
		{
			moveSelectionEnd.CanExecuteChanged.Invoke(this, e);
		};
		isText.CanExecute = ICommandExtensions.CanAlwaysExecute;
		isText.Execute = IsTextExecuted;
		save.CanExecute = (object arg) => !history.IsSaved;
		save.Execute = (object arg) =>
		{
			SaveExecuted((IFileSystem)arg);
		};
		saveAs.CanExecute = ICommandExtensions.CanAlwaysExecute;
		saveAs.Execute = (object arg) =>
		{
			SaveAsExecuted((IFileSystem)arg);
		};
		exportBackup.CanExecute = (object arg) => !history.HasDataChange;
		exportBackup.Execute = (object arg) =>
		{
			ExportBackupExecuted((IFileSystem)arg);
		};
		close.CanExecute = ICommandExtensions.CanAlwaysExecute;
		close.Execute = (object arg) =>
		{
			CloseExecuted((IFileSystem)arg);
		};
		selectAll.CanExecute = ICommandExtensions.CanAlwaysExecute;
		selectAll.Execute = (object arg) =>
		{
			SelectAllExecuted();
		};
	}

	/// <summary>
	/// Top-level scripts may be available through metadata.
	/// Find scripts called by those scripts, and add runs for those too.
	/// </summary>
	private void CascadeScripts()
	{
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel
		{
			DoNotClearConstants = true
		};
		using (ModelCacheScope.CreateScope(Model))
		{
			foreach (IScriptStartRun run in Runs(Model).OfType<IScriptStartRun>().ToList())
			{
				if (run is XSERun)
				{
					tools.CodeTool.ScriptParser.FormatScript<XSERun>(noChange, Model, run.Start);
				}
				else if (run is BSERun)
				{
					tools.CodeTool.BattleScriptParser.FormatScript<BSERun>(noChange, Model, run.Start);
				}
				else if (run is ASERun)
				{
					tools.CodeTool.AnimationScriptParser.FormatScript<ASERun>(noChange, Model, run.Start);
				}
			}
		}
	}

	private static IEnumerable<IFormattedRun> Runs(IDataModel model)
	{
		IFormattedRun run = model.GetNextRun(0);
		while (run.Start < model.Count)
		{
			yield return run;
			run = model.GetNextRun(run.Start + Math.Max(1, run.Length));
		}
	}

	private void CopyAddressExecute(IFileSystem fileSystem)
	{
		string copyText = (fileSystem.CopyText = scroll.ViewPointToDataIndex(selection.SelectionStart).ToString("X6"));
		RequestMenuClose?.Invoke(this, EventArgs.Empty);
		RaiseMessage("'" + copyText + "' copied to clipboard.");
	}

	private void CopyBytesExecute(IFileSystem fileSystem)
	{
		string copyText = (fileSystem.CopyText = GetSelectedByteContents());
		RequestMenuClose?.Invoke(this, EventArgs.Empty);
		RaiseMessage("'" + copyText + "' copied to clipboard.");
	}

	private void CopyExecute(IFileSystem filesystem, bool allowModelChanges)
	{
		int selectionStart = scroll.ViewPointToDataIndex(selection.SelectionStart);
		int selectionEnd = scroll.ViewPointToDataIndex(selection.SelectionEnd);
		int left = Math.Min(selectionStart, selectionEnd);
		int length = Math.Abs(selectionEnd - selectionStart) + 1;
		if (length > Singletons.CopyLimit)
		{
			RaiseError($"Cannot copy more than {Singletons.CopyLimit} bytes at once!");
		}
		else
		{
			bool usedHistory = false;
			if (left + length > Model.Count)
			{
				RaiseError("Cannot copy beyond the end of the data.");
			}
			else if (left < 0)
			{
				RaiseError("Cannot copy before the start of the data.");
			}
			else
			{
				if (ThumbParser.IsThumbSelection(Model, left, length) & allowModelChanges)
				{
					string text = tools.CodeTool.Parser.Parse(Model, left, length);
					string nl = Environment.NewLine;
					string name = $"thumb.misc.{left:X6}";
					PokemonModel.UniquifyName(Model, left, ref name);
					filesystem.CopyText = $"^thumb.misc.{left:X6} .thumb{nl}{text}{nl}.end";
					Model.ObserveAnchorWritten(history.CurrentChange, name, new NoInfoRun(left));
				}
				else if (allowModelChanges)
				{
					filesystem.CopyText = Model.Copy(() =>
					{
						usedHistory = true;
						return history.CurrentChange;
					}, left, length);
				}
				else
				{
					filesystem.CopyText = Model.Copy(() => (ModelDelta)null, left, length);
				}
				RefreshBackingData();
				if (usedHistory)
				{
					UpdateToolsFromSelection(left);
				}
			}
		}
		RequestMenuClose?.Invoke(this, EventArgs.Empty);
	}

	private void DeepCopyExecute(IFileSystem fileSystem)
	{
		int selectionStart = scroll.ViewPointToDataIndex(selection.SelectionStart);
		int selectionEnd = scroll.ViewPointToDataIndex(selection.SelectionEnd);
		int left = Math.Min(selectionStart, selectionEnd);
		int length = Math.Abs(selectionEnd - selectionStart) + 1;
		if (length > Singletons.CopyLimit)
		{
			RaiseError($"Cannot copy more than {Singletons.CopyLimit} bytes at once!");
		}
		else
		{
			bool usedHistory = false;
			fileSystem.CopyText = Model.Copy(() =>
			{
				usedHistory = true;
				return history.CurrentChange;
			}, left, length, deep: true);
			RefreshBackingData();
			if (usedHistory)
			{
				UpdateToolsFromSelection(left);
			}
		}
		RequestMenuClose?.Invoke(this, EventArgs.Empty);
	}

	private void MoveSelectionStartExecuted(object arg, Direction direction)
	{
		if (this[SelectionStart.X, SelectionStart.Y].Format is UnderEdit { AutocompleteOptions: not null } underEdit && underEdit.AutocompleteOptions.Count > 0)
		{
			int index = -1;
			for (int i = 0; i < underEdit.AutocompleteOptions.Count; i++)
			{
				if (underEdit.AutocompleteOptions[i].IsSelected)
				{
					index = i;
				}
			}
			IEnumerable<AutoCompleteSelectionItem> options = null;
			switch (direction)
			{
			case Direction.Up:
				index--;
				if (index < -1)
				{
					index = underEdit.AutocompleteOptions.Count - 1;
				}
				options = AutoCompleteSelectionItem.Generate(underEdit.AutocompleteOptions.Select((AutoCompleteSelectionItem option) => option.CompletionText), index);
				break;
			case Direction.Down:
				index++;
				if (index == underEdit.AutocompleteOptions.Count)
				{
					index = -1;
				}
				options = AutoCompleteSelectionItem.Generate(underEdit.AutocompleteOptions.Select((AutoCompleteSelectionItem option) => option.CompletionText), index);
				break;
			}
			if (options != null)
			{
				UnderEdit edit = new UnderEdit(underEdit.OriginalFormat, underEdit.CurrentText, underEdit.EditWidth, options);
				currentView[SelectionStart.X, SelectionStart.Y] = new HexElement(this[SelectionStart.X, SelectionStart.Y], edit);
				NotifyCollectionChanged(ResetArgs);
				return;
			}
		}
		PreviewScrollChanged?.Invoke(this, EventArgs.Empty);
		selection.MoveSelectionStart.Execute(arg);
	}

	public Point ConvertAddressToViewPoint(int address)
	{
		return scroll.DataIndexToViewPoint(address);
	}

	public int ConvertViewPointToAddress(Point p)
	{
		return scroll.ViewPointToDataIndex(p);
	}

	public IReadOnlyList<IContextItem> GetContextMenuItems(Point selectionPoint, IFileSystem fileSystem = null)
	{
		if (!IsSelected(selectionPoint))
		{
			return new IContextItem[0];
		}
		ContextItemFactory factory = new ContextItemFactory(this);
		HexElement cell = this[SelectionStart.X, SelectionStart.Y];
		(cell?.Format ?? None.Instance).Visit(factory, cell.Value);
		List<IContextItem> results = factory.Results.ToList();
		if (!SelectionStart.Equals(SelectionEnd))
		{
			results.Add(new ContextItem("Copy", Copy.Execute)
			{
				ShortcutText = "Ctrl+C"
			});
			results.Add(new ContextItem("Deep Copy", DeepCopy.Execute)
			{
				ShortcutText = "Ctrl+Shift+C"
			});
		}
		results.Add(new ContextItem("Paste", (object arg) =>
		{
			Edit(((IFileSystem)arg).CopyText);
		})
		{
			ShortcutText = "Ctrl+V"
		});
		if (fileSystem != null && fileSystem.CopyText != null && Enumerable.All(fileSystem.CopyText, (char c) => "0123456789ABCDEFabcdef".Contains(c) || char.IsWhiteSpace(c)))
		{
			results.Add(new ContextItem("Paste Raw Bytes", (object arg) =>
			{
				PasteRawBytes(((IFileSystem)arg).CopyText);
			}));
		}
		results.Add(new ContextItem("Copy Address", (object arg) =>
		{
			CopyAddressExecute((IFileSystem)arg);
		}));
		return results;
	}

	private void PasteRawBytes(string text)
	{
		text = text.Replace(" ", "").Replace("\n", "").Replace("\r", "")
			.ToUpper();
		int index = Math.Min(ConvertViewPointToAddress(SelectionStart), ConvertViewPointToAddress(SelectionEnd));
		Model.ExpandData(CurrentChange, index + text.Length / 2);
		scroll.DataLength = Model.Count;
		for (int i = 0; i < text.Length / 2; i++)
		{
			int num = "0123456789ABCDEFabcdef".IndexOf(text[i * 2]);
			int low = "0123456789ABCDEFabcdef".IndexOf(text[i * 2 + 1]);
			byte value = (byte)((num << 4) + low);
			IFormattedRun run = Model.GetNextRun(index + i);
			if (run.Start <= index + i)
			{
				if (run is ITableRun tableRun)
				{
					int contentIndex = tableRun.ConvertByteOffsetToArrayOffset(index + i).SegmentIndex;
					if (tableRun.ElementContent[contentIndex].Type == ElementContentType.Pointer)
					{
						Model.ClearFormat(CurrentChange, index + i, 1);
					}
				}
				if (run is PointerRun)
				{
					Model.ClearFormat(CurrentChange, index + i, 1);
				}
			}
			CurrentChange.ChangeData(Model, index + i, value);
		}
		SelectionStart = ConvertAddressToViewPoint(index + text.Length / 2);
		RefreshBackingDataFull();
	}

	public bool IsSelected(Point point)
	{
		return selection.IsSelected(point);
	}

	public bool IsTable(Point point)
	{
		int search = scroll.ViewPointToDataIndex(point);
		IFormattedRun run = Model.GetNextRun(search);
		if (run.Start <= search)
		{
			return run is ITableRun;
		}
		return false;
	}

	public void Refresh()
	{
		Refresh(onlyIfChanged: false);
	}

	/// <summary>
	/// The tab was selected: the same as <see cref="M:HavenSoft.HexManiac.Core.ViewModels.ViewPort.Refresh" />, except that the expensive parts (the table tool's content, the cache of the model) are left alone
	/// if no model was edited since this tab last looked, because then they can't be out of date. See <see cref="T:HavenSoft.HexManiac.Core.Models.ModelEditStamp" />.
	/// </summary>
	public void RefreshOnSelect()
	{
		Refresh(onlyIfChanged: true);
	}

	private void Refresh(bool onlyIfChanged)
	{
		bool num = onlyIfChanged && refreshedAtEdit == ModelEditStamp.Current && Model.InitializationWorkload.IsCompleted;
		scroll.DataLength = Model.Count;
		if (!num)
		{
			Model.ClearCacheScope();
		}
		int selectionStart = ConvertViewPointToAddress(SelectionStart);
		if (selectionStart > Model.Count + 1)
		{
			SelectionStart = ConvertAddressToViewPoint(Model.Count + 1);
		}
		scroll.UpdateHeaders();
		if (Model.GetNextRun(selectionStart) is ITableRun table && table.Start <= selectionStart)
		{
			scroll.SetTableMode(table.Start, table.Length);
		}
		RefreshBackingData();
		if (onlyIfChanged)
		{
			Tools?.TableTool.DataForCurrentRunChangedIfNeeded();
		}
		else
		{
			Tools?.TableTool.DataForCurrentRunChanged();
		}
		Tools?.SpriteTool.DataForCurrentRunChanged();
		Tools?.CodeTool.ClearConstantCache();
		Tools?.CodeTool.DataForCurrentRunChanged();
		UpdateAnchorText(ConvertViewPointToAddress(SelectionStart));
		refreshedAtEdit = ModelEditStamp.Current;
	}

	public void Cut(IFileSystem filesystem)
	{
		CopyExecute(filesystem, allowModelChanges: true);
		Clear.Execute();
	}

	public bool TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		if (file.Name.ToLower().EndsWith(".hma"))
		{
			string edit = Encoding.Default.GetString(file.Contents);
			pathContext = Path.GetDirectoryName(Path.GetFullPath(file.Name));
			history.ChangeCompleted();
			Edit(edit);
			return true;
		}
		if (file.Name.ToLower().EndsWith(".ips"))
		{
			history.ChangeCompleted();
			history.ClearHistory(needsSave: true);
			int destination = Patcher.ApplyIPSPatch(Model, file.Contents, new NoTrackChange());
			if (destination >= 0)
			{
				ReloadMetadata(Model.RawData, Model.ExportMetadata(RefTable, Singletons.MetadataInfo).Serialize());
			}
			Goto.Execute(destination);
			return true;
		}
		if (file.Name.ToLower().EndsWith(".ups"))
		{
			history.ChangeCompleted();
			int destination2 = Patcher.ApplyUPSPatch(Model, file.Contents, () => new NoTrackChange(), ignoreChecksums: false, out var direction);
			scroll.DataLength = Model.Count;
			switch (destination2)
			{
			case -1:
				RaiseError("UPS Header didn't match!");
				break;
			case -2:
				if (fileSystem.ShowOptions("UPS Patch Error", "The UPS source-file check failed: it isn't meant to be run on this file.", null, new VisualOption
				{
					Option = "Apply It Anyway",
					Index = 0,
					ShortDescription = "This is UNsafe",
					Description = "Applying a UPS when the checksum doesn't match can break your file." + Environment.NewLine + "But if you're sure that the patch doesn't interfere with any changes to your rom, you may choose to run it anyway."
				}, new VisualOption
				{
					Option = "Cancel",
					Index = 1,
					ShortDescription = "This is SAFE",
					Description = "The UPS will instead be opened as a hex file in a separate tab."
				}) == 0)
				{
					destination2 = Patcher.ApplyUPSPatch(Model, file.Contents, () => new NoTrackChange(), ignoreChecksums: true, out direction);
					scroll.DataLength = Model.Count;
					if (destination2 == -3)
					{
						RaiseError("Patch file is corrupt! (CRC doesn't match!)");
					}
					break;
				}
				return false;
			case -3:
				RaiseError("Patch file is corrupt! (CRC doesn't match!)");
				break;
			case -4:
				RaiseError("Source file size doesn't match!");
				break;
			case -5:
				RaiseError("Result file CRC doesn't match! Patch was still applied.");
				break;
			case -6:
				RaiseError("UPS chunks are corrupted! Patch was still applied.");
				break;
			case -7:
				RaiseError("Tried to write past the end of the result file! Patch was still applied.");
				break;
			}
			history.ClearHistory(needsSave: true);
			if (destination2 >= 0)
			{
				ReloadMetadata(Model.RawData, Model.ExportMetadata(RefTable, Singletons.MetadataInfo).Serialize());
				Goto.Execute(destination2);
				switch (direction)
				{
				case Patcher.UpsPatchDirection.SourceToDestination:
					RaiseMessage("Applied UPS: source->destination patch.");
					break;
				case Patcher.UpsPatchDirection.DestinationToSource:
					RaiseMessage("Reverted UPS: destination->source patch.");
					break;
				}
			}
			return true;
		}
		return false;
	}

	public void RaiseError(string text)
	{
		Log("Error: " + text);
		OnError?.Invoke(this, text);
	}

	/// <summary>
	/// Child viewports (such as search results) have no tools, so there may be no log to write to.
	/// </summary>
	private void Log(string message)
	{
		tools?.LogTool?.LogMessages.Add(message);
	}

	public void RaiseMessage(string text)
	{
		deferredMessage = text;
		Log("Message: " + deferredMessage);
		if (tools != null)
		{
			tools.Schedule(RaiseMessage);
		}
		else
		{
			RaiseMessage();
		}
	}

	private void RaiseMessage()
	{
		OnMessage?.Invoke(this, deferredMessage);
	}

	public void RaiseRequestTabChange(ITabContent tab)
	{
		RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(tab));
	}

	public void RaiseRequestTabChange(TabChangeRequestedEventArgs args)
	{
		RequestTabChange?.Invoke(this, args);
	}

	public void ClearAnchor()
	{
		int startDataIndex = scroll.ViewPointToDataIndex(SelectionStart);
		int endDataIndex = scroll.ViewPointToDataIndex(SelectionEnd);
		if (startDataIndex > endDataIndex)
		{
			int num = endDataIndex;
			int num2 = startDataIndex;
			startDataIndex = num;
			endDataIndex = num2;
		}
		scroll.ClearTableMode();
		Model.ClearAnchor(history.InsertCustomChange(new NoDataChangeDeltaModel()), startDataIndex, endDataIndex - startDataIndex + 1);
		Refresh();
	}

	/// <summary>
	/// The primary Edit method.
	/// If the edit is large, this will create a loading bar that runs from 0 to 100%,
	/// with parts of the edit split off to happen over time.
	/// </summary>
	public void Edit(string input)
	{
		if (UpdateInProgress && !inPythonScript)
		{
			return;
		}
		lock (threadlock)
		{
			UpdateInProgress = true;
			if (inPythonScript)
			{
				EditHelper(input, input.Length);
				return;
			}
			CurrentProgressScopes.Insert(0, tools.DeferUpdates);
			initialWorkLoad = input.Length;
			postEditWork = 0;
			holdWorkHistory = history.ContinueCurrentTransaction();
			EditCore(input);
		}
	}

	/// <summary>
	/// A separate Edit method that assumes that the edit is part of a larger operation.
	/// The loading bar will still be cleared after the edit, just in case.
	/// But this messes with how the loading bar will fill.
	/// </summary>
	public async Task Edit(string input, double startPercent, double endPercent)
	{
		CurrentProgressScopes.Insert(0, tools.DeferUpdates);
		initialWorkLoad = (int)((double)input.Length / (endPercent - startPercent));
		postEditWork = (int)((1.0 - endPercent) * (double)initialWorkLoad);
		initialWorkLoad -= postEditWork;
		await EditCoreAsync(input);
	}

	private void EditCore(string input)
	{
		int chunkSize = Math.Max(200, initialWorkLoad / 100);
		int maxSize = input.Length;
		if (dispatcher != null && input.Length > chunkSize)
		{
			int nextNewline = input.Substring(chunkSize).IndexOf('\n');
			if (nextNewline != -1)
			{
				maxSize = chunkSize + nextNewline + 1;
			}
		}
		exitEditEarly = false;
		int i = EditHelper(input, maxSize);
		if (exitEditEarly)
		{
			ClearEditWork();
			Refresh();
		}
		else if (input.Length > i)
		{
			Progress = (double)(initialWorkLoad - input.Length) / (double)(initialWorkLoad + postEditWork);
			dispatcher.DispatchWork(() =>
			{
				EditCore(input.Substring(i));
			});
		}
		else
		{
			ClearEditWork();
		}
	}

	private async Task EditCoreAsync(string input)
	{
		int chunkSize = Math.Max(200, initialWorkLoad / 100);
		int maxSize = input.Length;
		if (dispatcher != null && input.Length > chunkSize)
		{
			int nextNewline = input.Substring(chunkSize).IndexOf('\n');
			if (nextNewline != -1)
			{
				maxSize = chunkSize + nextNewline + 1;
			}
		}
		exitEditEarly = false;
		int i;
		lock (threadlock)
		{
			i = EditHelper(input, maxSize);
		}
		if (exitEditEarly)
		{
			lock (threadlock)
			{
				ClearEditWork();
				Refresh();
				return;
			}
		}
		if (input.Length > i)
		{
			await UpdateProgress((double)(initialWorkLoad - input.Length) / (double)(initialWorkLoad + postEditWork));
			await EditCoreAsync(input.Substring(i));
			return;
		}
		lock (threadlock)
		{
			ClearEditWork();
		}
	}

	private int EditHelper(string input, int maxSize)
	{
		int i = 0;
		try
		{
			for (i = 0; i < input.Length && i < maxSize; i++)
			{
				if (exitEditEarly)
				{
					break;
				}
				bool precededByWhitespace = i == 0 || input[i - 1] == ' ' || input[i - 1] == '\n';
				if (input[i] == '@' && input.Substring(i).StartsWith("@!game"))
				{
					skipToNextGameCode = false;
				}
				if (skipToNextGameCode)
				{
					continue;
				}
				if ((input[i] == '.' && input.Length > i + 6 && input.Substring(i + 1, 5).ToLower() == "thumb") & precededByWhitespace)
				{
					string[] lines = input.Substring(i).Split('\n', '\r');
					int endLine = lines.Length.Range().FirstOrDefault((int j) => (lines[j] + " ").ToLower().StartsWith(".end "));
					if (endLine == 0)
					{
						endLine = lines.Length - 1;
					}
					lines = lines.Take(endLine + 1).ToArray();
					int thumbLength = lines.Length - 1 + lines.Sum((string line) => line.Length);
					i += thumbLength - 1;
					InsertThumbCode(lines);
				}
				else if ((input[i] == '.' && input.Length > i + 7 && input.Substring(i + 1, 6).ToLower() == "python") & precededByWhitespace)
				{
					string[] lines2 = input.Substring(i).Split('\n', '\r');
					int endLine2 = lines2.Length.Range().FirstOrDefault((int j) => (lines2[j] + " ").ToLower().StartsWith(".end "));
					if (endLine2 == 0)
					{
						endLine2 = lines2.Length - 1;
					}
					lines2 = lines2.Take(endLine2 + 1).ToArray();
					int pythonLength = lines2.Length - 1 + lines2.Sum((string line) => line.Length);
					i += pythonLength - 1;
					string pythonContent = Environment.NewLine.Join(lines2.Skip(1).Take(lines2.Length - 2));
					using (ViewModelCore.Scope(ref inPythonScript, value: true, (bool val) =>
					{
						inPythonScript = val;
					}))
					{
						ErrorInfo result = PythonTool.RunPythonScript(pythonContent);
						if (result.HasError && !result.IsWarning)
						{
							RaiseError(result.ErrorMessage);
							exitEditEarly = true;
						}
					}
				}
				else
				{
					Edit(input[i]);
				}
			}
		}
		catch
		{
			ClearEditWork();
			throw;
		}
		return i;
	}

	public void InsertThumbCode(string[] lines)
	{
		int start = ConvertViewPointToAddress(SelectionStart);
		IReadOnlyList<byte> result = tools.CodeTool.Parser.Compile(CurrentChange, Model, start, lines);
		SelectionStart = ConvertAddressToViewPoint(start + result.Count);
		RefreshBackingData();
	}

	private void ClearEditWork()
	{
		CurrentProgressScopes.ForEach((IDisposable scope) =>
		{
			scope.Dispose();
		});
		CurrentProgressScopes.Clear();
		UpdateInProgress = false;
		skipToNextGameCode = false;
		pathContext = null;
		holdWorkHistory?.Dispose();
		holdWorkHistory = null;
	}

	public void Edit(ConsoleKey key)
	{
		lock (threadlock)
		{
			using (ModelCacheScope.CreateScope(Model))
			{
				Point point = GetEditPoint();
				int offset = scroll.ViewPointToDataIndex(point);
				IFormattedRun run = Model.GetNextRun(offset);
				HexElement element = this[point.X, point.Y];
				UnderEdit underEdit = element.Format as UnderEdit;
				if (key == ConsoleKey.Enter && underEdit != null)
				{
					if (underEdit.AutocompleteOptions != null && underEdit.AutocompleteOptions.Any((AutoCompleteSelectionItem option) => option.IsSelected))
					{
						int selectedIndex = AutoCompleteSelectionItem.SelectedIndex(underEdit.AutocompleteOptions);
						underEdit = new UnderEdit(underEdit.OriginalFormat, underEdit.AutocompleteOptions[selectedIndex].CompletionText, underEdit.EditWidth);
						currentView[point.X, point.Y] = new HexElement(element.Value, element.Edited, underEdit);
						RequestMenuClose?.Invoke(this, EventArgs.Empty);
						TryCompleteEdit(point);
					}
					else
					{
						Edit(Environment.NewLine);
					}
					return;
				}
				if (key == ConsoleKey.Enter && run is ITableRun arrayRun1)
				{
					ArrayOffset offsets = arrayRun1.ConvertByteOffsetToArrayOffset(offset);
					SilentScroll(offsets.SegmentStart + arrayRun1.ElementLength);
				}
				if (key == ConsoleKey.Tab && run is ITableRun arrayRun2)
				{
					ArrayOffset offsets2 = arrayRun2.ConvertByteOffsetToArrayOffset(offset);
					SilentScroll(offsets2.SegmentStart + arrayRun2.ElementContent[offsets2.SegmentIndex].Length);
				}
				if (key == ConsoleKey.Escape)
				{
					ClearEdits(SelectionStart);
					ClearMessage?.Invoke(this, EventArgs.Empty);
					RequestMenuClose?.Invoke(this, EventArgs.Empty);
				}
				if (key == ConsoleKey.Backspace)
				{
					if (run.Length > 4 && scroll.ViewPointToDataIndex(SelectionStart) == run.Start && scroll.ViewPointToDataIndex(SelectionEnd) == run.Start + run.Length - 1)
					{
						Clear.Execute();
					}
					else
					{
						AcceptBackspace(underEdit, element.Value, point);
					}
				}
			}
		}
	}

	public void Autocomplete(string input)
	{
		Point point = SelectionStart;
		HexElement element = this[point.X, point.Y];
		if (!(element.Format is UnderEdit underEdit))
		{
			return;
		}
		bool tryComplete = true;
		UnderEdit underEdit2;
		if (underEdit.AutocompleteOptions != null)
		{
			IReadOnlyList<AutoCompleteSelectionItem> options = underEdit.AutocompleteOptions;
			int index = options.Select((AutoCompleteSelectionItem option) => option.CompletionText).ToList().IndexOf(input);
			underEdit2 = new UnderEdit(underEdit.OriginalFormat, options[index].CompletionText, underEdit.EditWidth);
			tryComplete = options[index].IsFormatComplete;
		}
		else
		{
			underEdit2 = new UnderEdit(underEdit.OriginalFormat, input, underEdit.EditWidth);
		}
		currentView[point.X, point.Y] = new HexElement(element.Value, element.Edited, underEdit2);
		if (tryComplete)
		{
			TryCompleteEdit(point);
		}
		else
		{
			NotifyCollectionChanged(ResetArgs);
		}
	}

	public void RepointToNewCopy(int pointer)
	{
		int destinationAddress = Model.ReadPointer(pointer);
		if (destinationAddress == -134217728)
		{
			CreateNewData(pointer);
			return;
		}
		IFormattedRun destination = Model.GetNextRun(destinationAddress);
		if (Model.GetNextRun(pointer) is ITableRun tableRun)
		{
			ArrayOffset offset = tableRun.ConvertByteOffsetToArrayOffset(pointer);
			if (tableRun.ElementContent[offset.SegmentIndex] is ArrayRunPointerSegment pSegment)
			{
				IFormattedRun run = destination;
				if (Model.FormatRunFactory.GetStrategy(pSegment.InnerFormat, allowStreamCompressionErrors: true).TryParseData(Model, string.Empty, destinationAddress, ref run).HasError)
				{
					CreateNewData(pointer);
					return;
				}
			}
		}
		if (destination.Start != destinationAddress)
		{
			RepointWithoutRun(pointer, destinationAddress);
			return;
		}
		if (destination is ArrayRun)
		{
			RaiseError("Cannot automatically duplicate a table. This operation is unsafe.");
			return;
		}
		int newDestination;
		if (destination is LZRun { HasLengthErrors: not false } lz)
		{
			IReadOnlyList<byte> newCompressed = LZRun.Compress(LZRun.Decompress(Model, lz.Start, allowLengthErrors: true));
			newDestination = Model.FindFreeSpace(destination.Start, newCompressed.Count);
			if (newDestination == -1)
			{
				newDestination = Model.Count;
				Model.ExpandData(history.CurrentChange, Model.Count + newCompressed.Count);
			}
			history.CurrentChange.ChangeData(Model, newDestination, newCompressed);
		}
		else
		{
			if (destination.PointerSources.Count < 2)
			{
				RaiseError("This is the only pointer, no need to make a new copy.");
				return;
			}
			newDestination = Model.FindFreeSpace(destination.Start, destination.Length);
			if (newDestination == -1)
			{
				newDestination = Model.Count;
				Model.ExpandData(history.CurrentChange, Model.Count + destination.Length);
			}
			for (int i = 0; i < destination.Length; i++)
			{
				history.CurrentChange.ChangeData(Model, newDestination + i, Model[destination.Start + i]);
			}
		}
		Model.ClearPointer(CurrentChange, pointer, destination.Start);
		Model.WritePointer(CurrentChange, pointer, newDestination);
		IFormattedRun destination2 = Model.GetNextRun(destination.Start);
		Model.ObserveRunWritten(CurrentChange, destination2.Duplicate(newDestination, new SortedSpan<int>(pointer)));
		RaiseMessage("New Copy added at " + newDestination.ToString("X6"));
	}

	public void OpenInNewTab(int destination)
	{
		ViewPort child = new ViewPort(FileName, Model, dispatcher, Singletons, mapper?.Tutorials, mapper?.FileSystem, PythonTool, history, mapper?.Templates);
		child.selection.GotoAddress(destination);
		RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(child));
	}

	private bool CreateNewData(int pointer)
	{
		string errorText = "Can only create new data for a pointer with a format within a table.";
		if (!(Model.GetNextRun(pointer) is ITableRun tableRun))
		{
			RaiseError(errorText);
			return false;
		}
		ArrayOffset offsets = tableRun.ConvertByteOffsetToArrayOffset(pointer);
		if (!(tableRun.ElementContent[offsets.SegmentIndex] is ArrayRunPointerSegment { IsInnerFormatValid: not false } pointerSegment))
		{
			RaiseError(errorText);
			return false;
		}
		int length = Model.FormatRunFactory.GetStrategy(pointerSegment.InnerFormat).LengthForNewRun(Model, pointer);
		int insert = Model.FindFreeSpace(0, length);
		if (insert < 0)
		{
			insert = Model.Count;
			Model.ExpandData(CurrentChange, Model.Count + length);
			scroll.DataLength = Model.Count;
		}
		pointerSegment.WriteNewFormat(Model, CurrentChange, pointer, insert, tableRun.ElementContent);
		if (Model.GetNextRun(insert) is ITableRun newTable)
		{
			newTable.Append(CurrentChange, 0);
		}
		RaiseMessage($"New data added at {insert:X6}");
		RefreshBackingData();
		return true;
	}

	/// <summary>
	/// Sometimes, valid data exists in the game but no run could be added.
	/// In such cases, it could be because a conflict was detected between 2 runs in the data.
	/// Make a new copy of data, only if we can prove that the data is valid and only if no run is found.
	/// Leave the original data (and other pointers to it) untouched.
	/// </summary>
	private void RepointWithoutRun(int source, int destination)
	{
		if (!destination.InRange(0, Model.Count))
		{
			RaiseError("Could not find suitable freespace to use for the repoint.");
			return;
		}
		if (!(Model.GetNextRun(source) is ITableRun table))
		{
			RaiseError("Could not parse a data format for that pointer.");
			return;
		}
		ArrayOffset offset = table.ConvertByteOffsetToArrayOffset(source);
		if (!(table.ElementContent[offset.SegmentIndex] is ArrayRunPointerSegment segment))
		{
			RaiseError("Could not parse a data format for that pointer.");
			return;
		}
		RunStrategy strategy = Model.FormatRunFactory.GetStrategy(segment.InnerFormat);
		if (strategy == null)
		{
			RaiseError("Could not parse a data format for that pointer.");
			return;
		}
		IFormattedRun run = new NoInfoRun(destination, new SortedSpan<int>(source));
		if (strategy.TryParseData(Model, string.Empty, destination, ref run).HasError)
		{
			RaiseError("Could not parse a data format for that pointer.");
			return;
		}
		int newDestination = Model.FindFreeSpace(destination, run.Length);
		if (newDestination == -1)
		{
			newDestination = Model.Count;
			Model.ExpandData(history.CurrentChange, Model.Count + run.Length);
		}
		for (int i = 0; i < run.Length; i++)
		{
			history.CurrentChange.ChangeData(Model, newDestination + i, Model[destination + i]);
		}
		Model.WritePointer(CurrentChange, source, newDestination);
		IFormattedRun newRun = run.Duplicate(newDestination, new SortedSpan<int>(source));
		Model.ObserveRunWritten(CurrentChange, newRun);
		RaiseMessage($"Run moved to {newDestination:X6}. This pointer was updated, original data was not modified.");
		Refresh();
	}

	private void AcceptBackspace(UnderEdit underEdit, byte cellValue, Point point)
	{
		if (underEdit != null && underEdit.CurrentText.Length > 0)
		{
			string newText = underEdit.CurrentText.Substring(0, underEdit.CurrentText.Length - 1);
			IEnumerable<AutoCompleteSelectionItem> options = underEdit.AutocompleteOptions;
			if (options != null)
			{
				int selectedIndex = AutoCompleteSelectionItem.SelectedIndex(underEdit.AutocompleteOptions);
				options = GetAutocompleteOptions(underEdit.OriginalFormat, cellValue, newText, selectedIndex);
			}
			UnderEdit newFormat = new UnderEdit(underEdit.OriginalFormat, newText, underEdit.EditWidth, options);
			currentView[point.X, point.Y] = new HexElement(this[point.X, point.Y], newFormat);
			NotifyCollectionChanged(ResetArgs);
			return;
		}
		int index = scroll.ViewPointToDataIndex(point);
		if (underEdit != null)
		{
			DataClear operation = new DataClear(Model, history.CurrentChange, index);
			byte currentValue = (byte)((index < Model.Count) ? Model[index] : 0);
			underEdit.OriginalFormat.Visit(operation, currentValue);
			RefreshBackingData();
			SelectionStart = scroll.DataIndexToViewPoint(index - 1);
			point = GetEditPoint();
			index = scroll.ViewPointToDataIndex(point);
		}
		IFormattedRun run = Model.GetNextRun(index);
		HexElement cell = this[point];
		IDataFormat format;
		for (format = cell.Format; format is IDataFormatDecorator decorator; format = decorator.OriginalFormat)
		{
		}
		ConvertCellToText cellToText = new ConvertCellToText(Model, index);
		format.Visit(cellToText, cell.Value);
		if (format is IDataFormatInstance instance)
		{
			SelectionStart = scroll.DataIndexToViewPoint(instance.Source);
			string editText = cellToText.Result.Substring(0, cellToText.Result.Length - 1);
			currentView[SelectionStart.X, SelectionStart.Y] = new HexElement(cell.Value, cell.Edited, cell.Format.Edit(editText));
			NotifyCollectionChanged(ResetArgs);
			return;
		}
		if (run.Start > index)
		{
			SelectionStart = scroll.DataIndexToViewPoint(index);
			HexElement element = this[SelectionStart.X, SelectionStart.Y];
			string text = element.Value.ToString("X2");
			currentView[SelectionStart.X, SelectionStart.Y] = new HexElement(element, element.Format.Edit(text.Substring(0, text.Length - 1)));
			NotifyCollectionChanged(ResetArgs);
			return;
		}
		if (run is PCSRun || run is AsciiRun)
		{
			for (int i = index; i < run.Start + run.Length; i++)
			{
				history.CurrentChange.ChangeData(Model, i, byte.MaxValue);
			}
			int length = PCSString.ReadString(Model, run.Start, allowCharacterRepeates: true);
			if (run is PCSRun)
			{
				Model.ObserveRunWritten(history.CurrentChange, new PCSRun(Model, run.Start, length, run.PointerSources));
			}
			RefreshBackingData();
			SelectionStart = scroll.DataIndexToViewPoint(index - 1);
			return;
		}
		if (run is ITableRun array)
		{
			ArrayOffset offsets = array.ConvertByteOffsetToArrayOffset(index);
			if (array.ElementContent[offsets.SegmentIndex].Type == ElementContentType.PCS)
			{
				for (int j = index + 1; j < offsets.SegmentStart + array.ElementContent[offsets.SegmentIndex].Length; j++)
				{
					history.CurrentChange.ChangeData(Model, j, 0);
				}
				history.CurrentChange.ChangeData(Model, index, byte.MaxValue);
				RefreshBackingData();
				scroll.UpdateHeaders();
				SelectionStart = scroll.DataIndexToViewPoint(index - 1);
			}
			else if (array.ElementContent[offsets.SegmentIndex].Type == ElementContentType.Pointer)
			{
				TableBackspace(4);
			}
			else if (array.ElementContent[offsets.SegmentIndex].Type == ElementContentType.Integer)
			{
				TableBackspace(((Integer)format).Length);
			}
			else
			{
				if (array.ElementContent[offsets.SegmentIndex].Type != ElementContentType.BitArray)
				{
					throw new NotImplementedException();
				}
				TableBackspace(((BitArray)format).Length);
			}
			NotifyCollectionChanged(ResetArgs);
			return;
		}
		if (run is EggMoveRun || run is PLMRun)
		{
			PrepareForMultiSpaceEdit(point, 2);
			cell.Format.Visit(cellToText, cell.Value);
			string text2 = cellToText.Result;
			text2 = text2.Substring(0, text2.Length - 1);
			currentView[point.X, point.Y] = new HexElement(cell, new UnderEdit(cell.Format, text2, 2));
			NotifyCollectionChanged(ResetArgs);
			return;
		}
		if (run.Start <= index && run.Start + run.Length > index)
		{
			SelectionStart = scroll.DataIndexToViewPoint(run.Start);
			HexElement element2 = this[SelectionStart.X, SelectionStart.Y];
			element2.Format.Visit(cellToText, element2.Value);
			string text3 = cellToText.Result;
			int editLength = 1;
			if (element2.Format is Pointer)
			{
				editLength = 4;
			}
			for (int k = 0; k < run.Length; k++)
			{
				Point p = scroll.DataIndexToViewPoint(run.Start + k);
				string editString = ((k == 0) ? text3.Substring(0, text3.Length - 1) : string.Empty);
				if (k > 0)
				{
					editLength = 1;
				}
				UnderEdit newFormat2 = new UnderEdit(this[p.X, p.Y].Format, editString, editLength);
				currentView[p.X, p.Y] = new HexElement(this[p.X, p.Y], newFormat2);
			}
		}
		NotifyCollectionChanged(ResetArgs);
		void TableBackspace(int num)
		{
			PrepareForMultiSpaceEdit(point, num);
			cell.Format.Visit(cellToText, cell.Value);
			string text4 = cellToText.Result;
			if (format is BitArray)
			{
				for (int l = 1; l < num; l++)
				{
					byte extraData = Model[scroll.ViewPointToDataIndex(point) + l];
					cell.Format.Visit(cellToText, extraData);
					text4 += cellToText.Result;
				}
			}
			text4 = text4.Substring(0, text4.Length - 1);
			currentView[point.X, point.Y] = new HexElement(cell, new UnderEdit(cell.Format, text4, num));
		}
	}

	public IReadOnlyList<(int start, int end)> Find(string rawSearch, bool matchExactCase = false)
	{
		List<(int, int)> results = new List<(int, int)>();
		string cleanedSearchString = rawSearch;
		if (!matchExactCase)
		{
			cleanedSearchString = rawSearch.ToUpper().Trim();
		}
		List<ISearchByte> searchBytes = new List<ISearchByte>();
		if (cleanedSearchString.Length > 3 && !cleanedSearchString.Contains('"') && !cleanedSearchString.All("0123456789ABCDEFabcdef".Contains))
		{
			results.AddRange(FindUnquotedText(cleanedSearchString, searchBytes, matchExactCase));
		}
		IReadOnlyList<int> matchedWords = Model.GetMatchedWords(rawSearch);
		if (matchedWords.Count > 0)
		{
			results.AddRange(matchedWords.Select((int word) => (word, word)));
		}
		if (cleanedSearchString.Length == 6 && cleanedSearchString.All("0123456789ABCDEFabcdef".Contains))
		{
			searchBytes.AddRange(from b in Enumerable.Reverse(Parse(cleanedSearchString)).Append<byte>(8)
				select (SearchByte)b);
			results.AddRange(from num in Model.Search(searchBytes)
				select (result: num, num + 3));
		}
		if (cleanedSearchString.Length == 8 && cleanedSearchString.All("0123456789ABCDEFabcdef".Contains))
		{
			searchBytes.AddRange(from b in Enumerable.Reverse(Parse(cleanedSearchString))
				select (SearchByte)b);
			results.AddRange(from num in Model.Search(searchBytes)
				select (result: num, num + 3));
		}
		if (cleanedSearchString.StartsWith("BL ") && cleanedSearchString.Contains("<") && cleanedSearchString.EndsWith(">"))
		{
			results.AddRange(FindBranchLink(cleanedSearchString));
		}
		if (TryParseSearchString(searchBytes, cleanedSearchString, results.Count == 0))
		{
			List<(int, int)> textResults = (from num in Model.Search(searchBytes)
				select (result: num, num + searchBytes.Count - 1)).ToList();
			results.AddRange(textResults);
			foreach (var result in textResults)
			{
				if (Model.GetNextRun(result.Item1) is ArrayRun parentArray && parentArray.LengthFromAnchor == string.Empty)
				{
					results.AddRange(FindMatchingDataResultsFromArrayElement(parentArray, result.Item1));
				}
			}
		}
		results.Sort(((int start, int end) a, (int start, int end) b) => a.start.CompareTo(b.start));
		int offset = scroll.ViewPointToDataIndex(SelectionStart);
		IEnumerable<(int, int)> left = results.Where(((int start, int end) tuple) => tuple.start < offset);
		results = results.Where(((int start, int end) tuple) => tuple.start >= offset).Concat(left).ToList();
		NotifyNumberOfResults(rawSearch, results.Count);
		return results;
	}

	private IEnumerable<(int start, int end)> FindBranchLink(string command)
	{
		int addressStart = command.IndexOf(" <") + 2;
		int addressEnd = command.LastIndexOf(">");
		if (addressEnd < addressStart)
		{
			yield break;
		}
		string addressText = command.Substring(addressStart, addressEnd - addressStart);
		if (!int.TryParse(addressText, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var address))
		{
			address = Model.GetAddressFromAnchor(CurrentChange, -1, addressText);
			if (address < 0 || address >= Model.Count)
			{
				yield break;
			}
		}
		int offset = Math.Min(2097151, (address - 4) / 2);
		while (true)
		{
			int source = address - 4 - offset * 2;
			if (source + 4 <= Model.RawData.Length)
			{
				if (Model.RawData[source + 2] == (byte)offset && Model.RawData[source] == (byte)(offset >> 11) && Model.RawData[source + 3] == (0xF8 | (7 & (offset >> 8))) && Model.RawData[source + 1] == (0xF0 | (7 & (offset >> 19))))
				{
					yield return (start: source, end: source + 3);
				}
				offset--;
				continue;
			}
			break;
		}
	}

	private IEnumerable<(int start, int end)> FindUnquotedText(string cleanedSearchString, List<ISearchByte> searchBytes, bool matchExactCase)
	{
		List<byte> pcsBytes = Model.TextConverter.Convert(cleanedSearchString, out var containsBadCharacters);
		pcsBytes.RemoveAt(pcsBytes.Count - 1);
		if (containsBadCharacters)
		{
			yield break;
		}
		searchBytes.AddRange(pcsBytes.Select((byte b) => PCSSearchByte.Create(b, matchExactCase)));
		List<int> textResults = Model.Search(searchBytes).ToList();
		Model.ConsiderResultsAsTextRuns(() => new NoTrackChange(), textResults);
		foreach (int result in textResults)
		{
			if (!matchExactCase && Model.GetNextRun(result) is ArrayRun parentArray && parentArray.LengthFromAnchor == string.Empty)
			{
				foreach (var item in FindMatchingDataResultsFromArrayElement(parentArray, result))
				{
					yield return item;
				}
			}
			yield return (start: result, end: result + pcsBytes.Count - 1);
		}
		foreach (var item2 in Model.FindListUsages(cleanedSearchString))
		{
			yield return item2;
		}
	}

	/// <summary>
	/// When performing a search, sometimes one of the search results is text from a table.
	/// If so, then we also care about places where that table value is used.
	/// This function finds uses of an element in a table.
	/// </summary>
	private IEnumerable<(int start, int end)> FindMatchingDataResultsFromArrayElement(ArrayRun parentArray, int parentIndex)
	{
		ArrayOffset offsets = parentArray.ConvertByteOffsetToArrayOffset(parentIndex);
		string parentArrayName = Model.GetAnchorFromAddress(-1, parentArray.Start);
		if (offsets.SegmentIndex == 0 && parentArray.ElementContent[offsets.SegmentIndex].Type == ElementContentType.PCS)
		{
			IEnumerable<(int start, int end)> first = FindTableUsages(offsets, parentArrayName);
			IEnumerable<(int, int)> streamUses = FindStreamUsages(offsets, parentArrayName);
			return first.Concat(streamUses);
		}
		return Enumerable.Empty<(int, int)>();
	}

	private IEnumerable<(int start, int end)> FindTableUsages(ArrayOffset offsets, string parentArrayName)
	{
		foreach (ITableRun child in Model.All<ITableRun>())
		{
			if (child is ArrayRun arrayRun && arrayRun.LengthFromAnchor == parentArrayName)
			{
				int address = child.Start + child.ElementLength * offsets.ElementIndex;
				yield return (start: address, end: address + child.ElementLength - 1);
			}
			int segmentOffset = 0;
			foreach (ArrayRunElementSegment segment in child.ElementContent)
			{
				if (!(segment is ArrayRunEnumSegment enumSegment) || enumSegment.EnumName != parentArrayName)
				{
					segmentOffset += segment.Length;
					continue;
				}
				for (int i = 0; i < child.ElementCount; i++)
				{
					int address2 = child.Start + child.ElementLength * i + segmentOffset;
					if (Model.ReadMultiByteValue(address2, segment.Length) == offsets.ElementIndex)
					{
						yield return (start: address2, end: address2 + segment.Length - 1);
					}
				}
				segmentOffset += segment.Length;
			}
		}
	}

	private IEnumerable<(int start, int end)> FindStreamUsages(ArrayOffset offsets, string parentArrayName)
	{
		foreach (IStreamRun child in Model.Streams)
		{
			if (child is EggMoveRun eggRun)
			{
				foreach (var item in eggRun.Search(parentArrayName, offsets.ElementIndex))
				{
					yield return item;
				}
			}
			if (child is PLMRun plmRun && parentArrayName == "data.pokemon.moves.names")
			{
				foreach (var item2 in plmRun.Search(offsets.ElementIndex))
				{
					yield return item2;
				}
			}
			if (child is ITrainerTeamRun team)
			{
				foreach (int result in team.Search(parentArrayName, offsets.ElementIndex))
				{
					yield return (start: result, end: result + 1);
				}
			}
			if (!(child is TableStreamRun table))
			{
				continue;
			}
			foreach (var item3 in table.Search(parentArrayName, offsets.ElementIndex))
			{
				yield return item3;
			}
		}
	}

	private void NotifyNumberOfResults(string rawSearch, int results)
	{
		if (results == 1)
		{
			RaiseMessage("Found only 1 match for '" + rawSearch + "'.");
		}
		else if (results > 1)
		{
			RaiseMessage($"Found {results} matches for '{rawSearch}'.");
		}
	}

	private byte[] Parse(string content)
	{
		byte[] result = new byte[content.Length / 2];
		for (int i = 0; i < result.Length; i++)
		{
			string thisByte = content.Substring(i * 2, 2);
			result[i] += (byte)("0123456789ABCDEFabcdef".IndexOf(thisByte[0]) * 16);
			result[i] += (byte)"0123456789ABCDEFabcdef".IndexOf(thisByte[1]);
		}
		return result;
	}

	private bool TryParseSearchString(List<ISearchByte> searchBytes, string cleanedSearchString, bool errorOnParseError)
	{
		int i = 0;
		while (i < cleanedSearchString.Length)
		{
			if (cleanedSearchString[i] == ' ')
			{
				i++;
			}
			else if (cleanedSearchString[i] == '<')
			{
				if (!TryParsePointerSearchSegment(searchBytes, cleanedSearchString, ref i))
				{
					return false;
				}
			}
			else
			{
				if (cleanedSearchString[i] == '"' && TryParseStringSearchSegment(searchBytes, cleanedSearchString, ref i))
				{
					continue;
				}
				if (cleanedSearchString.Length >= i + 2 && cleanedSearchString.Substring(i, 2) == "XX")
				{
					searchBytes.Add(SearchByte.Wild);
					i += 2;
					continue;
				}
				if (cleanedSearchString.Length < i + 2 || !cleanedSearchString.Substring(i, 2).All("0123456789ABCDEFabcdef".Contains))
				{
					if (errorOnParseError)
					{
						RaiseError("Could not parse search term " + cleanedSearchString.Substring(i));
					}
					return false;
				}
				searchBytes.AddRange(from b in Parse(cleanedSearchString.Substring(i, 2))
					select (SearchByte)b);
				i += 2;
			}
		}
		return true;
	}

	private bool TryParsePointerSearchSegment(List<ISearchByte> searchBytes, string cleanedSearchString, ref int i)
	{
		int pointerEnd = cleanedSearchString.IndexOf('>', i);
		if (pointerEnd == -1)
		{
			RaiseError("Search mismatch: no closing >");
			return false;
		}
		string pointerContents = cleanedSearchString.Substring(i + 1, pointerEnd - i - 1);
		int address = Model.GetAddressFromAnchor(history.CurrentChange, -1, pointerContents);
		if (address != -134217728)
		{
			searchBytes.Add((SearchByte)(byte)address);
			searchBytes.Add((SearchByte)(byte)(address >> 8));
			searchBytes.Add((SearchByte)(byte)(address >> 16));
			searchBytes.Add((SearchByte)8);
		}
		else
		{
			if (!pointerContents.All("0123456789ABCDEFabcdef".Contains) || pointerContents.Length > 6)
			{
				RaiseError("Could not parse pointer <" + pointerContents + ">");
				return false;
			}
			searchBytes.AddRange(from b in Enumerable.Reverse(Parse(pointerContents)).Append<byte>(8)
				select (SearchByte)b);
		}
		i = pointerEnd + 1;
		return true;
	}

	private bool TryParseStringSearchSegment(List<ISearchByte> searchBytes, string cleanedSearchString, ref int i)
	{
		int endIndex = cleanedSearchString.IndexOf('"', i + 1);
		while (endIndex > i && cleanedSearchString[endIndex - 1] == '\\')
		{
			endIndex = cleanedSearchString.IndexOf('"', endIndex + 1);
		}
		if (endIndex > i)
		{
			List<byte> pcsBytes = Model.TextConverter.Convert(cleanedSearchString.Substring(i, endIndex + 1 - i), out var _);
			i = endIndex + 1;
			if (i == cleanedSearchString.Length)
			{
				pcsBytes.RemoveAt(pcsBytes.Count - 1);
			}
			searchBytes.AddRange(pcsBytes.Select((byte b) => new PCSSearchByte(b)));
			return true;
		}
		return false;
	}

	public IChildViewPort CreateChildView(int startAddress, int endAddress)
	{
		ChildViewPort child = new ChildViewPort(this, dispatcher, Singletons)
		{
			AllowMultipleElementsPerLine = true,
			PreferredWidth = 16,
			Width = Math.Min(24, Width)
		};
		IFormattedRun run = Model.GetNextRun(startAddress);
		if (run is ArrayRun array)
		{
			ArrayOffset offsets = array.ConvertByteOffsetToArrayOffset(startAddress);
			int lineStart = array.Start + array.ElementLength * offsets.ElementIndex;
			child.Goto.Execute(lineStart);
			child.SelectionStart = child.ConvertAddressToViewPoint(startAddress);
			Point endPoint = child.ConvertAddressToViewPoint(endAddress);
			if (endPoint.Y - child.SelectionStart.Y > 3)
			{
				child.Height = endPoint.Y - child.SelectionStart.Y + 1;
			}
			child.SelectionEnd = endPoint;
		}
		else if (run is ITableRun tableRun)
		{
			child.Goto.Execute(tableRun.Start);
			child.Width = ((tableRun.Length <= 32) ? tableRun.Length : tableRun.ElementLength);
			Point endPoint2 = child.ConvertAddressToViewPoint(endAddress);
			child.Height = endPoint2.Y + 1;
			child.SelectionStart = child.ConvertAddressToViewPoint(startAddress);
			child.SelectionEnd = endPoint2;
		}
		else
		{
			child.Goto.Execute(startAddress.ToString("X2"));
			Point endPoint3 = child.ConvertAddressToViewPoint(endAddress);
			if (endPoint3.Y > 3)
			{
				child.Height = endPoint3.Y + 1;
			}
			child.SelectionEnd = endPoint3;
		}
		return child;
	}

	public void FollowLink(int x, int y)
	{
		IDataFormat format;
		for (format = this[x, y].Format; format is IDataFormatDecorator decorator; format = decorator.OriginalFormat)
		{
		}
		using (ModelCacheScope.CreateScope(Model))
		{
			if (format is Pointer pointer)
			{
				if (pointer.Destination != -134217728)
				{
					Log("Follow Link " + pointer.DestinationAsText);
					selection.GotoAddress(pointer.Destination);
				}
				else if (string.IsNullOrEmpty(pointer.DestinationName))
				{
					RaiseError("null pointers point to nothing, so going to their source isn't possible.");
				}
				else
				{
					RaiseError("Pointer destination " + pointer.DestinationName + " not found.");
				}
				return;
			}
			if (format is MatchedWord word)
			{
				int address = Model.GetAddressFromAnchor(history.CurrentChange, -1, word.Name.Substring(2));
				if (address == -134217728)
				{
					RaiseError("No table with name '" + word.Name.Substring(2) + "' was found.");
				}
				else
				{
					selection.GotoAddress(address);
				}
				return;
			}
			int byteOffset = scroll.ViewPointToDataIndex(new Point(x, y));
			IFormattedRun currentRun = Model.GetNextRun(byteOffset);
			if (currentRun.Start > byteOffset)
			{
				return;
			}
			if (currentRun is ISpriteRun)
			{
				tools.SpriteTool.SpriteAddress = currentRun.Start;
				tools.SelectedIndex = Tools.IndexOf(Tools.SpriteTool);
			}
			else if (currentRun is IPaletteRun)
			{
				tools.SpriteTool.PaletteAddress = currentRun.Start;
				tools.SelectedIndex = Tools.IndexOf(Tools.SpriteTool);
			}
			else if (currentRun is IStreamRun)
			{
				Tools.StringTool.Address = currentRun.Start;
				Tools.SelectedIndex = Tools.IndexOf(Tools.StringTool);
			}
			else if (currentRun is ITableRun array)
			{
				ArrayOffset offsets = array.ConvertByteOffsetToArrayOffset(byteOffset);
				if (format is PCS)
				{
					Tools.StringTool.Address = offsets.SegmentStart - offsets.ElementIndex * array.ElementLength;
					Tools.SelectedIndex = Tools.IndexOf(Tools.StringTool);
				}
				else
				{
					Tools.TableTool.Address = array.Start + offsets.ElementIndex * array.ElementLength;
					Tools.SelectedIndex = Tools.IndexOf(Tools.TableTool);
				}
			}
		}
	}

	public void ExpandSelection(int x, int y)
	{
		int index = scroll.ViewPointToDataIndex(SelectionStart);
		IFormattedRun run = Model.GetNextRun(index);
		if (run.Start > index || run is NoInfoRun)
		{
			int length = ThumbParser.GetSelectionLength(Model, index);
			if (length == -1)
			{
				return;
			}
			SelectionEnd = scroll.DataIndexToViewPoint(index + length - 1);
			tools.SelectedTool = Tools.CodeTool;
			tools.CodeTool.Mode = CodeMode.Thumb;
		}
		else if (run is ITableRun array)
		{
			ArrayOffset offsets = array.ConvertByteOffsetToArrayOffset(index);
			if (array.ElementContent[offsets.SegmentIndex].Type == ElementContentType.Pointer)
			{
				FollowLink(x, y);
			}
			else
			{
				SelectionStart = scroll.DataIndexToViewPoint(offsets.SegmentStart);
				SelectionEnd = scroll.DataIndexToViewPoint(offsets.SegmentStart + array.ElementContent[offsets.SegmentIndex].Length - 1);
			}
		}
		else if (run is PointerRun)
		{
			FollowLink(x, y);
		}
		else if (run is IScriptStartRun xse)
		{
			int length2 = tools.CodeTool.ScriptParser.GetScriptSegmentLength(Model, run.Start);
			if (xse is BSERun)
			{
				length2 = tools.CodeTool.BattleScriptParser.GetScriptSegmentLength(Model, run.Start);
			}
			if (xse is ASERun)
			{
				length2 = tools.CodeTool.AnimationScriptParser.GetScriptSegmentLength(Model, run.Start);
			}
			if (xse is TSERun)
			{
				length2 = tools.CodeTool.BattleAIScriptParser.GetScriptSegmentLength(Model, run.Start);
			}
			SelectionStart = scroll.DataIndexToViewPoint(run.Start);
			SelectionEnd = scroll.DataIndexToViewPoint(run.Start + length2 - 1);
			tools.CodeTool.Mode = CodeMode.Script;
			if (xse is BSERun)
			{
				tools.CodeTool.Mode = CodeMode.BattleScript;
			}
			if (xse is ASERun)
			{
				tools.CodeTool.Mode = CodeMode.AnimationScript;
			}
			if (xse is TSERun)
			{
				tools.CodeTool.Mode = CodeMode.TrainerAiScript;
			}
			tools.SelectedIndex = tools.IndexOf(tools.CodeTool);
		}
		else
		{
			SelectionStart = scroll.DataIndexToViewPoint(run.Start);
			SelectionEnd = scroll.DataIndexToViewPoint(run.Start + run.Length - 1);
		}
		if (SelectionStart == SelectionEnd && scroll.ViewPointToDataIndex(SelectionStart) >= run.Start && scroll.ViewPointToDataIndex(SelectionEnd) < run.Start + run.Length)
		{
			SelectionStart = scroll.DataIndexToViewPoint(run.Start);
			SelectionEnd = scroll.DataIndexToViewPoint(run.Start + run.Length - 1);
		}
	}

	public void ConsiderReload(IFileSystem fileSystem)
	{
		if (history.IsSaved)
		{
			if (fileSystem is IWorkDispatcher dispatcher)
			{
				dispatcher.BlockOnUIWork(action);
			}
			else
			{
				action();
			}
		}
		void action()
		{
			try
			{
				LoadedFile file = fileSystem.LoadFile(FileName);
				if (file != null)
				{
					string[] metadata = fileSystem.MetadataFor(FileName);
					ReloadMetadata(file.Contents, metadata);
				}
			}
			catch (IOException)
			{
				RequestDelayedWork?.Invoke(this, () =>
				{
					ConsiderReload(fileSystem);
				});
			}
			catch (InvalidOperationException)
			{
				RequestDelayedWork?.Invoke(this, () =>
				{
					ConsiderReload(fileSystem);
				});
			}
		}
	}

	public void ReloadMetadata(byte[] data, string[] metadata)
	{
		Model.Load(data, (metadata != null) ? new StoredMetadata(metadata) : null);
		scroll.DataLength = Model.Count;
		RefreshBackingData();
		Model.InitializationWorkload.ContinueWith((Task task) =>
		{
			CascadeScripts();
			dispatcher.DispatchWork(RefreshBackingData);
		}, TaskContinuationOptions.ExecuteSynchronously);
		SelectionStart = SelectionStart;
	}

	public virtual void FindAllSources(int x, int y)
	{
		if (this[x, y].Format is Anchor)
		{
			FindAllSources(ConvertViewPointToAddress(new Point(x, y)));
		}
	}

	public void FindAllSources(int address)
	{
		string name = Model.GetAnchorFromAddress(-1, address);
		IFormattedRun run = Model.GetNextRun(address);
		string title = (string.IsNullOrEmpty(name) ? address.ToAddress() : name);
		title = "Sources of " + title;
		SearchResultsViewPort newTab = new SearchResultsViewPort(title);
		SortedSpan<int> sources = run.PointerSources;
		if (run is ArrayRun { SupportsInnerPointers: not false } array && address > run.Start && address < run.Start + run.Length)
		{
			sources = array.PointerSourcesForInnerElements[(address - run.Start) / array.ElementLength];
		}
		foreach (int source in sources ?? SortedSpan<int>.None)
		{
			newTab.Add(CreateChildView(source, source), source, source);
		}
		RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(newTab));
		RequestMenuClose?.Invoke(this, EventArgs.Empty);
	}

	public void OpenSearchResultsTab(string title, IReadOnlyList<(int start, int end)> showSelection, IReadOnlyList<(int start, int end)> gotoSelection = null)
	{
		if (gotoSelection == null)
		{
			gotoSelection = showSelection;
		}
		if (showSelection.Count == 1)
		{
			var (start, end) = showSelection[0];
			selection.GotoAddress(start);
			SelectionStart = scroll.DataIndexToViewPoint(start);
			SelectionEnd = scroll.DataIndexToViewPoint(end);
			return;
		}
		SearchResultsViewPort newTab = new SearchResultsViewPort(title);
		for (int i = 0; i < showSelection.Count; i++)
		{
			var (showStart, showEnd) = showSelection[i];
			var (gotoStart, gotoEnd) = gotoSelection[i];
			newTab.Add(CreateChildView(showStart, showEnd), gotoStart, gotoEnd);
		}
		TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(newTab);
		RequestTabChange(this, args);
		if (!args.RequestAccepted)
		{
			MapEditorViewModel mapEditor = MapEditor;
			if (mapEditor != null && mapEditor.IsValidState)
			{
				RequestTabChange(MapEditor, args);
			}
		}
	}

	public void OpenDexReorderTab(string dexTableName)
	{
		TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(new DexReorderTab(fs, this, dexTableName, "data.pokedex.stats", dexTableName == "data.pokedex.national"));
		RequestTabChange(this, args);
		if (!args.RequestAccepted)
		{
			mapper?.RaiseRequestTabChange(args);
		}
	}

	public void OpenSpriteGalleryTab()
	{
		TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(new SpriteGalleryTab(this));
		RequestTabChange(this, args);
		if (!args.RequestAccepted)
		{
			mapper?.RaiseRequestTabChange(args);
		}
	}

	public void OpenEditorTab(string editor)
	{
		if (editor.Equals("sound", StringComparison.OrdinalIgnoreCase) || editor.Equals("music", StringComparison.OrdinalIgnoreCase) || editor.Equals("cries", StringComparison.OrdinalIgnoreCase))
		{
			OpenSoundTab();
		}
		else if (editor.Equals("sprites", StringComparison.OrdinalIgnoreCase) || editor.Equals("gallery", StringComparison.OrdinalIgnoreCase))
		{
			OpenSpriteGalleryTab();
		}
		else if (editor.Equals("animations", StringComparison.OrdinalIgnoreCase) || editor.Equals("tiles", StringComparison.OrdinalIgnoreCase))
		{
			OpenTilesetAnimationTab(0, 0, secondary: false);
		}
		else if (editor.Equals("customization", StringComparison.OrdinalIgnoreCase) || editor.Equals("character", StringComparison.OrdinalIgnoreCase))
		{
			OpenCharacterCustomizationTab();
		}
		else if (editor.Equals("intro", StringComparison.OrdinalIgnoreCase))
		{
			OpenIntroManagerTab();
		}
		else if (editor.Equals("reflections", StringComparison.OrdinalIgnoreCase) || editor.Equals("reflection", StringComparison.OrdinalIgnoreCase))
		{
			OpenOverworldSpritesEditor(OverworldSecondarySection.Reflections);
		}
		else if (editor.Equals("fieldeffects", StringComparison.OrdinalIgnoreCase))
		{
			OpenOverworldSpritesEditor(OverworldSecondarySection.FieldEffects);
		}
		else
		{
			RaiseError("Unknown editor '" + editor + "'. Try 'editor:sound', 'editor:sprites', 'editor:animations', 'editor:customization', 'editor:intro', 'editor:reflections' or 'editor:fieldeffects'.");
		}
	}

	/// <summary>
	/// Shows the overworld sprite table (the sprite that is selected there, or the first one) with the secondary overworld panel on its right, at the given section:
	/// the field effects (grass, ripples, shadows, dust, with their palettes) and the reflection palettes. A section the game doesn't have falls back to the other one.
	/// </summary>
	public void OpenOverworldSpritesEditor(OverworldSecondarySection section)
	{
		if (!OverworldSecondaryElementViewModel.IsSupported(Model) || Model.GetTable("graphics.overworld.sprites") == null)
		{
			RaiseError("This ROM has no overworld sprite table together with field effects or reflection palettes that the editors can read, so there is nothing to show here.");
			return;
		}
		SecondarySection = section;
		ITableRun table = Model.GetTable("graphics.overworld.sprites");
		TableTool tableTool = Tools.TableTool;
		int current = tableTool?.Address ?? (-1);
		if (current >= table.Start && current < table.Start + table.ElementLength * table.ElementCount)
		{
			tableTool.ShowSecondarySection(section);
		}
		else
		{
			Goto.Execute("graphics.overworld.sprites/0");
		}
		if (tableTool != null)
		{
			Tools.SelectedTool = tableTool;
		}
	}

	public void OpenCharacterCustomizationTab()
	{
		if (!CharacterCustomizationTab.IsSupported(Model))
		{
			RaiseError("This ROM has no character customization tables (the graphics.characterCustomization.* anchors in its metadata), so there is nothing to edit here. The CUBE ROM has them.");
			return;
		}
		CharacterCustomizationTab characterCustomizationTab = new CharacterCustomizationTab(this);
		characterCustomizationTab.OnError += (object? sender, string e) =>
		{
			RaiseError(e);
		};
		characterCustomizationTab.OnMessage += (object? sender, string e) =>
		{
			RaiseMessage(e);
		};
		TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(characterCustomizationTab);
		RequestTabChange(this, args);
		if (!args.RequestAccepted)
		{
			mapper?.RaiseRequestTabChange(args);
		}
	}

	public void OpenIntroManagerTab()
	{
		if (!IntroManagerTab.IsSupported(Model))
		{
			RaiseError("The Intro Manager works on Pokémon Ruby, Sapphire, Emerald, FireRed and LeafGreen (and games made from them, like CUBE). It could not recognize this ROM's new game intro, so there is nothing to edit here.");
			return;
		}
		IntroManagerTab introManagerTab = new IntroManagerTab(this);
		introManagerTab.OnError += (object? sender, string e) =>
		{
			RaiseError(e);
		};
		introManagerTab.OnMessage += (object? sender, string e) =>
		{
			RaiseMessage(e);
		};
		TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(introManagerTab);
		RequestTabChange(this, args);
		if (!args.RequestAccepted)
		{
			mapper?.RaiseRequestTabChange(args);
		}
	}

	public void OpenTilesetAnimationTab(int group, int map, bool secondary)
	{
		if (!TilesetAnimationTab.IsSupported(Model))
		{
			RaiseError("This ROM's metadata has no tileset animation constants (tilesetanim.*), so the animated tiles editor can't be used here.");
			return;
		}
		TilesetAnimationTab tilesetAnimationTab = new TilesetAnimationTab(fs, this, group, map, secondary);
		tilesetAnimationTab.OnError += (object? sender, string e) =>
		{
			RaiseError(e);
		};
		tilesetAnimationTab.OnMessage += (object? sender, string e) =>
		{
			RaiseMessage(e);
		};
		TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(tilesetAnimationTab);
		RequestTabChange(this, args);
		if (!args.RequestAccepted)
		{
			mapper?.RaiseRequestTabChange(args);
		}
	}

	public void OpenSoundTab()
	{
		if (!SoundTab.IsSupported(Model))
		{
			RaiseError("This ROM has no cry table or song table.");
			return;
		}
		SoundTab soundTab = new SoundTab(fs, this);
		soundTab.OnError += (object? sender, string e) =>
		{
			RaiseError(e);
		};
		soundTab.OnMessage += (object? sender, string e) =>
		{
			RaiseMessage(e);
		};
		TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(soundTab);
		RequestTabChange(this, args);
		if (!args.RequestAccepted)
		{
			mapper?.RaiseRequestTabChange(args);
		}
	}

	/// <summary>
	/// Create an image editor for the sprite (or palette) at the address, without showing it. The caller shows it by raising RequestTabChange.
	/// Throws ImageEditorViewModelCreationException if the address is not a sprite the editor can work with.
	/// </summary>
	public ImageEditorViewModel CreateImageEditor(int address, int spritePage, int palettePage)
	{
		return new ImageEditorViewModel(history, Model, address, Save, tools.SpriteTool.PaletteAddress)
		{
			SpritePage = spritePage,
			PalettePage = palettePage
		};
	}

	public void OpenImageEditorTab(int address, int spritePage, int palettePage, int preferredTileWidth = -1)
	{
		try
		{
			ImageEditorViewModel newTab = CreateImageEditor(address, spritePage, palettePage);
			TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(newTab);
			RequestTabChange(this, args);
			if (!args.RequestAccepted)
			{
				MapEditorViewModel mapEditor = MapEditor;
				if (mapEditor != null && mapEditor.IsValidState)
				{
					MapEditor.RaiseRequestTabChange(args);
				}
			}
			if (preferredTileWidth != -1 && newTab.CanEditTilesetWidth)
			{
				newTab.CurrentTilesetWidth = preferredTileWidth.LimitToRange(newTab.MinimumTilesetWidth, newTab.MaximumTilesetWidth);
			}
		}
		catch (ImageEditorViewModelCreationException ex)
		{
			RaiseError(ex.Message);
		}
	}

	public void GotoScript(int address)
	{
		Log("Goto Script: " + address.ToAddress());
		if (RecentDuplicates.Count == 0)
		{
			RecentDuplicates.Add(this);
		}
		int start;
		foreach (ViewPort tab in RecentDuplicates)
		{
			start = tab.ConvertViewPointToAddress(tab.SelectionStart);
			if (start == address)
			{
				TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(tab);
				RequestTabChange?.Invoke(mapper, args);
				if (!args.RequestAccepted)
				{
					mapper?.RaiseRequestTabChange(args);
				}
				if (args.RequestAccepted)
				{
					tab.selection.SetJumpBackTab(mapper);
					FocusToolPanel.Raise(this);
				}
				return;
			}
		}
		start = ConvertViewPointToAddress(SelectionStart);
		if (tools.SelectedTool is CodeTool && Model.GetNextRun(start) is XSERun xse && xse.Start == start)
		{
			ViewPort newTab = CreateDuplicate();
			newTab.RecentDuplicates = RecentDuplicates;
			RecentDuplicates.Add(newTab);
			newTab.Goto.Execute(address);
			mapper?.RaiseRequestTabChange(new TabChangeRequestedEventArgs(newTab));
		}
		else
		{
			Goto.Execute(address);
		}
	}

	private void ValidateMatchedWords()
	{
		for (IFormattedRun run = Model.GetNextRun(0); run != NoInfoRun.NullRun; run = Model.GetNextRun(run.Start + Math.Max(1, run.Length)))
		{
			if (run is WordRun wordRun)
			{
				int address = Model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, wordRun.SourceArrayName);
				if (address != -134217728 && Model.GetNextRun(address) is ArrayRun array)
				{
					int actualValue = Model.ReadValue(wordRun.Start);
					if (array.ElementCount != actualValue)
					{
						RaiseMessage($"MatchedWord at {wordRun.Start:X6} was expected to have value {array.ElementCount}, but was {actualValue}.");
						Goto.Execute(wordRun.Start.ToString("X6"));
						break;
					}
				}
			}
		}
	}

	public void InsertPalette16()
	{
		int selectionPoint = scroll.ViewPointToDataIndex(SelectionStart);
		IFormattedRun run1 = Model.GetNextRun(selectionPoint);
		IFormattedRun run2 = Model.GetNextRun(selectionPoint + 1);
		if (run1.Start + 32 != run2.Start || !(run1 is NoInfoRun))
		{
			RaiseError("Palettes insertion requires a no-format anchor with exactly 32 bytes of space.");
			return;
		}
		for (int i = 0; i < 16; i++)
		{
			if (Model.ReadMultiByteValue(run1.Start + i * 2, 2) >= 32768)
			{
				RaiseError($"Palette colors only use 15 bits, but the high bit it set at {run1.Start + i * 2 + 1:X6}.");
				return;
			}
		}
		string currentName = Model.GetAnchorFromAddress(-1, run1.Start);
		if (string.IsNullOrEmpty(currentName))
		{
			currentName = $"{"graphics.new.palette"}.{run1.Start:X6}";
		}
		Model.ObserveAnchorWritten(CurrentChange, currentName, new PaletteRun(run1.Start, new PaletteFormat(4, 1)));
		Refresh();
		UpdateToolsFromSelection(run1.Start);
	}

	public void CascadeScript(int address)
	{
		Width = Math.Max(Width, 16);
		Height = Math.Max(Height, 16);
		string addressText = address.ToString("X6");
		Goto.Execute(addressText);
		int length = tools.CodeTool.ScriptParser.GetScriptSegmentLength(Model, address);
		IFormattedRun run = Model.GetNextRun(address);
		while (run.Start < address + length)
		{
			Model.ClearFormat(CurrentChange, address, 1);
			run = Model.GetNextRun(run.Start + run.Length);
		}
		using (ModelCacheScope.CreateScope(Model))
		{
			tools.CodeTool.ScriptParser.FormatScript<XSERun>(CurrentChange, Model, address);
		}
		SelectionStart = scroll.DataIndexToViewPoint(address);
		SelectionEnd = scroll.DataIndexToViewPoint(address + length - 1);
		tools.CodeTool.Mode = CodeMode.Script;
		tools.SelectedIndex = tools.IndexOf(tools.CodeTool);
	}

	private void Edit(char input)
	{
		Point point = GetEditPoint();
		HexElement element = this[point.X, point.Y];
		if (input.IsAny('\r', '\n'))
		{
			input = ' ';
			withinComment = false;
			if (element.Format is PCS || element.Format is ErrorPCS)
			{
				return;
			}
		}
		if (element.Format is UnderEdit && input == ',')
		{
			input = ' ';
		}
		if (!ShouldAcceptInput(point, element, input))
		{
			ClearEdits(point);
			return;
		}
		SelectionStart = point;
		if (element == this[point.X, point.Y])
		{
			UnderEdit newFormat;
			if (element.Format is UnderEdit { AutocompleteOptions: not null } underEdit)
			{
				string newText = underEdit.CurrentText + input;
				IEnumerable<AutoCompleteSelectionItem> autoCompleteOptions = GetAutocompleteOptions(underEdit.OriginalFormat, element.Value, newText);
				newFormat = new UnderEdit(underEdit.OriginalFormat, newText, underEdit.EditWidth, autoCompleteOptions);
			}
			else
			{
				newFormat = element.Format.Edit(input.ToString());
			}
			currentView[point.X, point.Y] = new HexElement(element, newFormat);
		}
		if (!TryCompleteEdit(point))
		{
			NotifyCollectionChanged(ResetArgs);
		}
	}

	private IEnumerable<AutoCompleteSelectionItem> GetAutocompleteOptions(IDataFormat originalFormat, byte value, string newText, int selectedIndex = -1)
	{
		using (ModelCacheScope.CreateScope(Model))
		{
			AutocompleteCell visitor = new AutocompleteCell(Model, newText, selectedIndex);
			(originalFormat ?? Undefined.Instance).Visit(visitor, value);
			return visitor.Result;
		}
	}

	private void ClearEdits(Point point)
	{
		if (this[point.X, point.Y].Format is UnderEdit)
		{
			RefreshBackingData();
		}
		withinComment = false;
	}

	private Point GetEditPoint()
	{
		int val = scroll.ViewPointToDataIndex(SelectionStart);
		int selectionEnd = scroll.ViewPointToDataIndex(SelectionEnd);
		int leftEdge = Math.Min(val, selectionEnd);
		Point point = scroll.DataIndexToViewPoint(leftEdge);
		scroll.ScrollToPoint(ref point);
		return point;
	}

	private void IsTextExecuted(object notUsed)
	{
		dispatcher.BlockOnUIWork(() =>
		{
			int num = scroll.ViewPointToDataIndex(selection.SelectionStart);
			int num2 = scroll.ViewPointToDataIndex(selection.SelectionEnd);
			int left = Math.Min(num, num2);
			int length = Math.Abs(num2 - num) + 1;
			List<int> startLocations = Model.FindPossibleTextStartingPlaces(left, length);
			if (Model.ConsiderResultsAsTextRuns(() => history.InsertCustomChange(new NoDataChangeDeltaModel()), startLocations) == 0)
			{
				RaiseError("Failed to automatically find text at that location.");
			}
			else
			{
				RefreshBackingData();
			}
			RequestMenuClose?.Invoke(this, EventArgs.Empty);
		});
	}

	private bool ShouldAcceptInput(Point point, HexElement element, char input)
	{
		int memoryLocation = scroll.ViewPointToDataIndex(point);
		if (!(element.Format is UnderEdit))
		{
			if (input == '+')
			{
				int index = scroll.ViewPointToDataIndex(point);
				if (Model.IsAtEndOfArray(index, out ITableRun _))
				{
					return true;
				}
			}
			switch (input)
			{
			case '@':
			case '^':
			{
				PrepareForMultiSpaceEdit(point, 4);
				AutoCompleteSelectionItem[] autoCompleteOptions = ((input == '@') ? new AutoCompleteSelectionItem[0] : null);
				UnderEdit underEdit2 = new UnderEdit(element.Format, input.ToString(), 4, autoCompleteOptions);
				currentView[point.X, point.Y] = new HexElement(element, underEdit2);
				return true;
			}
			case '#':
			{
				UnderEdit underEdit = new UnderEdit(element.Format, input.ToString());
				currentView[point.X, point.Y] = new HexElement(element, underEdit);
				withinComment = true;
				return true;
			}
			}
		}
		StartCellEdit startCellEdit = new StartCellEdit(Model, memoryLocation, input);
		element.Format.Visit(startCellEdit, element.Value);
		if (startCellEdit.NewFormat != null)
		{
			currentView[point.X, point.Y] = new HexElement(element, startCellEdit.NewFormat);
			if (startCellEdit.NewFormat.EditWidth > 1)
			{
				PrepareForMultiSpaceEdit(point, startCellEdit.NewFormat.EditWidth);
			}
		}
		return startCellEdit.Result;
	}

	private (Point start, Point end) GetSelectionSpan(Point p)
	{
		int index = scroll.ViewPointToDataIndex(p);
		IFormattedRun run = Model.GetNextRun(index);
		if (run.Start > index)
		{
			return (start: p, end: p);
		}
		IDataFormat format;
		for (format = run.CreateDataFormat(Model, index); format is IDataFormatDecorator decorator; format = decorator.OriginalFormat)
		{
		}
		if (format is IDataFormatInstance instance)
		{
			return pair(instance.Source, instance.Source + instance.Length - 1);
		}
		if (!(run is ITableRun array))
		{
			return (start: p, end: p);
		}
		int naturalEnd = array.Start + array.ElementCount * array.ElementLength;
		if (naturalEnd <= index)
		{
			return pair(naturalEnd, array.Start + array.Length - 1);
		}
		ArrayOffset offset = array.ConvertByteOffsetToArrayOffset(index);
		ElementContentType type = array.ElementContent[offset.SegmentIndex].Type;
		if (type == ElementContentType.Pointer || type == ElementContentType.Integer || type == ElementContentType.BitArray)
		{
			return pair(offset.SegmentStart, offset.SegmentStart + array.ElementContent[offset.SegmentIndex].Length - 1);
		}
		return (start: p, end: p);
		(Point, Point) pair(int start, int end)
		{
			return (scroll.DataIndexToViewPoint(start), scroll.DataIndexToViewPoint(end));
		}
	}

	private void PrepareForMultiSpaceEdit(Point point, int length)
	{
		int index = scroll.ViewPointToDataIndex(point);
		int endIndex = index + length - 1;
		for (int i = 1; i < length; i++)
		{
			point = scroll.DataIndexToViewPoint(index + i);
			if (point.Y >= Height)
			{
				return;
			}
			HexElement element = this[point.X, point.Y];
			UnderEdit newFormat = element.Format.Edit(string.Empty);
			currentView[point.X, point.Y] = new HexElement(element, newFormat);
		}
		selection.PropertyChanged -= SelectionPropertyChanged;
		SelectionEnd = scroll.DataIndexToViewPoint(endIndex);
		selection.PropertyChanged += SelectionPropertyChanged;
	}

	private bool TryCompleteEdit(Point point)
	{
		selection.PreviewSelectionStartChanged -= ClearActiveEditBeforeSelectionChanges;
		using (new StubDisposable
		{
			Dispose = () =>
			{
				selection.PreviewSelectionStartChanged += ClearActiveEditBeforeSelectionChanges;
			}
		})
		{
			HexElement element = this[point.X, point.Y];
			if (!(element.Format is UnderEdit underEdit))
			{
				return false;
			}
			if (TryGeneralCompleteEdit(underEdit.CurrentText, point, out var result))
			{
				return result;
			}
			int dataIndex = scroll.ViewPointToDataIndex(point);
			CompleteCellEdit completeEditOperation = new CompleteCellEdit(Model, scroll, dataIndex, underEdit.CurrentText, () => history.CurrentChange);
			using (ModelCacheScope.CreateScope(Model))
			{
				(underEdit.OriginalFormat ?? Undefined.Instance).Visit(completeEditOperation, element.Value);
				if (completeEditOperation.Result)
				{
					IFormattedRun previousRun = Model.GetNextRun(dataIndex);
					if (previousRun is ITableRun tableRun && tableRun.Start <= dataIndex)
					{
						ArrayOffset offsets = tableRun.ConvertByteOffsetToArrayOffset(dataIndex);
						ErrorInfo errorInfo = tableRun.NotifyChildren(Model, history.CurrentChange, offsets.ElementIndex, offsets.SegmentIndex);
						HandleErrorInfo(errorInfo);
					}
					if (completeEditOperation.NewCell != null)
					{
						currentView[point.X, point.Y] = completeEditOperation.NewCell;
					}
					if (completeEditOperation.DataMoved || completeEditOperation.NewDataIndex > scroll.DataLength)
					{
						scroll.DataLength = Model.Count;
						scroll.ClearTableMode();
					}
					IFormattedRun run = Model.GetNextRun(completeEditOperation.NewDataIndex);
					if (run.Start > completeEditOperation.NewDataIndex)
					{
						run = new NoInfoRun(Model.Count);
					}
					if (completeEditOperation.DataMoved)
					{
						UpdateToolsFromSelection(run.Start);
					}
					if (run is ITableRun || previousRun is ITableRun)
					{
						Tools.Schedule(Tools.TableTool.DataForCurrentRunChanged);
					}
					if (run is ITableRun || run is IStreamRun || previousRun is ITableRun || previousRun is IStreamRun)
					{
						Tools.Schedule(Tools.StringTool.DataForCurrentRunChanged);
					}
					if (run is ISpriteRun || run is IPaletteRun || previousRun is ISpriteRun || previousRun is IPaletteRun)
					{
						tools.Schedule(tools.SpriteTool.DataForCurrentRunChanged);
						tools.Schedule(tools.TableTool.DataForCurrentRunChanged);
					}
					if (completeEditOperation.MessageText != null)
					{
						RaiseMessage(completeEditOperation.MessageText);
					}
					if (completeEditOperation.ErrorText != null)
					{
						RaiseError(completeEditOperation.ErrorText);
					}
					RefreshBackingData(point);
					if (!SilentScroll(completeEditOperation.NewDataIndex) && completeEditOperation.NewCell == null)
					{
						RefreshBackingData();
					}
					tools.Schedule(UpdateToolsFromSelection);
				}
			}
			return completeEditOperation.Result;
		}
	}

	/// <summary>
	/// Some edits are valid no matter where you are in the data.
	/// Try to complete one of those edits here.
	/// Return true if it's a special edit. Result is true if the edit was completed.
	/// </summary>
	private bool TryGeneralCompleteEdit(string currentText, Point point, out bool result)
	{
		result = false;
		if (currentText.StartsWith('@'.ToString()))
		{
			if (currentText.Length == 2 && currentText[1] == '{')
			{
				int currentAddress = scroll.ViewPointToDataIndex(point);
				if (currentAddress + 4 > Model.Count)
				{
					ClearEdits(point);
					RaiseError($"Could not jump using pointer at {currentAddress:X6}");
					exitEditEarly = true;
					RequestMenuClose?.Invoke(this, EventArgs.Empty);
					result = true;
					return true;
				}
				int destination = Model.ReadPointer(currentAddress);
				if (destination == -134217728)
				{
					if (CreateNewData(currentAddress))
					{
						destination = Model.ReadPointer(currentAddress);
					}
					else
					{
						RaiseError($"Could not jump using pointer at {currentAddress:X6}");
						exitEditEarly = true;
					}
				}
				ClearEdits(point);
				if (destination >= 0 && destination < Model.Count)
				{
					using (ChangeHistory.ContinueCurrentTransaction())
					{
						Goto.Execute(destination);
						selection.SetJumpBackPoint(currentAddress + 4);
					}
				}
				else if (destination != -134217728)
				{
					RaiseError($"Could not jump using pointer at {currentAddress:X6}");
					exitEditEarly = true;
				}
				RequestMenuClose?.Invoke(this, EventArgs.Empty);
				result = true;
			}
			else if (currentText.Length == 2 && currentText[1] == '}')
			{
				ClearEdits(point);
				using (ChangeHistory.ContinueCurrentTransaction())
				{
					selection.Back.Execute();
				}
				RequestMenuClose?.Invoke(this, EventArgs.Empty);
				result = true;
			}
			if ((!char.IsWhiteSpace(currentText[currentText.Length - 1]) || currentText[1] != '!' || ((IEnumerable<char>)currentText).Count('(') <= ((IEnumerable<char>)currentText).Count(')')) && char.IsWhiteSpace(currentText[currentText.Length - 1]))
			{
				string destination2 = currentText.Substring(1).Trim();
				ClearEdits(point);
				if (currentText.Contains("="))
				{
					UpdateConstant(destination2);
				}
				else
				{
					string[] parts = destination2.Split('!');
					if (!string.IsNullOrWhiteSpace(parts[0]))
					{
						Goto.Execute(parts[0]);
					}
					for (int i = 1; i < parts.Length; i++)
					{
						ExecuteMetacommand(parts[i]);
					}
					UpdateSelectedBytes();
				}
				RequestMenuClose?.Invoke(this, EventArgs.Empty);
				result = true;
			}
			return true;
		}
		if (currentText.StartsWith('#'.ToString()))
		{
			if (currentText.Length > 1 && currentText.EndsWith('#'.ToString()))
			{
				withinComment = false;
			}
			result = (currentText.EndsWith(" ") || currentText.EndsWith("#")) && !withinComment;
			if (result)
			{
				ClearEdits(point);
			}
			return true;
		}
		if (currentText.StartsWith('^'.ToString()))
		{
			TryUpdate(ref anchorText, currentText, "AnchorText");
			if (!char.IsWhiteSpace(currentText[currentText.Length - 1]) && !currentText.EndsWith('`'.ToString()) && !currentText.EndsWith('"'.ToString()))
			{
				AnchorTextVisible = true;
				return true;
			}
			if (currentText.EndsWith("`asc`"))
			{
				AnchorTextVisible = true;
				return true;
			}
			if (currentText.Sum((char c) => c switch
			{
				']' => -1, 
				'[' => 1, 
				_ => 0, 
			}) != 0)
			{
				AnchorTextVisible = true;
				return true;
			}
			if (((IEnumerable<char>)currentText).Count('`') % 2 != 0 || ((IEnumerable<char>)currentText).Count('"') % 2 != 0)
			{
				AnchorTextVisible = true;
				return true;
			}
			if (!CompleteAnchorEdit(point))
			{
				exitEditEarly = true;
			}
			result = true;
			return true;
		}
		UnderEdit underEdit = this[point.X, point.Y].Format as UnderEdit;
		if (currentText.StartsWith('.'.ToString()) && currentText.Count((char c) => c == '.') == 1 && !(underEdit.OriginalFormat is PCS) && !(underEdit.OriginalFormat is Ascii))
		{
			result = CompleteDirectiveEdit(point, currentText);
			return true;
		}
		int dataIndex = scroll.ViewPointToDataIndex(point);
		if (currentText == '+'.ToString() && Model.IsAtEndOfArray(dataIndex, out ITableRun arrayRun))
		{
			ITableRun originalArray = arrayRun;
			ErrorInfo errorInfo = Model.CompleteArrayExtension(history.CurrentChange, 1, ref arrayRun);
			if (!errorInfo.HasError || errorInfo.IsWarning)
			{
				if (arrayRun != null && arrayRun.Start != originalArray.Start)
				{
					RefreshBackingData(point);
					ScrollFromTableMove(dataIndex, originalArray, arrayRun);
				}
				RefreshBackingData();
				SelectionEnd = GetSelectionSpan(SelectionStart).end;
			}
			else
			{
				RefreshBackingData();
			}
			HandleErrorInfo(errorInfo);
			result = true;
			return true;
		}
		return false;
	}

	private void UpdateConstant(string expression)
	{
		string[] parts = expression.Split('=');
		if (parts.Length != 2)
		{
			RaiseError("Could not parse constant assignment expression.");
			return;
		}
		if (!int.TryParse(parts[1], out var value) && (!parts[1].StartsWith("0x") || !int.TryParse(parts[1].Substring(2), NumberStyles.HexNumber, CultureInfo.CurrentCulture, out value)))
		{
			RaiseError("Could not parse constant assignment expression.");
			return;
		}
		IReadOnlyList<int> locations = Model.GetMatchedWords(parts[0]);
		if (locations == null || locations.Count == 0)
		{
			Model.SetUnmappedConstant(CurrentChange, parts[0], value);
		}
		foreach (int address in locations)
		{
			if (Model.GetNextRun(address) is WordRun currentRun)
			{
				int writeValue = value + currentRun.ValueOffset;
				if (writeValue < 0 || writeValue > 255)
				{
					RaiseError($"{currentRun.Start:X6}: value out of range!");
				}
				Model.WriteMultiByteValue(address, currentRun.Length, CurrentChange, writeValue);
			}
		}
	}

	/// <summary>
	/// Current Available metacommands:
	/// lz(1024) -&gt; write 1024 compressed bytes. Error if we're not in freespace, do nothing if we're at lz data of the expected length already.
	/// 00(32)   -&gt; Write 32 bytes of zero. Error if we're not in freespace (FF).
	///             * Does not error if clearing a subset (or entire) table, so long as the clear matches a multiple of a row length. Still clears that data though.
	///             * Does not error if clearing exactly the length of a non-table run. Don't clear the data either: all 0's may not be valid (such as with strings)
	/// FF(0x20) -&gt; Write 0x20 bytes of FF. Errors if there's any metadata. Used for deleting unused bytes.
	/// put(1234)-&gt; put the bytes 12, then 34, at the current location, but don't change the current selection.
	///             works no matter what the current data is.
	/// importimage(path, greedy) -&gt; imports over the current sprite (or pointer to sprite) using cautious, greedy, or smart.
	///                              Path is relative to the current rom, unless loading from an .hma file.
	/// exportimage(path) -&gt; exports an image
	/// </summary>
	private void ExecuteMetacommand(string command)
	{
		command = command.ToLower();
		int index = scroll.ViewPointToDataIndex(SelectionStart);
		command.IndexOf("(");
		int paramsEnd = command.IndexOf(")");
		int length = 0;
		if (command.StartsWith("lz(") && paramsEnd > 3 && int.TryParse(command.Substring(3, paramsEnd - 3), out length))
		{
			byte[] existingCompressedData = LZRun.Decompress(Model, index);
			IReadOnlyList<byte> newCompressed = LZRun.Compress(new byte[length], 0, length);
			if (existingCompressedData != null && existingCompressedData.Length == length)
			{
				return;
			}
			if (newCompressed.Count.Range().All((int num) => Model[index + num] == byte.MaxValue))
			{
				for (int i = 0; i < newCompressed.Count; i++)
				{
					CurrentChange.ChangeData(Model, index + i, newCompressed[i]);
				}
			}
			else
			{
				RaiseError($"Writing {length} compressed bytes would overwrite existing data.");
				exitEditEarly = true;
			}
		}
		else if (command.StartsWith("00(") && paramsEnd > 3 && int.TryParse(command.Substring(3, paramsEnd - 3), out length))
		{
			IFormattedRun currentRun = Model.GetNextRun(index);
			ITableRun tableRun = currentRun as ITableRun;
			if (tableRun != null && currentRun.Start == index && length % tableRun.ElementLength == 0 && length <= tableRun.Length)
			{
				ClearPointersFromTable(tableRun, index, length);
				for (int i2 = 0; i2 < length; i2++)
				{
					CurrentChange.ChangeData(Model, index + i2, 0);
				}
			}
			else
			{
				if (tableRun == null && currentRun.Start == index && currentRun.Length == length)
				{
					return;
				}
				if (length.Range().All((int num) => Model[index + num] == byte.MaxValue))
				{
					for (int i3 = 0; i3 < length; i3++)
					{
						CurrentChange.ChangeData(Model, index + i3, 0);
					}
				}
				else
				{
					RaiseError($"Writing {length} 00 bytes would overwrite existing data.");
					exitEditEarly = true;
				}
			}
		}
		else if (command.StartsWith("ff(") && paramsEnd > 3 && command.Substring(3, paramsEnd - 3).TryParseInt(out length))
		{
			IFormattedRun currentRun2 = Model.GetNextRun(index);
			if (currentRun2.Start < index || (currentRun2.Start == index && !(currentRun2 is NoInfoRun)) || (currentRun2.Start > index && currentRun2.Start < index + length))
			{
				RaiseError($"Writing {length} FF bytes would overwrite formatted data.");
				exitEditEarly = true;
			}
			else
			{
				for (int i4 = 0; i4 < length; i4++)
				{
					CurrentChange.ChangeData(Model, index + i4, byte.MaxValue);
				}
			}
		}
		else if (command.StartsWith("game(") && paramsEnd > 5)
		{
			string content = command.Substring(5, paramsEnd - 5).ToLower();
			string gameCode = Model.GetGameCode().ToLower();
			if (!(content == "all") && !content.Contains(gameCode))
			{
				skipToNextGameCode = true;
			}
		}
		else if (command.StartsWith("put(") && paramsEnd > 4)
		{
			string content2 = command.Substring(4, paramsEnd - 4);
			if (content2.Length % 2 != 0 || !content2.All("0123456789ABCDEFabcdef".Contains))
			{
				RaiseError("'put' expects hex bytes as an argument. ");
				exitEditEarly = true;
				return;
			}
			int putLength = content2.Length / 2;
			List<IFormattedRun> overwrittenPointers = new List<IFormattedRun>();
			IFormattedRun run = Model.GetNextRun(index);
			while (run.Start < index + putLength && run.Start < Model.Count)
			{
				if (run is PointerRun && run.Start + run.Length > index)
				{
					overwrittenPointers.Add(run);
				}
				run = Model.GetNextRun(run.Start + Math.Max(run.Length, 1));
			}
			foreach (IFormattedRun pointer in overwrittenPointers)
			{
				Model.ClearFormat(CurrentChange, pointer.Start, pointer.Length);
			}
			for (int i5 = 0; i5 < putLength; i5++)
			{
				byte data = byte.Parse(content2.Substring(i5 * 2, 2), NumberStyles.HexNumber);
				CurrentChange.ChangeData(Model, index + i5, data);
			}
		}
		else if (command.StartsWith("importimage(") && paramsEnd > 12)
		{
			string text = command.Substring(12, paramsEnd - 12);
			IFormattedRun run2 = Model.GetNextRun(index);
			if (run2 is ITableRun table)
			{
				ArrayOffset offset = table.ConvertByteOffsetToArrayOffset(index);
				index = Model.ReadPointer(offset.SegmentStart);
				run2 = Model.GetNextRun(index);
			}
			else if (run2 is PointerRun pointer2)
			{
				index = Model.ReadPointer(pointer2.Start);
				run2 = Model.GetNextRun(index);
			}
			string[] args = text.Trim().Split(' ').ToArray();
			if (args.Length != 2)
			{
				RaiseError($"importimage: expected 2 arguments, but got {args.Length}.");
				exitEditEarly = true;
				return;
			}
			if (!Enum.TryParse<ImportType>(args[1], ignoreCase: true, out var importType))
			{
				RaiseError("Expected Cautious, Greedy, or Smart, but got " + args[1] + ".");
				exitEditEarly = true;
				return;
			}
			ErrorInfo error = Tools.SpriteTool.TryImport(mapper.FileSystem, pathContext ?? Path.GetDirectoryName(FullFileName), run2.Start, args[0], importType);
			if (error != null && error.HasError)
			{
				if (error.IsWarning)
				{
					RaiseMessage(error.ErrorMessage);
					return;
				}
				RaiseError(error.ErrorMessage);
				exitEditEarly = true;
			}
		}
		else if (command.StartsWith("exportimage(") && paramsEnd > 12)
		{
			string content3 = command.Substring(12, paramsEnd - 12);
			IFormattedRun run3 = Model.GetNextRun(index);
			if (run3 is ITableRun table2)
			{
				ArrayOffset offset2 = table2.ConvertByteOffsetToArrayOffset(index);
				index = Model.ReadPointer(offset2.SegmentStart);
				run3 = Model.GetNextRun(index);
			}
			else if (run3 is PointerRun pointer3)
			{
				index = Model.ReadPointer(pointer3.Start);
				run3 = Model.GetNextRun(index);
			}
			ErrorInfo error2 = Tools.SpriteTool.Export(mapper.FileSystem, pathContext ?? Path.GetDirectoryName(fullFileName), run3.Start, content3);
			if (error2 != null && error2.HasError)
			{
				if (error2.IsWarning)
				{
					RaiseMessage(error2.ErrorMessage);
					return;
				}
				RaiseError(error2.ErrorMessage);
				exitEditEarly = true;
			}
		}
		else
		{
			RaiseError("Could not parse metacommand " + command + ".");
			exitEditEarly = true;
		}
	}

	public void AbortScript()
	{
		exitEditEarly |= UpdateInProgress;
	}

	private void ClearPointersFromTable(ITableRun tableRun, int index, int length)
	{
		foreach (ArrayRunElementSegment segment in tableRun.ElementContent)
		{
			if (segment.Type == ElementContentType.Pointer)
			{
				for (int i = tableRun.ElementContent.Until((ArrayRunElementSegment seg) => seg == segment).Sum((ArrayRunElementSegment seg) => seg.Length); i < length; i += tableRun.ElementLength)
				{
					int destination = Model.ReadPointer(tableRun.Start + i);
					Model.ClearPointer(CurrentChange, tableRun.Start + i, destination);
				}
			}
		}
	}

	/// <returns>True if it was completed successfully, false if some sort of error occurred and we should abort the remainder of the edit.</returns>
	private bool CompleteAnchorEdit(Point point)
	{
		UnderEdit underEdit = (UnderEdit)this[point.X, point.Y].Format;
		int index = scroll.ViewPointToDataIndex(point);
		ErrorInfo errorInfo;
		using (ModelCacheScope.CreateScope(Model))
		{
			if (underEdit.CurrentText.Trim() == "^" + PCSRun.SharedFormatString)
			{
				errorInfo = ((Model.ConsiderResultsAsTextRuns(() => history.CurrentChange, new int[1] { index }) != 0) ? ErrorInfo.NoError : new ErrorInfo("An anchor with nothing pointing to it must have a name."));
			}
			else if (underEdit.CurrentText == "^" + PLMRun.SharedFormatString)
			{
				if (!PokemonModel.ConsiderAsPlmStream(Model, index, history.CurrentChange))
				{
					errorInfo = new ErrorInfo("An anchor with nothing pointing to it must have a name.");
				}
				else
				{
					errorInfo = ErrorInfo.NoError;
					Tools.StringTool.RefreshContentAtAddress();
				}
			}
			else if (underEdit.CurrentText == "^" + XSERun.SharedFormatString)
			{
				CascadeScript(index);
				errorInfo = ErrorInfo.NoError;
			}
			else
			{
				errorInfo = PokemonModel.ApplyAnchor(Model, history.CurrentChange, index, underEdit.CurrentText);
				Tools.StringTool.RefreshContentAtAddress();
			}
		}
		ClearEdits(point);
		UpdateToolsFromSelection(index);
		if (errorInfo == ErrorInfo.NoError)
		{
			if (Model.GetNextRun(index) is ArrayRun array && array.Start == index)
			{
				Goto.Execute(index.ToString("X2"));
			}
			return true;
		}
		HandleErrorInfo(errorInfo);
		return errorInfo.IsWarning;
	}

	private bool CompleteDirectiveEdit(Point point, string currentText)
	{
		currentText = currentText.ToLower();
		if (!currentText.EndsWith(" "))
		{
			return false;
		}
		if (currentText.StartsWith(".align ") && currentText.Length > 8)
		{
			if (!int.TryParse(currentText.Substring(7), out var value))
			{
				value = 4;
			}
			ClearEdits(point);
			int index = scroll.ViewPointToDataIndex(point);
			if (value == 2)
			{
				SelectionStart = scroll.DataIndexToViewPoint(index + point.X % 2);
			}
			if (value == 4 && point.X % 4 != 0)
			{
				SelectionStart = scroll.DataIndexToViewPoint(index + 4 - point.X % 4);
			}
		}
		else if (currentText.StartsWith(".text"))
		{
			ClearEdits(point);
		}
		else if (currentText.StartsWith(".thumb"))
		{
			ClearEdits(point);
		}
		else if (currentText.StartsWith(".python"))
		{
			ClearEdits(point);
		}
		else
		{
			RaiseError("'" + currentText.Substring(1).Trim() + "' is not a valid directive.");
		}
		return false;
	}

	private void ScrollFromTableMove(int initialSelection, ITableRun oldRun, ITableRun newRun)
	{
		scroll.DataLength = Model.Count;
		int tableOffset = scroll.DataIndex - oldRun.Start;
		int relativeSelection = initialSelection - oldRun.Start;
		selection.PropertyChanged -= SelectionPropertyChanged;
		selection.GotoAddress(newRun.Start + tableOffset);
		selection.SelectionStart = scroll.DataIndexToViewPoint(newRun.Start + relativeSelection);
		selection.PropertyChanged += SelectionPropertyChanged;
	}

	private bool SilentScroll(int memoryLocation)
	{
		Point nextPoint = scroll.DataIndexToViewPoint(memoryLocation);
		bool didScroll = true;
		if (!scroll.ScrollToPoint(ref nextPoint))
		{
			NotifyCollectionChanged(ResetArgs);
			didScroll = false;
		}
		UpdateSelectionWithoutNotify(nextPoint);
		return didScroll;
	}

	public void HandleErrorInfo(ErrorInfo info)
	{
		if (info.HasError)
		{
			if (info.IsWarning)
			{
				RaiseMessage(info.ErrorMessage);
			}
			else
			{
				RaiseError(info.ErrorMessage);
			}
		}
	}

	/// <summary>
	/// When automatically updating the selection,
	/// update it without notifying ourselves.
	/// This lets us tell the difference between a manual cell change and an auto-cell change,
	/// which is useful for deciding change history boundaries.
	/// </summary>
	private void UpdateSelectionWithoutNotify(Point nextPoint)
	{
		selection.PropertyChanged -= SelectionPropertyChanged;
		SelectionStart = nextPoint;
		NotifyPropertyChanged("SelectionStart");
		NotifyPropertyChanged("SelectionEnd");
		selection.PropertyChanged += SelectionPropertyChanged;
	}

	private void ModelChangedByTool(object sender, IFormattedRun run)
	{
		if (run.Start < scroll.ViewPointToDataIndex(new Point(Width - 1, Height - 1)) || run.Start + run.Length > scroll.DataIndex)
		{
			RefreshBackingData();
			scroll.UpdateHeaders();
		}
		if (run is ITableRun && sender != Tools.StringTool && Model.GetNextRun(Tools.StringTool.Address).Start == run.Start)
		{
			Tools.StringTool.DataForCurrentRunChanged();
		}
		if (run is ITableRun && Model.GetNextRun(Tools.TableTool.Address).Start == run.Start)
		{
			Tools.TableTool.DataForCurrentRunChanged();
		}
	}

	private void ModelDataMovedByTool(object sender, (int originalLocation, int newLocation) locations)
	{
		scroll.DataLength = Model.Count;
		int num = ConvertViewPointToAddress(SelectionStart);
		int end = ConvertViewPointToAddress(SelectionEnd);
		if (num - 1 <= locations.originalLocation && locations.originalLocation < end + 1)
		{
			int offset = locations.originalLocation - scroll.DataIndex;
			selection.GotoAddress(locations.newLocation - offset);
		}
		RaiseMessage($"Data was automatically moved to {locations.newLocation:X6}. Pointers were updated.");
	}

	private void ModelChangedByCodeTool(object sender, ErrorInfo e)
	{
		RefreshBackingData();
		HandleErrorInfo(e);
	}

	private void RefreshBackingData(Point p)
	{
		lock (threadlock)
		{
			int index = scroll.ViewPointToDataIndex(p);
			bool edited = Model.HasChanged(index);
			if ((index < 0) | (index >= Model.Count))
			{
				currentView[p.X, p.Y] = HexElement.Undefined;
				return;
			}
			IFormattedRun run = Model.GetNextRun(index);
			if (index < run.Start)
			{
				currentView[p.X, p.Y] = new HexElement(Model[index], edited, None.Instance);
				return;
			}
			IDataFormat format = run.CreateDataFormat(Model, index);
			format = Model.WrapFormat(run, format, index);
			currentView[p.X, p.Y] = new HexElement(Model[index], edited, format);
		}
	}

	private void RefreshBackingData()
	{
		lock (threadlock)
		{
			currentView = new HexElement[Width, Height];
			RequestMenuClose?.Invoke(this, EventArgs.Empty);
			NotifyCollectionChanged(ResetArgs);
			NotifyPropertyChanged("FreeSpaceStart");
		}
	}

	private void RefreshBackingDataFull()
	{
		lock (threadlock)
		{
			currentView = new HexElement[Width, Height];
			IFormattedRun run = null;
			using (ModelCacheScope.CreateScope(Model))
			{
				for (int y = 0; y < Height; y++)
				{
					for (int x = 0; x < Width; x++)
					{
						int index = scroll.ViewPointToDataIndex(new Point(x, y));
						bool edited = Model.HasChanged(index);
						if (run == null || index >= run.Start + run.Length)
						{
							run = Model.GetNextRun(index) ?? new NoInfoRun(Model.Count);
						}
						if (index < scroll.DataStart || index >= scroll.DataLength)
						{
							currentView[x, y] = HexElement.Undefined;
						}
						else if (index >= run.Start)
						{
							IDataFormat format = ((run is BaseRun baseRun) ? baseRun.CreateDataFormat(Model, index, x == 0, Width) : run.CreateDataFormat(Model, index));
							format = Model.WrapFormat(run, format, index);
							currentView[x, y] = new HexElement(Model[index], edited, format);
						}
						else if (index >= 0 && index < Model.Count)
						{
							currentView[x, y] = new HexElement(Model[index], edited, None.Instance);
						}
						else
						{
							currentView[x, y] = new HexElement(0, edited: false, Undefined.Instance);
						}
					}
				}
			}
			if (FindBytes == null)
			{
				return;
			}
			int fullLength = Width * Height;
			for (int i = 0; i < fullLength; i++)
			{
				bool possibleMatch = FindBytes.Length != 0;
				for (int j = 0; j < FindBytes.Length; j++)
				{
					if (!(DataOffset + i + j).InRange(0, Model.Count) || Model[DataOffset + i + j] != FindBytes[j])
					{
						possibleMatch = false;
						break;
					}
				}
				if (!possibleMatch)
				{
					continue;
				}
				for (int k = 0; k < FindBytes.Length; k++)
				{
					int num = (i + k) % Width;
					int num2 = (i + k) / Width;
					int x2 = num;
					int y2 = num2;
					if (y2 < Height)
					{
						if (currentView[x2, y2].Format is None)
						{
							currentView[x2, y2] = new HexElement(currentView[x2, y2].Value, currentView[x2, y2].Edited, None.ResultInstance);
						}
						else if (currentView[x2, y2].Format is Anchor anchor && anchor.OriginalFormat is None)
						{
							Anchor newWrapper = new Anchor(None.ResultInstance, anchor.Name, anchor.Format, anchor.Sources);
							currentView[x2, y2] = new HexElement(currentView[x2, y2].Value, currentView[x2, y2].Edited, newWrapper);
						}
					}
				}
				i += FindBytes.Length - 1;
			}
		}
	}

	private void UpdateColumnHeaders()
	{
		int index = scroll.ViewPointToDataIndex(new Point(0, 0));
		ArrayRun run = Model.GetNextRun(index) as ArrayRun;
		if (run != null && run.Start > index)
		{
			run = null;
		}
		IReadOnlyList<ColumnHeaderRow> headers = run?.GetColumnHeaders(Width, index) ?? ColumnHeaderRow.GetDefaultColumnHeaders(Width, index);
		for (int i = 0; i < headers.Count; i++)
		{
			if (i < ColumnHeaders.Count)
			{
				ColumnHeaders[i] = headers[i];
			}
			else
			{
				ColumnHeaders.Add(headers[i]);
			}
		}
		while (ColumnHeaders.Count > headers.Count)
		{
			ColumnHeaders.RemoveAt(ColumnHeaders.Count - 1);
		}
		UpdateColumnHeaderSelection();
	}

	private void UpdateColumnHeaderSelection()
	{
		if (ColumnHeaders.Count == 1 && SelectionStart.Y == SelectionEnd.Y)
		{
			int x = SelectionStart.X;
			int x2 = SelectionEnd.X;
			int left = x;
			int right = x2;
			if (left > right)
			{
				int num = right;
				x = left;
				left = num;
				right = x;
			}
			int offset = 0;
			for (int i = 0; i < ColumnHeaders[0].ColumnHeaders.Count; i++)
			{
				ColumnHeaders[0].ColumnHeaders[i].IsSelected = left <= offset && offset <= right;
				offset += ColumnHeaders[0].ColumnHeaders[i].ByteWidth;
			}
			return;
		}
		for (int j = 0; j < ColumnHeaders.Count; j++)
		{
			for (int k = 0; k < ColumnHeaders[j].ColumnHeaders.Count; k++)
			{
				ColumnHeaders[j].ColumnHeaders[k].IsSelected = false;
			}
		}
	}

	private void OpenLink(string link)
	{
		NativeProcess.Start(link);
	}

	private void NotifyCollectionChanged(NotifyCollectionChangedEventArgs args)
	{
		CollectionChanged?.Invoke(this, args);
	}
}
