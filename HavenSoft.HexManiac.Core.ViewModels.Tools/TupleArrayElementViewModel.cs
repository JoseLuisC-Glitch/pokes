using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class TupleArrayElementViewModel : ViewModelCore, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private bool visible;

	private string theme;

	private string name;

	public bool Visible
	{
		get
		{
			return visible;
		}
		set
		{
			Set(ref visible, value, "Visible");
		}
	}

	public string Theme
	{
		get
		{
			return theme;
		}
		set
		{
			Set(ref theme, value, "Theme");
		}
	}

	public bool IsInError => false;

	public string ErrorText => string.Empty;

	public int ZIndex => 0;

	public string Name
	{
		get
		{
			return name;
		}
		set
		{
			TryUpdate(ref name, value, "Name");
		}
	}

	public ObservableCollection<ITupleElementViewModel> Children { get; }

	public event EventHandler DataChanged;

	public event EventHandler DataSelected;

	private void RaiseDataChanged()
	{
		DataChanged?.Invoke(this, EventArgs.Empty);
	}

	private void RaiseDataSelected()
	{
		DataSelected?.Invoke(this, EventArgs.Empty);
	}

	public TupleArrayElementViewModel(ViewPort viewPort, ArrayRunTupleSegment tupleItem, int start)
	{
		Children = new ObservableCollection<ITupleElementViewModel>();
		Name = tupleItem.Name;
		int bitOffset = 0;
		for (int i = 0; i < tupleItem.Elements.Count; i++)
		{
			ITupleElementViewModel child = null;
			if (!string.IsNullOrEmpty(tupleItem.Elements[i].Name))
			{
				child = ((tupleItem.Elements[i].BitWidth == 1) ? new CheckBoxTupleElementViewModel(viewPort, start, bitOffset, tupleItem.Elements[i], RaiseDataChanged) : (string.IsNullOrEmpty(tupleItem.Elements[i].SourceName) ? ((ITupleElementViewModel)new NumericTupleElementViewModel(viewPort, start, bitOffset, tupleItem.Elements[i], RaiseDataChanged, RaiseDataSelected)) : ((ITupleElementViewModel)new EnumTupleElementViewModel(viewPort, start, bitOffset, tupleItem.Elements[i], RaiseDataChanged, RaiseDataSelected))));
			}
			if (child != null)
			{
				Children.Add(child);
				AddSilentChild(child);
			}
			bitOffset += tupleItem.Elements[i].BitWidth;
		}
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is TupleArrayElementViewModel that))
		{
			return false;
		}
		if (that.Children.Count != Children.Count)
		{
			return false;
		}
		if (Name != that.Name)
		{
			return false;
		}
		for (int i = 0; i < Children.Count; i++)
		{
			if (!Children[i].TryCopy(that.Children[i]))
			{
				return false;
			}
		}
		return true;
	}
}
