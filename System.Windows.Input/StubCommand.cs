using HavenSoft.AutoImplement.Delegation;

namespace System.Windows.Input;

public class StubCommand : ICommand
{
	public EventImplementation<EventArgs> CanExecuteChanged = new EventImplementation<EventArgs>();

	public Func<object, bool> CanExecute { get; set; }

	public Action<object> Execute { get; set; }

	event EventHandler ICommand.CanExecuteChanged
	{
		add
		{
			CanExecuteChanged.add(value.Invoke);
		}
		remove
		{
			CanExecuteChanged.remove(value.Invoke);
		}
	}

	bool ICommand.CanExecute(object parameter)
	{
		if (CanExecute != null)
		{
			return CanExecute(parameter);
		}
		return false;
	}

	void ICommand.Execute(object parameter)
	{
		if (Execute != null)
		{
			Execute(parameter);
		}
	}
}
