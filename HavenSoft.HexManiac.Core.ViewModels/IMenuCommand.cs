using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels;

public interface IMenuCommand : ICommand
{
	string Text { get; }
}
