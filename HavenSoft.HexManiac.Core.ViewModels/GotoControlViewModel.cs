using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class GotoControlViewModel : ViewModelCore
{
	private readonly IEditableViewPort viewPort;

	private IReadOnlyList<DocLabel> availableDocs;

	private bool withinTextChange;

	private bool devMode;

	private bool controlVisible;

	private bool loading = true;

	private string text = string.Empty;

	private int completionIndex = -1;

	private bool showAutoCompleteOptions;

	private IReadOnlyList<AutoCompleteSelectionItem> autoCompleteOptions = new AutoCompleteSelectionItem[0];

	private bool showAll;

	private bool allowToggleShowAll = true;

	private ObservableCollection<GotoShortcutViewModel> shortcuts = new ObservableCollection<GotoShortcutViewModel>();

	public bool ControlVisible
	{
		get
		{
			return controlVisible;
		}
		set
		{
			if (TryUpdate(ref controlVisible, value, "ControlVisible") & value)
			{
				CompletionIndex = -1;
				if (CubeScripts.IsAvailable(viewPort?.Model))
				{
					RefreshOptions();
				}
			}
			if (value)
			{
				MoveFocusToGoto?.Invoke(this, EventArgs.Empty);
			}
		}
	}

	public bool Loading
	{
		get
		{
			return loading;
		}
		set
		{
			Set(ref loading, value, "Loading");
		}
	}

	public string Text
	{
		get
		{
			return text;
		}
		set
		{
			if (viewPort?.Model == null || !TryUpdate(ref text, value, "Text"))
			{
				return;
			}
			ShowAll = true;
			withinTextChange = true;
			using (new StubDisposable
			{
				Dispose = () =>
				{
					withinTextChange = false;
				}
			})
			{
				RefreshOptions();
			}
		}
	}

	public int CompletionIndex
	{
		get
		{
			return completionIndex;
		}
		set
		{
			if (value < -1)
			{
				value = autoCompleteOptions.Count - 1;
			}
			if (value >= autoCompleteOptions.Count)
			{
				value = -1;
			}
			Set(ref completionIndex, value, "CompletionIndex");
		}
	}

	public bool ShowAutoCompleteOptions
	{
		get
		{
			return showAutoCompleteOptions;
		}
		set
		{
			TryUpdate(ref showAutoCompleteOptions, value, "ShowAutoCompleteOptions");
		}
	}

	public IReadOnlyList<AutoCompleteSelectionItem> AutoCompleteOptions
	{
		get
		{
			return autoCompleteOptions;
		}
		private set
		{
			TryUpdateSequence<IReadOnlyList<AutoCompleteSelectionItem>, AutoCompleteSelectionItem>(ref autoCompleteOptions, value, "AutoCompleteOptions");
		}
	}

	public bool ShowAll
	{
		get
		{
			return showAll;
		}
		set
		{
			Set(ref showAll, value, (bool oldValue) =>
			{
				if (showAll)
				{
					MoveFocusToGoto?.Invoke(this, EventArgs.Empty);
				}
				UpdateShortcutSize();
			}, "ShowAll");
		}
	}

	public bool AllowToggleShowAll
	{
		get
		{
			return allowToggleShowAll;
		}
		set
		{
			Set(ref allowToggleShowAll, value, "AllowToggleShowAll");
		}
	}

	public ICommand MoveAutoCompleteSelectionUp { get; }

	public ICommand MoveAutoCompleteSelectionDown { get; }

	public ICommand Goto { get; }

	public ICommand ShowGoto { get; }

	public ObservableCollection<GotoShortcutViewModel> Shortcuts
	{
		get
		{
			return shortcuts;
		}
		set
		{
			shortcuts = value;
			NotifyPropertyChanged("Shortcuts");
			UpdateShortcutSize();
		}
	}

	public ObservableCollection<GotoLabelSection> PrefixSelections { get; }

	public event EventHandler MoveFocusToGoto;

	/// <summary>Raised when one of the shortcut buttons gets (or is promised) an animation, so the clock that plays them can start.</summary>
	public event EventHandler ShortcutAnimationsChanged;

	public void RefreshOptions()
	{
		UpdatePrefixSelectionsAfterTextChange();
	}

	private void UpdateShortcutSize()
	{
		foreach (GotoShortcutViewModel shortcut in shortcuts)
		{
			shortcut.SmallMode = false;
		}
	}

	internal void RaiseShortcutAnimationsChanged()
	{
		ShortcutAnimationsChanged?.Invoke(this, EventArgs.Empty);
	}

	public GotoControlViewModel(ITabContent tabContent, IWorkDispatcher dispatcher, IReadOnlyList<DocLabel> docs, bool devMode)
	{
		GotoControlViewModel gotoControlViewModel = this;
		availableDocs = docs;
		viewPort = tabContent as IEditableViewPort;
		this.devMode = devMode;
		if (tabContent is MapEditorViewModel mevm)
		{
			viewPort = mevm.ViewPort;
		}
		MoveAutoCompleteSelectionUp = new StubCommand
		{
			CanExecute = ICommandExtensions.CanAlwaysExecute,
			Execute = (object arg) =>
			{
				int num = gotoControlViewModel.CompletionIndex;
				gotoControlViewModel.CompletionIndex = num - 1;
			}
		};
		MoveAutoCompleteSelectionDown = new StubCommand
		{
			CanExecute = ICommandExtensions.CanAlwaysExecute,
			Execute = (object arg) =>
			{
				int num = gotoControlViewModel.CompletionIndex;
				gotoControlViewModel.CompletionIndex = num + 1;
			}
		};
		Goto = new StubCommand
		{
			CanExecute = (object arg) => gotoControlViewModel.viewPort?.Goto != null,
			Execute = (object arg) =>
			{
				gotoControlViewModel.viewPort.Model.InitializationWorkload.ContinueWith((Task task) => dispatcher.DispatchWork(() =>
				{
					string text = gotoControlViewModel.Text;
					int num = gotoControlViewModel.completionIndex.LimitToRange(-1, gotoControlViewModel.AutoCompleteOptions.Count - 1);
					if (num != -1)
					{
						text = gotoControlViewModel.AutoCompleteOptions[num].CompletionText;
					}
					if (arg is string)
					{
						text = (string)arg;
					}
					if (gotoControlViewModel.viewPort is ViewPort viewPort && text.StartsWith("@") && text.Contains(" ") && (text.Contains("^") || text.Contains("!")))
					{
						viewPort.Edit(text + " ");
					}
					else
					{
						gotoControlViewModel.viewPort?.Goto?.Execute(text);
					}
					gotoControlViewModel.ControlVisible = false;
					gotoControlViewModel.ShowAutoCompleteOptions = false;
				}), TaskContinuationOptions.ExecuteSynchronously);
			}
		};
		ShowGoto = new StubCommand
		{
			CanExecute = (object arg) => gotoControlViewModel.viewPort?.Goto != null && (arg is bool || arg == null),
			Execute = (object arg) =>
			{
				gotoControlViewModel.AllowToggleShowAll = false;
				gotoControlViewModel.ControlVisible = (bool)(arg ?? ((object)(!gotoControlViewModel.ControlVisible)));
			}
		};
		PrefixSelections = new ObservableCollection<GotoLabelSection>();
		UpdatePrefixSelectionsAfterTextChange();
	}

	public void UpdateDocs(IList<DocLabel> docs)
	{
		availableDocs = availableDocs.Concat(docs).ToList();
	}

	private void UpdatePrefixSelectionsAfterTextChange()
	{
		string[] previousSelections = GotoLabelSection.GetSectionSelections(PrefixSelections).ToArray();
		PrefixSelections.Clear();
		if (viewPort == null || viewPort.Model == null)
		{
			return;
		}
		GotoLabelSection section = GotoLabelSection.Build(viewPort.Model, Text, availableDocs, PrefixSelections, viewPort is ViewPort vp && vp.HasValidMapper);
		PrefixSelections.Add(AddListeners(section));
		int i;
		for (i = 0; i < previousSelections.Length && PrefixSelections.Count > i; i++)
		{
			GotoToken matchingToken = PrefixSelections[i].Tokens.FirstOrDefault((GotoToken token) => token.Content == previousSelections[i]);
			if (matchingToken == null)
			{
				break;
			}
			matchingToken.IsSelected = true;
		}
		UpdateTooltips();
		foreach (GotoShortcutViewModel shortcut in shortcuts)
		{
			shortcut.Visible = PrefixSelections.Count == 1;
		}
	}

	private void UpdatePrefixSelectionsAfterSelectionMade()
	{
		string currentSelection = string.Join(".", GotoLabelSection.GetSectionSelections(PrefixSelections));
		int address = -134217728;
		IReadOnlyList<int> matchedWords = viewPort.Model.GetMatchedWords(currentSelection);
		ShowAll = true;
		if (matchedWords.Count > 0)
		{
			viewPort?.Goto?.Execute(currentSelection);
			ControlVisible = false;
			ShowAutoCompleteOptions = false;
			DeselectLastRow();
			return;
		}
		List<MapInfo> matchedMaps = viewPort.Model.GetMatchingMaps(currentSelection);
		if ((matchedMaps.Count == 1 || matchedMaps.Any((MapInfo map) => map.Name == currentSelection)) && GotoLabelSection.Build(viewPort.Model, Text, availableDocs, PrefixSelections, viewPort is ViewPort vp1 && vp1.HasValidMapper).Tokens.Count == 0)
		{
			viewPort?.Goto?.Execute(currentSelection);
			ControlVisible = false;
			ShowAutoCompleteOptions = false;
			DeselectLastRow();
			return;
		}
		DocLabel matchingDoc = availableDocs.FirstOrDefault((DocLabel doc) => doc.Label == currentSelection);
		if (matchingDoc != null && viewPort is ViewPort vp2 && GotoLabelSection.Build(viewPort.Model, Text, availableDocs, PrefixSelections, vp2.HasValidMapper).Tokens.Count == 0)
		{
			OpenLink(matchingDoc.Url);
			ControlVisible = false;
			ShowAutoCompleteOptions = false;
			DeselectLastRow();
			return;
		}
		using (ModelCacheScope.CreateScope(viewPort.Model))
		{
			address = viewPort.Model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, currentSelection);
			if (address == -134217728)
			{
				address = GotoAliases.FindAddress(viewPort.Model, currentSelection);
			}
		}
		if (address != -134217728 && !withinTextChange)
		{
			viewPort?.Goto?.Execute(address);
			ControlVisible = false;
			ShowAutoCompleteOptions = false;
			DeselectLastRow();
		}
		else if (address != -134217728)
		{
			DeselectLastRow();
		}
		else
		{
			GotoLabelSection newSection = GotoLabelSection.Build(viewPort.Model, Text, availableDocs, PrefixSelections, viewPort is ViewPort vp3 && vp3.HasValidMapper);
			PrefixSelections.Add(AddListeners(newSection));
			foreach (GotoShortcutViewModel shortcut in shortcuts)
			{
				shortcut.Visible = PrefixSelections.Count == 1;
			}
		}
		UpdateTooltips();
	}

	private void OpenLink(string link)
	{
		NativeProcess.Start(link);
	}

	private void UpdateTooltips()
	{
		using (ModelCacheScope.CreateScope(viewPort.Model))
		{
			foreach (GotoLabelSection prefix in PrefixSelections)
			{
				string currentSelection = string.Join(".", GotoLabelSection.GetSectionSelections(PrefixSelections.Until((GotoLabelSection section) => section == prefix)));
				foreach (GotoToken token in prefix.Tokens)
				{
					string fullName = token.Content;
					if (!string.IsNullOrEmpty(currentSelection))
					{
						fullName = currentSelection + "." + token.Content;
					}
					token.UpdateHoverTip(viewPort, availableDocs, fullName);
				}
			}
		}
	}

	private void DeselectLastRow()
	{
		ShowAll = true;
		foreach (GotoToken token in PrefixSelections.Last().Tokens)
		{
			token.IsSelected = false;
		}
	}

	private GotoLabelSection AddListeners(GotoLabelSection section)
	{
		section.ClearLowerRows += (object? sender, EventArgs e) =>
		{
			int num = PrefixSelections.IndexOf(sender);
			while (num >= 0 && PrefixSelections.Count > num + 1)
			{
				PrefixSelections.RemoveAt(PrefixSelections.Count - 1);
			}
			foreach (GotoShortcutViewModel shortcut in shortcuts)
			{
				shortcut.Visible = PrefixSelections.Count == 1;
			}
		};
		section.GenerateLowerRow += (object? sender, EventArgs e) =>
		{
			UpdatePrefixSelectionsAfterSelectionMade();
		};
		return section;
	}
}
