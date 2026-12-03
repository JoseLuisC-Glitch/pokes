using System;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class EnumTupleElementViewModel : ViewModelCore, ITupleElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private readonly TupleSegment seg;

	private readonly ViewPort viewPort;

	private bool copying;

	public string Name => seg.Name;

	public int BitOffset { get; }

	public int BitLength => seg.BitWidth;

	public int Start { get; private set; }

	public string EnumName => seg.SourceName;

	private Action RaiseDataChanged { get; }

	private Action RaiseDataSelected { get; }

	public FilteringComboOptions FilteringComboOptions { get; } = new FilteringComboOptions();

	public EnumTupleElementViewModel(ViewPort viewPort, int start, int bitOffset, TupleSegment segment, Action raiseDataChanged, Action raiseDataSelected)
	{
		EnumTupleElementViewModel enumTupleElementViewModel = this;
		ViewPort viewPort2 = viewPort;
		this.viewPort = viewPort2;
		int num = (Start = start);
		BitOffset = bitOffset;
		seg = segment;
		AddSilentChild(FilteringComboOptions);
		RaiseDataChanged = raiseDataChanged;
		RaiseDataSelected = raiseDataSelected;
		FilteringComboOptions.Update(ComboOption.Convert(ArrayRunEnumSegment.GetOptions(viewPort.Model, EnumName)), seg.Read(viewPort.Model, Start, BitOffset));
		FilteringComboOptions.Bind("ModelValue", (FilteringComboOptions sender, PropertyChangedEventArgs e) =>
		{
			if (!enumTupleElementViewModel.copying)
			{
				enumTupleElementViewModel.seg.Write(viewPort.Model, viewPort.CurrentChange, enumTupleElementViewModel.Start, enumTupleElementViewModel.BitOffset, enumTupleElementViewModel.FilteringComboOptions.ModelValue);
				enumTupleElementViewModel.RaiseDataChanged();
			}
		});
	}

	public bool TryCopy(ITupleElementViewModel other)
	{
		if (!(other is EnumTupleElementViewModel that))
		{
			return false;
		}
		if (EnumName != that.EnumName)
		{
			return false;
		}
		if (Name != that.Name)
		{
			return false;
		}
		if (BitOffset != that.BitOffset)
		{
			return false;
		}
		if (BitLength != that.BitLength)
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
		NotifyPropertyChanged("Start");
		return true;
	}

	public void Focus()
	{
		RaiseDataSelected?.Invoke();
	}
}
