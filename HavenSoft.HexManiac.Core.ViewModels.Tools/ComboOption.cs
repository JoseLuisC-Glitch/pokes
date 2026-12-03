using System.Collections.Generic;
using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

/// <summary>
/// This exists to wrap a string, just so that WPF doesn't mess up the combo-box selection in the case of multiple indexes having the same text.
/// </summary>
public class ComboOption : INotifyPropertyChanged
{
	public virtual bool DisplayAsText => true;

	public string Text { get; }

	public int Index { get; }

	event PropertyChangedEventHandler INotifyPropertyChanged.PropertyChanged
	{
		add
		{
		}
		remove
		{
		}
	}

	public ComboOption(string text, int index)
	{
		Text = text;
		Index = index;
	}

	public override string ToString()
	{
		return Text;
	}

	public static IEnumerable<ComboOption> Convert(IEnumerable<string> options)
	{
		int count = 0;
		foreach (string option in options)
		{
			yield return new ComboOption(option, count);
			count++;
		}
	}
}
