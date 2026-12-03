using System;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class NumericTupleElementViewModel : ViewModelCore, ITupleElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private readonly TupleSegment seg;

	private readonly ViewPort viewPort;

	public string Name => seg.Name;

	public int BitOffset { get; }

	public int BitLength => seg.BitWidth;

	public int Start { get; private set; }

	private Action RaiseDataChanged { get; }

	private Action RaiseDataSelected { get; }

	public int Content
	{
		get
		{
			return seg.Read(viewPort.Model, Start, BitOffset);
		}
		set
		{
			seg.Write(viewPort.Model, viewPort.CurrentChange, Start, BitOffset, value);
			NotifyPropertyChanged("Content");
			RaiseDataChanged();
		}
	}

	public NumericTupleElementViewModel(ViewPort viewPort, int start, int bitOffset, TupleSegment segment, Action raiseDataChanged, Action raiseDataSelected)
	{
		this.viewPort = viewPort;
		seg = segment;
		int num = (Start = start);
		BitOffset = bitOffset;
		RaiseDataChanged = raiseDataChanged;
		RaiseDataSelected = raiseDataSelected;
	}

	public virtual bool TryCopy(ITupleElementViewModel other)
	{
		if (!(other is NumericTupleElementViewModel that))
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
		NotifyPropertyChanged("Start");
		NotifyPropertyChanged("Content");
		return true;
	}

	public void Focus()
	{
		RaiseDataSelected?.Invoke();
	}
}
