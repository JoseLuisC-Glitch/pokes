using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// Utility base-class that adds the PropertyChanged event and adds protected methods to simplify calling it.
/// It also adds protected methods to simplify the creation of commands.
/// </summary>
public class ViewModelCore : ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private int deferCount;

	private int silenceCount;

	private ISet<string> deferredPropertyNotifications;

	private readonly Stack<List<IDisposable>> silenceScopes = new Stack<List<IDisposable>>();

	private readonly List<ICanSilencePropertyNotifications> silentChildren = new List<ICanSilencePropertyNotifications>();

	public event PropertyChangedEventHandler PropertyChanged;

	protected void AddSilentChild(ICanSilencePropertyNotifications child)
	{
		silentChildren.Add(child);
		if (silenceScopes.Count > 0)
		{
			silenceScopes.Peek().Add(child.SilencePropertyNotifications());
		}
	}

	protected void RemoveSilentChild(ICanSilencePropertyNotifications child)
	{
		silentChildren.Remove(child);
	}

	protected void ClearSilentChildren()
	{
		silentChildren.Clear();
	}

	public IDisposable SilencePropertyNotifications()
	{
		silenceCount++;
		silenceScopes.Push(silentChildren.Select((ICanSilencePropertyNotifications child) => child.SilencePropertyNotifications()).ToList());
		bool disposed = false;
		return new StubDisposable
		{
			Dispose = () =>
			{
				if (!disposed)
				{
					disposed = true;
					silenceCount--;
					silenceScopes.Pop().ForEach((IDisposable scope) =>
					{
						scope.Dispose();
					});
				}
			}
		};
	}

	public IDisposable DeferPropertyNotifications()
	{
		deferCount++;
		if (deferredPropertyNotifications == null)
		{
			deferredPropertyNotifications = new HashSet<string>();
		}
		bool disposed = false;
		return new StubDisposable
		{
			Dispose = () =>
			{
				if (!disposed)
				{
					disposed = true;
					deferCount--;
					if (deferCount == 0)
					{
						string[] propertyNames = deferredPropertyNotifications.ToArray();
						deferredPropertyNotifications = null;
						NotifyPropertiesChanged(propertyNames);
					}
				}
			}
		};
	}

	protected void NotifyPropertyChanged([CallerMemberName] string propertyName = null)
	{
		if (silenceCount <= 0)
		{
			if (deferredPropertyNotifications != null)
			{
				deferredPropertyNotifications.Add(propertyName);
			}
			else
			{
				PropertyChanged?.Notify(this, propertyName);
			}
		}
	}

	/// <summary>
	/// The oldValue will not be stored / notified if we're deferring property notifications
	/// </summary>
	protected void NotifyPropertyChanged<T>(T oldValue, [CallerMemberName] string propertyName = null)
	{
		if (silenceCount <= 0)
		{
			if (deferredPropertyNotifications != null)
			{
				deferredPropertyNotifications.Add(propertyName);
			}
			else
			{
				PropertyChanged?.Notify(this, oldValue, propertyName);
			}
		}
	}

	protected void NotifyPropertiesChanged(params string[] propertyNames)
	{
		foreach (string name in propertyNames)
		{
			NotifyPropertyChanged(name);
		}
	}

	protected void NotifyPropertyChanged(PropertyChangedEventArgs args)
	{
		PropertyChanged?.Notify(this, args);
	}

	/// <summary>
	/// Utility function to make writing property updates easier.
	/// If the backing field's value does not match the new value, the backing field is updated and PropertyChanged gets called.
	/// </summary>
	/// <typeparam name="T">The type of the property being updated.</typeparam>
	/// <param name="backingField">A reference to the backing field of the property being changed.</param>
	/// <param name="newValue">The new value for the property.</param>
	/// <param name="propertyName">The name of the property to notify on. If the property is the caller, the compiler will figure this parameter out automatically.</param>
	/// <returns>false if the data did not need to be updated, true if it did.</returns>
	protected bool TryUpdate<T>(ref T field, T value, [CallerMemberName] string propertyName = null) where T : IEquatable<T>
	{
		if (field == null && value == null)
		{
			return false;
		}
		if (field != null && field.Equals(value))
		{
			return false;
		}
		T oldValue = field;
		field = value;
		NotifyPropertyChanged(oldValue, propertyName);
		return true;
	}

	protected void Set<T>(ref T field, T value, Action<T> changeHandler, [CallerMemberName] string propertyName = null) where T : IEquatable<T>
	{
		T oldValue = field;
		if (TryUpdate(ref field, value, propertyName))
		{
			changeHandler?.Invoke(oldValue);
		}
	}

	protected void SetEnum<T>(ref T field, T value, Action<T> changeHandler, [CallerMemberName] string propertyName = null) where T : Enum
	{
		T oldValue = field;
		if (PropertyChanged.TryUpdateEnum(this, ref field, value, propertyName))
		{
			changeHandler?.Invoke(oldValue);
		}
	}

	protected void Set<T>(ref T field, T value, [CallerMemberName] string propertyName = null) where T : IEquatable<T>
	{
		Set(ref field, value, null, propertyName);
	}

	protected void SetEnum<T>(ref T field, T value, [CallerMemberName] string propertyName = null) where T : Enum
	{
		SetEnum(ref field, value, null, propertyName);
	}

	protected bool TryUpdateEnum<T>(ref T backingField, T newValue, [CallerMemberName] string propertyName = null) where T : Enum
	{
		return PropertyChanged.TryUpdateEnum(this, ref backingField, newValue, propertyName);
	}

	protected bool TryUpdateSequence<T, U>(ref T backingField, T newValue, [CallerMemberName] string propertyName = null) where T : IEnumerable<U> where U : IEquatable<U>
	{
		if (backingField == null && newValue == null)
		{
			return false;
		}
		if (backingField != null && backingField.Count() == newValue.Count())
		{
			bool allMatch = true;
			foreach (var pair in backingField.Zip(newValue, (U a, U b) => (a: a, b: b)))
			{
				var (val, _) = pair;
				if (!val.Equals(pair.b))
				{
					allMatch = false;
					break;
				}
			}
			if (allMatch)
			{
				return false;
			}
		}
		T oldValue = backingField;
		backingField = newValue;
		NotifyPropertyChanged(oldValue, propertyName);
		return true;
	}

	protected StubCommand StubCommand<T>(ref StubCommand field, Action<T> execute, Func<T, bool> canExecute = null)
	{
		if (field != null)
		{
			return field;
		}
		field = new StubCommand
		{
			Execute = (object arg) =>
			{
				execute((arg is T val) ? val : default(T));
			},
			CanExecute = (object arg) => canExecute?.Invoke((T)arg) ?? true
		};
		return field;
	}

	protected StubCommand StubCommand(ref StubCommand field, Action execute, Func<bool> canExecute = null)
	{
		if (field != null)
		{
			return field;
		}
		field = new StubCommand
		{
			Execute = (object arg) =>
			{
				execute();
			},
			CanExecute = (object arg) => canExecute?.Invoke() ?? true
		};
		return field;
	}

	protected static IDisposable Scope<T>(ref T field, T value, Action<T> lambda)
	{
		T originalValue = field;
		StubDisposable result = new StubDisposable
		{
			Dispose = () =>
			{
				lambda(originalValue);
			}
		};
		field = value;
		return result;
	}
}
