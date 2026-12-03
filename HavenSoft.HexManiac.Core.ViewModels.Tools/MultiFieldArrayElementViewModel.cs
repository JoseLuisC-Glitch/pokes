using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class MultiFieldArrayElementViewModel : ViewModelCore, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private string theme;

	private string content;

	private bool visible = true;

	private List<IMultiEnabledArrayElementViewModel> fields = new List<IMultiEnabledArrayElementViewModel>();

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

	public bool IsInError => false;

	public string ErrorText => string.Empty;

	public int ZIndex => 0;

	public ICommand Undo { get; }

	public ICommand Redo { get; }

	public string Content
	{
		get
		{
			return content;
		}
		set
		{
			Set(ref content, value, (string oldValue) =>
			{
				string[] array = content.SplitLines();
				for (int i = 0; i < fields.Count && i < array.Length; i++)
				{
					string[] array2 = array[i].Split(':', 2);
					if (array2.Length != 1)
					{
						string displayText = array2[1].Trim();
						if (fields[i] is FieldArrayElementViewModel fieldArrayElementViewModel)
						{
							fieldArrayElementViewModel.Content = displayText;
						}
						else if (fields[i] is ComboBoxArrayElementViewModel comboBoxArrayElementViewModel)
						{
							comboBoxArrayElementViewModel.FilteringComboOptions.DisplayText = displayText;
							comboBoxArrayElementViewModel.FilteringComboOptions.SelectConfirm();
						}
					}
				}
				DataChanged?.Invoke(this, EventArgs.Empty);
			}, "Content");
		}
	}

	public event EventHandler DataChanged;

	public event EventHandler DataSelected;

	public MultiFieldArrayElementViewModel(ViewPort port)
	{
		ICommand undo = port.Undo;
		ICommand redo = port.Redo;
		Undo = undo;
		Redo = redo;
	}

	public void Add(IMultiEnabledArrayElementViewModel field)
	{
		fields.Add(field);
		RecalculateBody();
	}

	public bool Filter(string filter)
	{
		foreach (IMultiEnabledArrayElementViewModel field in fields)
		{
			if (field.Name.MatchesPartial(filter))
			{
				return true;
			}
		}
		return false;
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		MultiFieldArrayElementViewModel that = other as MultiFieldArrayElementViewModel;
		if (that == null)
		{
			return false;
		}
		if (content == that.content && fields.Count == that.fields.Count)
		{
			return fields.Count.Range().All((int i) => fields[i].TryCopy(that.fields[i]));
		}
		return false;
	}

	private void RecalculateBody()
	{
		int longestName = fields.Select((IMultiEnabledArrayElementViewModel f) => f.Name.Length).Max();
		StringBuilder content = new StringBuilder();
		bool first = true;
		foreach (IMultiEnabledArrayElementViewModel field in fields)
		{
			if (!first)
			{
				content.AppendLine();
			}
			else
			{
				first = false;
			}
			content.Append(field.Name.PadRight(longestName, ' '));
			content.Append(" : ");
			if (field is FieldArrayElementViewModel field2)
			{
				content.Append(field2.Content);
			}
			else if (field is ComboBoxArrayElementViewModel combo)
			{
				content.Append(combo.FilteringComboOptions.DisplayText);
			}
		}
		this.content = content.ToString();
		NotifyPropertyChanged("Content");
	}

	public IReadOnlyList<AutocompleteItem> GetAutoComplete(string line, int caretLineIndex, int caretCharacterIndex)
	{
		string[] parts = line.Split(':', 2);
		if (parts.Length != 2)
		{
			return Array.Empty<AutocompleteItem>();
		}
		string name = parts[0].Trim();
		IMultiEnabledArrayElementViewModel field = fields.FirstOrDefault((IMultiEnabledArrayElementViewModel f) => f.Name == name);
		if (field == null)
		{
			return Array.Empty<AutocompleteItem>();
		}
		if (field is ComboBoxArrayElementViewModel combo)
		{
			string content = parts[1].Trim();
			combo.FilteringComboOptions.DisplayText = content;
			return combo.FilteringComboOptions.FilteredOptions.Select((ComboOption option) => new AutocompleteItem(option.Text, parts[0] + ": " + option.Text)
			{
				CharacterOffset = parts[0].Length
			}).ToArray();
		}
		return Array.Empty<AutocompleteItem>();
	}
}
