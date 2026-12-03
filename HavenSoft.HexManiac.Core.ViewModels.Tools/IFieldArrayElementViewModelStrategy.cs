namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public interface IFieldArrayElementViewModelStrategy
{
	ElementContentViewModelType Type { get; }

	void UpdateModelFromViewModel(FieldArrayElementViewModel viewModel);

	string UpdateViewModelFromModel(FieldArrayElementViewModel viewModel);
}
