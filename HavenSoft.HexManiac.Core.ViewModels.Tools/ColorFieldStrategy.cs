using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class ColorFieldStrategy : IFieldArrayElementViewModelStrategy
{
	public static ColorFieldStrategy Instance { get; } = new ColorFieldStrategy();

	public ElementContentViewModelType Type => ElementContentViewModelType.ColorField;

	public void UpdateModelFromViewModel(FieldArrayElementViewModel viewModel)
	{
		IReadOnlyList<short> colors = PaletteCollection.ParseColor(viewModel.Content);
		if (colors.Count != 0)
		{
			PaletteRun.WriteColor(viewModel.Model, viewModel.ViewPort.CurrentChange, viewModel.Start, colors[0]);
		}
	}

	public string UpdateViewModelFromModel(FieldArrayElementViewModel viewModel)
	{
		return UncompressedPaletteColor.Convert(PaletteRun.FlipColorChannels((short)viewModel.Model.ReadMultiByteValue(viewModel.Start, viewModel.Length)));
	}
}
