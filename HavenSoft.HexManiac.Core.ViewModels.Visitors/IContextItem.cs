using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels.Visitors;

public interface IContextItem
{
	string Text { get; }

	ICommand Command { get; }

	object Parameter { get; }

	string ShortcutText { get; }
}
