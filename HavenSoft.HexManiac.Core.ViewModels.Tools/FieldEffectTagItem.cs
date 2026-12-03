using System;
using System.Globalization;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

/// <summary>A two-byte tag of a field effect's template (a hex number), as a box to type in.</summary>
public class FieldEffectTagItem : ViewModelCore
{
	private readonly FieldEffectElementViewModel owner;

	private int address;

	private string text;

	public string Label { get; }

	public string Text
	{
		get
		{
			return text;
		}
		set
		{
			value = (value ?? string.Empty).Trim();
			if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
			{
				value = value.Substring(2);
			}
			if (!int.TryParse(value, NumberStyles.AllowHexSpecifier, null, out var number) || number < 0 || number > 65535)
			{
				NotifyPropertyChanged("Text");
				return;
			}
			string formatted = number.ToString("X4");
			if (!(text == formatted))
			{
				text = formatted;
				NotifyPropertyChanged("Text");
				owner.WriteTag(address, number);
			}
		}
	}

	public FieldEffectTagItem(FieldEffectElementViewModel owner, string label, int address, int value)
	{
		this.owner = owner;
		Label = label;
		Reset(address, value);
	}

	/// <summary>Shows what the ROM says (a different effect, or a change from somewhere else) without writing anything.</summary>
	public void Reset(int newAddress, int value)
	{
		address = newAddress;
		string newText = ((value < 0) ? string.Empty : value.ToString("X4"));
		if (!(text == newText))
		{
			text = newText;
			NotifyPropertyChanged("Text");
		}
	}
}
