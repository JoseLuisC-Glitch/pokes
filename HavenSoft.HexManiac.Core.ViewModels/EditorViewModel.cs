using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using Force.Crc32;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Map;
using HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class EditorViewModel : ViewModelCore, IEnumerable<ITabContent>, IEnumerable, INotifyCollectionChanged
{
	public const string ApplicationName = "HexManiacAdvance";

	private readonly IFileSystem fileSystem;

	private readonly IWorkDispatcher workDispatcher;

	private readonly bool allowLoadingMetadata;

	private readonly List<ITabContent> tabs;

	private readonly List<StubCommand> commandsToRefreshOnTabChange = new List<StubCommand>();

	private readonly StubCommand newCommand = new StubCommand();

	private readonly StubCommand open = new StubCommand();

	private readonly StubCommand duplicateCurrentTab = new StubCommand();

	private readonly StubCommand save = new StubCommand();

	private readonly StubCommand saveAs = new StubCommand();

	private readonly StubCommand exportBackup = new StubCommand();

	private readonly StubCommand saveAll = new StubCommand();

	private readonly StubCommand runFile = new StubCommand();

	private readonly StubCommand close = new StubCommand();

	private readonly StubCommand closeAll = new StubCommand();

	private readonly StubCommand undo = new StubCommand();

	private readonly StubCommand redo = new StubCommand();

	private readonly StubCommand cut = new StubCommand();

	private readonly StubCommand copy = new StubCommand();

	private readonly StubCommand deepCopy = new StubCommand();

	private readonly StubCommand paste = new StubCommand();

	private readonly StubCommand delete = new StubCommand();

	private readonly StubCommand selectAll = new StubCommand();

	private readonly StubCommand back = new StubCommand();

	private readonly StubCommand forward = new StubCommand();

	private readonly StubCommand find = new StubCommand();

	private readonly StubCommand findPrevious = new StubCommand();

	private readonly StubCommand findNext = new StubCommand();

	private readonly StubCommand showFind = new StubCommand();

	private readonly StubCommand showHexConverter = new StubCommand();

	private readonly StubCommand hideSearchControls = new StubCommand();

	private readonly StubCommand diffSinceLastSave = new StubCommand();

	private readonly StubCommand resetZoom = new StubCommand();

	private readonly StubCommand resetAlignment = new StubCommand();

	private readonly StubCommand resetTheme = new StubCommand();

	private readonly StubCommand clearError = new StubCommand();

	private readonly StubCommand clearMessage = new StubCommand();

	private readonly StubCommand displayAsText = new StubCommand();

	private readonly StubCommand displayAsEventScript = new StubCommand();

	private readonly StubCommand displayAsSprite = new StubCommand();

	private readonly StubCommand displayAsColorPalette = new StubCommand();

	private readonly StubCommand toggleMatrix = new StubCommand();

	private readonly StubCommand toggleScrollAnimation = new StubCommand();

	private readonly StubCommand toggleTableHeaders = new StubCommand();

	private readonly Dictionary<Func<ITabContent, ICommand>, EventHandler> forwardExecuteChangeNotifications;

	private (IViewPort tab, int start, int end)[] recentFindResults = new (IViewPort, int, int)[0];

	private int currentFindResultIndex;

	private bool showDevMenu;

	private StubCommand copyAlignedAddress;

	private StubCommand copyAnchorReference;

	private GotoControlViewModel gotoViewModel = new GotoControlViewModel(null, null, null, devMode: false);

	private string overlayText;

	private bool showOverlayText;

	private bool findControlVisible;

	private bool hexConverterVisible;

	private string hexText;

	private string decText;

	private byte[] searchBytes;

	private string findText = string.Empty;

	private bool matchExactCase;

	private bool searchAllFiles = true;

	private bool logAppStartupProgress;

	private int zoomLevel = 16;

	private bool insertAutoActive = true;

	private bool showError;

	private string errorMessage;

	private bool showMessage;

	private bool useTableEntryHeaders = true;

	private bool allowSingleTableMode = true;

	private bool spartanMode;

	private bool focusOnGotoShortcuts = true;

	private bool showMatrix = true;

	private bool animateScroll = true;

	private bool useDedicatedGraphics = true;

	private bool useHardwareAcceleration = true;

	private string graphicsStatus = string.Empty;

	private bool autoAdjustDataWidth = true;

	private bool stretchData = true;

	private bool allowMultipleElementsPerLine;

	private bool tutorialsAcknowledged;

	private bool newVersionAcknowledged;

	private bool base10Length;

	private StubCommand launchScriptsLocation;

	private string infoMessage;

	private int maxDiffSegCount = 1000;

	private int maxSearchResults = 400;

	private bool showAutomationPanel;

	private StubCommand toggleShowAutomationPanelCommand;

	private int selectedIndex;

	private StubCommand diffLeft;

	private StubCommand diffRight;

	private bool withinNotListeningScope;

	public bool ShowDeveloperMenu
	{
		get
		{
			return showDevMenu;
		}
		set
		{
			Set(ref showDevMenu, value, "ShowDeveloperMenu");
		}
	}

	public bool RecentFileMenuEnabled => RecentFileViewModels.Any();

	public ICommand New => newCommand;

	public ICommand Open => open;

	public ICommand DuplicateCurrentTab => duplicateCurrentTab;

	public bool IsMetadataOnlyChange => SelectedTab?.IsMetadataOnlyChange ?? false;

	public ICommand Save => save;

	public ICommand SaveAs => saveAs;

	public ICommand SaveAll => saveAll;

	public ICommand ExportBackup => exportBackup;

	public ICommand RunFile => runFile;

	public ICommand Close => close;

	public ICommand CloseAll => closeAll;

	public ICommand Undo => undo;

	public ICommand Redo => redo;

	public ICommand Cut => cut;

	public ICommand Copy => copy;

	public ICommand DeepCopy => deepCopy;

	public ICommand Paste => paste;

	public ICommand Delete => delete;

	public ICommand SelectAll => selectAll;

	public ICommand DiffSinceLastSave => diffSinceLastSave;

	public ICommand Back => back;

	public ICommand Forward => forward;

	public ICommand Find => find;

	public ICommand FindPrevious => findPrevious;

	public ICommand FindNext => findNext;

	public ICommand ShowFind => showFind;

	public ICommand ShowHexConverter => showHexConverter;

	public ICommand HideSearchControls => hideSearchControls;

	public ICommand ResetZoom => resetZoom;

	public ICommand ResetAlignment => resetAlignment;

	public ICommand ResetTheme => resetTheme;

	public ICommand ClearError => clearError;

	public ICommand ClearMessage => clearMessage;

	public ICommand DisplayAsText => displayAsText;

	public ICommand DisplayAsEventScript => displayAsEventScript;

	public ICommand DisplayAsSprite => displayAsSprite;

	public ICommand DisplayAsColorPalette => displayAsColorPalette;

	public ICommand ToggleMatrix => toggleMatrix;

	public ICommand ToggleScrollAnimation => toggleScrollAnimation;

	public ICommand ToggleTableHeaders => toggleTableHeaders;

	public ICommand CopyAlignedAddress => StubCommand<IFileSystem>(ref copyAlignedAddress, ExecuteCopyAlignedAddress);

	public ICommand CopyAnchorReference => StubCommand<IFileSystem>(ref copyAnchorReference, ExecuteCopyAnchorReference);

	public MapTutorialsViewModel MapTutorials { get; } = new MapTutorialsViewModel();

	/// <summary>Plays the animated buttons of the Goto dialog while it is shown (and the window is the active one). The window tells it when it is deactivated.</summary>
	public ShortcutAnimationClock ShortcutClock { get; }

	public GotoControlViewModel GotoViewModel
	{
		get
		{
			return gotoViewModel;
		}
		private set
		{
			GotoControlViewModel old = gotoViewModel;
			gotoViewModel = value;
			NotifyPropertyChanged(old, "GotoViewModel");
		}
	}

	public string OverlayText
	{
		get
		{
			return overlayText;
		}
		set
		{
			Set(ref overlayText, value, "OverlayText");
		}
	}

	public bool ShowOverlayText
	{
		get
		{
			return showOverlayText;
		}
		set
		{
			Set(ref showOverlayText, value, "ShowOverlayText");
		}
	}

	public bool FindControlVisible
	{
		get
		{
			return findControlVisible;
		}
		private set
		{
			if (value)
			{
				ClearError.Execute();
				ClearMessage.Execute();
				gotoViewModel.ControlVisible = false;
				HexConverterVisible = false;
			}
			TryUpdate(ref findControlVisible, value, "FindControlVisible");
			if (value)
			{
				MoveFocusToFind?.Invoke(this, EventArgs.Empty);
			}
			FindTextChanged();
		}
	}

	public bool HexConverterVisible
	{
		get
		{
			return hexConverterVisible;
		}
		private set
		{
			if (value)
			{
				ClearError.Execute();
				ClearMessage.Execute();
				gotoViewModel.ControlVisible = false;
				FindControlVisible = false;
			}
			TryUpdate(ref hexConverterVisible, value, "HexConverterVisible");
			if (value)
			{
				MoveFocusToHexConverter?.Invoke(this, EventArgs.Empty);
			}
		}
	}

	public string HexText
	{
		get
		{
			return hexText;
		}
		set
		{
			if (TryUpdate(ref hexText, value, "HexText"))
			{
				int result = DoMath(hexText, (string text) => (!text.TryParseHex(out var result2)) ? ((int?)null) : new int?(result2));
				Set(ref decText, result.ToString(), "DecText");
			}
		}
	}

	public string DecText
	{
		get
		{
			return decText;
		}
		set
		{
			if (TryUpdate(ref decText, value, "DecText"))
			{
				int result = DoMath(decText, (string text) => (!int.TryParse(text, out var result2)) ? ((int?)null) : new int?(result2));
				Set(ref hexText, result.ToString("X1"), "HexText");
			}
		}
	}

	public byte[] SearchBytes
	{
		get
		{
			return searchBytes;
		}
		set
		{
			searchBytes = value;
			NotifyPropertyChanged("SearchBytes");
		}
	}

	public string FindText
	{
		get
		{
			return findText;
		}
		set
		{
			Set(ref findText, value, FindTextChanged, "FindText");
		}
	}

	public bool MatchExactCase
	{
		get
		{
			return matchExactCase;
		}
		set
		{
			Set(ref matchExactCase, value, "MatchExactCase");
		}
	}

	public bool SearchAllFiles
	{
		get
		{
			return searchAllFiles;
		}
		set
		{
			Set(ref searchAllFiles, value, "SearchAllFiles");
		}
	}

	public bool LogAppStartupProgress
	{
		get
		{
			return logAppStartupProgress;
		}
		set
		{
			Set(ref logAppStartupProgress, value, "LogAppStartupProgress");
		}
	}

	public int ZoomLevel
	{
		get
		{
			return zoomLevel;
		}
		set
		{
			TryUpdate(ref zoomLevel, value, "ZoomLevel");
		}
	}

	public bool InsertAutoActive
	{
		get
		{
			return insertAutoActive;
		}
		set
		{
			Set(ref insertAutoActive, value, (bool old) =>
			{
				foreach (ITabContent tab in tabs)
				{
					if (tab is ViewPort viewPort)
					{
						viewPort.Tools.CodeTool.InsertAutoActive = insertAutoActive;
					}
				}
			}, "InsertAutoActive");
		}
	}

	public bool ShowError
	{
		get
		{
			return showError;
		}
		private set
		{
			if (value)
			{
				gotoViewModel.ControlVisible = false;
				FindControlVisible = false;
				HexConverterVisible = false;
				ShowMessage = false;
			}
			if (TryUpdate(ref showError, value, "ShowError"))
			{
				clearError.CanExecuteChanged.Invoke(clearError, EventArgs.Empty);
			}
		}
	}

	public string ErrorMessage
	{
		get
		{
			return errorMessage;
		}
		set
		{
			TryUpdate(ref errorMessage, value, "ErrorMessage");
			ShowError = !string.IsNullOrEmpty(ErrorMessage);
		}
	}

	public bool ShowMessage
	{
		get
		{
			return showMessage;
		}
		private set
		{
			if (value)
			{
				gotoViewModel.ControlVisible = false;
				FindControlVisible = false;
				HexConverterVisible = false;
				ShowError = false;
			}
			else
			{
				infoMessage = string.Empty;
			}
			if (TryUpdate(ref showMessage, value, "ShowMessage"))
			{
				clearMessage.CanExecuteChanged.Invoke(clearMessage, EventArgs.Empty);
			}
		}
	}

	public bool UseTableEntryHeaders
	{
		get
		{
			return useTableEntryHeaders;
		}
		set
		{
			if (!TryUpdate(ref useTableEntryHeaders, value, "UseTableEntryHeaders"))
			{
				return;
			}
			foreach (ITabContent tab in tabs)
			{
				if (tab is ViewPort viewModel)
				{
					viewModel.UseCustomHeaders = useTableEntryHeaders;
				}
			}
		}
	}

	public bool AllowSingleTableMode
	{
		get
		{
			return allowSingleTableMode;
		}
		set
		{
			Set(ref allowSingleTableMode, value, (bool arg) =>
			{
				foreach (ITabContent tab in tabs)
				{
					if (tab is IEditableViewPort editableViewPort)
					{
						editableViewPort.AllowSingleTableMode = allowSingleTableMode;
					}
				}
			}, "AllowSingleTableMode");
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
				foreach (ITabContent tab in tabs)
				{
					tab.SpartanMode = spartanMode;
					tab.Refresh();
				}
			}, "SpartanMode");
		}
	}

	public bool FocusOnGotoShortcuts
	{
		get
		{
			return focusOnGotoShortcuts;
		}
		set
		{
			Set(ref focusOnGotoShortcuts, value, "FocusOnGotoShortcuts");
		}
	}

	public bool IsNewVersionAvailable { get; set; }

	public DateTime LastUpdateCheck { get; set; }

	public bool ShowMatrix
	{
		get
		{
			return showMatrix;
		}
		set
		{
			Set(ref showMatrix, value, "ShowMatrix");
		}
	}

	public bool AnimateScroll
	{
		get
		{
			return animateScroll;
		}
		set
		{
			Set(ref animateScroll, value, "AnimateScroll");
		}
	}

	/// <summary>Ask Windows to run this program on the dedicated (high performance) graphics card instead of the one built into the processor. On by default. Needs a restart.</summary>
	public bool UseDedicatedGraphics
	{
		get
		{
			return useDedicatedGraphics;
		}
		set
		{
			Set(ref useDedicatedGraphics, value, (bool old) =>
			{
				ShowStatus("The graphics card setting is used the next time CUBHMA starts: close CUBHMA and open it again.");
			}, "UseDedicatedGraphics");
		}
	}

	/// <summary>Let the graphics card draw the program's windows. Turn it off if the graphics driver causes problems: the processor draws everything then. On by default. Needs a restart.</summary>
	public bool UseHardwareAcceleration
	{
		get
		{
			return useHardwareAcceleration;
		}
		set
		{
			Set(ref useHardwareAcceleration, value, (bool old) =>
			{
				ShowStatus("The rendering setting is used the next time CUBHMA starts: close CUBHMA and open it again.");
			}, "UseHardwareAcceleration");
		}
	}

	/// <summary>One line that says how the program is drawing right now (graphics card or processor). The WPF layer fills it in at startup.</summary>
	public string GraphicsStatus
	{
		get
		{
			return graphicsStatus;
		}
		set
		{
			Set(ref graphicsStatus, value ?? string.Empty, "GraphicsStatus");
		}
	}

	/// <summary>The View menu's choices for the opacity of the movement-permission grid in the map editor, in percent.</summary>
	public static IReadOnlyList<int> CollisionGridOpacityChoices { get; } = new int[6] { 10, 25, 40, 50, 75, 100 };

	/// <summary>
	/// 0 to 100: how strongly the movement-permission grid is drawn in the map editor.
	/// There is only one value: the slider in the map editor changes the same one (MapEditorViewModel.CollisionGridOpacity).
	/// It is saved with the other application settings.
	/// </summary>
	public int CollisionGridOpacity
	{
		get
		{
			return BlockMapViewModel.CollisionGridOpacity;
		}
		set
		{
			value = value.LimitToRange(0, 100);
			if (value == BlockMapViewModel.CollisionGridOpacity)
			{
				return;
			}
			BlockMapViewModel.CollisionGridOpacity = value;
			NotifyPropertyChanged("CollisionGridOpacity");
			using IEnumerator<ITabContent> enumerator = GetEnumerator();
			while (enumerator.MoveNext())
			{
				if (enumerator.Current is MapEditorViewModel mapTab)
				{
					mapTab.RefreshCollisionGrid();
				}
			}
		}
	}

	/// <summary>
	/// How the map editor draws an object event whose graphics is a graphics variable (the View menu's choice, saved with the other settings).
	/// Every map shows the same choice.
	/// </summary>
	public GraphicsVariableDisplay GraphicsVariableDisplay
	{
		get
		{
			return ObjectEventViewModel.GraphicsVariableDisplay;
		}
		set
		{
			if (!Enum.IsDefined(typeof(GraphicsVariableDisplay), value))
			{
				value = GraphicsVariableDisplay.ScriptSprite;
			}
			if (value == ObjectEventViewModel.GraphicsVariableDisplay)
			{
				return;
			}
			ObjectEventViewModel.GraphicsVariableDisplay = value;
			NotifyPropertyChanged("GraphicsVariableDisplay");
			using IEnumerator<ITabContent> enumerator = GetEnumerator();
			while (enumerator.MoveNext())
			{
				if (enumerator.Current is MapEditorViewModel mapTab)
				{
					mapTab.RefreshEventGraphics();
				}
			}
		}
	}

	/// <summary>
	/// How the script editor writes flags and variables: numbers (default, only the flags the ROM named on purpose keep their names)
	/// or every define (View &gt; Script Flags&amp;Vars, saved with the other settings).
	/// </summary>
	public ScriptNameDisplay ScriptNameDisplay
	{
		get
		{
			return ScriptArg.NameDisplay;
		}
		set
		{
			if (!Enum.IsDefined(typeof(ScriptNameDisplay), value))
			{
				value = ScriptNameDisplay.Numbers;
			}
			if (value == ScriptArg.NameDisplay)
			{
				return;
			}
			ScriptArg.NameDisplay = value;
			NotifyPropertyChanged("ScriptNameDisplay");
			using IEnumerator<ITabContent> enumerator = GetEnumerator();
			while (enumerator.MoveNext())
			{
				if (enumerator.Current is IViewPort viewPort)
				{
					viewPort.Tools.CodeTool.DataForCurrentRunChanged();
				}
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

	public bool TutorialsAcknowledged
	{
		get
		{
			return tutorialsAcknowledged;
		}
		set
		{
			Set(ref tutorialsAcknowledged, value, "TutorialsAcknowledged");
		}
	}

	public bool NewVersionAcknowledged
	{
		get
		{
			return newVersionAcknowledged;
		}
		set
		{
			Set(ref newVersionAcknowledged, value, "NewVersionAcknowledged");
		}
	}

	public bool Base10Length
	{
		get
		{
			return base10Length;
		}
		set
		{
			Set(ref base10Length, value, "Base10Length");
		}
	}

	public ICommand LaunchScriptsLocation => StubCommand(ref launchScriptsLocation, () =>
	{
		fileSystem.LaunchProcess("resources/scripts");
	});

	public Theme Theme { get; }

	public IFileSystem FileSystem => fileSystem;

	public string InformationMessage
	{
		get
		{
			return infoMessage;
		}
		private set
		{
			if (TryUpdate(ref infoMessage, value, "InformationMessage"))
			{
				ShowMessage = !string.IsNullOrEmpty(InformationMessage);
			}
		}
	}

	public int MaximumDiffSegments
	{
		get
		{
			return maxDiffSegCount;
		}
		set
		{
			Set(ref maxDiffSegCount, value.LimitToRange(1, 10000), "MaximumDiffSegments");
		}
	}

	public bool HideDiffPointerChanges { get; set; }

	public int MaximumSearchResults
	{
		get
		{
			return maxSearchResults;
		}
		set
		{
			Set(ref maxSearchResults, value.LimitToRange(1, 10000), "MaximumSearchResults");
		}
	}

	public IToolTrayViewModel Tools => (SelectedTab as IViewPort)?.Tools;

	public IReadOnlyList<IQuickEditItem> QuickEditsPokedex { get; }

	public IReadOnlyList<IQuickEditItem> QuickEditsExpansion { get; }

	public IReadOnlyList<IQuickEditItem> QuickEditsMisc { get; }

	public bool ShowAutomationPanel
	{
		get
		{
			return showAutomationPanel;
		}
		set
		{
			Set(ref showAutomationPanel, value, "ShowAutomationPanel");
		}
	}

	public ICommand ToggleShowAutomationPanelCommand => StubCommand(ref toggleShowAutomationPanelCommand, () =>
	{
		ShowAutomationPanel = !ShowAutomationPanel;
	});

	public PythonTool PythonTool { get; }

	public Singletons Singletons { get; }

	public ITabContent this[int index] => tabs[index];

	public int Count => tabs.Count;

	public int SelectedIndex
	{
		get
		{
			return selectedIndex;
		}
		set
		{
			using (WorkWithoutListeningToCommandsFromCurrentTab())
			{
				if (!TryUpdate(ref selectedIndex, value, "SelectedIndex"))
				{
					return;
				}
				findPrevious.RaiseCanExecuteChanged();
				findNext.RaiseCanExecuteChanged();
				runFile.RaiseCanExecuteChanged();
				duplicateCurrentTab.RaiseCanExecuteChanged();
				if (selectedIndex >= 0 && selectedIndex < tabs.Count)
				{
					TabSwitch.Refresh(tabs[selectedIndex]);
				}
				UpdateGotoViewModel();
				foreach (IQuickEditItem item in QuickEditsPokedex.Concat(QuickEditsExpansion).Concat(QuickEditsMisc))
				{
					item.TabChanged();
				}
				NotifyPropertyChanged("SelectedTab");
				NotifyPropertyChanged("ShowWidthOptions");
				NotifyPropertyChanged("IsMetadataOnlyChange");
				NotifyPropertyChanged("CanCalculateHashes");
				diffLeft.RaiseCanExecuteChanged();
				diffRight.RaiseCanExecuteChanged();
				if (SelectedTab is IViewPort vp)
				{
					vp.FindBytes = SearchBytes;
				}
				MoveFocusToPrimaryContent.Raise(this);
			}
		}
	}

	public bool ShowWidthOptions => SelectedTab is IEditableViewPort;

	public ITabContent SelectedTab
	{
		get
		{
			if (SelectedIndex >= 0)
			{
				return tabs[SelectedIndex];
			}
			return null;
		}
	}

	public ObservableCollection<string> RecentFiles { get; }

	public ObservableCollection<RecentFileViewModel> RecentFileViewModels { get; } = new ObservableCollection<RecentFileViewModel>();

	public bool CanCalculateHashes => SelectedTab is IEditableViewPort;

	public ICommand DiffLeft => StubCommand<ITabContent>(ref diffLeft, ExecuteDiffLeft, CanExecuteDiffLeft);

	public ICommand DiffRight => StubCommand<ITabContent>(ref diffRight, ExecuteDiffRight, CanExecuteDiffRight);

	public event EventHandler<Action> RequestDelayedWork;

	public event EventHandler MoveFocusToFind;

	public event EventHandler MoveFocusToHexConverter;

	public event EventHandler MoveFocusToPrimaryContent;

	public event NotifyCollectionChangedEventHandler CollectionChanged;

	private int DoMath(string text, Func<string, int?> parse)
	{
		List<int> operators = (from index in text.Length.Range()
			where text[index] == '+' || text[index] == '-'
			select index).ToList();
		operators.Add(text.Length);
		int? left = parse(text.Substring(0, operators[0]));
		if (!left.HasValue)
		{
			return 0;
		}
		for (int i = 1; i < operators.Count; i++)
		{
			char op = text[operators[i - 1]];
			int length = operators[i] - operators[i - 1] - 1;
			int? right = parse(text.Substring(operators[i - 1] + 1, length));
			if (!right.HasValue)
			{
				return 0;
			}
			int value = ((op != '-') ? (left.Value + right.Value) : (left.Value - right.Value));
			left = value;
		}
		return left.Value;
	}

	public void RunQuickEdit(IQuickEditItem edit)
	{
		ITabContent tab = (SelectedIndex.InRange(0, tabs.Count) ? tabs[SelectedIndex] : null);
		if (tab != null || edit is IStandaloneQuickEdit)
		{
			if (tab is MapEditorViewModel map)
			{
				TabChangeRequested(map, new TabChangeRequestedEventArgs(map.ViewPort));
				tab = map.ViewPort;
			}
			IViewPort viewPort = tab as IViewPort;
			gotoViewModel.ControlVisible = false;
			edit.Run(viewPort).ContinueWith(ContinueQuickEdit, TaskContinuationOptions.ExecuteSynchronously);
		}
	}

	private void ContinueQuickEdit(Task<ErrorInfo> completedTask)
	{
		if ((SelectedIndex.InRange(0, tabs.Count) ? (tabs[SelectedIndex] as IViewPort) : null) is IEditableViewPort editableViewPort)
		{
			editableViewPort.ClearProgress();
		}
		ErrorInfo error = completedTask.Result;
		if (error.HasError)
		{
			if (error.IsWarning)
			{
				InformationMessage = error.ErrorMessage;
			}
			else
			{
				ErrorMessage = error.ErrorMessage;
			}
		}
	}

	private void FindTextChanged(string oldValue = null)
	{
		if (FindControlVisible && TryParseBytes(findText, out byte[] result))
		{
			SearchBytes = result;
		}
		else
		{
			SearchBytes = null;
		}
		if (SelectedTab is IViewPort tab)
		{
			tab.FindBytes = SearchBytes;
		}
	}

	public EditorViewModel(IFileSystem fileSystem, IWorkDispatcher workDispatcher = null, bool allowLoadingMetadata = true, IReadOnlyList<IQuickEditItem> utilities = null)
	{
		EditorViewModel editorViewModel = this;
		this.fileSystem = fileSystem;
		string[] metadata = fileSystem.MetadataFor("HexManiacAdvance") ?? new string[0];
		string copyLimitLine = metadata.FirstOrDefault((string line) => line.StartsWith("CopyLimit = "));
		if (copyLimitLine == null || !int.TryParse(copyLimitLine.Split('=').Last().Trim(), out var copyLimit))
		{
			copyLimit = 40000;
		}
		Singletons = new Singletons(workDispatcher, copyLimit);
		this.workDispatcher = workDispatcher ?? InstantDispatch.Instance;
		ShortcutClock = new ShortcutAnimationClock(this.workDispatcher);
		this.allowLoadingMetadata = allowLoadingMetadata;
		QuickEditsPokedex = utilities ?? new List<IQuickEditItem>
		{
			new UpdateDexConversionTable(),
			new ReorderDex("National", "data.pokedex.national"),
			new ReorderDex("Regional", "data.pokedex.regional"),
			new LevelUpMoveSorter()
		}.Select((IQuickEditItem edit) => new EditItemWrapper(edit)).ToList();
		List<IQuickEditItem> expansionUtils = new List<IQuickEditItem>
		{
			new ExpandRom(fileSystem),
			new MakeTutorsExpandable(),
			new MakeMovesExpandable(),
			new AddTilesetAnimation(fileSystem)
		};
		_ = Singletons.MetadataInfo.IsPublicRelease;
		QuickEditsExpansion = expansionUtils.Select((IQuickEditItem edit) => new EditItemWrapper(edit)).ToList();
		QuickEditsMisc = new List<IQuickEditItem>
		{
			new RomOverview(),
			new DecapNames(),
			new ApplyCFRUPatch
			{
				Editor = this
			},
			new ApplyCubePatch(this),
			new ApplyCubeOptimization(this, fileSystem),
			new UpdateCube(this, fileSystem),
			new OpenSpriteGallery(),
			new OpenSoundEditor(),
			new OpenAnimatedTiles(),
			new OpenCharacterCustomization(),
			new OpenIntroManager(),
			new OpenReflectionPalettes()
		};
		tabs = new List<ITabContent>();
		selectedIndex = -1;
		ImplementCommands();
		copy = CreateWrapperForSelected((ITabContent tab) => tab.Copy, preventIfScreenBlocked: true);
		deepCopy = CreateWrapperForSelected((ITabContent tab) => tab.DeepCopy, preventIfScreenBlocked: true);
		diffSinceLastSave = CreateWrapperForSelected((ITabContent tab) => tab.Diff);
		delete = CreateWrapperForSelected((ITabContent tab) => tab.Clear, preventIfScreenBlocked: true);
		selectAll = CreateWrapperForSelected((ITabContent tab) => tab.SelectAll, preventIfScreenBlocked: true);
		save = CreateWrapperForSelected((ITabContent tab) => tab.Save);
		saveAs = CreateWrapperForSelected((ITabContent tab) => tab.SaveAs);
		exportBackup = CreateWrapperForSelected((ITabContent tab) => tab.ExportBackup);
		close = CreateWrapperForSelected((ITabContent tab) => tab.Close);
		undo = CreateWrapperForSelected((ITabContent tab) => tab.Undo, preventIfScreenBlocked: true);
		redo = CreateWrapperForSelected((ITabContent tab) => tab.Redo, preventIfScreenBlocked: true);
		back = CreateWrapperForSelected((ITabContent tab) => tab.Back, preventIfScreenBlocked: true);
		forward = CreateWrapperForSelected((ITabContent tab) => tab.Forward, preventIfScreenBlocked: true);
		resetAlignment = CreateWrapperForSelected((ITabContent tab) => tab.ResetAlignment, preventIfScreenBlocked: true);
		displayAsText = CreateWrapperForSelected((ITabContent tab) => (tab as ViewPort)?.Shortcuts.DisplayAsText, preventIfScreenBlocked: true);
		displayAsEventScript = CreateWrapperForSelected((ITabContent tab) => (tab as ViewPort)?.Shortcuts.DisplayAsEventScript, preventIfScreenBlocked: true);
		displayAsSprite = CreateWrapperForSelected((ITabContent tab) => (tab as ViewPort)?.Shortcuts.DisplayAsSprite, preventIfScreenBlocked: true);
		displayAsColorPalette = CreateWrapperForSelected((ITabContent tab) => (tab as ViewPort)?.Shortcuts.DisplayAsColorPalette, preventIfScreenBlocked: true);
		saveAll = CreateWrapperForAll((ITabContent tab) => tab.Save);
		closeAll = CreateWrapperForAll((ITabContent tab) => tab.Close);
		forwardExecuteChangeNotifications = new Dictionary<Func<ITabContent, ICommand>, EventHandler>
		{
			{
				(ITabContent tab) => tab.Copy,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.copy.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => tab.DeepCopy,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.deepCopy.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => tab.Diff,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.diffSinceLastSave.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => tab.Clear,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.delete.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => tab.SelectAll,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.selectAll.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => tab.Save,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.save.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => tab.SaveAs,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.saveAs.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => tab.ExportBackup,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.exportBackup.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => tab.Close,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.close.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => tab.Undo,
				(object? sender, EventArgs e) =>
				{
					workDispatcher.DispatchWork(() =>
					{
						editorViewModel.undo.CanExecuteChanged.Invoke(editorViewModel, e);
					});
				}
			},
			{
				(ITabContent tab) => tab.Redo,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.redo.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => tab.Back,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.back.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => tab.Forward,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.forward.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => tab.ResetAlignment,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.resetAlignment.CanExecuteChanged.Invoke(editorViewModel, e);
				}
			},
			{
				(ITabContent tab) => (tab as ViewPort)?.Shortcuts.DisplayAsText,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.displayAsText.RaiseCanExecuteChanged();
				}
			},
			{
				(ITabContent tab) => (tab as ViewPort)?.Shortcuts.DisplayAsEventScript,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.displayAsEventScript.RaiseCanExecuteChanged();
				}
			},
			{
				(ITabContent tab) => (tab as ViewPort)?.Shortcuts.DisplayAsSprite,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.displayAsSprite.RaiseCanExecuteChanged();
				}
			},
			{
				(ITabContent tab) => (tab as ViewPort)?.Shortcuts.DisplayAsColorPalette,
				(object? sender, EventArgs e) =>
				{
					editorViewModel.displayAsColorPalette.RaiseCanExecuteChanged();
				}
			}
		};
		Theme = new Theme(metadata);
		LogAppStartupProgress = Enumerable.Contains(metadata, "LogAppStartupProgress = True");
		UseTableEntryHeaders = !Enumerable.Contains(metadata, "UseTableEntryHeaders = False");
		AllowSingleTableMode = !Enumerable.Contains(metadata, "AllowSingleTableMode = False");
		SpartanMode = Enumerable.Contains(metadata, "SpartanMode = True");
		InsertAutoActive = !Enumerable.Contains(metadata, "InsertAutoActive = False");
		ShowMatrix = !Enumerable.Contains(metadata, "ShowMatrixGrid = False");
		FocusOnGotoShortcuts = !Enumerable.Contains(metadata, "FocusOnGotoShortcuts = False");
		AnimateScroll = !Enumerable.Contains(metadata, "AnimateScroll = False");
		useDedicatedGraphics = GraphicsSettings.IsEnabled(metadata, "UseDedicatedGraphics");
		useHardwareAcceleration = GraphicsSettings.IsEnabled(metadata, "UseHardwareAcceleration");
		string collisionGridLine = metadata.FirstOrDefault((string line) => line.StartsWith("CollisionGridOpacity = "));
		if (collisionGridLine != null && int.TryParse(collisionGridLine.Split('=').Last().Trim(), out var collisionGridOpacity))
		{
			BlockMapViewModel.CollisionGridOpacity = collisionGridOpacity;
		}
		string graphicsVariableLine = metadata.FirstOrDefault((string line) => line.StartsWith("GraphicsVariableDisplay = "));
		if (graphicsVariableLine != null && int.TryParse(graphicsVariableLine.Split('=').Last().Trim(), out var graphicsVariableDisplay) && Enum.IsDefined(typeof(GraphicsVariableDisplay), graphicsVariableDisplay))
		{
			ObjectEventViewModel.GraphicsVariableDisplay = (GraphicsVariableDisplay)graphicsVariableDisplay;
		}
		string scriptNameLine = metadata.FirstOrDefault((string line) => line.StartsWith("ScriptNameDisplay = "));
		ScriptArg.NameDisplay = ((scriptNameLine != null && int.TryParse(scriptNameLine.Split('=').Last().Trim(), out var scriptNameDisplay) && Enum.IsDefined(typeof(ScriptNameDisplay), scriptNameDisplay)) ? ((ScriptNameDisplay)scriptNameDisplay) : ScriptNameDisplay.Numbers);
		AutoAdjustDataWidth = !Enumerable.Contains(metadata, "AutoAdjustDataWidth = False");
		StretchData = !Enumerable.Contains(metadata, "StretchData = False");
		IsNewVersionAvailable = Enumerable.Contains(metadata, "IsNewVersionAvailable = True");
		AllowMultipleElementsPerLine = Enumerable.Contains(metadata, "AllowMultipleElementsPerLine = True");
		TutorialsAcknowledged = Enumerable.Contains(metadata, "AcknowledgeTutorials = True");
		Base10Length = Enumerable.Contains(metadata, "Base10Length = True");
		string lastUpdateCheckLine = metadata.FirstOrDefault((string line) => line.StartsWith("LastUpdateCheck = "));
		if (lastUpdateCheckLine != null && DateTime.TryParse(lastUpdateCheckLine.Split('=').Last().Trim(), out var lastUpdateCheck))
		{
			LastUpdateCheck = lastUpdateCheck;
		}
		string zoomLine = metadata.FirstOrDefault((string line) => line.StartsWith("ZoomLevel ="));
		if (zoomLine != null && int.TryParse(zoomLine.Split('=').Last().Trim(), out var zoomLevel))
		{
			ZoomLevel = zoomLevel;
		}
		string maxDiffLine = metadata.FirstOrDefault((string line) => line.StartsWith("MaximumDiffSegments = "));
		if (maxDiffLine != null && int.TryParse(maxDiffLine.Split('=').Last().Trim(), out var maxDiffs))
		{
			MaximumDiffSegments = maxDiffs;
		}
		metadata.FirstOrDefault((string line) => line.StartsWith("MaximumSearchResults = "));
		if (maxDiffLine != null && int.TryParse(maxDiffLine.Split('=').Last().Trim(), out var maxSearchResults))
		{
			MaximumSearchResults = maxSearchResults;
		}
		string recentFilesLine = metadata.FirstOrDefault((string line) => line.StartsWith("RecentFiles = ["));
		if (recentFilesLine != null)
		{
			RecentFiles = ParseRecentFiles(recentFilesLine);
		}
		else
		{
			RecentFiles = new ObservableCollection<string>();
		}
		PopulateRecentFilesViewModel();
		PythonTool = new PythonTool(this);
		MapTutorials.Load(metadata);
	}

	public static ICommand Wrap(IQuickEditItem quickEdit)
	{
		return new StubCommand
		{
			CanExecute = (object arg) => quickEdit.CanRun((IViewPort)arg),
			Execute = (object arg) =>
			{
				quickEdit.Run((IViewPort)arg);
			}
		};
	}

	public void WriteAppLevelMetadata()
	{
		List<string> metadata = new List<string>
		{
			"[GeneralSettings]",
			$"LogAppStartupProgress = {LogAppStartupProgress}",
			$"UseTableEntryHeaders = {UseTableEntryHeaders}",
			$"AllowSingleTableMode = {AllowSingleTableMode}",
			$"InsertAutoActive = {InsertAutoActive}",
			$"ShowMatrixGrid = {ShowMatrix}",
			$"FocusOnGotoShortcuts = {FocusOnGotoShortcuts}",
			$"ZoomLevel = {ZoomLevel}",
			$"MaximumDiffSegments = {MaximumDiffSegments}",
			$"MaximumSearchResults = {MaximumSearchResults}",
			$"CopyLimit = {Singletons.CopyLimit}",
			$"AnimateScroll = {AnimateScroll}",
			GraphicsSettings.SettingLine("UseDedicatedGraphics", UseDedicatedGraphics),
			GraphicsSettings.SettingLine("UseHardwareAcceleration", UseHardwareAcceleration),
			$"CollisionGridOpacity = {CollisionGridOpacity}",
			$"GraphicsVariableDisplay = {(int)GraphicsVariableDisplay}",
			$"ScriptNameDisplay = {(int)ScriptNameDisplay}",
			$"AutoAdjustDataWidth = {AutoAdjustDataWidth}",
			$"StretchData = {StretchData}",
			$"AllowMultipleElementsPerLine = {AllowMultipleElementsPerLine}",
			$"IsNewVersionAvailable = {IsNewVersionAvailable}",
			$"LastUpdateCheck = {LastUpdateCheck}",
			$"AcknowledgeTutorials = {TutorialsAcknowledged}",
			$"Base10Length = {Base10Length}",
			$"SpartanMode = {SpartanMode}",
			MapTutorials.Serialize(),
			SerializeRecentFiles(),
			string.Empty
		};
		metadata.AddRange(Theme.Serialize());
		fileSystem.SaveMetadata("HexManiacAdvance", metadata.ToArray());
	}

	private void ImplementCommands()
	{
		newCommand.CanExecute = ICommandExtensions.CanAlwaysExecute;
		newCommand.Execute = (object arg) =>
		{
			PokemonModel model = new PokemonModel(new byte[0], null, Singletons);
			Add(new ViewPort(string.Empty, model, workDispatcher, Singletons, MapTutorials, FileSystem, PythonTool));
		};
		open.CanExecute = ICommandExtensions.CanAlwaysExecute;
		open.Execute = ExecuteOpen;
		duplicateCurrentTab.CanExecute = (object arg) => SelectedTab?.CanDuplicate ?? false;
		duplicateCurrentTab.Execute = (object arg) =>
		{
			SelectedTab?.Duplicate();
			gotoViewModel.ControlVisible = true;
		};
		runFile.CanExecute = (object arg) =>
		{
			ITabContent tabContent = SelectedTab;
			if (tabContent is MapEditorViewModel mapEditorViewModel)
			{
				tabContent = mapEditorViewModel.ViewPort;
			}
			return tabContent is IEditableViewPort editableViewPort && !editableViewPort.ChangeHistory.HasDataChange;
		};
		runFile.Execute = (object arg) =>
		{
			ITabContent tabContent = SelectedTab;
			if (tabContent is MapEditorViewModel mapEditorViewModel)
			{
				tabContent = mapEditorViewModel.ViewPort;
			}
			((IFileSystem)arg).LaunchProcess(((IEditableViewPort)tabContent).FullFileName);
		};
		ImplementFindCommands();
		showHexConverter.CanExecute = ICommandExtensions.CanAlwaysExecute;
		showHexConverter.Execute = (object arg) =>
		{
			HexConverterVisible = (bool)arg;
		};
		hideSearchControls.CanExecute = ICommandExtensions.CanAlwaysExecute;
		hideSearchControls.Execute = (object arg) =>
		{
			gotoViewModel.ControlVisible = false;
			FindControlVisible = false;
			HexConverterVisible = false;
			ShowError = false;
			ShowMessage = false;
		};
		clearError.CanExecute = (object arg) => showError;
		clearError.Execute = (object arg) =>
		{
			ErrorMessage = string.Empty;
		};
		clearMessage.CanExecute = (object arg) => showMessage;
		clearMessage.Execute = (object arg) =>
		{
			InformationMessage = string.Empty;
		};
		toggleMatrix.CanExecute = ICommandExtensions.CanAlwaysExecute;
		toggleMatrix.Execute = (object arg) =>
		{
			ShowMatrix = !ShowMatrix;
		};
		toggleScrollAnimation.CanExecute = ICommandExtensions.CanAlwaysExecute;
		toggleScrollAnimation.Execute = (object arg) =>
		{
			AnimateScroll = !AnimateScroll;
		};
		resetZoom.CanExecute = ICommandExtensions.CanAlwaysExecute;
		resetZoom.Execute = (object arg) =>
		{
			ZoomLevel = 16;
			using IEnumerator<ITabContent> enumerator = GetEnumerator();
			while (enumerator.MoveNext())
			{
				ITabContent current = enumerator.Current;
				if (current is MapEditorViewModel mapEditorViewModel)
				{
					mapEditorViewModel.ResetZoom();
				}
				if (current is ViewPort viewPort)
				{
					viewPort.Tools.CodeTool.FontSize = 12;
				}
			}
		};
		resetTheme.CanExecute = ICommandExtensions.CanAlwaysExecute;
		resetTheme.Execute = (object arg) =>
		{
			Theme.Reset();
		};
		toggleTableHeaders.CanExecute = ICommandExtensions.CanAlwaysExecute;
		toggleTableHeaders.Execute = (object arg) =>
		{
			UseTableEntryHeaders = !UseTableEntryHeaders;
		};
		cut.CanExecute = (object arg) => SelectedTab?.Copy?.CanExecute(arg) == true;
		cut.Execute = (object arg) =>
		{
			if (SelectedTab != null && SelectedTab.Copy != null && SelectedTab.Clear != null)
			{
				if (SelectedTab is ViewPort viewPort)
				{
					viewPort.Cut(fileSystem);
				}
				else
				{
					SelectedTab.Copy.Execute(fileSystem);
					SelectedTab.Clear.Execute();
				}
			}
		};
		paste.CanExecute = (object arg) => SelectedTab is ViewPort || (SelectedTab is ImageEditorViewModel imageEditorViewModel && imageEditorViewModel.Paste.CanExecute(FileSystem));
		paste.Execute = (object arg) =>
		{
			if (!gotoViewModel.ControlVisible)
			{
				if (SelectedTab is ImageEditorViewModel imageEditorViewModel)
				{
					imageEditorViewModel.Paste.Execute(FileSystem);
				}
				else
				{
					string text = fileSystem.CopyText;
					if (text.Contains(Environment.NewLine) || text.Contains('^'))
					{
						text += " ";
						text = text.Replace(Environment.NewLine, "\n");
					}
					if (((IEnumerable<char>)text).Count('"') % 2 == 0 && text.Length > 2 && !text.EndsWith(' '))
					{
						text += " ";
					}
					if (SelectedTab is ViewPort viewPort)
					{
						viewPort.Edit(text);
					}
				}
			}
		};
	}

	public void CopyMessage()
	{
		fileSystem.CopyText = InformationMessage;
	}

	/// <summary>Lets a long-running utility tell the user what it is doing (shown like any other information message).</summary>
	public void ShowStatus(string message)
	{
		InformationMessage = message;
	}

	/// <summary>
	/// Swaps the ROM of an open tab for new data with new metadata (used by "Apply CUBE"):
	/// a new tab for the same file name opens in the place of the old one, and the old tab and every tab that works on the same ROM close without asking.
	/// Nothing is written to disk: the new tab is tagged as having unsaved changes (as soon as it has loaded), so saving (over the same file, or with Save As) stays the user's choice.
	/// Returns the new tab, or null if the old tab is not open. Throws, before anything has been changed, if the metadata can not be read.
	/// </summary>
	public ViewPort ReplaceRomTab(ViewPort oldTab, byte[] newData, string[] metadataLines)
	{
		int index = tabs.IndexOf(oldTab);
		if (index < 0)
		{
			return null;
		}
		IDataModel oldModel = oldTab.Model;
		string fileName = oldTab.FileName ?? string.Empty;
		int insertAt = tabs.Take(index).Count((ITabContent tab2) => ModelOf(tab2) != oldModel);
		StoredMetadata metadata = new StoredMetadata(metadataLines);
		IDataModel model = (fileName.ToLower().EndsWith(".gba") ? new HardcodeTablesModel(Singletons, newData, metadata) : new PokemonModel(newData, metadata, Singletons));
		ViewPort viewPort = new ViewPort(fileName, model, workDispatcher, Singletons, MapTutorials, FileSystem, PythonTool);
		Add(viewPort);
		viewPort.InitializationWorkload.ContinueWith((Task task) => workDispatcher.DispatchWork(() =>
		{
			viewPort.ChangeHistory.TagAsUnsaved();
		}), TaskContinuationOptions.ExecuteSynchronously);
		foreach (ITabContent tab in tabs.ToList())
		{
			if (tab != viewPort && ModelOf(tab) == oldModel)
			{
				RemoveTab(tab, EventArgs.Empty);
			}
		}
		for (int newIndex = tabs.IndexOf(viewPort); newIndex > insertAt; newIndex--)
		{
			SwapTabs(newIndex - 1, newIndex);
		}
		return viewPort;
	}

	/// <summary>The ROM that a tab shows or edits, or null for tabs that do not belong to one ROM.</summary>
	private static IDataModel ModelOf(ITabContent tab)
	{
		if (!(tab is IViewPort viewPort))
		{
			if (!(tab is MapEditorViewModel { ViewPort: var viewPort2 }))
			{
				if (!(tab is DexReorderTab dex))
				{
					if (!(tab is SpriteGalleryTab gallery))
					{
						if (!(tab is SoundTab sound))
						{
							if (!(tab is TilesetAnimationTab animations))
							{
								if (!(tab is CharacterCustomizationTab customization))
								{
									if (tab is IntroManagerTab intro)
									{
										return intro.Model;
									}
									return null;
								}
								return customization.Model;
							}
							return animations.Model;
						}
						return sound.Model;
					}
					return gallery.Model;
				}
				return dex.Model;
			}
			return viewPort2?.Model;
		}
		return viewPort.Model;
	}

	/// <summary>Asks the "Apply CUBE" and "Apply CUBE optimization" menu items again whether it can run: the open ROM may just have been edited, or saved, or restored by undo.</summary>
	private void RefreshApplyCubeAvailability()
	{
		foreach (IQuickEditItem edit in QuickEditsMisc)
		{
			if (edit is ApplyCubePatch || edit is ApplyCubeOptimization || edit is UpdateCube)
			{
				edit.TabChanged();
			}
		}
	}

	public void CopyError()
	{
		fileSystem.CopyText = ErrorMessage;
	}

	private async void ExecuteOpen(object arg)
	{
		try
		{
			LoadedFile file = (arg as LoadedFile) ?? fileSystem.OpenFile("GameBoy Advanced", "gba");
			if (file == null)
			{
				return;
			}
			if (SelectedTab is IEditableViewPort editableViewPort)
			{
				await editableViewPort.Model.InitializationWorkload;
				if (SelectedTab.TryImport(file, fileSystem))
				{
					return;
				}
			}
			else
			{
				ITabContent selectedTab = SelectedTab;
				if (selectedTab is SoundTab soundTab)
				{
					await soundTab.Model.InitializationWorkload;
					if (soundTab.TryImport(file, fileSystem))
					{
						return;
					}
				}
			}
			UpdateRecentFiles(file.Name);
			string[] metadataText = new string[0];
			if (allowLoadingMetadata)
			{
				metadataText = fileSystem.MetadataFor(file.Name) ?? new string[0];
			}
			StoredMetadata metadata;
			try
			{
				metadata = new StoredMetadata(metadataText);
			}
			catch (ArgumentNullException ex)
			{
				ErrorMessage = ex.Message;
				return;
			}
			catch (ArgumentOutOfRangeException ex2)
			{
				ErrorMessage = ex2.Message;
				return;
			}
			IDataModel model = (file.Name.ToLower().EndsWith(".gba") ? new HardcodeTablesModel(Singletons, file.Contents, metadata) : new PokemonModel(file.Contents, metadata, Singletons));
			ViewPort viewPort = new ViewPort(file.Name, model, workDispatcher, Singletons, MapTutorials, FileSystem, PythonTool);
			bool rewriteMetadata = metadata.IsEmpty || StoredMetadata.NeedVersionUpdate(metadata.Version, Singletons.MetadataInfo.VersionNumber);
			viewPort.Model.InitializationWorkload.ContinueWith((Task task) =>
			{
				LogMessageCollection logMessageCollection = viewPort.Tools?.LogTool?.LogMessages;
				if (rewriteMetadata)
				{
					if (model is PokemonModel pokemonModel && pokemonModel.MissingStoredAnchors.Count > 0 && metadataText.Length != 0)
					{
						string text = MetadataBackupName(file.Name, metadata.Version);
						if (fileSystem.SaveMetadata(text, metadataText))
						{
							logMessageCollection?.Add($"Metadata: {pokemonModel.MissingStoredAnchors.Count} anchor(s) of the TOML could not be loaded. The original TOML was copied to {text}.toml before updating it.");
						}
					}
					if (!Singletons.GameReferenceTables.TryGetValue(model.GetGameCode(), out GameReferenceTables value))
					{
						value = null;
					}
					fileSystem.SaveMetadata(file.Name, viewPort.Model.ExportMetadata(value, Singletons.MetadataInfo).Serialize());
				}
				if (model is PokemonModel pokemonModel2 && pokemonModel2.LoadingMessages.Count > 0)
				{
					logMessageCollection?.AddRange(pokemonModel2.LoadingMessages);
				}
			}, TaskContinuationOptions.ExecuteSynchronously);
			Add(viewPort);
		}
		catch (IOException ex3)
		{
			ErrorMessage = ex3.Message;
		}
	}

	/// <summary>The name (without the .toml extension) for the copy of a TOML that is kept before an older version's TOML is rewritten.</summary>
	public static string MetadataBackupName(string romFileName, string tomlVersion)
	{
		string text = (romFileName.ToLower().EndsWith(".gba") ? romFileName.Substring(0, romFileName.Length - 4) : romFileName);
		string version = (string.IsNullOrEmpty(tomlVersion) ? "old" : new string(tomlVersion.Where((char c) => char.IsLetterOrDigit(c) || c == '.' || c == '-').ToArray()));
		return text + ".backup-v" + version;
	}

	private void ImplementFindCommands()
	{
		find.CanExecute = ICommandExtensions.CanAlwaysExecute;
		find.Execute = (object arg) =>
		{
			FindExecuted((string)arg);
		};
		findPrevious.CanExecute = (object arg) => recentFindResults.Any(((IViewPort tab, int start, int end) pair) => pair.tab == SelectedTab);
		findPrevious.Execute = (object arg) =>
		{
			int num = 0;
			while (num < recentFindResults.Length)
			{
				num++;
				currentFindResultIndex--;
				if (currentFindResultIndex < 0)
				{
					currentFindResultIndex += recentFindResults.Length;
				}
				var (viewPort, start, end) = recentFindResults[currentFindResultIndex];
				if (viewPort == SelectedTab)
				{
					JumpTo(viewPort, start, end);
					break;
				}
			}
		};
		findNext.CanExecute = (object arg) => recentFindResults.Any(((IViewPort tab, int start, int end) pair) => pair.tab == SelectedTab);
		findNext.Execute = (object arg) =>
		{
			int num = 0;
			while (num < recentFindResults.Length)
			{
				num++;
				currentFindResultIndex++;
				if (currentFindResultIndex >= recentFindResults.Length)
				{
					currentFindResultIndex -= recentFindResults.Length;
				}
				var (viewPort, start, end) = recentFindResults[currentFindResultIndex];
				if (viewPort == SelectedTab)
				{
					JumpTo(viewPort, start, end);
					break;
				}
			}
		};
		showFind.CanExecute = ICommandExtensions.CanAlwaysExecute;
		showFind.Execute = (object arg) =>
		{
			FindControlVisible = (bool)(arg ?? ((object)(!FindControlVisible)));
		};
	}

	private static void JumpTo(IViewPort tab, int start, int end)
	{
		tab.Goto.Execute(start.ToString("X2"));
		if (tab is ViewPort viewPort)
		{
			viewPort.SelectionEnd = viewPort.ConvertAddressToViewPoint(end);
		}
	}

	public void Add(ITabContent content)
	{
		content.SpartanMode = spartanMode;
		tabs.Add(content);
		SelectedIndex = tabs.Count - 1;
		AddContentListeners(content);
		CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, content));
		if (content is IViewPort viewModel)
		{
			if (viewModel.Model != null)
			{
				viewModel.Model.InitializationWorkload.ContinueWith((Task task) => Singletons.WorkDispatcher.DispatchWork(() =>
				{
					foreach (IQuickEditItem item in QuickEditsPokedex.Concat(QuickEditsExpansion).Concat(QuickEditsMisc))
					{
						item.TabChanged();
					}
					gotoViewModel.RefreshOptions();
					IReadOnlyList<GotoShortcutViewModel> readOnlyList = CreateGotoShortcuts(gotoViewModel);
					if (readOnlyList != null)
					{
						gotoViewModel.Shortcuts = new ObservableCollection<GotoShortcutViewModel>(readOnlyList);
					}
				}), TaskContinuationOptions.ExecuteSynchronously);
			}
			viewModel.UseCustomHeaders = useTableEntryHeaders;
			viewModel.Base10Length = base10Length;
			if (viewModel is IEditableViewPort evp)
			{
				evp.AllowSingleTableMode = AllowSingleTableMode;
			}
			viewModel.AutoAdjustDataWidth = AutoAdjustDataWidth;
			viewModel.AllowMultipleElementsPerLine = AllowMultipleElementsPerLine;
			viewModel.StretchData = StretchData;
			if (content is ViewPort viewPort)
			{
				viewPort.Tools.CodeTool.InsertAutoActive = InsertAutoActive;
				viewPort.Tools.CodeTool.Bind("InsertAutoActive", (CodeTool tool, PropertyChangedEventArgs e) =>
				{
					InsertAutoActive = tool.InsertAutoActive;
				});
				bool anyTabsHaveMatchingViewModel = false;
				foreach (ITabContent tab in tabs)
				{
					if (tab is MapEditorViewModel map)
					{
						anyTabsHaveMatchingViewModel |= map.ViewPort == viewPort;
					}
					if (tab is ViewPort vp && tab != viewPort)
					{
						anyTabsHaveMatchingViewModel |= vp.Model == viewPort.Model;
					}
				}
				if (!anyTabsHaveMatchingViewModel && viewPort.FileName.ToLower().EndsWith(".gba"))
				{
					ErrorMessage = string.Empty;
					InformationMessage = string.Empty;
					gotoViewModel.ControlVisible = true;
				}
			}
		}
		RefreshTabHeaderContextMenus();
	}

	private void CloseOtherViewports(object? sender, IDataModel e)
	{
		if (!(sender is IViewPort viewPort))
		{
			return;
		}
		bool anyTabsClosed = false;
		for (int i = 0; i < Count; i++)
		{
			if (tabs[i] is IViewPort target && target != viewPort && target.Model == viewPort.Model)
			{
				RemoveTab(target, null);
				i--;
				anyTabsClosed = true;
			}
		}
		if (anyTabsClosed)
		{
			InformationMessage = "Other tabs for that in-memory file were automatically closed.";
		}
	}

	public void CalculateHashes()
	{
		if (SelectedTab is IEditableViewPort viewPort)
		{
			string sha = GetSHA1(viewPort);
			string crc = GetCRC32(viewPort);
			string nl = Environment.NewLine;
			fileSystem.ShowCustomMessageBox($"SHA1:{nl}{sha}{nl}{nl}CRC32:{nl}{crc}", false);
		}
	}

	public static string GetSHA1(IEditableViewPort viewPort)
	{
		return string.Concat(from b in SHA1.Create().ComputeHash(viewPort.Model.RawData)
			select b.ToString("X2"));
	}

	public static string GetCRC32(IEditableViewPort viewPort)
	{
		return Crc32Algorithm.Compute(viewPort.Model.RawData).ToString("X8");
	}

	public void SwapTabs(int a, int b)
	{
		ITabContent temp = tabs[a];
		tabs[a] = tabs[b];
		tabs[b] = temp;
		if (selectedIndex == a)
		{
			selectedIndex = b;
		}
		else if (selectedIndex == b)
		{
			selectedIndex = a;
		}
		NotifyCollectionChangedEventArgs args = new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Move, tabs[a], a, b);
		CollectionChanged?.Invoke(this, args);
		RefreshTabHeaderContextMenus();
	}

	private void RefreshTabHeaderContextMenus()
	{
		diffLeft.RaiseCanExecuteChanged();
		diffRight.RaiseCanExecuteChanged();
		foreach (ITabContent tab in tabs)
		{
			if (tab is ViewPort vp)
			{
				vp.RefreshTabCommands();
			}
		}
	}

	public IEnumerator<ITabContent> GetEnumerator()
	{
		return tabs.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}

	private void CanDiffRequested(object sender, CanDiffEventArgs e)
	{
		ITabContent tab = (ITabContent)sender;
		if (e.Direction == Direction.Left)
		{
			e.Result = CanExecuteDiffLeft(tab);
		}
		if (e.Direction == Direction.Right)
		{
			e.Result = CanExecuteDiffRight(tab);
		}
	}

	private void DiffRequested(object sender, Direction direction)
	{
		ITabContent tab = (ITabContent)sender;
		if (direction == Direction.Left)
		{
			ExecuteDiffLeft(tab);
		}
		if (direction == Direction.Right)
		{
			ExecuteDiffRight(tab);
		}
	}

	private void CanCreatePatch(object sender, CanPatchEventArgs e)
	{
		ITabContent tab = (ITabContent)sender;
		int index = tabs.IndexOf(tab);
		int otherIndex = e.Direction switch
		{
			Direction.Left => index - 1, 
			Direction.Right => index + 1, 
			_ => throw new NotImplementedException(), 
		};
		if (otherIndex >= 0 && otherIndex < tabs.Count && tabs[index] is ViewPort viewPort1 && tabs[otherIndex] is ViewPort viewPort2)
		{
			bool bigFile = viewPort1.Model.Count > 16777216 || viewPort2.Model.Count > 16777216;
			if (!((e.PatchType == PatchType.Ips) & bigFile) && viewPort1.ChangeHistory.IsSaved && viewPort2.ChangeHistory.IsSaved)
			{
				e.Result = true;
			}
		}
	}

	private void CreatePatch(object sender, CanPatchEventArgs e)
	{
		ITabContent tab = (ITabContent)sender;
		int index = tabs.IndexOf(tab);
		int otherIndex = e.Direction switch
		{
			Direction.Left => index - 1, 
			Direction.Right => index + 1, 
			_ => throw new NotImplementedException(), 
		};
		if (otherIndex < 0 || otherIndex >= tabs.Count || !(tabs[index] is ViewPort viewPort1) || !(tabs[otherIndex] is ViewPort viewPort2))
		{
			return;
		}
		bool bigFile = viewPort1.Model.Count > 16777216 || viewPort2.Model.Count > 16777216;
		if (((e.PatchType == PatchType.Ips) & bigFile) || !viewPort1.ChangeHistory.IsSaved || !viewPort2.ChangeHistory.IsSaved)
		{
			return;
		}
		byte[] patchData;
		string extension;
		if (e.PatchType == PatchType.Ips)
		{
			patchData = Patcher.BuildIpsPatch(viewPort1.Model.RawData, viewPort2.Model.RawData);
			extension = "ips";
		}
		else
		{
			if (e.PatchType != PatchType.Ups)
			{
				throw new NotImplementedException();
			}
			patchData = Patcher.BuildUpsPatch(viewPort1.Model.RawData, viewPort2.Model.RawData);
			extension = "ups";
		}
		string path = Path.GetDirectoryName(viewPort1.FullFileName);
		string defaultName = $"{path}/{viewPort1.Name}_to_{viewPort2.Name}.{extension}";
		if (!fileSystem.Exists(defaultName))
		{
			fileSystem.Save(new LoadedFile(defaultName, patchData));
		}
		else
		{
			defaultName = fileSystem.RequestNewName(defaultName, "Patch", extension);
			if (defaultName == null)
			{
				return;
			}
			fileSystem.Save(new LoadedFile(defaultName, patchData));
		}
		InformationMessage = "Created " + defaultName;
	}

	private void ExecuteDiffLeft(ITabContent tab)
	{
		if (tab == null)
		{
			tab = SelectedTab;
		}
		int index = tabs.IndexOf(tab);
		int leftIndex = index - 1;
		if (leftIndex >= 0)
		{
			DiffTabs(leftIndex, index);
		}
	}

	private bool CanExecuteDiffLeft(ITabContent tab)
	{
		if (tab == null)
		{
			tab = SelectedTab;
		}
		int index = tabs.IndexOf(tab);
		int leftIndex = index - 1;
		if (leftIndex >= 0 && tabs[leftIndex] is ViewPort)
		{
			return tabs[index] is ViewPort;
		}
		return false;
	}

	private void ExecuteDiffRight(ITabContent tab)
	{
		if (tab == null)
		{
			tab = SelectedTab;
		}
		int index = tabs.IndexOf(tab);
		int rightIndex = index + 1;
		if (rightIndex < tabs.Count)
		{
			DiffTabs(index, rightIndex);
		}
	}

	private bool CanExecuteDiffRight(ITabContent tab)
	{
		if (tab == null)
		{
			tab = SelectedTab;
		}
		int index = tabs.IndexOf(tab);
		int rightIndex = index + 1;
		if (index >= 0 && rightIndex < tabs.Count && tabs[index] is ViewPort)
		{
			return tabs[rightIndex] is ViewPort;
		}
		return false;
	}

	private void DiffTabs(int left, int right)
	{
		if (!(tabs[left] is ViewPort leftViewPort))
		{
			ErrorMessage = "You can only diff data tabs!";
			return;
		}
		if (!(tabs[right] is ViewPort rightViewPort))
		{
			ErrorMessage = "You can only diff data tabs!";
			return;
		}
		leftViewPort.MaxDiffSegmentCount = maxDiffSegCount;
		leftViewPort.HideDiffPointerChanges = HideDiffPointerChanges;
		leftViewPort.Diff.Execute(rightViewPort);
	}

	public static bool TryParseBytes(string text, out byte[] results)
	{
		results = null;
		List<byte> parsed = new List<byte>();
		string[] array = text.Split(" ".ToCharArray(), StringSplitOptions.RemoveEmptyEntries);
		foreach (string token in array)
		{
			if (token.Length != 2)
			{
				return false;
			}
			if (!byte.TryParse(token, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var result))
			{
				return false;
			}
			parsed.Add(result);
		}
		results = parsed.ToArray();
		return true;
	}

	private StubCommand CreateWrapperForSelected(Func<ITabContent, ICommand> commandGetter, bool preventIfScreenBlocked = false)
	{
		StubCommand command = new StubCommand
		{
			CanExecute = (object arg) => SelectedIndex >= 0 && (commandGetter(tabs[SelectedIndex])?.CanExecute(fileSystem) ?? false),
			Execute = (object arg) =>
			{
				if (!preventIfScreenBlocked || !gotoViewModel.ControlVisible)
				{
					ITabContent tabContent = tabs[SelectedIndex];
					ICommand command2 = commandGetter(tabContent);
					if (command2 != null)
					{
						if (command2 == tabContent.Save || command2 == tabContent.SaveAs)
						{
							IViewPort viewPort = tabContent as IViewPort;
							if (viewPort != null && !string.IsNullOrEmpty(viewPort.FileName))
							{
								fileSystem.RemoveListenerForFile(viewPort.FileName, viewPort.ConsiderReload);
								using (new StubDisposable
								{
									Dispose = () =>
									{
										fileSystem.AddListenerToFile(viewPort.FileName, viewPort.ConsiderReload);
									}
								})
								{
									command2.Execute(fileSystem);
									UpdateRecentFiles(viewPort.FileName);
									return;
								}
							}
						}
						if (tabContent is ViewPort viewPort2)
						{
							viewPort2.MaxDiffSegmentCount = maxDiffSegCount;
						}
						command2.Execute(fileSystem);
					}
				}
			}
		};
		commandsToRefreshOnTabChange.Add(command);
		return command;
	}

	private StubCommand CreateWrapperForAll(Func<ITabContent, ICommand> commandGetter)
	{
		return new StubCommand
		{
			CanExecute = (object arg) => tabs.Any((ITabContent tab) => commandGetter(tab)?.CanExecute(fileSystem) ?? false),
			Execute = (object arg) =>
			{
				tabs.ToList().ForEach((ITabContent tab) =>
				{
					if (commandGetter(tab).CanExecute(fileSystem))
					{
						commandGetter(tab).Execute(fileSystem);
					}
				});
			}
		};
	}

	private void FindExecuted(string search)
	{
		if (search == null)
		{
			search = findText;
		}
		List<(IViewPort, int, int)> results = new List<(IViewPort, int, int)>();
		List<IDataModel> searchedModels = new List<IDataModel>();
		foreach (ITabContent tab in tabs)
		{
			if (!searchAllFiles && tab != SelectedTab)
			{
				continue;
			}
			IViewPort viewPort = tab as IViewPort;
			if (viewPort != null && searchedModels.All((IDataModel model) => model != viewPort.Model) && (tab == SelectedTab || !tabs.Any((ITabContent tabContent) => tabContent is IViewPort viewPort3 && viewPort3 == SelectedTab && viewPort3.Model == viewPort.Model)))
			{
				viewPort.Model?.InitializationWorkload.Wait();
				results.AddRange(from offset in viewPort.Find(search, MatchExactCase)
					select (viewPort: viewPort, start: offset.start, end: offset.end));
				searchedModels.Add(viewPort.Model);
			}
		}
		FindControlVisible = false;
		if (results.Count == 0)
		{
			if (search.Length < 4)
			{
				ErrorMessage = "Query '" + search + "' is too short. Narrow your search.";
			}
			else
			{
				ErrorMessage = "Could not find " + search + ".";
			}
			return;
		}
		recentFindResults = results.ToArray();
		findPrevious.CanExecuteChanged.Invoke(findPrevious, EventArgs.Empty);
		findNext.CanExecuteChanged.Invoke(findNext, EventArgs.Empty);
		if (results.Count == 1)
		{
			(IViewPort, int, int) tuple = results[0];
			IViewPort tab2 = tuple.Item1;
			int start = tuple.Item2;
			int end = tuple.Item3;
			SelectedIndex = tabs.IndexOf(tab2);
			tab2.Goto.Execute(start.ToString("X2"));
			if (tab2 is ViewPort viewPort2)
			{
				SearchResultsViewPort.SelectRange(viewPort2, new SelectionRange
				{
					Start = start,
					End = end
				});
			}
			return;
		}
		if (results.Count > MaximumSearchResults)
		{
			ErrorMessage = $"Found {results.Count} results: please refine your search.";
			return;
		}
		SearchResultsViewPort newTab = new SearchResultsViewPort(search);
		foreach (var (tab3, start2, end2) in results)
		{
			newTab.Add(tab3.CreateChildView(start2, end2), start2, end2);
		}
		Add(newTab);
		InformationMessage = $"Found {results.Count} matches for '{search}'.";
	}

	private void RemoveTab(object sender, EventArgs e)
	{
		ITabContent tab = (ITabContent)sender;
		if (!tabs.Contains(tab))
		{
			return;
		}
		int index = tabs.IndexOf(tab);
		if (index == SelectedIndex)
		{
			using (WorkWithoutListeningToCommandsFromCurrentTab())
			{
				tabs.Remove(tab);
				RemoveContentListeners(tab);
				if (selectedIndex == tabs.Count)
				{
					SelectedIndex = tabs.Count - 1;
				}
				try
				{
					CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, tab, index));
				}
				catch (ArgumentOutOfRangeException)
				{
					CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
				}
			}
			UpdateGotoViewModel();
		}
		else
		{
			if (index < SelectedIndex)
			{
				selectedIndex--;
			}
			RemoveContentListeners(tab);
			tabs.Remove(tab);
			CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, tab, index));
			diffLeft.RaiseCanExecuteChanged();
			diffRight.RaiseCanExecuteChanged();
		}
	}

	private void AddContentListeners(ITabContent content)
	{
		content.Closed += RemoveTab;
		content.OnError += AcceptError;
		content.OnMessage += AcceptMessage;
		content.ClearMessage += AcceptMessageClear;
		content.RequestTabChange += TabChangeRequested;
		content.RequestDelayedWork += ForwardDelayedWork;
		content.RequestCanDiff += CanDiffRequested;
		content.RequestDiff += DiffRequested;
		content.RequestCanCreatePatch += CanCreatePatch;
		content.RequestCreatePatch += CreatePatch;
		content.PropertyChanged += TabPropertyChanged;
		content.RequestRefreshGotoShortcuts += RefreshGotoShortcuts;
		if (content.Save != null)
		{
			content.Save.CanExecuteChanged += RaiseSaveAllCanExecuteChanged;
		}
		if (content is IViewPort viewPort)
		{
			viewPort.RequestCloseOtherViewports += CloseOtherViewports;
			if (!string.IsNullOrEmpty(viewPort.FileName))
			{
				fileSystem.AddListenerToFile(viewPort.FileName, viewPort.ConsiderReload);
			}
		}
	}

	private void RemoveContentListeners(ITabContent content)
	{
		content.Closed -= RemoveTab;
		content.OnError -= AcceptError;
		content.OnMessage -= AcceptMessage;
		content.ClearMessage -= AcceptMessageClear;
		content.RequestTabChange -= TabChangeRequested;
		content.RequestDelayedWork -= ForwardDelayedWork;
		content.RequestCanDiff -= CanDiffRequested;
		content.RequestDiff -= DiffRequested;
		content.RequestCanCreatePatch -= CanCreatePatch;
		content.RequestCreatePatch -= CreatePatch;
		content.PropertyChanged -= TabPropertyChanged;
		content.RequestRefreshGotoShortcuts -= RefreshGotoShortcuts;
		if (content.Save != null)
		{
			content.Save.CanExecuteChanged -= RaiseSaveAllCanExecuteChanged;
		}
		if (content is IViewPort viewPort)
		{
			viewPort.RequestCloseOtherViewports -= CloseOtherViewports;
			if (!string.IsNullOrEmpty(viewPort.FileName))
			{
				fileSystem.RemoveListenerForFile(viewPort.FileName, viewPort.ConsiderReload);
			}
		}
	}

	private void RefreshGotoShortcuts(object sender, EventArgs e)
	{
		if (SelectedTab == sender)
		{
			IReadOnlyList<GotoShortcutViewModel> collection = CreateGotoShortcuts(GotoViewModel);
			if (collection != null)
			{
				GotoViewModel.Shortcuts = new ObservableCollection<GotoShortcutViewModel>(collection);
			}
		}
	}

	private void UpdateGotoViewModel()
	{
		GotoViewModel.PropertyChanged -= GotoPropertyChanged;
		List<DocLabel> docs = new List<DocLabel>();
		if (SelectedTab is IEditableViewPort vp && vp.Model.Count >= 256 && Singletons.DocReference.TryGetValue(vp.Model.GetGameCode().Substring(0, 4), out IReadOnlyList<DocLabel> fixedDocs))
		{
			docs.AddRange(fixedDocs);
		}
		GotoViewModel = new GotoControlViewModel(SelectedTab, workDispatcher, docs, showDevMenu)
		{
			ShowAll = !FocusOnGotoShortcuts,
			Text = GotoViewModel?.Text
		};
		IReadOnlyList<GotoShortcutViewModel> collection = CreateGotoShortcuts(GotoViewModel);
		if (collection != null)
		{
			GotoViewModel.Shortcuts = new ObservableCollection<GotoShortcutViewModel>(collection);
		}
		GotoViewModel.PropertyChanged += GotoPropertyChanged;
		ShortcutClock.Attach(GotoViewModel);
		if (SelectedTab is IEditableViewPort vp2)
		{
			IDataModel model = vp2.Model;
			BaseModel bm = model as BaseModel;
			if (bm != null)
			{
				GotoControlViewModel vm = GotoViewModel;
				vp2.InitializationWorkload.ContinueWith((Task task) =>
				{
					if (vm == GotoViewModel)
					{
						vm.UpdateDocs(bm.GenerateDocumentationLabels(Singletons.ScriptLines));
					}
				});
			}
		}
		NotifyPropertyChanged("Tools");
	}

	private IReadOnlyList<GotoShortcutViewModel> CreateGotoShortcuts(GotoControlViewModel gotoViewModel)
	{
		ITabContent tab = SelectedTab;
		if (tab is MapEditorViewModel mapEditor)
		{
			tab = mapEditor.ViewPort;
		}
		if (!(tab is IEditableViewPort viewPort))
		{
			gotoViewModel.Loading = false;
			return null;
		}
		IDataModel model = viewPort.Model;
		if (model == null)
		{
			gotoViewModel.Loading = false;
			return null;
		}
		model.InitializationWorkload.ContinueWith((Task task) => Singletons.WorkDispatcher.DispatchWork(() =>
		{
			gotoViewModel.Loading = false;
		}), TaskContinuationOptions.ExecuteSynchronously);
		List<GotoShortcutViewModel> results = new List<GotoShortcutViewModel>();
		for (int i = 0; i < model.GotoShortcuts.Count; i++)
		{
			if (model.GetAddressFromAnchor(new ModelDelta(), -1, model.GotoShortcuts[i].GotoAnchor) == -134217728)
			{
				string destination = model.GotoShortcuts[i].GotoAnchor;
				List<MapInfo> matchingMaps = model.GetMatchingMaps(destination);
				if (matchingMaps.Count > 1)
				{
					matchingMaps = matchingMaps.Where((MapInfo info) => info.Name.Contains(destination)).ToList();
				}
				if (matchingMaps.Count != 1)
				{
					continue;
				}
			}
			int spriteAddress = model.GetAddressFromAnchor(new ModelDelta(), -1, model.GotoShortcuts[i].ImageAnchor);
			BaseRun run = model.GetNextRun(spriteAddress) as BaseRun;
			IPixelViewModel sprite;
			if (!model.GotoShortcuts[i].ImageAnchor.EndsWith("/"))
			{
				if (run is ISpriteRun spriteRun)
				{
					sprite = SpriteDecorator.BuildSprite(viewPort.Model, spriteRun, useTransparency: true);
				}
				else
				{
					sprite = ((!(run.CreateDataFormat(viewPort.Model, run.Start, leftEdgeHint: true, 16) is SpriteDecorator decorator)) ? null : decorator.Pixels);
				}
			}
			else
			{
				int length = model.GotoShortcuts[i].ImageAnchor.Length;
				int source = model.GetAddressFromAnchor(new ModelDelta(), -1, model.GotoShortcuts[i].ImageAnchor.Substring(0, length - 1));
				sprite = ToolTipContentVisitor.BuildContentForRun(model, source, spriteAddress, run) as IPixelViewModel;
			}
			string anchor = model.GotoShortcuts[i].GotoAnchor;
			string text = model.GotoShortcuts[i].DisplayText;
			GotoShortcutViewModel shortcut = new GotoShortcutViewModel(gotoViewModel, viewPort, sprite, anchor, text);
			ShortcutIcons.CustomizeMenuButton(model, shortcut, anchor, model.GotoShortcuts[i].ImageAnchor);
			ShortcutFallbackIcons.Attach(shortcut, anchor);
			results.Add(shortcut);
		}
		AddEditorShortcuts(gotoViewModel, viewPort, results);
		return results;
	}

	/// <summary>
	/// Top-level shortcuts for the Sound editor, the Animated Tiles editor and the Character Customization editor (they use the 'editor:' goto prefix, which ViewPort.Goto turns into opening the matching tab),
	/// plus 'OW Sprites', which jumps straight to the overworld sprite table (its sprite gallery is shown inside the table).
	/// </summary>
	private static void AddEditorShortcuts(GotoControlViewModel gotoViewModel, IEditableViewPort viewPort, List<GotoShortcutViewModel> results)
	{
		IDataModel model = viewPort.Model;
		if (SoundTab.IsSupported(model) && !results.Any((GotoShortcutViewModel shortcut) => shortcut.DisplayText == "Sound"))
		{
			AddButton(() => ShortcutIcons.PokeFlute(model), "editor:sound", "Sound");
		}
		if (model.GetTable("graphics.overworld.sprites") != null && !results.Any((GotoShortcutViewModel shortcut) => shortcut.DisplayText == "OW Sprites"))
		{
			AddButton(() => ShortcutIcons.FirstOverworldSprite(model), "graphics.overworld.sprites", "OW Sprites");
		}
		if (IntroManagerTab.IsSupported(model) && !results.Any((GotoShortcutViewModel shortcut) => shortcut.DisplayText.Replace("\n", " ") == "Intro Manager"))
		{
			AddButton(() => ShortcutIcons.BirchBag(model), "editor:intro", "Intro\nManager");
		}
		if (TilesetAnimationTab.IsSupported(model) && !results.Any((GotoShortcutViewModel shortcut) => shortcut.DisplayText == "Anim Tiles"))
		{
			AddButton(() => FindItemIcon(model, "Wailmer Pail", "Pail", "Watering"), "editor:animations", "Anim Tiles").SetAnimationSource(() => ShortcutIcons.FlowerAnimation(model));
		}
		if (CharacterCustomizationTab.IsSupported(model) && !results.Any((GotoShortcutViewModel shortcut) => shortcut.DisplayText.Replace("\n", " ") == "Character Customization"))
		{
			AddButton(() => ShortcutIcons.CharacterFront(model) ?? ShortcutIcons.BrendanStanding(model), "editor:customization", "Character\nCustomization");
		}
		GotoShortcutViewModel AddButton(Func<IPixelViewModel> picture, string anchor, string text)
		{
			GotoShortcutViewModel shortcut = new GotoShortcutViewModel(gotoViewModel, viewPort, picture, anchor, text);
			ShortcutFallbackIcons.Attach(shortcut, anchor);
			results.Add(shortcut);
			return shortcut;
		}
	}

	private static IPixelViewModel FindItemIcon(IDataModel model, params string[] nameHints)
	{
		try
		{
			ITableRun items = model.GetTable("data.items.stats");
			if (items == null)
			{
				return null;
			}
			ArrayRunElementSegment iconSegment = items.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == "icon" && segment is ArrayRunPointerSegment);
			if (iconSegment == null)
			{
				return null;
			}
			IReadOnlyList<string> names = model.GetOptions("data.items.stats");
			int offset = items.ElementContent.Until((ArrayRunElementSegment segment) => segment == iconSegment).Sum((ArrayRunElementSegment segment) => segment.Length);
			foreach (string hint in nameHints)
			{
				for (int i = 0; i < names.Count && i < items.ElementCount; i++)
				{
					if (names[i].Contains(hint, StringComparison.OrdinalIgnoreCase))
					{
						int iconAddress = model.ReadPointer(items.Start + items.ElementLength * i + offset);
						if (model.GetNextRun(iconAddress) is ISpriteRun spriteRun && spriteRun.Start == iconAddress)
						{
							return SpriteDecorator.BuildSprite(model, spriteRun, useTransparency: true);
						}
					}
				}
			}
		}
		catch (Exception)
		{
		}
		return null;
	}

	private void ForwardDelayedWork(object sender, Action e)
	{
		RequestDelayedWork?.Invoke(this, e);
	}

	private void TabPropertyChanged(object sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == "IsMetadataOnlyChange")
		{
			NotifyPropertyChanged("IsMetadataOnlyChange");
		}
		if (e.PropertyName == "FileName" && sender is IViewPort viewPort)
		{
			string oldName = ((ExtendedPropertyChangedEventArgs<string>)e).OldValue;
			if (!string.IsNullOrEmpty(oldName))
			{
				fileSystem.RemoveListenerForFile(oldName, viewPort.ConsiderReload);
			}
			if (!string.IsNullOrEmpty(viewPort.FileName))
			{
				fileSystem.AddListenerToFile(viewPort.FileName, viewPort.ConsiderReload);
			}
		}
		if (e.PropertyName == "Name")
		{
			workDispatcher.DispatchWork(runFile.RaiseCanExecuteChanged);
			if (sender == SelectedTab)
			{
				workDispatcher.DispatchWork(RefreshApplyCubeAvailability);
			}
		}
		if (!(sender is IViewPort viewPort2))
		{
			return;
		}
		if (e.PropertyName == "AutoAdjustDataWidth")
		{
			AutoAdjustDataWidth = viewPort2.AutoAdjustDataWidth;
		}
		if (e.PropertyName == "StretchData")
		{
			StretchData = viewPort2.StretchData;
		}
		if (e.PropertyName == "AllowMultipleElementsPerLine")
		{
			AllowMultipleElementsPerLine = viewPort2.AllowMultipleElementsPerLine;
		}
		if (e.PropertyName == "Base10Length")
		{
			Base10Length = viewPort2.Base10Length;
		}
		using IEnumerator<ITabContent> enumerator = GetEnumerator();
		while (enumerator.MoveNext())
		{
			ITabContent tab = enumerator.Current;
			if (tab == viewPort2 || !(tab is IViewPort viewPort3))
			{
				continue;
			}
			string[] syncedProperties = new string[5] { "Height", "AutoAdjustDataWidth", "StretchData", "AllowMultipleElementsPerLine", "Base10Length" };
			if (e.PropertyName.IsAny(syncedProperties))
			{
				RemoveContentListeners(tab);
				if (e.PropertyName == "Height")
				{
					int oldHeight = ((ExtendedPropertyChangedEventArgs<int>)e).OldValue;
					viewPort3.Height += viewPort2.Height - oldHeight;
				}
				else if (e.PropertyName == "AutoAdjustDataWidth")
				{
					viewPort3.AutoAdjustDataWidth = AutoAdjustDataWidth;
				}
				else if (e.PropertyName == "StretchData")
				{
					viewPort3.StretchData = StretchData;
				}
				else if (e.PropertyName == "AllowMultipleElementsPerLine")
				{
					viewPort3.AllowMultipleElementsPerLine = AllowMultipleElementsPerLine;
				}
				else if (e.PropertyName == "Base10Length")
				{
					viewPort3.Base10Length = Base10Length;
				}
				AddContentListeners(tab);
			}
		}
	}

	private void GotoPropertyChanged(object sender, PropertyChangedEventArgs e)
	{
		if (e.PropertyName == "ControlVisible")
		{
			if (gotoViewModel.ControlVisible)
			{
				ClearError.Execute();
				ClearMessage.Execute();
				FindControlVisible = false;
				HexConverterVisible = false;
			}
			else
			{
				MoveFocusToPrimaryContent.Raise(this);
			}
		}
		if (e.PropertyName == "ShowAll")
		{
			FocusOnGotoShortcuts = !gotoViewModel.ShowAll;
		}
	}

	private void AcceptError(object sender, string message)
	{
		if (sender is MapEditorViewModel map)
		{
			map.ViewPort.Tools?.LogTool?.LogMessages.Add("Error: " + message);
		}
		ErrorMessage = message;
	}

	private void AcceptMessage(object sender, string message)
	{
		if (sender is MapEditorViewModel map)
		{
			map.ViewPort.Tools?.LogTool?.LogMessages.Add("Message: " + message);
		}
		InformationMessage = message;
	}

	private void AcceptMessageClear(object sender, EventArgs e)
	{
		HideSearchControls.Execute();
	}

	private ObservableCollection<string> ParseRecentFiles(string recentFilesLine)
	{
		ObservableCollection<string> list = new ObservableCollection<string>();
		string[] array = recentFilesLine.Split('[')[1].Split(']')[0].Split(',');
		for (int i = 0; i < array.Length; i++)
		{
			string element = array[i].Trim(' ', '"', '\'');
			if (fileSystem.Exists(element))
			{
				list.Add(element);
			}
		}
		return list;
	}

	private string SerializeRecentFiles()
	{
		string content = string.Join(", ", RecentFiles.Select((string file) => "\"" + file + "\""));
		return "RecentFiles = [" + content + "]";
	}

	private void UpdateRecentFiles(string filename)
	{
		int index = RecentFiles.IndexOf(filename);
		switch (index)
		{
		case 0:
			return;
		default:
			RecentFiles.RemoveAt(index);
			break;
		case -1:
			break;
		}
		RecentFiles.Insert(0, filename);
		while (RecentFiles.Count > 5)
		{
			RecentFiles.RemoveAt(RecentFiles.Count - 1);
		}
		PopulateRecentFilesViewModel();
	}

	private void PopulateRecentFilesViewModel()
	{
		RecentFileViewModels.Clear();
		foreach (string file in RecentFiles)
		{
			string closureFile = file;
			RecentFileViewModels.Add(new RecentFileViewModel(file, new StubCommand
			{
				CanExecute = (object arg) => true,
				Execute = (object arg) =>
				{
					LoadedFile parameter = fileSystem.LoadFile(closureFile);
					Open.Execute(parameter);
				}
			}));
			NotifyPropertyChanged("RecentFileMenuEnabled");
		}
	}

	private void TabChangeRequested(object sender, TabChangeRequestedEventArgs args)
	{
		bool isNewTabWithSameModel = !tabs.Contains(args.NewTab) && sender is ViewPort oldViewPort && args.NewTab is ViewPort newViewPort && oldViewPort.Model == newViewPort.Model;
		if (sender == SelectedTab || isNewTabWithSameModel)
		{
			args.RequestAccepted = true;
			int index = tabs.IndexOf(args.NewTab);
			if (index == -1)
			{
				Add(args.NewTab);
			}
			else
			{
				SelectedIndex = index;
			}
		}
	}

	private void AdjustNotificationsFromCurrentTab(Action<ICommand, EventHandler> adjust)
	{
		if (selectedIndex < 0 || selectedIndex >= tabs.Count)
		{
			return;
		}
		ITabContent tab = tabs[selectedIndex];
		foreach (KeyValuePair<Func<ITabContent, ICommand>, EventHandler> kvp in forwardExecuteChangeNotifications)
		{
			Func<ITabContent, ICommand> key = kvp.Key;
			EventHandler notify = kvp.Value;
			ICommand command = key(tab);
			if (command != null)
			{
				adjust(command, notify);
			}
		}
	}

	private IDisposable WorkWithoutListeningToCommandsFromCurrentTab()
	{
		if (withinNotListeningScope)
		{
			return new StubDisposable();
		}
		withinNotListeningScope = true;
		AdjustNotificationsFromCurrentTab(remove);
		return new StubDisposable
		{
			Dispose = () =>
			{
				commandsToRefreshOnTabChange.ForEach((StubCommand command) =>
				{
					command.CanExecuteChanged.Invoke(command, EventArgs.Empty);
				});
				AdjustNotificationsFromCurrentTab(add);
				withinNotListeningScope = false;
			}
		};
		static void add(ICommand command, EventHandler notify)
		{
			command.CanExecuteChanged += notify;
		}
		static void remove(ICommand command, EventHandler notify)
		{
			command.CanExecuteChanged -= notify;
		}
	}

	private void RaiseSaveAllCanExecuteChanged(object sender, EventArgs e)
	{
		workDispatcher.BlockOnUIWork(() =>
		{
			saveAll.CanExecuteChanged.Invoke(this, e);
		});
	}

	private void ExecuteCopyAlignedAddress(IFileSystem fileSystem)
	{
		if (!(SelectedTab is ViewPort currentTab))
		{
			ErrorMessage = "Selected tab must be a ViewPort.";
			return;
		}
		List<string> addresses = new List<string>();
		foreach (ITabContent tab in tabs)
		{
			if (tab is ViewPort viewPort)
			{
				addresses.Add(viewPort.ConvertViewPointToAddress(currentTab.SelectionStart).ToString("X6"));
			}
		}
		fileSystem.CopyText = string.Join(", ", addresses);
		InformationMessage = $"Copied {addresses.Count} addresses.";
	}

	private void ExecuteCopyAnchorReference(IFileSystem fileSystem)
	{
		if (!(SelectedTab is ViewPort viewport))
		{
			ErrorMessage = "Selected tab must be a ViewPort.";
			return;
		}
		int address = viewport.ConvertViewPointToAddress(viewport.SelectionStart);
		IFormattedRun run = viewport.Model.GetNextRun(address);
		string anchor = viewport.Model.GetAnchorFromAddress(-1, address);
		if (!string.IsNullOrEmpty(anchor))
		{
			SortedSpan<int> pointerSources = run.PointerSources;
			if (pointerSources != null && pointerSources.Count != 0)
			{
				string gameCode = viewport.Model.GetGameCode();
				string addresses = ", ".Join(Singletons.GameReferenceTables.GuessSources(gameCode, run.PointerSources[0]));
				StringBuilder content = new StringBuilder();
				content.AppendLine("```");
				StringBuilder stringBuilder = content;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(8, 4, stringBuilder);
				handler.AppendFormatted(anchor);
				handler.AppendLiteral(", ");
				handler.AppendFormatted(addresses);
				handler.AppendLiteral(", ");
				handler.AppendFormatted(run.FormatString);
				handler.AppendLiteral(" // ");
				handler.AppendFormatted(gameCode);
				stringBuilder.AppendLine(ref handler);
				content.AppendLine("```");
				fileSystem.CopyText = content.ToString();
				InformationMessage = "Copied " + anchor + " reference.";
				return;
			}
		}
		ErrorMessage = "Must select a named anchor with at least one pointer.";
	}
}
