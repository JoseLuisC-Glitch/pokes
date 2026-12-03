using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels.Visitors;

public class DisabledContextItem : IContextItem
{
	public string Text { get; }

	public ICommand Command { get; }

	public object Parameter { get; }

	public string ShortcutText { get; set; }

	public DisabledContextItem(string text, object parameter = null)
	{
		Text = text;
		Command = new StubCommand
		{
			CanExecute = (object arg) => false,
			Execute = (object arg) =>
			{
			}
		};
		Parameter = parameter;
	}
}
