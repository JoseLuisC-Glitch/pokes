using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class EnumTableCellViewModel : TableCellViewModel
{
	private readonly ArrayRunEnumSegment segment;

	private bool copying;

	public FilteringComboOptions FilteringComboOptions { get; } = new FilteringComboOptions();

	public EnumTableCellViewModel(ViewPort viewPort, string name, int start, int length, ArrayRunEnumSegment segment, IReadOnlyList<ComboOption> allOptions, Action raiseDataChanged)
		: base(viewPort, name, start, length, raiseDataChanged)
	{
		EnumTableCellViewModel enumTableCellViewModel = this;
		this.segment = segment;
		AddSilentChild(FilteringComboOptions);
		List<ComboOption> options = new List<ComboOption>(allOptions);
		int value = viewPort.Model.ReadMultiByteValue(start, length) - segment.ValueOffset;
		int selectedIndex = options.FindIndex((ComboOption option) => option.Index == value);
		if (selectedIndex < 0)
		{
			selectedIndex = Enumerable.Count(options, (ComboOption option) => option.Index < value);
			options.Insert(selectedIndex, new ComboOption(value.ToString(), value));
		}
		FilteringComboOptions.Update(options, selectedIndex);
		FilteringComboOptions.Bind("ModelValue", (FilteringComboOptions sender, PropertyChangedEventArgs e) =>
		{
			if (!enumTableCellViewModel.copying)
			{
				viewPort.Model.WriteMultiByteValue(enumTableCellViewModel.Start, enumTableCellViewModel.Length, viewPort.CurrentChange, sender.ModelValue + segment.ValueOffset);
				enumTableCellViewModel.NotifyTable();
				raiseDataChanged();
			}
		});
	}

	public override bool TryCopy(TableCellViewModel other)
	{
		if (!(other is EnumTableCellViewModel that))
		{
			return false;
		}
		if (Name != that.Name || Length != that.Length || segment.EnumName != that.segment.EnumName)
		{
			return false;
		}
		Start = that.Start;
		using (ViewModelCore.Scope(ref copying, value: true, (bool old) =>
		{
			copying = old;
		}))
		{
			FilteringComboOptions.Update(that.FilteringComboOptions.AllOptions, that.FilteringComboOptions.SelectedIndex);
		}
		return true;
	}
}
