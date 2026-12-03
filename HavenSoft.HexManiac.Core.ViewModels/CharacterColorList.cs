using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// One of the lists, skin tones, clothes colours or secondary colours: the rows, the colours of the selected row (edited with the same colour picker as any palette),
/// and the buttons that add, copy, remove and move rows. Everything is written to the ROM the moment it changes, and can be undone.
/// </summary>
public class CharacterColorList : ViewModelCore
{
	private readonly CharacterCustomizationTab tab;

	private bool refreshing;

	private int selectedIndex = -1;

	private string colorSummary = string.Empty;

	private string problem;

	private StubCommand add;

	private StubCommand duplicate;

	private StubCommand remove;

	private StubCommand moveUp;

	private StubCommand moveDown;

	private StubCommand derive;

	private StubCommand fix;

	private StubCommand open;

	public CharacterColorTable Table { get; }

	public CharacterColorKind Kind => Table.Kind;

	public string Title => Kind switch
	{
		CharacterColorKind.SkinTone => "Skin tones", 
		CharacterColorKind.Clothes => "Clothes colours", 
		_ => "Secondary colours (the red parts)", 
	};

	public ObservableCollection<CharacterColorRowItem> Rows { get; } = new ObservableCollection<CharacterColorRowItem>();

	/// <summary>What is in the ROM, row by row (kept in step with <see cref="P:HavenSoft.HexManiac.Core.ViewModels.CharacterColorList.Rows" />).</summary>
	public List<CharacterColorRow> Data { get; } = new List<CharacterColorRow>();

	/// <summary>The colours of the selected row, edited with the palette editor (the skin, clothes or secondary colours are its three colours).</summary>
	public PaletteCollection Palette { get; }

	public int SelectedIndex
	{
		get
		{
			return selectedIndex;
		}
		set
		{
			Select(value);
		}
	}

	public CharacterColorRow SelectedData
	{
		get
		{
			if (selectedIndex < 0 || selectedIndex >= Data.Count)
			{
				return null;
			}
			return Data[selectedIndex];
		}
	}

	public bool HasSelection
	{
		get
		{
			if (selectedIndex >= 0)
			{
				return selectedIndex < Rows.Count;
			}
			return false;
		}
	}

	public bool IsOriginalSelected => selectedIndex == 0;

	public bool CanEditSelected
	{
		get
		{
			if (selectedIndex > 0)
			{
				return selectedIndex < Rows.Count;
			}
			return false;
		}
	}

	public string SelectedTitle
	{
		get
		{
			if (!HasSelection)
			{
				return string.Empty;
			}
			if (selectedIndex != 0)
			{
				return $"Row {selectedIndex}: {Data[selectedIndex].Name}";
			}
			return "Row 0 is the original look: the game doesn't recolour it, so there is nothing to edit. Pick another row to change its colours.";
		}
	}

	public string ColorSummary
	{
		get
		{
			return colorSummary;
		}
		private set
		{
			Set(ref colorSummary, value, "ColorSummary");
		}
	}

	public string Problem
	{
		get
		{
			return problem;
		}
		private set
		{
			if (TryUpdate(ref problem, value, "Problem"))
			{
				NotifyPropertyChanged("HasProblem");
			}
		}
	}

	public bool HasProblem => !string.IsNullOrEmpty(problem);

	public string CountText
	{
		get
		{
			int count = Rows.Count;
			return $"{count} {((count == 1) ? Table.Noun : Table.NounPlural)} (the game can use up to {255})";
		}
	}

	public ICommand Add => StubCommand(ref add, AddRow, () => Table.Exists && !HasProblem && Rows.Count < 255);

	public ICommand Duplicate => StubCommand(ref duplicate, DuplicateRow, () => Table.Exists && !HasProblem && HasSelection && Rows.Count < 255);

	public ICommand Remove => StubCommand(ref remove, RemoveRow, () => !HasProblem && CanEditSelected);

	public ICommand MoveUp => StubCommand(ref moveUp, () =>
	{
		MoveRow(-1);
	}, () => !HasProblem && selectedIndex > 1);

	public ICommand MoveDown => StubCommand(ref moveDown, () =>
	{
		MoveRow(1);
	}, () => !HasProblem && selectedIndex > 0 && selectedIndex < Rows.Count - 1);

	public ICommand DeriveShadeCommand => StubCommand(ref derive, DeriveShades, () => CanEditSelected);

	public ICommand FixCount => StubCommand(ref fix, FixTable, () => Table.Run != null && HasProblem);

	public ICommand OpenTable => StubCommand(ref open, () =>
	{
		tab.OpenTable(Table);
	}, () => Table.Run != null);

	public CharacterColorList(CharacterCustomizationTab tab, CharacterColorTable table, ChangeHistory<ModelDelta> history)
	{
		this.tab = tab;
		Table = table;
		Palette = new PaletteCollection(tab, null, history)
		{
			PreferredColumns = 3
		};
		Palette.SetContents(new short[3]);
		Palette.ColorsChanged += (object? sender, EventArgs e) =>
		{
			PaletteEdited();
		};
		Palette.Elements.CollectionChanged += (object? sender, NotifyCollectionChangedEventArgs e) =>
		{
			PaletteEdited();
		};
	}

