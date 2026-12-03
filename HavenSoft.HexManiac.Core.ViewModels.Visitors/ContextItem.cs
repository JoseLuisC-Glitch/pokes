using System;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels.Visitors;

public class ContextItem : IContextItem
{
	public string Text { get; }

	public ICommand Command { get; }

	public object Parameter { get; }

	public string ShortcutText { get; set; }

	public ContextItem(string text, Action<object> action, object parameter = null)
	{
		Text = text;
		Command = new StubCommand
		{
			CanExecute = ((action == null) ? ((Func<object, bool>)((object sender) => false)) : new Func<object, bool>(ICommandExtensions.CanAlwaysExecute)),
			Execute = action
		};
		Parameter = parameter;
	}
}
