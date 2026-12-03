using System;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class CheckBoxTupleElementViewModel : ViewModelCore, ITupleElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private readonly TupleSegment seg;

	private readonly ViewPort viewPort;

	private Action RaiseDataChanged { get; }

	public string Name => seg.Name;

	public int BitOffset { get; }

	public int BitLength => 1;

	public int Start { get; private set; }

	public bool IsChecked
	{
		get
		{
			return seg.Read(viewPort.Model, Start, BitOffset) == 1;
		}
		set
		{
			int bit = (value ? 1 : 0);
			seg.Write(viewPort.Model, viewPort.CurrentChange, Start, BitOffset, bit);
			NotifyPropertyChanged("IsChecked");
			RaiseDataChanged();
		}
	}

	public CheckBoxTupleElementViewModel(ViewPort viewPort, int start, int bitOffset, TupleSegment segment, Action raiseDataChanged)
	{
		this.viewPort = viewPort;
		seg = segment;
		int num = (Start = start);
		BitOffset = bitOffset;
		RaiseDataChanged = raiseDataChanged;
	}

	public bool TryCopy(ITupleElementViewModel other)
	{
		if (!(other is CheckBoxTupleElementViewModel that))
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
		Start = that.Start;
		NotifyPropertyChanged("Start");
		NotifyPropertyChanged("IsChecked");
		return true;
	}
}
