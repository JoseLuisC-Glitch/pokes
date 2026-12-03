using System;
using System.ComponentModel;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class ButtonArrayElementViewModel : ViewModelCore, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private string theme;

	private bool visible = true;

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

	public bool IsInError => false;

	public string ErrorText => string.Empty;

	public int ZIndex => 0;

	public string Text { get; private set; }

	public string ToolTipText { get; private set; }

	public ICommand Command { get; private set; }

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

	event EventHandler IArrayElementViewModel.DataChanged
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler IArrayElementViewModel.DataSelected
	{
		add
		{
		}
		remove
		{
		}
	}

	public ButtonArrayElementViewModel(string text, Action action)
	{
		Text = text;
		ToolTipText = text;
		Command = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				action();
			}
		};
	}

	public ButtonArrayElementViewModel(string text, string toolTip, Action action)
	{
		Text = text;
		ToolTipText = toolTip;
		Command = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				action();
			}
		};
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is ButtonArrayElementViewModel button))
		{
			return false;
		}
		if (Text != button.Text)
		{
			return false;
		}
		if (ToolTipText != button.ToolTipText)
		{
			return false;
		}
		Command = button.Command;
		Visible = other.Visible;
		NotifyPropertyChanged("Command");
		return true;
	}
}
