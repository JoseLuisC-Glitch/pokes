using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core;

/// <summary>
/// Conventions-based ICommand implementation.
/// Given a name of an {Execute} method,
/// it searches for a Can{Execute} method and a Can{Execute}Changed event.
/// The Can{Execute} method and Can{Execute}Changed event are optional.
/// </summary>
public class MethodCommand : ICommand
{
	private object context;

	public object Context
	{
		get
		{
			return context;
		}
		set
		{
			object oldContext = context;
			context = value;
			SetupFromContext(oldContext, context);
			RaiseCanExecuteChanged(this, EventArgs.Empty);
		}
	}

	public string ExecuteName { get; }

	public string CanExecuteName { get; }

	public string CanExecuteChangedName { get; }

	public event EventHandler CanExecuteChanged;

	/// <param name="context">The object that has the members.</param>
	/// <param name="executeMethodName">The name to use for the Execute method.</param>
	public MethodCommand(object context, string executeMethodName, string canExecuteMethodName = null, string canExecuteChangedEventName = null)
	{
		ExecuteName = executeMethodName;
		CanExecuteName = canExecuteMethodName ?? ("Can" + ExecuteName);
		CanExecuteChangedName = canExecuteChangedEventName ?? ("Can" + ExecuteName + "Changed");
		Context = context;
	}

	private void SetupFromContext(object oldContext, object newContext)
	{
		if (oldContext != null)
		{
			EventInfo contextEvent = oldContext.GetType().GetEvent(CanExecuteChangedName);
			if (contextEvent != null)
			{
				contextEvent.RemoveEventHandler(oldContext, new EventHandler(RaiseCanExecuteChanged));
			}
			if (oldContext is INotifyPropertyChanged vm)
			{
				vm.PropertyChanged -= OnContextPropertyChanged;
			}
		}
		if (newContext != null)
		{
			EventInfo contextEvent2 = newContext.GetType().GetEvent(CanExecuteChangedName);
			if (contextEvent2 != null)
			{
				contextEvent2.AddEventHandler(newContext, new EventHandler(RaiseCanExecuteChanged));
			}
			if (newContext is INotifyPropertyChanged vm2)
			{
				vm2.PropertyChanged += OnContextPropertyChanged;
			}
		}
	}

	private void OnContextPropertyChanged(object sender, PropertyChangedEventArgs e)
	{
		if (!(e.PropertyName != CanExecuteName))
		{
			RaiseCanExecuteChanged(this, e);
		}
	}

	private void RaiseCanExecuteChanged(object sender, EventArgs e)
	{
		CanExecuteChanged?.Invoke(this, e);
	}

	/// <summary>
	/// Defaults to true if no Can{Execute} method is found.
	/// </summary>
	public bool CanExecute(object parameter)
	{
		if (Context == null)
		{
			return false;
		}
		MethodInfo canExecuteMethod = Context.GetType().GetMethod(CanExecuteName);
		if ((from m in Context.GetType().GetMethods()
			where m.Name == ExecuteName && m.GetParameters().Length < 2
			select m).ToList().Count != 1)
		{
			return false;
		}
		if (canExecuteMethod == null)
		{
			PropertyInfo canExecuteProperty = Context.GetType().GetProperty(CanExecuteName);
			if (canExecuteProperty == null || canExecuteProperty.PropertyType != typeof(bool))
			{
				return true;
			}
			return ((bool?)canExecuteProperty.GetValue(Context)) ?? true;
		}
		if (canExecuteMethod.ReturnType != typeof(bool))
		{
			return true;
		}
		return canExecuteMethod.GetParameters().Length switch
		{
			0 => (canExecuteMethod.Invoke(Context, Array.Empty<object>()) as bool?) ?? true, 
			1 => (canExecuteMethod.Invoke(Context, new object[1] { parameter }) as bool?) ?? true, 
			_ => true, 
		};
	}

	public void Execute(object parameter)
	{
		MethodInfo execute = Context.GetType().GetMethods().Single((MethodInfo m) => m.Name == ExecuteName && m.GetParameters().Length < 2);
		if (execute == null)
		{
			return;
		}
		object result;
		try
		{
			result = execute.GetParameters().Length switch
			{
				0 => execute.Invoke(Context, Array.Empty<object>()), 
				1 => execute.Invoke(Context, new object[1] { parameter }), 
				_ => throw new InvalidOperationException(ExecuteName + ": too many parameters!"), 
			};
		}
		catch (TargetInvocationException ex)
		{
			throw ex.InnerException;
		}
		if (!(result is Task task))
		{
			return;
		}
		task.ContinueWith((Task t) =>
		{
			if (t.Exception == null)
			{
				return;
			}
			if (t.Exception.InnerExceptions.Count == 1)
			{
				throw t.Exception.InnerExceptions[0];
			}
			throw t.Exception;
		}, TaskContinuationOptions.OnlyOnFaulted);
	}
}
