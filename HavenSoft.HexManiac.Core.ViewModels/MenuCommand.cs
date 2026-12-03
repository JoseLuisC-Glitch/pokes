using System;
using System.ComponentModel;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels;

public record MenuCommand(string Text, Action Execute, Func<bool> CanExecute = null) : INotifyPropertyChanged, IMenuCommand, ICommand
{
	public event EventHandler? CanExecuteChanged;

	public event PropertyChangedEventHandler? PropertyChanged;

	bool ICommand.CanExecute(object? parameter)
	{
		return CanExecute?.Invoke() ?? true;
	}

	void ICommand.Execute(object? parameter)
	{
		Execute?.Invoke();
	}
}
public record MenuCommand<T>(string Text, Action<T> Execute, Func<T, bool> CanExecute = null) : INotifyPropertyChanged, IMenuCommand, ICommand
{
	public T Parameter { get; init; }

	public event EventHandler? CanExecuteChanged;

	public event PropertyChangedEventHandler? PropertyChanged;

	bool ICommand.CanExecute(object? parameter)
	{
		if (!((parameter ?? ((object)Parameter)) is T arg))
		{
			return false;
		}
		return CanExecute?.Invoke(arg) ?? true;
	}

	void ICommand.Execute(object? parameter)
	{
		if ((parameter ?? ((object)Parameter)) is T arg)
		{
			Execute?.Invoke(arg);
		}
	}
}
