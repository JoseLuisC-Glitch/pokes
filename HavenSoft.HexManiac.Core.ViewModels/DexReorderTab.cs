using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class DexReorderTab : ViewModelCore, ITabContent, INotifyPropertyChanged
{
	private readonly IFileSystem fs;

	private readonly ChangeHistory<ModelDelta> history;

	private readonly IDataModel model;

	private readonly string dexOrder;

	private readonly string dexInfo;

	private readonly bool isNational;

	private readonly bool isExpansion;

	private readonly StubCommand undo;

	private readonly StubCommand redo;

	private string filter = string.Empty;

	private double spriteScale = 1.0;

	private int selectionStart;

	private int selectionEnd;

	public ObservableCollection<SortablePokemon> Elements { get; } = new ObservableCollection<SortablePokemon>();

	public string Name => "Adjust Dex Order";

	public string FullFileName { get; }

	public bool SpartanMode { get; set; }

	public IDataModel Model => model;

	public string Filter
	{
		get
		{
			return filter;
		}
		set
		{
			if (!TryUpdate(ref filter, value, "Filter"))
			{
				return;
			}
			foreach (SortablePokemon element in Elements)
			{
				element.MatchToFilter(filter);
			}
		}
	}

	public bool IsMetadataOnlyChange => false;

	public ICommand Save { get; }

	public ICommand SaveAs { get; }

	public ICommand ExportBackup { get; } = new StubCommand();

	public ICommand Undo => undo;

	public ICommand Redo => redo;

	public ICommand Copy { get; } = new StubCommand();

	public ICommand DeepCopy { get; } = new StubCommand();

	public ICommand Diff => null;

	public ICommand DiffLeft => null;

	public ICommand DiffRight => null;

	public ICommand Clear { get; } = new StubCommand();

	public ICommand SelectAll { get; } = new StubCommand();

	public ICommand Goto { get; } = new StubCommand();

	public ICommand ResetAlignment { get; } = new StubCommand();

	public ICommand Back { get; } = new StubCommand();

	public ICommand Forward { get; } = new StubCommand();

	public ICommand Close { get; }

	public bool CanDuplicate => false;

	public bool CanIpsPatchRight => false;

	public bool CanUpsPatchRight => false;

	public double SpriteScale
	{
		get
		{
			return spriteScale;
		}
		set
		{
			Set(ref spriteScale, value.LimitToRange(0.25, 4.0), (double old) =>
			{
				foreach (SortablePokemon element in Elements)
				{
					element.SpriteScale = SpriteScale;
				}
			}, "SpriteScale");
		}
	}

	public int SelectionStart
	{
		get
		{
			return selectionStart;
		}
		set
		{
			int num = Math.Min(selectionStart, selectionEnd);
			int last = Math.Max(selectionStart, selectionEnd);
			if ((num > value || value > last) && TryUpdate(ref selectionStart, value, "SelectionStart"))
			{
				SelectionEnd = selectionStart;
			}
		}
	}

	public int SelectionEnd
	{
		get
		{
			return selectionEnd;
		}
		set
		{
			TryUpdate(ref selectionEnd, value, "SelectionEnd");
			UpdateSelection();
		}
	}

	public event EventHandler<string> OnError;

	public event EventHandler Closed;

	event EventHandler<string> ITabContent.OnMessage
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler ITabContent.ClearMessage
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<TabChangeRequestedEventArgs> ITabContent.RequestTabChange
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<Action> ITabContent.RequestDelayedWork
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler ITabContent.RequestMenuClose
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<Direction> ITabContent.RequestDiff
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<CanDiffEventArgs> ITabContent.RequestCanDiff
	{
		add
		{
		}
		remove
		{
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

	public void IpsPatchRight()
	{
	}

	public void UpsPatchRight()
	{
	}

	public DexReorderTab(IFileSystem fileSystem, ViewPort viewPort, string dexOrder, string dexInfo, bool isNational)
	{
		FullFileName = viewPort.Name;
		fs = fileSystem;
		history = viewPort.ChangeHistory;
		model = viewPort.Model;
		this.dexOrder = dexOrder;
		this.dexInfo = dexInfo;
		this.isNational = isNational;
		isExpansion = model.GetTable(dexOrder) == null && ExpansionDex.IsExpansionLayout(model);
		Save = viewPort.Save;
		SaveAs = viewPort.SaveAs;
		undo = new StubCommand
		{
			CanExecute = history.Undo.CanExecute,
			Execute = (object arg) =>
			{
				history.Undo.Execute(arg);
				Refresh();
			}
		};
		history.Undo.CanExecuteChanged += UndoCanExecuteWatcher;
		redo = new StubCommand
		{
			CanExecute = history.Redo.CanExecute,
			Execute = (object arg) =>
			{
				history.Redo.Execute(arg);
				Refresh();
			}
		};
		history.Redo.CanExecuteChanged += RedoCanExecuteWatcher;
		Close = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				Closed?.Invoke(this, EventArgs.Empty);
				history.Undo.CanExecuteChanged -= UndoCanExecuteWatcher;
				history.Redo.CanExecuteChanged -= RedoCanExecuteWatcher;
			}
		};
	}

	public void Refresh()
	{
		history.ChangeCompleted();
		Elements.Clear();
		if (isExpansion)
		{
			RefreshExpansion();
			return;
		}
		ITableRun dexOrder = (ITableRun)model.GetNextRun(model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, this.dexOrder));
		ITableRun dexInfo = (ITableRun)model.GetNextRun(model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, this.dexInfo));
		int elementCount = dexOrder.ElementCount;
		ModelTable dexOrderTable = new ModelTable(model, dexOrder.Start);
		string indexName = dexOrder.ElementContent[0].Name;
		SortablePokemon[] elements = new SortablePokemon[dexInfo.ElementCount - 1];
		Dictionary<int, int> usedIndices = new Dictionary<int, int>();
		List<string> warnings = new List<string>();
		for (int i = 0; i < elementCount; i++)
		{
			int dexIndex = dexOrderTable[i].GetValue(indexName);
			if (dexIndex >= dexInfo.ElementCount)
			{
				if (dexIndex > elementCount)
				{
					warnings.Add($"Dex Reorder Warning: pokemon {i} is set to pokedex slot {dexIndex - 1} which is more than the number of pokemon!");
				}
				if (!usedIndices.ContainsKey(dexIndex))
				{
					usedIndices[dexIndex] = 0;
				}
				usedIndices[dexIndex]++;
			}
			else if (dexIndex != 0 && dexIndex <= elements.Length)
			{
				if (elements[dexIndex - 1] != null)
				{
					elements[dexIndex - 1].AddSource(i + 1);
					continue;
				}
				elements[dexIndex - 1] = new SortablePokemon(model, i + 1)
				{
					SpriteScale = SpriteScale
				};
			}
		}
		for (int j = dexInfo.ElementCount; j < elementCount; j++)
		{
			if (usedIndices.ContainsKey(j) && usedIndices[j] > 1)
			{
				warnings.Add($"Dex Reorder Warning: pokedex slot {j} is used more than once!");
			}
		}
		for (int k = 0; k < elements.Length; k++)
		{
			if (elements[k] == null)
			{
				elements[k] = new SortablePokemon(model, 0)
				{
					SpriteScale = SpriteScale
				};
			}
			Elements.Add(elements[k]);
			elements[k].MatchToFilter(filter);
		}
		if (warnings.Count > 0)
		{
			string header = "Warning: Pokedex data in unexpected form!" + Environment.NewLine + Environment.NewLine;
			fs.ShowCustomMessageBox(header + Environment.NewLine.Join(warnings), false);
		}
	}

	/// <summary>
	/// One element per national dex slot (with all the forms that share the number), or per regional slot.
	/// Each element remembers the national number it stands for, which is what gets written back.
	/// </summary>
	private void RefreshExpansion()
	{
		Dictionary<int, List<int>> byNational = ExpansionDex.SpeciesByNational(model);
		IEnumerable<int> enumerable2;
		if (!isNational)
		{
			IEnumerable<int> enumerable = ExpansionDex.ReadRegional(model);
			enumerable2 = enumerable;
		}
		else
		{
			enumerable2 = Enumerable.Range(1, ExpansionDex.NationalCount(model));
		}
		foreach (int national in enumerable2)
		{
			byNational.TryGetValue(national, out var species);
			SortablePokemon element = new SortablePokemon(model, (species != null && species.Count > 0) ? species[0] : 0)
			{
				SpriteScale = SpriteScale,
				DexNumber = national
			};
			if (isNational && species != null)
			{
				foreach (int form in species.Skip(1))
				{
					element.AddSource(form);
				}
			}
			Elements.Add(element);
			element.MatchToFilter(filter);
		}
	}

	public bool TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		return false;
	}

	private void UpdateSelection()
	{
		int first = Math.Min(selectionStart, selectionEnd);
		int last = Math.Max(selectionStart, selectionEnd);
		for (int i = 0; i < Elements.Count; i++)
		{
			Elements[i].Selected = first <= i && i <= last;
		}
	}

	public void CompleteCurrentInteraction()
	{
		try
		{
			UpdateDexFromSortOrder();
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, ex.Message);
		}
		history.ChangeCompleted();
	}

	public IList<(int index, int direction)> HandleMove(int originalIndex, int newIndex)
	{
		List<(int, int)> otherMovedElements = new List<(int, int)>();
		if (originalIndex == newIndex)
		{
			return otherMovedElements;
		}
		int first = Math.Min(selectionStart, selectionEnd);
		int last = Math.Max(selectionStart, selectionEnd);
		newIndex = Math.Max(newIndex, originalIndex - first);
		newIndex = Math.Min(newIndex, Elements.Count - 1 - last + originalIndex);
		List<int> targetElements = Enumerable.Range(first, last - first + 1).ToList();
		if (originalIndex < newIndex)
		{
			targetElements.Reverse();
		}
		foreach (int index in targetElements)
		{
			SortablePokemon element = Elements[index];
			Elements.RemoveAt(index);
			Elements.Insert(newIndex - originalIndex + index, element);
		}
		for (int i = first; i < newIndex - (originalIndex - first); i++)
		{
			otherMovedElements.Add((i, last - first + 1));
		}
		for (int i2 = last; i2 > newIndex + (last - originalIndex); i2--)
		{
			otherMovedElements.Add((i2, first - last - 1));
		}
		selectionStart += newIndex - originalIndex;
		SelectionEnd += newIndex - originalIndex;
		return otherMovedElements;
	}

	private void UpdateDexFromSortOrder()
	{
		ModelDelta token = history.CurrentChange;
		if (isExpansion)
		{
			List<int> order = Elements.Select((SortablePokemon element) => element.DexNumber).ToList();
			if (isNational)
			{
				ExpansionDex.ApplyNationalOrder(model, token, order);
				for (int i = 0; i < Elements.Count; i++)
				{
					Elements[i].DexNumber = i + 1;
				}
			}
			else
			{
				ExpansionDex.WriteRegional(model, token, order);
			}
			return;
		}
		ITableRun dexOrder = (ITableRun)model.GetNextRun(model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, this.dexOrder));
		ITableRun dexInfo = (ITableRun)model.GetNextRun(model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, this.dexInfo));
		List<int> oldOrder = new List<int>();
		for (int i2 = dexOrder.Start; i2 < dexOrder.Start + dexOrder.Length; i2 += dexOrder.ElementLength)
		{
			oldOrder.Add(model.ReadMultiByteValue(i2, dexOrder.ElementContent[0].Length));
		}
		IList<int> newOrder = Invert(Elements, oldOrder);
		byte[] oldDexInfo = new byte[dexInfo.Length];
		Array.Copy(model.RawData, dexInfo.Start, oldDexInfo, 0, dexInfo.Length);
		if (isNational)
		{
			model.ClearFormat(new TransientModelDelta(), dexInfo.Start, dexInfo.Length);
		}
		int i3;
		for (i3 = 1; i3 < dexInfo.ElementCount; i3++)
		{
			if (!isNational)
			{
				continue;
			}
			int originalIndex = i3;
			foreach (int newIndex in (from index in (from index in oldOrder.Count.Range()
					where oldOrder[index] == i3
					select index).ToList()
				select newOrder[index]).Distinct().ToList())
			{
				if (newIndex != originalIndex)
				{
					for (int j = 0; j < dexInfo.ElementLength; j++)
					{
						token.ChangeData(model, dexInfo.Start + dexInfo.ElementLength * newIndex + j, oldDexInfo[dexInfo.ElementLength * originalIndex + j]);
					}
				}
			}
		}
		for (int i4 = 0; i4 < newOrder.Count; i4++)
		{
			int start = dexOrder.Start + dexOrder.ElementLength * i4;
			model.WriteMultiByteValue(start, dexOrder.ElementContent[0].Length, token, newOrder[i4]);
		}
		if (isNational)
		{
			model.ObserveAnchorWritten(new TransientModelDelta(), "data.pokedex.stats", dexInfo);
		}
		UpdateDexConversionTable.Run(model, token);
	}

	private IList<int> Invert(IReadOnlyList<SortablePokemon> list, IList<int> filler)
	{
		int[] result = new int[filler.Count];
		for (int i = 0; i < filler.Count; i++)
		{
			result[i] = filler[i];
		}
		for (int j = 0; j < list.Count; j++)
		{
			if (list[j].CanonicalIndex == 0)
			{
				continue;
			}
			result[list[j].CanonicalIndex - 1] = j + 1;
			foreach (int index in list[j].ExtraIndices)
			{
				result[index - 1] = j + 1;
			}
		}
		return result;
	}

	private void UndoCanExecuteWatcher(object sender, EventArgs e)
	{
		undo.CanExecuteChanged.Invoke(undo, EventArgs.Empty);
	}

	private void RedoCanExecuteWatcher(object sender, EventArgs e)
	{
		redo.CanExecuteChanged.Invoke(redo, EventArgs.Empty);
	}
}
