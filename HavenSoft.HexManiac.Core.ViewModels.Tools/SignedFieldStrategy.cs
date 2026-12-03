using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class SignedFieldStrategy : IFieldArrayElementViewModelStrategy
{
	public static SignedFieldStrategy Instance { get; } = new SignedFieldStrategy();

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
		int number = viewModel.Model.ReadMultiByteValue(viewModel.Start, viewModel.Length);
		if (viewModel.Length == 1)
		{
			number = (sbyte)number;
		}
		if (viewModel.Length == 2)
		{
			number = (short)number;
		}
		return number.ToString();
	}
}
