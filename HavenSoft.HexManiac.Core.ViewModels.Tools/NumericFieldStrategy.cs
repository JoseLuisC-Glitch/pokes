using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class NumericFieldStrategy : IFieldArrayElementViewModelStrategy
{
	public static NumericFieldStrategy Instance { get; } = new NumericFieldStrategy();

	public ElementContentViewModelType Type => ElementContentViewModelType.NumericField;

	public void UpdateModelFromViewModel(FieldArrayElementViewModel viewModel)
	{
		if (viewModel.Content.TryParseInt(out var content))
		{
			viewModel.Model.WriteMultiByteValue(viewModel.Start, viewModel.Length, viewModel.ViewPort.CurrentChange, content);
			ITableRun self = (ITableRun)viewModel.Model.GetNextRun(viewModel.Start);
			ArrayOffset offsets = self.ConvertByteOffsetToArrayOffset(viewModel.Start);
			ErrorInfo error = self.NotifyChildren(viewModel.Model, viewModel.ViewPort.CurrentChange, offsets.ElementIndex, offsets.SegmentIndex);
			if (error.IsWarning)
			{
				viewModel.ViewPort.RaiseMessage(error.ErrorMessage);
			}
		}
		else
		{
			viewModel.ErrorText = viewModel.Name + " must be an integer.";
		}
	}

	public string UpdateViewModelFromModel(FieldArrayElementViewModel viewModel)
	{
		return viewModel.Model.ReadMultiByteValue(viewModel.Start, viewModel.Length).ToString();
	}
}
