using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class ComboBoxArrayElementViewModel : ViewModelCore, IMultiEnabledArrayElementViewModel, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private string name;

	private string enumName;

	private int start;

	private int length;

	private EventHandler dataChanged;

	private EventHandler dataSelected;

	private string theme;

	private string errorText;

	private bool visible = true;

	private bool copying;

	public ViewPort ViewPort { get; }

	public string TableName { get; private set; }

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

	public ICommand GotoSource { get; private set; }

	public ElementContentViewModelType Type => ElementContentViewModelType.ComboBox;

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

	public FilteringComboOptions FilteringComboOptions { get; } = new FilteringComboOptions();

	public string FilterText
	{
		get
		{
			return FilteringComboOptions.DisplayText;
		}
		set
		{
			FilteringComboOptions.DisplayText = value;
		}
	}

	public IList<ComboOption> Options => FilteringComboOptions.FilteredOptions;

	public int SelectedIndex
	{
		get
		{
			return FilteringComboOptions.SelectedIndex;
		}
		set
		{
			FilteringComboOptions.SelectedIndex = value;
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

	public ComboBoxArrayElementViewModel(ViewPort viewPort, Selection selection, string name, int start, int length)
	{
		ComboBoxArrayElementViewModel comboBoxArrayElementViewModel = this;
		List<ComboOption> fullOptions = new List<ComboOption>();
		AddSilentChild(FilteringComboOptions);
		int selectedIndex = 0;
		ViewPort viewPort2 = viewPort;
		ViewPort = viewPort2;
		string text = (Name = name);
		int num = (Start = start);
		num = (Length = length);
		ITableRun run = (ITableRun)ViewPort.Model.GetNextRun(Start);
		TableName = viewPort.Model.GetAnchorFromAddress(-1, run.Start);
		ArrayOffset offsets = run.ConvertByteOffsetToArrayOffset(start);
		ArrayRunElementSegment rawSegment = run.ElementContent[offsets.SegmentIndex];
		if (rawSegment is ArrayRunRecordSegment recordSegment)
		{
			rawSegment = recordSegment.CreateConcrete(viewPort.Model, start);
		}
		ArrayRunEnumSegment segment = rawSegment as ArrayRunEnumSegment;
		enumName = segment.EnumName;
		Lazy<int> optionSource = new Lazy<int>(() => -134217728);
		if (segment != null)
		{
			optionSource = new Lazy<int>(() => comboBoxArrayElementViewModel.CalculateOptionSource(comboBoxArrayElementViewModel.enumName));
			fullOptions = new List<ComboOption>(segment.GetComboOptions(ViewPort.Model));
		}
		else
		{
			fullOptions = new List<ComboOption>();
		}
		int modelValue = ViewPort.Model.ReadMultiByteValue(start, length) - segment.ValueOffset;
		if (fullOptions.All((ComboOption option) => option.Index != modelValue))
		{
			ComboOption newOption = new ComboOption(modelValue.ToString(), modelValue - segment.ValueOffset);
			int insertIndex = fullOptions.Where((ComboOption option) => option.Index < newOption.Index).Count();
			fullOptions.Insert(insertIndex, newOption);
			selectedIndex = insertIndex;
		}
		else
		{
			selectedIndex = fullOptions.FindIndex((ComboOption option) => option.Index == modelValue);
		}
		FilteringComboOptions.Update(fullOptions, selectedIndex);
		GotoSource = new StubCommand
		{
			CanExecute = (object arg) => optionSource.Value != -134217728,
			Execute = (object arg) =>
			{
				int num4 = comboBoxArrayElementViewModel.ViewPort.Model.ReadMultiByteValue(comboBoxArrayElementViewModel.Start, comboBoxArrayElementViewModel.Length) - segment.ValueOffset;
				int address = ((viewPort.Model.GetNextRun(optionSource.Value) is ITableRun tableRun && num4 < tableRun.ElementCount) ? (tableRun.Start + tableRun.ElementLength * num4) : optionSource.Value);
				selection.GotoAddress(address);
			}
		};
		FilteringComboOptions.Bind("ModelValue", (FilteringComboOptions options, PropertyChangedEventArgs args) =>
		{
			if (!comboBoxArrayElementViewModel.copying)
			{
				ITableRun tableRun = (ITableRun)comboBoxArrayElementViewModel.ViewPort.Model.GetNextRun(comboBoxArrayElementViewModel.Start);
				ArrayOffset arrayOffset = tableRun.ConvertByteOffsetToArrayOffset(comboBoxArrayElementViewModel.Start);
				ArrayRunElementSegment arrayRunElementSegment = tableRun.ElementContent[arrayOffset.SegmentIndex];
				if (arrayRunElementSegment is ArrayRunRecordSegment arrayRunRecordSegment)
				{
					arrayRunElementSegment = arrayRunRecordSegment.CreateConcrete(comboBoxArrayElementViewModel.ViewPort.Model, comboBoxArrayElementViewModel.Start);
				}
				ArrayRunEnumSegment arrayRunEnumSegment = (ArrayRunEnumSegment)arrayRunElementSegment;
				comboBoxArrayElementViewModel.ViewPort.Model.WriteMultiByteValue(comboBoxArrayElementViewModel.Start, comboBoxArrayElementViewModel.Length, comboBoxArrayElementViewModel.ViewPort.ChangeHistory.CurrentChange, options.ModelValue + arrayRunEnumSegment.ValueOffset);
				ErrorInfo errorInfo = tableRun.NotifyChildren(comboBoxArrayElementViewModel.ViewPort.Model, comboBoxArrayElementViewModel.ViewPort.ChangeHistory.CurrentChange, arrayOffset.ElementIndex, arrayOffset.SegmentIndex);
				if (errorInfo.HasError && errorInfo.IsWarning)
				{
					comboBoxArrayElementViewModel.ViewPort.RaiseMessage(errorInfo.ErrorMessage);
				}
				else if (errorInfo.HasError)
				{
					comboBoxArrayElementViewModel.ViewPort.RaiseError(errorInfo.ErrorMessage);
				}
				comboBoxArrayElementViewModel.dataChanged?.Invoke(comboBoxArrayElementViewModel, EventArgs.Empty);
			}
		});
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is ComboBoxArrayElementViewModel comboBox))
		{
			return false;
		}
		if (comboBox.FilteringComboOptions.AllOptions?.FirstOrDefault()?.DisplayAsText != FilteringComboOptions.AllOptions?.FirstOrDefault()?.DisplayAsText)
		{
			return false;
		}
		Name = comboBox.Name;
		TableName = comboBox.TableName;
		Length = comboBox.Length;
		Start = comboBox.Start;
		Visible = comboBox.Visible;
		using (ViewModelCore.Scope(ref copying, value: true, (bool old) =>
		{
			copying = old;
		}))
		{
			FilteringComboOptions.Update(comboBox.FilteringComboOptions.AllOptions, comboBox.FilteringComboOptions.SelectedIndex);
		}
		ErrorText = comboBox.ErrorText;
		if (enumName != comboBox.enumName)
		{
			enumName = comboBox.enumName;
			GotoSource = comboBox.GotoSource;
			NotifyPropertyChanged("GotoSource");
		}
		dataChanged = comboBox.dataChanged;
		dataSelected = comboBox.dataSelected;
		return true;
	}

	public void Focus()
	{
		dataSelected?.Invoke(this, EventArgs.Empty);
	}

	private int CalculateOptionSource(string name)
	{
		IDataModel model = ViewPort.Model;
		int initialGuess = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, name);
		if (initialGuess != -134217728)
		{
			return initialGuess;
		}
		if (!model.TryGetList(name, out ValidationList _))
		{
			return -134217728;
		}
		List<ArrayRun> arrays = model.Arrays.Where((ArrayRun array) => array.LengthFromAnchor == name).ToList();
		if (arrays.Count != 1)
		{
			return -134217728;
		}
		return arrays[0].Start;
	}
}
