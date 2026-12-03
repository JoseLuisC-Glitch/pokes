using System;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class FieldArrayElementViewModel : ViewModelCore, IMultiEnabledArrayElementViewModel, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private readonly IFieldArrayElementViewModelStrategy strategy;

	private string name;

	private int start;

	private int length;

	private EventHandler dataChanged;

	private EventHandler dataSelected;

	private bool visible = true;

	private string theme;

	private string errorText;

	private bool protectContentChange;

	private string content;

	public ViewPort ViewPort { get; }

	public IDataModel Model { get; }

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

	public int Start
	{
		get
		{
			return start;
		}
		set
		{
			TryUpdate(ref start, value, "Start");
		}
	}

	public int Length
	{
		get
		{
			return length;
		}
		set
		{
			TryUpdate(ref length, value, "Length");
		}
	}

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

	public ElementContentViewModelType Type => strategy.Type;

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

	public bool IsInError => errorText != string.Empty;

	public string ErrorText
	{
		get
		{
			return errorText;
		}
		set
		{
			if (TryUpdate(ref errorText, value, "ErrorText"))
			{
				NotifyPropertyChanged("IsInError");
			}
		}
	}

	public int ZIndex => 0;

	public string Content
	{
		get
		{
			return content;
		}
		set
		{
			if (!TryUpdate(ref content, value, "Content"))
			{
				return;
			}
			ErrorText = string.Empty;
			strategy.UpdateModelFromViewModel(this);
			if (!IsInError)
			{
				if (Model.GetNextRun(Start) is ITableRun table)
				{
					ArrayOffset offsets = table.ConvertByteOffsetToArrayOffset(Start);
					ErrorInfo info = table.NotifyChildren(Model, ViewPort.CurrentChange, offsets.ElementIndex, offsets.SegmentIndex);
					ViewPort.HandleErrorInfo(info);
				}
				using (ViewModelCore.Scope(ref protectContentChange, value: true, (bool old) =>
				{
					protectContentChange = old;
				}))
				{
					dataChanged?.Invoke(this, EventArgs.Empty);
				}
			}
		}
	}

	public event EventHandler DataChanged
	{
		add
		{
			dataChanged = (EventHandler)Delegate.Combine(dataChanged, value);
		}
		remove
		{
			dataChanged = (EventHandler)Delegate.Remove(dataChanged, value);
		}
	}

	public event EventHandler DataSelected
	{
		add
		{
			dataSelected = (EventHandler)Delegate.Combine(dataSelected, value);
		}
		remove
		{
			dataSelected = (EventHandler)Delegate.Remove(dataSelected, value);
		}
	}

	public event EventHandler CanAcceptChanged;

	public FieldArrayElementViewModel(ViewPort viewPort, string name, int start, int length, IFieldArrayElementViewModelStrategy strategy)
	{
		this.strategy = strategy;
		IDataModel model = viewPort.Model;
		ViewPort = viewPort;
		Model = model;
		string text = (Name = name);
		int num = (Start = start);
		num = (Length = length);
		content = strategy.UpdateViewModelFromModel(this);
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is FieldArrayElementViewModel field))
		{
			return false;
		}
		if (!TryCopy(field))
		{
			return false;
		}
		if (strategy.Type != field.strategy.Type)
		{
			return false;
		}
		Name = field.Name;
		Start = field.Start;
		Length = field.Length;
		Visible = other.Visible;
		if (!protectContentChange)
		{
			TryUpdate(ref content, field.Content, "Content");
		}
		ErrorText = field.ErrorText;
		dataChanged = field.dataChanged;
		dataSelected = field.dataSelected;
		CanAcceptChanged?.Invoke(this, EventArgs.Empty);
		return true;
	}

	protected virtual bool TryCopy(FieldArrayElementViewModel other)
	{
		return true;
	}

	public void Accept()
	{
		if (Type == ElementContentViewModelType.Address)
		{
			ViewPort.Goto.Execute(Content);
		}
	}

	public bool CanAccept()
	{
		if (Type == ElementContentViewModelType.Address)
		{
			return ViewPort.Goto.CanExecute(Content);
		}
		return false;
	}

	public void ResetContent()
	{
		Content = strategy.UpdateViewModelFromModel(this);
	}

	public void Focus()
	{
		dataSelected?.Invoke(this, EventArgs.Empty);
	}

	public void IncrementValue()
	{
		if (strategy is NumericFieldStrategy && int.TryParse(Content, out var value))
		{
			Content = (value + ((!(name.ToLower() == "yoffset")) ? 1 : (-1))).ToString();
		}
	}

	public void DecrementValue()
	{
		if (strategy is NumericFieldStrategy && int.TryParse(Content, out var value))
		{
			Content = (value + ((name.ToLower() == "yoffset") ? 1 : (-1))).ToString();
		}
	}
}