	/// <summary>Reads the table again and updates the rows in place (so the list keeps its scroll position). Selects the given row, or keeps the selected one.</summary>
	public void Reload(int select = -1)
	{
		refreshing = true;
		try
		{
			IReadOnlyList<CharacterColorRow> rows = Table.ReadRows();
			Problem = Table.Problem;
			Data.Clear();
			Data.AddRange(rows);
			for (int i = 0; i < rows.Count; i++)
			{
				if (i < Rows.Count)
				{
					Rows[i].Update(rows[i]);
				}
				else
				{
					Rows.Add(new CharacterColorRowItem(this, rows[i]));
				}
			}
			while (Rows.Count > rows.Count)
			{
				Rows.RemoveAt(Rows.Count - 1);
			}
			int index = ((select >= 0) ? select : selectedIndex);
			SetSelection((Rows.Count == 0) ? (-1) : Math.Max(0, Math.Min(index, Rows.Count - 1)));
		}
		finally
		{
			refreshing = false;
		}
		NotifyPropertyChanged("CountText");
		NotifyPropertyChanged("HasSelection");
		RaiseCommandStates();
	}

	private void SetSelection(int index)
	{
		selectedIndex = index;
		for (int i = 0; i < Rows.Count; i++)
		{
			Rows[i].Selected = i == index;
		}
		CharacterColorRow row = SelectedData;
		bool wasRefreshing = refreshing;
		refreshing = true;
		try
		{
			Palette.SetContents((row == null) ? new short[3] : row.Colors.Select(GbaColor.ToDisplay).ToArray());
		}
		finally
		{
			refreshing = wasRefreshing;
		}
		UpdateSummary();
		NotifyPropertyChanged("SelectedIndex");
		NotifyPropertyChanged("SelectedData");
		NotifyPropertyChanged("HasSelection");
		NotifyPropertyChanged("IsOriginalSelected");
		NotifyPropertyChanged("CanEditSelected");
		NotifyPropertyChanged("SelectedTitle");
	}

	private void UpdateSummary()
	{
		CharacterColorRow row = SelectedData;
		if (row == null || row.Index == 0)
		{
			ColorSummary = string.Empty;
			return;
		}
		ColorSummary = $"{Part("Main", row.Colors[0])}   {Part("Shadow", row.Colors[1])}   {Part("Highlight", row.Colors[2])}   (red:green:blue, each 0 to 31)";
		static string Part(string label, ushort color)
		{
			return label + " " + GbaColor.Describe(color);
		}
	}

	public void Select(int index)
	{
		if (index != selectedIndex && index >= 0 && index < Rows.Count)
		{
			tab.CompleteEdit();
			SetSelection(index);
			RaiseCommandStates();
			tab.SelectionChanged(this);
		}
	}

	/// <summary>The palette editor changed one of the three colours (or moved one): write what it shows into the selected row.</summary>
	private void PaletteEdited()
	{
		if (refreshing || selectedIndex <= 0 || selectedIndex >= Data.Count || Palette.Elements.Count != 3)
		{
			return;
		}
		ushort[] colors = Palette.Elements.Select((SelectableColor element) => GbaColor.FromDisplay(element.Color)).ToArray();
		if (!Data[selectedIndex].Colors.SequenceEqual(colors))
		{
			CharacterEditResult result = Table.SetColors(selectedIndex, colors);
			if (!result.Success)
			{
				tab.ReportError(result.Message);
				return;
			}
			Data[selectedIndex] = Table.ReadRow(selectedIndex);
			Rows[selectedIndex].Update(Data[selectedIndex]);
			UpdateSummary();
			tab.ColorsEdited(this, selectedIndex);
		}
	}

	/// <summary>Makes the shadow and the highlight from the main colour of the selected row.</summary>
	public void DeriveShades()
	{
		if (CanEditSelected)
		{
			tab.RunEdit(this, () => Table.DeriveShades(selectedIndex));
		}
	}

	public bool Rename(CharacterColorRowItem item, string text)
	{
		if (item == null || item.Index <= 0 || item.Index >= Data.Count)
		{
			return false;
		}
		if ((text ?? string.Empty).Trim() == item.Name)
		{
			return true;
		}
		return tab.RunEdit(this, () => Table.SetName(item.Index, text), item.Index);
	}

	private void RaiseCommandStates()
	{
		add?.RaiseCanExecuteChanged();
		duplicate?.RaiseCanExecuteChanged();
		remove?.RaiseCanExecuteChanged();
		moveUp?.RaiseCanExecuteChanged();
		moveDown?.RaiseCanExecuteChanged();
		derive?.RaiseCanExecuteChanged();
		fix?.RaiseCanExecuteChanged();
		open?.RaiseCanExecuteChanged();
	}

	private void AddRow()
	{
		IReadOnlyList<ushort> colors = (CanEditSelected ? SelectedData.Colors : DefaultColors());
		tab.RunEdit(this, () => Table.Add(Table.UniqueName(Table.DefaultName), colors));
	}

	private IReadOnlyList<ushort> DefaultColors()
	{
		ushort main = ((Kind == CharacterColorKind.SkinTone) ? GbaColor.Pack(25, 18, 13) : GbaColor.Pack(26, 6, 6));
		ushort shadow;
		ushort highlight;
		if (Kind == CharacterColorKind.Secondary)
		{
			(shadow, highlight) = GbaColor.DeriveSecondaryShades(main);
		}
		else
		{
			(shadow, highlight) = GbaColor.DeriveShades(main);
		}
		return new ushort[3] { main, shadow, highlight };
	}

	private void DuplicateRow()
	{
		if (HasSelection)
		{
			int index = selectedIndex;
			tab.RunEdit(this, () => Table.Duplicate(index));
		}
	}

	private void RemoveRow()
	{
		if (CanEditSelected)
		{
			int index = selectedIndex;
			tab.RunEdit(this, () => Table.Remove(index));
		}
	}

	private void MoveRow(int direction)
	{
		int index = selectedIndex;
		tab.RunEdit(this, () => Table.Move(index, direction));
	}

	private void FixTable()
	{
		tab.RunEdit(this, () => Table.FixCount());
	}
}
