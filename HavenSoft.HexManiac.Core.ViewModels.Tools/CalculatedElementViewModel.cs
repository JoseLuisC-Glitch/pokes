using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class CalculatedElementViewModel : ViewModelCore, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private IDataModel model;

	private ArrayRunCalculatedSegment segment;

	private int dataStart;

	private string theme;

	private bool visible;

	public string Name => segment.Name;

	public string CalculatedValue
	{
		get
		{
			if (!(segment.Model.GetNextRun(dataStart) is ITableRun table))
			{
				return string.Empty;
			}
			ArrayOffset offset = table.ConvertByteOffsetToArrayOffset(dataStart);
			double value = segment.CalculatedValue(table.Start + table.ElementLength * offset.ElementIndex);
			string text = value.ToString();
			if (value == (double)(int)value && segment.Enum != null)
			{
				IReadOnlyList<string> options = model.GetOptions(segment.Enum);
				if (value.InRange(0.0, options.Count))
				{
					text = options[(int)value];
				}
			}
			else if (value != (double)(int)value)
			{
				text = value.ToString("F2");
			}
			return text;
		}
	}

	public ObservableCollection<CalculatedElementViewModelOperand> Operands { get; private set; }

	public string Operator => segment.Operator;

	public bool HasOperator => segment.HasOperator;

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

	public bool IsInError => false;

	public string ErrorText => string.Empty;

	public int ZIndex => 0;

	public event EventHandler DataChanged;

	public event EventHandler DataSelected;

	public CalculatedElementViewModel(IViewPort viewPort, ArrayRunCalculatedSegment segment, int start)
	{
		this.segment = segment;
		dataStart = start;
		model = viewPort.Model;
		Operands = new ObservableCollection<CalculatedElementViewModelOperand>();
		foreach (string operand in segment.Operands)
		{
			Operands.Add(new CalculatedElementViewModelOperand(operand, viewPort, start));
		}
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is CalculatedElementViewModel that))
		{
			return false;
		}
		ArrayRunCalculatedSegment arrayRunCalculatedSegment = that.segment;
		int num = that.dataStart;
		segment = arrayRunCalculatedSegment;
		dataStart = num;
		model = that.model;
		Operands.Clear();
		foreach (CalculatedElementViewModelOperand operand in that.Operands)
		{
			Operands.Add(operand);
		}
		NotifyPropertiesChanged("Name", "CalculatedValue", "Operator", "HasOperator");
		return true;
	}
}
