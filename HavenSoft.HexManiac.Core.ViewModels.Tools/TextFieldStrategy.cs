using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class TextFieldStrategy : IFieldArrayElementViewModelStrategy
{
	public static TextFieldStrategy Instance { get; } = new TextFieldStrategy();

	public ElementContentViewModelType Type => ElementContentViewModelType.TextField;

	public void UpdateModelFromViewModel(FieldArrayElementViewModel viewModel)
	{
		List<byte> textBytes = viewModel.Model.TextConverter.Convert(viewModel.Content, out var _);
		while (textBytes.Count < viewModel.Length)
		{
			textBytes.Add(0);
		}
		if (textBytes.Count > viewModel.Length)
		{
			textBytes[viewModel.Length - 1] = byte.MaxValue;
		}
		for (int i = 0; i < viewModel.Length; i++)
		{
			viewModel.ViewPort.CurrentChange.ChangeData(viewModel.Model, viewModel.Start + i, textBytes[i]);
		}
	}

	public string UpdateViewModelFromModel(FieldArrayElementViewModel viewModel)
	{
		string text = viewModel.Model.TextConverter.Convert(viewModel.Model, viewModel.Start, viewModel.Length)?.Trim() ?? string.Empty;
		if (text.StartsWith("\""))
		{
			text = text.Substring(1);
		}
		if (text.EndsWith("\""))
		{
			text = text.Substring(0, text.Length - 1);
		}
		return text;
	}
}
