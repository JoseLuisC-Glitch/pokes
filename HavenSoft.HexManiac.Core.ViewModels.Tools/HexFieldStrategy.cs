using System;
using System.Globalization;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class HexFieldStrategy : IFieldArrayElementViewModelStrategy
{
	public static HexFieldStrategy Instance { get; } = new HexFieldStrategy();

	public ElementContentViewModelType Type => ElementContentViewModelType.HexField;

	/// <summary>Hexadecimal digits, with or without the 0x in front. Typing 1005 means 0x1005 (it used to be read as the decimal number 1005).</summary>
	public static bool TryParseHex(string text, int length, out long value)
	{
		value = 0L;
		text = (text ?? string.Empty).Trim();
		if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
		{
			text = text.Substring(2);
		}
		if (text.Length == 0 || text.Length > 8)
		{
			return false;
		}
		if (!uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var parsed))
		{
			return false;
		}
		value = parsed;
		if (length < 4)
		{
			return value < 1L << 8 * length;
		}
		return true;
	}

	public void UpdateModelFromViewModel(FieldArrayElementViewModel viewModel)
	{
		if (TryParseHex(viewModel.Content, viewModel.Length, out var hexValue))
		{
			viewModel.Model.WriteMultiByteValue(viewModel.Start, viewModel.Length, viewModel.ViewPort.CurrentChange, (int)hexValue);
			return;
		}
		viewModel.ErrorText = $"Value should be hexadecimal, up to {viewModel.Length * 2} digits (for example 1005 or 0x1005).";
	}

	public string UpdateViewModelFromModel(FieldArrayElementViewModel viewModel)
	{
		string text = viewModel.Model.ReadMultiByteValue(viewModel.Start, viewModel.Length).ToString($"X{viewModel.Length * 2}");
		return "0x" + text;
	}
}
