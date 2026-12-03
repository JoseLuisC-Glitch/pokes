using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class TableRowViewModel : ViewModelCore
{
	public int Index { get; }

	public string Label { get; private set; }

	public bool ShowLabel { get; }

	/// <summary>How often this row is the one that appears, in percent ("20%"): empty if the game's odds for this kind of list are not known.</summary>
	public string Chance { get; private set; }

	public bool ShowChance { get; }

	public IReadOnlyList<TableCellViewModel> Cells { get; }

	public TableRowViewModel(int index, string label, bool showLabel, IReadOnlyList<TableCellViewModel> cells, string chance = "", bool showChance = false)
	{
		bool flag = showLabel;
		string text = chance ?? string.Empty;
		bool flag2 = showChance;
		Index = index;
		string text2 = (Label = label);
		ShowLabel = flag;
		Cells = cells;
		text2 = (Chance = text);
		ShowChance = flag2;
	}

	public bool TryCopy(TableRowViewModel other)
	{
		if (other.Cells.Count != Cells.Count || other.ShowLabel != ShowLabel || other.ShowChance != ShowChance)
		{
			return false;
		}
		for (int i = 0; i < Cells.Count; i++)
		{
			if (!Cells[i].TryCopy(other.Cells[i]))
			{
				return false;
			}
		}
		if (Label != other.Label)
		{
			Label = other.Label;
			NotifyPropertyChanged("Label");
		}
		if (Chance != other.Chance)
		{
			Chance = other.Chance;
			NotifyPropertyChanged("Chance");
		}
		return true;
	}
}
