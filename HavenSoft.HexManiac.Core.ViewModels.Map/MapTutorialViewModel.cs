using System;
using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public record MapTutorialViewModel(string Icon, string Title, string Content) : INotifyPropertyChanged
{
	private bool incomplete;

	private double target;

	public bool Incomplete
	{
		get
		{
			return incomplete;
		}
		set
		{
			PropertyChanged.TryUpdate(this, ref incomplete, value, "Incomplete");
		}
	}

	public double TargetPosition
	{
		get
		{
			return target;
		}
		set
		{
			PropertyChanged.TryUpdate(this, ref target, value, "TargetPosition");
		}
	}

	public double TopEdge => TargetPosition * 90.0;

	public int Index { get; set; }

	public string IndexText => $"{Index} of 36";

	public event EventHandler AnimateMovement;

	public event EventHandler RequestClose;

	public event PropertyChangedEventHandler? PropertyChanged;

	public void TriggerAnimation()
	{
		AnimateMovement.Raise(this);
	}

	public void Close()
	{
		RequestClose.Raise(this);
	}
}
