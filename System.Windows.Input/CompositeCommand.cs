using System.Collections.Generic;
using System.Linq;

namespace System.Windows.Input;

public class CompositeCommand : List<ICommand>, ICommand
{
	public virtual event EventHandler CanExecuteChanged
	{
		add
		{
			ForEach((ICommand listItem) =>
			{
				listItem.CanExecuteChanged += value;
			});
		}
		remove
		{
			ForEach((ICommand listItem) =>
			{
				listItem.CanExecuteChanged -= value;
			});
		}
	}

	public virtual bool CanExecute(object parameter)
	{
		List<bool> results = new List<bool>();
		for (int i = 0; i < Count; i++)
		{
			results.Add(base[i].CanExecute(parameter));
		}
		if (results.Count > 0 && results.All((bool result) => result.Equals(results[0])))
		{
			return results[0];
		}
		return false;
	}

	public virtual void Execute(object parameter)
	{
		for (int i = 0; i < Count; i++)
		{
			base[i].Execute(parameter);
		}
	}
}
