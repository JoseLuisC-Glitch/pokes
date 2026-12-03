using System;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

/// <summary>
/// Represents an indivdual map script from a map script table (type 2 or type 4).
/// </summary>
public class MapSubScriptViewModel : ViewModelCore
{
	private readonly IEditableViewPort viewPort;

	private readonly EventTemplate eventTemplate;

	private int start;

	private int variable;

	private int val;

	private int address;

	private string variableText;

	private string valueText;

	private string addressText;

	public int Start => start;

	public string Variable
	{
		get
		{
			return variableText;
		}
		set
		{
			Set(ref variableText, value, (string arg) =>
			{
				if (variableText.TryParseHex(out var result))
				{
					variable = result;
					viewPort.Model.WriteMultiByteValue(start, 2, viewPort.ChangeHistory.CurrentChange, variable);
					NotifyPropertyChanged("CanGenerateNewVar");
				}
			}, "Variable");
		}
	}

	public string Value
	{
		get
		{
			return valueText;
		}
		set
		{
			Set(ref valueText, value, (string arg) =>
			{
				if (int.TryParse(valueText, out var result))
				{
					val = result;
					viewPort.Model.WriteMultiByteValue(start + 2, 2, viewPort.ChangeHistory.CurrentChange, val);
				}
			}, "Value");
		}
	}

	public string Address
	{
		get
		{
			return addressText;
		}
		set
		{
			Set(ref addressText, value, (string arg) =>
			{
				if (addressText.Trim("<> ".ToCharArray()).TryParseHex(out var result))
				{
					address = result;
					viewPort.Model.UpdateArrayPointer(viewPort.ChangeHistory.CurrentChange, null, null, -1, start + 4, address);
				}
			}, "Address");
		}
	}

	public int ScriptAddress => address;

	public bool CanGenerateNewVar => variable == 0;

	public event EventHandler<MapScriptDeleteEventArgs> DeleteMe;

	public MapSubScriptViewModel(IEditableViewPort viewPort, EventTemplate eventTemplate, int start)
	{
		this.viewPort = viewPort;
		this.eventTemplate = eventTemplate;
		this.start = start;
		variable = viewPort.Model.ReadMultiByteValue(start, 2);
		val = viewPort.Model.ReadMultiByteValue(start + 2, 2);
		address = viewPort.Model.ReadPointer(start + 4);
		variableText = variable.ToString("X4");
		valueText = val.ToString();
		addressText = $"<{address:X6}>";
	}

	public void GenerateNewVar()
	{
		variable = eventTemplate.FindNextUnusedVariable();
		Variable = variable.ToString("X4");
	}

	public void Delete()
	{
		MapScriptDeleteEventArgs args = new MapScriptDeleteEventArgs();
		DeleteMe.Raise(this, args);
		_ = args.Success;
	}

	public void Goto()
	{
		BlockMapViewModel.GotoAddress(viewPort, address);
	}
}
