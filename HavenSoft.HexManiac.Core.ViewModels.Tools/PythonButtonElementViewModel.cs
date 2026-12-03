using System;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class PythonButtonElementViewModel : ViewModelCore, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private readonly ViewPort viewPort;

	private readonly ArrayRunPythonButtonSegment segment;

	private int elementAddress;

	private string theme;

	private bool visible;

	private string name;

	private string tooltip;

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

	public string Name
	{
		get
		{
			return name;
		}
		set
		{
			Set(ref name, value, "Name");
		}
	}

	public string Tooltip
	{
		get
		{
			if (tooltip != null)
			{
				return tooltip;
			}
			if (viewPort.PythonTool.HasFunction(segment.FunctionName))
			{
				tooltip = viewPort.PythonTool.GetComment(segment.FunctionName);
			}
			return tooltip;
		}
	}

	public bool IsInError => false;

	public string ErrorText => string.Empty;

	public int ZIndex => 0;

	public event EventHandler DataChanged;

	public event EventHandler DataSelected;

	public PythonButtonElementViewModel(ViewPort viewPort, ArrayRunPythonButtonSegment segment, int elementAddress)
	{
		this.viewPort = viewPort;
		this.segment = segment;
		this.elementAddress = elementAddress;
		name = segment.Name;
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (other is PythonButtonElementViewModel button && button.segment.Name == Name)
		{
			Name = button.segment.Name;
			elementAddress = button.elementAddress;
			return true;
		}
		return false;
	}

	public bool CanExecute()
	{
		return viewPort.PythonTool.HasFunction(segment.FunctionName);
	}

	public void Execute()
	{
		if (viewPort.Model.GetNextRun(elementAddress) is ITableRun tableRun)
		{
			int elementIndex = tableRun.ConvertByteOffsetToArrayOffset(elementAddress).ElementIndex;
			viewPort.PythonTool.AddVariable("element", new ModelTable(viewPort.Model, tableRun, () => viewPort.CurrentChange)[elementIndex]);
			ErrorInfo error = viewPort.PythonTool.RunPythonScript(segment.FunctionName + "(element)");
			if (error.HasError && !error.IsWarning)
			{
				viewPort.RaiseError(error.ErrorMessage);
			}
			viewPort.Refresh();
		}
	}
}
