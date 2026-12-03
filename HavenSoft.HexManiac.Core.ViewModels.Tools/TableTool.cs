using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class TableTool : ViewModelCore, IToolViewModel, INotifyPropertyChanged
{
	/// <summary>
	/// The names behind the two dropdowns at the top of the tool (section, table).
	/// Working them out means looking at every table in the ROM, and every refresh asks for them several times,
	/// so they are remembered until the data changes. That also means the dropdowns get the same list back
	/// and don't have to throw away and rebuild their items each time the cursor moves.
	/// </summary>
	private sealed class TableNames
	{
		private readonly List<string> names;

		private readonly Dictionary<string, IReadOnlyList<string>> tablesInSection = new Dictionary<string, IReadOnlyList<string>>();

		public IReadOnlyList<string> Sections { get; }

		public TableNames(List<string> names)
		{
			this.names = names;
			List<string> sections = names.Select((string name) =>
			{
				string[] array = name.Split('.');
				return (array.Length > 2) ? string.Join(".", array.Take(2)) : array[0];
			}).Distinct().ToList();
			sections.Sort();
			Sections = sections;
		}

		public IReadOnlyList<string> TablesIn(string section)
		{
			lock (tablesInSection)
			{
				if (tablesInSection.TryGetValue(section, out IReadOnlyList<string> existing))
				{
					return existing;
				}
				List<string> tableList = (from name in names
					where name.StartsWith(section + ".")
					select name.Substring(section.Length + 1)).ToList();
				tableList.Sort();
				return tablesInSection[section] = tableList;
			}
		}
	}

	private readonly IDataModel model;

	private readonly Selection selection;

	private readonly ChangeHistory<ModelDelta> history;

	private readonly ViewPort viewPort;

	private readonly IToolTrayViewModel toolTray;

	private readonly IWorkDispatcher dispatcher;

	private readonly IDelayWorkTimer loadMapUsageTimer;

	private readonly IDelayWorkTimer dataChangedTimer;

	private int selectedTableSection;

	private int selectedTableIndex;

	private string currentElementName;

	private readonly StubCommand previous;

	private readonly StubCommand next;

	private readonly StubCommand append;

	private StubCommand incrementAdd;

	private StubCommand decrementAdd;

	private int addCount = 1;

	private bool useMultiFieldFeature;

	private int address = -134217728;

	private int addressToIgnore = -134217728;

	private bool enabled;

	private bool usageOptionsOpen;

	private string fieldFilter = string.Empty;

	private bool ignoreFurtherCommands;

	public const string TrainerSlidesTable = "data.trainers.slides";

	private bool widenedForSecondaryColumn;

	private int childIndexGroup;

	private int usageChildInsertionIndex;

	private bool dataForCurrentRunChangeUpdate;

	/// <summary>
	/// What the content of the tool was built from. Building the content for a table element is the expensive part of selecting a tab (sprites, palettes, long lists of choices),
	/// so when a tab is selected again and nothing it was built from has changed, the content can stay as it is: see <see cref="P:HavenSoft.HexManiac.Core.ViewModels.Tools.TableTool.IsUpToDate" />.
	/// </summary>
	private (long edits, int address, bool spartanMode, string fieldFilter, bool useMultiFieldFeature)? builtFrom;

	private bool selfChange;

	private long usingCacheStamp = -1L;

	private readonly Dictionary<string, IReadOnlyList<IStreamRun>> streamsUsingCache = new Dictionary<string, IReadOnlyList<IStreamRun>>();

	private readonly Dictionary<string, IReadOnlyList<ArrayRun>> arraysUsingCache = new Dictionary<string, IReadOnlyList<ArrayRun>>();

	public string Name => "Table";

	public IReadOnlyList<string> TableSections => GetTableNames().Sections;

	public int SelectedTableSection
	{
		get
		{
			return selectedTableSection;
		}
		set
		{
			if (!dataForCurrentRunChangeUpdate)
			{
				Set(ref selectedTableSection, value, UpdateTableList, "SelectedTableSection");
			}
		}
	}

	public IReadOnlyList<string> TableList
	{
		get
		{
			TableNames names = GetTableNames();
			if (selectedTableSection == -1 || selectedTableSection >= names.Sections.Count)
			{
				return new string[0];
			}
			return names.TablesIn(names.Sections[selectedTableSection]);
		}
	}

	public int SelectedTableIndex
	{
		get
		{
			return selectedTableIndex;
		}
		set
		{
			if (TryUpdate(ref selectedTableIndex, value, "SelectedTableIndex") && selectedTableIndex != -1 && !dataForCurrentRunChangeUpdate)
			{
				UpdateAddressFromSectionAndSelection();
			}
		}
	}

	private IReadOnlyList<ITableRun> UnmatchedArrays
	{
		get
		{
			List<ITableRun> list = new List<ITableRun>();
			foreach (string anchor in model.Anchors)
			{
				ITableRun table = model.GetTable(anchor);
				if (table != null && (!(table is ArrayRun array) || string.IsNullOrEmpty(array.LengthFromAnchor)))
				{
					list.Add(table);
				}
			}
			return list;
		}
	}

	public string CurrentElementName
	{
		get
		{
			return currentElementName;
		}
		private set
		{
			TryUpdate(ref currentElementName, value, "CurrentElementName");
		}
	}

	public FilteringComboOptions CurrentElementSelector { get; }

	public ICommand Previous => previous;

	public ICommand Next => next;

	public ICommand Append => append;

	public ICommand IncrementAdd => StubCommand(ref incrementAdd, IncrementAddExecute, IncrementAddCanExecute);

	public ICommand DecrementAdd => StubCommand(ref decrementAdd, DecrementAddExecute, DecrementAddCanExecute);

	public int AddCount
	{
		get
		{
			return addCount;
		}
		set
		{
			value = Math.Min(Math.Max(1, value), 500);
			Set(ref addCount, value, (int arg) =>
			{
				CommandCanExecuteChanged();
			}, "AddCount");
		}
	}

	public bool UseMultiFieldFeature
	{
		get
		{
			return useMultiFieldFeature;
		}
		set
		{
			Set(ref useMultiFieldFeature, value, (bool old) =>
			{
				foreach (TableGroupViewModel group in Groups)
				{
					group.UseMultiFieldFeature = useMultiFieldFeature;
				}
				DataForCurrentRunChanged();
			}, "UseMultiFieldFeature");
		}
	}

	public ObservableCollection<IArrayElementViewModel> UsageChildren { get; }

	public ObservableCollection<TableGroupViewModel> Groups { get; }

	public int Address
	{
		get
		{
			return address;
		}
		set
		{
			if (value != addressToIgnore && TryUpdate(ref address, value, "Address"))
			{
				IFormattedRun run = model.GetNextRun(value);
				if (run.Start > value || !(run is ITableRun))
				{
					Enabled = false;
					CommandCanExecuteChanged();
				}
				else
				{
					CommandCanExecuteChanged();
					Enabled = true;
					toolTray.Schedule(DataForCurrentRunChanged);
				}
			}
		}
	}

	public bool Enabled
	{
		get
		{
			return enabled;
		}
		private set
		{
			TryUpdate(ref enabled, value, "Enabled");
		}
	}

	public bool UsageOptionsOpen
	{
		get
		{
			return usageOptionsOpen;
		}
		set
		{
			Set(ref usageOptionsOpen, value, "UsageOptionsOpen");
		}
	}

	public string FieldFilter
	{
		get
		{
			return fieldFilter;
		}
		set
		{
			Set(ref fieldFilter, value, (string oldVal) =>
			{
				ApplyFieldFilter();
			}, "FieldFilter");
		}
	}

	public double VerticalOffset { get; set; }

	public IList<IArrayElementViewModel> Children => Groups.SelectMany((TableGroupViewModel group) => group.Members).ToList();

	public bool HasUsageOptions
	{
		get
		{
			using (IEnumerator<IArrayElementViewModel> enumerator = UsageChildren.GetEnumerator())
			{
				if (enumerator.MoveNext())
				{
					if (!(enumerator.Current is MapOptionsArrayElementViewModel mapUsage))
					{
						return true;
					}
					return mapUsage.MapPreviews.Count > 0;
				}
			}
			return false;
		}
	}

	private (long edits, int address, bool spartanMode, string fieldFilter, bool useMultiFieldFeature) CurrentSignature => (edits: ModelEditStamp.Current, address: address, spartanMode: viewPort.SpartanMode, fieldFilter: fieldFilter, useMultiFieldFeature: useMultiFieldFeature);

	/// <summary>
	/// True if the content is exactly what <see cref="M:HavenSoft.HexManiac.Core.ViewModels.Tools.TableTool.DataForCurrentRunChanged" /> would build right now:
	/// the last build finished, and since then no model has been edited and the cursor, the filter and the modes are the same.
	/// A model that is still loading is never up to date, because it finds its tables in the background without going through the edit counter.
	/// </summary>
	public bool IsUpToDate
	{
		get
		{
			if (builtFrom.HasValue && model.InitializationWorkload.IsCompleted)
			{
				(long, int, bool, string, bool) value = builtFrom.Value;
				(long, int, bool, string, bool) currentSignature = CurrentSignature;
				if (value.Item1 == currentSignature.Item1 && value.Item2 == currentSignature.Item2 && value.Item3 == currentSignature.Item3 && value.Item4 == currentSignature.Item4)
				{
					return value.Item5 == currentSignature.Item5;
				}
				return false;
			}
			return false;
		}
	}

	public event EventHandler<IFormattedRun> ModelDataChanged;

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event EventHandler RequestMenuClose;

	public event EventHandler<(int originalLocation, int newLocation)> ModelDataMoved;

	private void UpdateTableList(int oldValue = 0)
	{
		NotifyPropertyChanged("TableList");
		UpdateAddressFromSectionAndSelection();
	}

	private void UpdateAddressFromSectionAndSelection(int oldValue = 0)
	{
		if (selectedTableSection != -1 && selectedTableIndex != -1)
		{
			string arrayName = TableSections[selectedTableSection];
			IReadOnlyList<string> tableList = TableList;
			if (selectedTableIndex >= tableList.Count)
			{
				TryUpdate(ref selectedTableIndex, 0, "SelectedTableIndex");
			}
			arrayName = arrayName + "." + tableList[selectedTableIndex];
			int start = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, arrayName);
			selection.GotoAddress(start);
			Address = start;
		}
	}

	private TableNames GetTableNames()
	{
		return model.CurrentCacheScope.GetOrAdd("table-tool-names", () => new TableNames(UnmatchedArrays.Select((ITableRun array) => model.GetAnchorFromAddress(-1, array.Start)).ToList()));
	}

	private void CommandCanExecuteChanged()
	{
		previous.RaiseCanExecuteChanged();
		next.RaiseCanExecuteChanged();
		append.RaiseCanExecuteChanged();
		incrementAdd.RaiseCanExecuteChanged();
		decrementAdd.RaiseCanExecuteChanged();
	}

	private void IncrementAddExecute()
	{
		AddCount++;
		CommandCanExecuteChanged();
	}

	private void DecrementAddExecute()
	{
		AddCount--;
		CommandCanExecuteChanged();
	}

	private bool IncrementAddCanExecute()
	{
		if (append.CanExecute(null))
		{
			return addCount < 500;
		}
		return false;
	}

	private bool DecrementAddCanExecute()
	{
		if (append.CanExecute(null))
		{
			return addCount > 1;
		}
		return false;
	}

	public TableTool(IDataModel model, Selection selection, ChangeHistory<ModelDelta> history, ViewPort viewPort, IToolTrayViewModel toolTray, IWorkDispatcher dispatcher)
	{
		TableTool tableTool = this;
		this.model = model;
		this.selection = selection;
		this.history = history;
		this.viewPort = viewPort;
		this.toolTray = toolTray;
		this.dispatcher = dispatcher;
		loadMapUsageTimer = dispatcher.CreateDelayTimer();
		dataChangedTimer = new ImmediateWorkTimer();
		CurrentElementSelector = new FilteringComboOptions();
		CurrentElementSelector.Bind("ModelValue", UpdateViewPortSelectionFromTableComboBoxIndex);
		Groups = new ObservableCollection<TableGroupViewModel>();
		UsageChildren = new ObservableCollection<IArrayElementViewModel>();
		previous = new StubCommand
		{
			CanExecute = (object parameter) => model.GetNextRun(tableTool.address) is ITableRun tableRun && tableRun.Start < tableTool.address,
			Execute = async (object parameter) =>
			{
				if (tableTool.ignoreFurtherCommands)
				{
					return;
				}
				using (ViewModelCore.Scope(ref tableTool.ignoreFurtherCommands, value: true, (bool value) =>
				{
					tableTool.ignoreFurtherCommands = value;
				}))
				{
					await dispatcher.WaitForRenderingAsync();
					int num = selection.Scroll.ViewPointToDataIndex(selection.SelectionStart);
					int num2 = selection.Scroll.ViewPointToDataIndex(selection.SelectionEnd);
					int start = num;
					int end = num2;
					ITableRun array = (ITableRun)model.GetNextRun(tableTool.address);
					if (array.Start <= start && start < array.Start + array.Length && array.Start <= end && end < array.Start + array.Length)
					{
						start -= array.ElementLength;
						end -= array.ElementLength;
					}
					else
					{
						start = tableTool.address - array.ElementLength;
						end = tableTool.address - 1;
					}
					selection.SelectionStart = selection.Scroll.DataIndexToViewPoint(start);
					selection.SelectionEnd = selection.Scroll.DataIndexToViewPoint(end);
				}
			}
		};
		next = new StubCommand
		{
			CanExecute = (object parameter) => model.GetNextRun(tableTool.address) is ITableRun tableRun && tableRun.Start + tableRun.Length > tableTool.address + tableRun.ElementLength,
			Execute = async (object parameter) =>
			{
				if (tableTool.ignoreFurtherCommands)
				{
					return;
				}
				using (ViewModelCore.Scope(ref tableTool.ignoreFurtherCommands, value: true, (bool value) =>
				{
					tableTool.ignoreFurtherCommands = value;
				}))
				{
					await dispatcher.WaitForRenderingAsync();
					int num = selection.Scroll.ViewPointToDataIndex(selection.SelectionStart);
					int num2 = selection.Scroll.ViewPointToDataIndex(selection.SelectionEnd);
					int start = num;
					int end = num2;
					ITableRun array = (ITableRun)model.GetNextRun(tableTool.address);
					if (array.Start <= start && start < array.Start + array.Length && array.Start <= end && end < array.Start + array.Length)
					{
						start += array.ElementLength;
						end += array.ElementLength;
					}
					else
					{
						start = tableTool.address + array.ElementLength;
						end = tableTool.address + array.ElementLength * 2 - 1;
					}
					selection.SelectionStart = selection.Scroll.DataIndexToViewPoint(start);
					selection.SelectionEnd = selection.Scroll.DataIndexToViewPoint(end);
				}
			}
		};
		append = new StubCommand
		{
			CanExecute = (object parameter) =>
			{
				if (!(model.GetNextRun(tableTool.address) is ITableRun { CanAppend: not false } tableRun))
				{
					return false;
				}
				return (tableRun is TableStreamRun { AllowsZeroElements: not false } && tableTool.address == tableRun.Start + tableRun.ElementLength * tableRun.ElementCount) || tableTool.address == tableRun.Start + tableRun.ElementLength * (tableRun.ElementCount - 1);
			},
			Execute = (object parameter) =>
			{
				using (ModelCacheScope.CreateScope(model))
				{
					ITableRun table = (ITableRun)model.GetNextRun(tableTool.address);
					ITableRun tableRun = table;
					int dataOffset = viewPort.DataOffset;
					ErrorInfo errorInfo = model.CompleteArrayExtension(viewPort.CurrentChange, tableTool.addCount, ref table);
					if (table != null)
					{
						if (table.Start != tableRun.Start)
						{
							tableTool.ModelDataMoved?.Invoke(tableTool, (tableRun.Start, table.Start));
							viewPort.Goto.Execute(table.Start + (dataOffset - tableRun.Start));
							selection.SelectionStart = viewPort.ConvertAddressToViewPoint(table.Start + table.Length - table.ElementLength);
						}
						if (errorInfo.HasError && !errorInfo.IsWarning)
						{
							tableTool.OnError?.Invoke(tableTool, errorInfo.ErrorMessage);
						}
						else
						{
							if (errorInfo.IsWarning)
							{
								tableTool.OnMessage?.Invoke(tableTool, errorInfo.ErrorMessage);
							}
							tableTool.ModelDataChanged?.Invoke(tableTool, table);
							selection.SelectionStart = selection.Scroll.DataIndexToViewPoint(table.Start + table.Length - table.ElementLength);
							selection.SelectionEnd = selection.Scroll.DataIndexToViewPoint(selection.Scroll.ViewPointToDataIndex(selection.SelectionStart) + table.ElementLength - 1);
						}
					}
					else
					{
						tableTool.append.RaiseCanExecuteChanged();
					}
					viewPort.Refresh();
					tableTool.RequestMenuClose?.Invoke(tableTool, EventArgs.Empty);
					_ = model is PokemonModel;
				}
				tableTool.AddCount = 1;
			}
		};
		CurrentElementName = "The Table tool only works if your cursor is on table data.";
	}

	/// <summary>
	/// The overworld sprites get one more column to the right of their fields: the field effects and the reflection palettes (see <see cref="T:HavenSoft.HexManiac.Core.ViewModels.Tools.OverworldSecondaryElementViewModel" />).
	/// The tool panel grows to make room for it the first time, if it is narrower than three columns need; the panel can be made narrower again by hand, and then it stays that way.
	/// </summary>
	private void AddOverworldSecondaryColumn()
	{
		while (Groups.Count <= childIndexGroup)
		{
			AddGroup();
		}
		AddChild(new OverworldSecondaryElementViewModel(viewPort));
		Groups[childIndexGroup].Close();
		childIndexGroup++;
		if (!widenedForSecondaryColumn)
		{
			widenedForSecondaryColumn = true;
			viewPort.EnsureToolPanelWidth(1000.0);
		}
	}

	/// <summary>Switches the secondary overworld panel next to the overworld sprites to another section.</summary>
	public void ShowSecondarySection(OverworldSecondarySection section)
	{
		foreach (OverworldSecondaryElementViewModel item in Children.OfType<OverworldSecondaryElementViewModel>())
		{
			item.Show(section);
		}
	}

	private void AddGroup()
	{
		Groups.Add(new TableGroupViewModel(viewPort)
		{
			ForwardModelChanged = (IStreamArrayElementViewModel element) =>
			{
				element.DataChanged += ForwardModelChanged;
			},
			ForwardModelDataMoved = (IStreamArrayElementViewModel element) =>
			{
				element.DataMoved += ForwardModelDataMoved;
			}
		});
	}

	private void AddChild(IArrayElementViewModel child)
	{
		if (child != null)
		{
			while (Groups.Count <= childIndexGroup)
			{
				AddGroup();
			}
			Groups[childIndexGroup].Add(child);
		}
	}

	private void MoveToNextGroup()
	{
		Groups[childIndexGroup].Close();
		childIndexGroup++;
		if (Groups.Count > childIndexGroup)
		{
			Groups[childIndexGroup].Open();
		}
	}

	private void AddUsageChild(IArrayElementViewModel child)
	{
		if (usageChildInsertionIndex == UsageChildren.Count)
		{
			UsageChildren.Add(child);
		}
		else if (!UsageChildren[usageChildInsertionIndex].TryCopy(child))
		{
			UsageChildren[usageChildInsertionIndex] = child;
		}
		usageChildInsertionIndex++;
	}

	public void DataForCurrentRunChanged()
	{
		foreach (TableGroupViewModel group in Groups)
		{
			foreach (IArrayElementViewModel member in group.Members)
			{
				if ((member is ComboBoxArrayElementViewModel box && box.FilteringComboOptions.DropDownIsOpen) || member is TableRowsStreamElementViewModel { IsDropDownOpen: not false })
				{
					return;
				}
			}
		}
		dataChangedTimer.DelayCall(TimeSpan.FromSeconds(0.6), DataForCurrentRunChangedCore);
	}

	/// <summary>The same as <see cref="M:HavenSoft.HexManiac.Core.ViewModels.Tools.TableTool.DataForCurrentRunChanged" />, but does nothing if the content is already <see cref="P:HavenSoft.HexManiac.Core.ViewModels.Tools.TableTool.IsUpToDate" />.</summary>
	public void DataForCurrentRunChangedIfNeeded()
	{
		if (!IsUpToDate)
		{
			DataForCurrentRunChanged();
		}
	}

	private void DataForCurrentRunChangedCore()
	{
		builtFrom = null;
		DataForCurrentRunChangedBuild();
		if (model.InitializationWorkload.IsCompleted)
		{
			builtFrom = CurrentSignature;
		}
	}

	private void DataForCurrentRunChangedBuild()
	{
		foreach (TableGroupViewModel group2 in Groups)
		{
			foreach (IArrayElementViewModel member in group2.Members)
			{
				ClearHandlers(member);
			}
		}
		foreach (IArrayElementViewModel child in UsageChildren)
		{
			ClearHandlers(child);
		}
		foreach (TableGroupViewModel group3 in Groups)
		{
			group3.Open();
		}
		childIndexGroup = 0;
		usageChildInsertionIndex = 0;
		if (!(model.GetNextRun(Address) is ITableRun array) || array.Start > Address)
		{
			CurrentElementName = "The Table tool only works if your cursor is on table data.";
			Groups.Clear();
			UsageChildren.Clear();
			using (ViewModelCore.Scope(ref dataForCurrentRunChangeUpdate, value: true, (bool val) =>
			{
				dataForCurrentRunChangeUpdate = val;
			}))
			{
				NotifyPropertyChanged("TableSections");
			}
			NotifyPropertyChanged("HasUsageOptions");
			return;
		}
		dataForCurrentRunChangeUpdate = true;
		string basename = model.GetAnchorFromAddress(-1, array.Start);
		bool hasAnchorName = !string.IsNullOrEmpty(basename);
		string[] anchorParts = basename.Split('.');
		NotifyPropertyChanged("TableSections");
		if (anchorParts.Length == 1)
		{
			TryUpdate(ref selectedTableSection, TableSections.IndexOf(anchorParts[0]), "SelectedTableSection");
			NotifyPropertyChanged("TableList");
		}
		else if (anchorParts.Length == 2)
		{
			TryUpdate(ref selectedTableSection, TableSections.IndexOf(anchorParts[0]), "SelectedTableSection");
			NotifyPropertyChanged("TableList");
			TryUpdate(ref selectedTableIndex, TableList.IndexOf(anchorParts[1]), "SelectedTableSection");
		}
		else
		{
			TryUpdate(ref selectedTableSection, TableSections.IndexOf(anchorParts[0] + "." + anchorParts[1]), "SelectedTableSection");
			NotifyPropertyChanged("TableList");
			TryUpdate(ref selectedTableIndex, TableList.IndexOf(string.Join(".", anchorParts.Skip(2))), "SelectedTableIndex");
		}
		dataForCurrentRunChangeUpdate = false;
		if (string.IsNullOrEmpty(basename))
		{
			basename = array.Start.ToString("X6");
		}
		int index = (Address - array.Start) / array.ElementLength;
		if (0 <= index && index < array.ElementCount)
		{
			CurrentElementName = $"{basename}/{index}";
			UpdateCurrentElementSelector(array, index);
			TableGroupViewModel streamGroup = null;
			bool showsOverworldSprites = false;
			int elementOffset = array.Start + array.ElementLength * index;
			if (!(array is ArrayRun arrayRun))
			{
				if (Groups.Count == 2)
				{
					streamGroup = Groups[1];
					streamGroup.GroupName = "Other";
					streamGroup.Open();
				}
				else
				{
					streamGroup = new TableGroupViewModel(viewPort)
					{
						ForwardModelChanged = (IStreamArrayElementViewModel element) =>
						{
							element.DataChanged += ForwardModelChanged;
						},
						ForwardModelDataMoved = (IStreamArrayElementViewModel element) =>
						{
							element.DataMoved += ForwardModelDataMoved;
						}
					};
					streamGroup.Open();
				}
				SplitterArrayElementViewModel header = new SplitterArrayElementViewModel(viewPort, basename, elementOffset);
				AddChild(header);
				Groups[childIndexGroup].AddChildrenFromTable(viewPort, selection, array, index, header, streamGroup);
				MoveToNextGroup();
				Groups[0].GroupName = basename;
			}
			else
			{
				index -= arrayRun.ParentOffset.BeginningMargin;
				string originalTableName = basename;
				if (!string.IsNullOrEmpty(arrayRun.LengthFromAnchor) && model.GetMatchedWords(arrayRun.LengthFromAnchor).Count == 0)
				{
					basename = arrayRun.LengthFromAnchor;
				}
				IReadOnlyList<TableGroup> groups = new TableGroup[1]
				{
					new TableGroup("Other", new string[1] { originalTableName })
				};
				if (!viewPort.SpartanMode)
				{
					groups = model.GetTableGroups(basename) ?? groups;
				}
				if (groups.Count == 1)
				{
					if (Groups.Count == 2)
					{
						streamGroup = Groups[1];
						streamGroup.GroupName = "Other";
						streamGroup.Open();
					}
					else
					{
						streamGroup = new TableGroupViewModel(viewPort)
						{
							ForwardModelChanged = (IStreamArrayElementViewModel element) =>
							{
								element.DataChanged += ForwardModelChanged;
							},
							ForwardModelDataMoved = (IStreamArrayElementViewModel element) =>
							{
								element.DataMoved += ForwardModelDataMoved;
							}
						};
						streamGroup.Open();
					}
				}
				foreach (TableGroup group in groups)
				{
					while (Groups.Count <= childIndexGroup)
					{
						AddGroup();
					}
					TableGroupViewModel helperGroup = streamGroup ?? Groups[childIndexGroup];
					foreach (string table in group.Tables)
					{
						TableGroupMember member2 = TableGroupMember.Parse(table);
						string tableName = member2.TableName;
						int partition = member2.Partition;
						string tableName2 = tableName;
						int partition2 = partition;
						int currentArrayStart = model.GetAddressFromAnchor(new ModelDelta(), -1, tableName2);
						if (!(model.GetNextRun(currentArrayStart) is ArrayRun currentArray))
						{
							continue;
						}
						int currentIndex = index + currentArray.ParentOffset.BeginningMargin;
						if (currentIndex < 0 || currentIndex >= currentArray.ElementCount)
						{
							continue;
						}
						elementOffset = currentArray.Start + currentArray.ElementLength * currentIndex;
						SplitterArrayElementViewModel header2 = new SplitterArrayElementViewModel(viewPort, tableName2, elementOffset);
						AddChild(header2);
						Groups[childIndexGroup].AddChildrenFromTable(viewPort, selection, currentArray, currentIndex, header2, helperGroup, partition2, member2.Fields);
						if (tableName2 == "graphics.overworld.sprites")
						{
							AddChild(new SpriteGalleryElementViewModel(viewPort, currentIndex));
							showsOverworldSprites = true;
						}
						if (FieldEffects.IsFieldEffectTable(tableName2))
						{
							AddChild(new FieldEffectElementViewModel(viewPort, currentIndex));
						}
						if (!(tableName2 == "data.trainers.stats") || !(member2.HasFieldList ? member2.ShowsField("name") : (partition2 == 2)))
						{
							continue;
						}
						ITableRun slides = model.GetTable("data.trainers.slides");
						if (slides != null && currentIndex < slides.ElementCount)
						{
							int slideIndex = currentIndex;
							AddChild(new ButtonArrayElementViewModel("Battle messages…", "Edit what this trainer says during battle (first turn, last Pokémon, low HP, ...)", () =>
							{
								viewPort.Goto.Execute($"{"data.trainers.slides"}/{slideIndex}");
							}));
						}
					}
					while (Groups.Count <= childIndexGroup)
					{
						AddGroup();
					}
					Groups[childIndexGroup].GroupName = group.GroupName;
					MoveToNextGroup();
				}
			}
			if (Groups.Count == 1)
			{
				streamGroup.Close();
				Groups.Add(streamGroup);
				childIndexGroup++;
			}
			else if (streamGroup != null)
			{
				while (Groups.Count <= childIndexGroup)
				{
					AddGroup();
				}
				streamGroup.Close();
				if (Groups[childIndexGroup] != streamGroup)
				{
					Groups[childIndexGroup] = streamGroup;
				}
				childIndexGroup++;
			}
			if (showsOverworldSprites && OverworldSecondaryElementViewModel.IsSupported(model))
			{
				AddOverworldSecondaryColumn();
			}
			if (!(array is ArrayRun) && streamGroup != null)
			{
				streamGroup.GroupName = NameForStreamGroup(streamGroup);
			}
			if (hasAnchorName || basename != array.Start.ToString("X6"))
			{
				AddChildrenFromStreams(array, basename, index);
			}
		}
		while (Groups.Count > childIndexGroup)
		{
			Groups.RemoveAt(Groups.Count - 1);
		}
		while (UsageChildren.Count > usageChildInsertionIndex)
		{
			UsageChildren.RemoveAt(UsageChildren.Count - 1);
		}
		foreach (TableGroupViewModel group4 in Groups)
		{
			foreach (IArrayElementViewModel member3 in group4.Members)
			{
				AddHandlers(member3);
			}
		}
		foreach (IArrayElementViewModel child2 in UsageChildren)
		{
			AddHandlers(child2);
		}
		AddDummyGroup();
		int paletteIndex = Children.Where((IArrayElementViewModel arrayElementViewModel) => arrayElementViewModel is SpriteElementViewModel).Select((IArrayElementViewModel c) =>
		{
			SpriteElementViewModel spriteElementViewModel = (SpriteElementViewModel)c;
			return (spriteElementViewModel.CurrentPalette <= spriteElementViewModel.MaxPalette) ? spriteElementViewModel.CurrentPalette : 0;
		}).Concat(1.Range())
			.Max();
		foreach (IArrayElementViewModel child3 in Children)
		{
			if (child3 is SpriteElementViewModel sevm)
			{
				sevm.CurrentPalette = paletteIndex;
				sevm.UpdateTiles();
			}
			if (child3 is SplitterArrayElementViewModel splitter)
			{
				splitter.UpdateCollapsed(fieldFilter);
			}
		}
		foreach (IArrayElementViewModel child4 in Children)
		{
			if (child4 is PokemonAnimationPreviewViewModel preview)
			{
				preview.UpdateNow();
			}
		}
		foreach (TableGroupViewModel group5 in Groups)
		{
			_ = group5;
		}
		NotifyPropertyChanged("HasUsageOptions");
		NotifyPropertyChanged("Children");
	}

	/// <summary>
	/// An embedded table (one found through a pointer, like a wild encounter list) is titled with its address on the left,
	/// so the group of linked data on the right gets a title as well: the name of the field it came from, if there is just one.
	/// </summary>
	private static string NameForStreamGroup(TableGroupViewModel group)
	{
		List<StreamElementViewModel> streams = (from stream in @group.Members.OfType<StreamElementViewModel>()
			where stream.Parent != null
			select stream).ToList();
		if (streams.Count != 1)
		{
			return "Other";
		}
		return streams[0].ParentName;
	}

	private void AddHandlers(IArrayElementViewModel member)
	{
		member.DataChanged += ForwardModelChanged;
		member.DataSelected += HandleDataSelected;
	}

	private void ClearHandlers(IArrayElementViewModel member)
	{
		member.DataChanged -= ForwardModelChanged;
		member.DataSelected -= HandleDataSelected;
	}

	private void UpdateCurrentElementSelector(ITableRun array, int index)
	{
		SetupFromModel(array.Start + array.ElementLength * index);
	}

	private void SetupFromModel(int address)
	{
		if (!(model.GetNextRun(address) is ITableRun tableRun))
		{
			return;
		}
		ArrayOffset offset = tableRun.ConvertByteOffsetToArrayOffset(address);
		List<string> allOptions = tableRun.ElementNames?.ToList();
		if (allOptions == null)
		{
			allOptions = (from num in tableRun.ElementCount.Range()
				select num.ToString()).ToList();
		}
		while (allOptions.Count < tableRun.ElementCount)
		{
			allOptions.Add(allOptions.Count.ToString());
		}
		int selectedIndex = offset.ElementIndex;
		List<ComboOption> options = new List<ComboOption>();
		for (int i = 0; i < allOptions.Count; i++)
		{
			options.Add(new ComboOption(allOptions[i], i));
		}
		using (ViewModelCore.Scope(ref selfChange, value: true, (bool old) =>
		{
			selfChange = old;
		}))
		{
			CurrentElementSelector.Update(options, selectedIndex);
		}
	}

	/// <summary>
	/// This extra group is added just to make the single tables look right in the table tool.
	/// </summary>
	private void AddDummyGroup()
	{
		if (Groups.Count <= 1)
		{
			AddGroup();
		}
	}

	private void UpdateViewPortSelectionFromTableComboBoxIndex(object sender = null, EventArgs e = null)
	{
		if (!selfChange && !CurrentElementSelector.DropDownIsOpen)
		{
			ITableRun array = (ITableRun)model.GetNextRun(Address);
			int address = array.Start + array.ElementLength * CurrentElementSelector.SelectedIndex;
			selection.SelectionStart = selection.Scroll.DataIndexToViewPoint(address);
			selection.SelectionEnd = selection.Scroll.DataIndexToViewPoint(address + array.ElementLength - 1);
		}
	}

	private bool UsingCacheIsValid()
	{
		long stamp = ModelEditStamp.RunsCurrent;
		if (!model.InitializationWorkload.IsCompleted)
		{
			return false;
		}
		if (usingCacheStamp != stamp)
		{
			streamsUsingCache.Clear();
			arraysUsingCache.Clear();
			usingCacheStamp = stamp;
		}
		return true;
	}

	private IReadOnlyList<IStreamRun> StreamsUsing(string basename)
	{
		bool useCache = UsingCacheIsValid();
		if (useCache && streamsUsingCache.TryGetValue(basename, out IReadOnlyList<IStreamRun> cached))
		{
			return cached;
		}
		IReadOnlyList<IStreamRun> result = model.CurrentCacheScope.GetOrAdd("table-tool-streams-using:" + basename, (Func<IReadOnlyList<IStreamRun>>)(() => model.Streams.Where((IStreamRun stream) => stream.DependsOn(basename)).ToList()));
		if (useCache)
		{
			streamsUsingCache[basename] = result;
		}
		return result;
	}

	private IReadOnlyList<ArrayRun> ArraysUsing(string basename)
	{
		bool useCache = UsingCacheIsValid();
		if (useCache && arraysUsingCache.TryGetValue(basename, out IReadOnlyList<ArrayRun> cached))
		{
			return cached;
		}
		IReadOnlyList<ArrayRun> result = model.CurrentCacheScope.GetOrAdd("table-tool-arrays-using:" + basename, (Func<IReadOnlyList<ArrayRun>>)(() => model.Arrays.Where((ArrayRun table) => table.DependsOn(basename)).ToList()));
		if (useCache)
		{
			arraysUsingCache[basename] = result;
		}
		return result;
	}

	private void AddChildrenFromStreams(ITableRun array, string basename, int index)
	{
		List<(int, int)> plmResults = new List<(int, int)>();
		List<(int, int)> eggResults = new List<(int, int)>();
		List<int> trainerResults = new List<int>();
		List<(int, int)> streamResults = new List<(int, int)>();
		foreach (IStreamRun item in StreamsUsing(basename))
		{
			if (item is PLMRun plmRun)
			{
				plmResults.AddRange(plmRun.Search(index));
			}
			if (item is EggMoveRun eggRun)
			{
				eggResults.AddRange(eggRun.Search(basename, index));
			}
			if (item is ITrainerTeamRun trainerRun)
			{
				trainerResults.AddRange(trainerRun.Search(basename, index));
			}
			if (item is TableStreamRun streamRun)
			{
				streamResults.AddRange(streamRun.Search(basename, index));
			}
		}
		int parentOffset = ((array is ArrayRun arrayRun) ? arrayRun.ParentOffset.BeginningMargin : 0);
		string elementName = ((array.ElementNames.Count > index + parentOffset && index + parentOffset >= 0) ? array.ElementNames[index + parentOffset] : ("Element " + index));
		if (trainerResults.Count > 0)
		{
			List<(int result, int)> selections = trainerResults.Select((int result) => (result: result, result + 1)).ToList();
			ITableRun trainerTable = model.GetTable("data.trainers.stats");
			List<(int, int)> trainerAddresses = ((trainerTable != null) ? selections.Select(((int result, int) s) =>
			{
				int? num = model.GetNextRun(s.result).PointerSources?.FirstOrDefault();
				if (num.HasValue)
				{
					int valueOrDefault = num.GetValueOrDefault();
					int elementIndex = trainerTable.ConvertByteOffsetToArrayOffset(valueOrDefault).ElementIndex;
					return (trainerTable.Start + trainerTable.ElementLength * elementIndex, trainerTable.Start + trainerTable.ElementLength * (elementIndex + 1) - 1);
				}
				return ((int, int))s;
			}).ToList() : null);
			AddUsageChild(new ButtonArrayElementViewModel("trainer teams", () =>
			{
				UsageOptionsOpen = false;
				viewPort.OpenSearchResultsTab(elementName + " within data.trainers.stats", selections, trainerAddresses);
			}));
		}
		if (plmResults.Count > 0)
		{
			AddUsageChild(new ButtonArrayElementViewModel("level-up moves", () =>
			{
				UsageOptionsOpen = false;
				viewPort.OpenSearchResultsTab(elementName + " within data.pokemon.moves.levelup", plmResults);
			}));
		}
		if (eggResults.Count > 0)
		{
			AddUsageChild(new ButtonArrayElementViewModel("egg moves", () =>
			{
				UsageOptionsOpen = false;
				viewPort.OpenSearchResultsTab(elementName + " within data.pokemon.moves.egg", eggResults);
			}));
		}
		foreach (ArrayRun table in ArraysUsing(basename))
		{
			List<(int, int)> results = new List<(int, int)>(table.Search(model, basename, index));
			if (results.Count != 0)
			{
				string name = model.GetAnchorFromAddress(-1, table.Start);
				AddUsageChild(new ButtonArrayElementViewModel(name, name, () =>
				{
					UsageOptionsOpen = false;
					viewPort.OpenSearchResultsTab(elementName + " within " + name, results);
				}));
			}
		}
		if (streamResults.Count > 0)
		{
			AddUsageChild(new ButtonArrayElementViewModel("other streams", () =>
			{
				UsageOptionsOpen = false;
				viewPort.OpenSearchResultsTab(elementName + " within streams", streamResults);
			}));
		}
		if (viewPort.Tools.CodeTool.ScriptParser.DependsOn(basename).Any())
		{
			AddUsageChild(new ButtonArrayElementViewModel("scripts", () =>
			{
				List<(int, int)> list = new List<(int, int)>(FindXseScriptUses(basename, index));
				if (list.Count == 0)
				{
					OnMessage?.Invoke(this, "No matches were found.");
				}
				else
				{
					UsageOptionsOpen = false;
					viewPort.Tools.SelectedTool = viewPort.Tools.CodeTool;
					viewPort.Tools.CodeTool.Mode = CodeMode.Script;
					viewPort.OpenSearchResultsTab(elementName + " within scripts", list);
					viewPort.Tools.SelectedTool = viewPort.Tools.CodeTool;
					viewPort.Tools.CodeTool.Mode = CodeMode.Script;
				}
			}));
		}
		if ((basename == "graphics.overworld.sprites" || basename == "data.items.stats" || basename == "data.maps.names" || viewPort.Tools.CodeTool.ScriptParser.DependsOn(basename).Any()) && viewPort.MapEditor != null && viewPort.MapEditor.IsValidState && !viewPort.SpartanMode)
		{
			MapOptionsArrayElementViewModel mapOptions = new MapOptionsArrayElementViewModel(dispatcher, loadMapUsageTimer, viewPort.MapEditor, basename, index);
			mapOptions.MapPreviews.CollectionChanged += (object? sender, NotifyCollectionChangedEventArgs e) =>
			{
				NotifyPropertyChanged("HasUsageOptions");
			};
			AddUsageChild(mapOptions);
		}
	}

	public IEnumerable<(int, int)> FindXseScriptUses(string basename, int index)
	{
		ScriptParser parser = viewPort.Tools.CodeTool.ScriptParser;
		List<IScriptLine> list = parser.DependsOn(basename).ToList();
		List<byte> filter = new List<byte>();
		foreach (IScriptLine line in list)
		{
			if (line is MacroScriptLine macro && macro.Args[0] is SilentMatchArg silent)
			{
				filter.Add(silent.ExpectedValue);
			}
			if (line is ScriptLine)
			{
				filter.Add(line.LineCode[0]);
			}
		}
		foreach (ScriptSpot spot in Flags.GetAllScriptSpots(model, parser, Flags.GetAllTopLevelScripts(model), filter.ToArray()))
		{
			int check = spot.Address + spot.Line.LineCode.Count;
			foreach (IScriptArg arg in spot.Line.Args)
			{
				int length = arg.Length(model, check);
				if (arg.EnumTableName == basename && model.ReadMultiByteValue(check, length) == index)
				{
					yield return (spot.Address, check + length - 1);
				}
				check += length;
			}
		}
	}

	private void ApplyFieldFilter()
	{
		foreach (IArrayElementViewModel child in Children)
		{
			if (child is SplitterArrayElementViewModel splitter)
			{
				splitter.UpdateCollapsed(fieldFilter);
			}
		}
	}

	private void ForwardModelChanged(object sender, EventArgs e)
	{
		ModelDataChanged?.Invoke(this, model.GetNextRun(Address));
	}

	private void ForwardModelDataMoved(object sender, (int originalStart, int newStart) e)
	{
		ModelDataMoved?.Invoke(this, e);
	}

	private void HandleDataSelected(object sender, EventArgs e)
	{
		if (sender is IArrayElementViewModel vm)
		{
			if (vm is FieldArrayElementViewModel field)
			{
				GotoFromField(field.Start);
			}
			if (vm is ComboBoxArrayElementViewModel combo)
			{
				GotoFromField(combo.Start);
			}
			if (vm is TupleArrayElementViewModel tuple)
			{
				GotoFromField(tuple.Children[0].Start);
			}
		}
	}

	/// <summary>
	/// Clicking a field moves the cursor of the main view to it. When the field belongs to a struct that this content shows through a pointer (the picture data of an overworld sprite),
	/// the cursor would then be in another table, and the tool would turn into the tool of that struct: the field being clicked would be replaced before anything could be typed into it.
	/// The content stays as it is instead.
	/// </summary>
	private void GotoFromField(int fieldStart)
	{
		IFormattedRun current = model.GetNextRun(address);
		IFormattedRun target = model.GetNextRun(fieldStart);
		if (current is ITableRun && target is ITableRun targetTable && current.Start != target.Start && target.Start <= fieldStart)
		{
			addressToIgnore = target.Start + targetTable.ElementLength * targetTable.ConvertByteOffsetToArrayOffset(fieldStart).ElementIndex;
		}
		try
		{
			viewPort.Goto.Execute(fieldStart);
		}
		finally
		{
			addressToIgnore = -134217728;
		}
	}
}
