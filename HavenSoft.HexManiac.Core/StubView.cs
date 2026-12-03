using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core;

public class StubView
{
	public List<string> PropertyNotifications { get; } = new List<string>();

	public List<string> CommandCanExecuteChangedNotifications { get; } = new List<string>();

	public List<string> EventNotifications { get; } = new List<string>();

	public StubView(INotifyPropertyChanged viewModel)
	{
		viewModel.PropertyChanged += Collect;
		foreach (PropertyInfo commandProperty in from prop in viewModel.GetType().GetProperties()
			where typeof(ICommand).IsAssignableFrom(prop.PropertyType)
			select prop)
		{
			ICommand command = (ICommand)commandProperty.GetValue(viewModel);
			if (command != null)
			{
				command.CanExecuteChanged += (object? sender, EventArgs e) =>
				{
					CommandCanExecuteChangedNotifications.Add(commandProperty.Name);
				};
			}
		}
		EventInfo[] events = viewModel.GetType().GetEvents();
		foreach (EventInfo ev in events)
		{
			EventInfo closureCapture = ev;
			try
			{
				if (ev.EventHandlerType == typeof(EventHandler))
				{
					ev.AddEventHandler(viewModel, (EventHandler)((object? sender, EventArgs e) =>
					{
						EventNotifications.Add(closureCapture.Name);
					}));
					continue;
				}
				if (ev.EventHandlerType == typeof(PropertyChangedEventHandler))
				{
					ev.AddEventHandler(viewModel, (PropertyChangedEventHandler)((object? sender, PropertyChangedEventArgs e) =>
					{
						EventNotifications.Add(closureCapture.Name);
					}));
					continue;
				}
				if (ev.EventHandlerType == typeof(NotifyCollectionChangedEventHandler))
				{
					ev.AddEventHandler(viewModel, (NotifyCollectionChangedEventHandler)((object? sender, NotifyCollectionChangedEventArgs e) =>
					{
						EventNotifications.Add(closureCapture.Name);
					}));
					continue;
				}
				Type eventParams = ev.EventHandlerType.GetMethod("Invoke").GetParameters()[1].ParameterType;
				MethodInfo create = GetType().GetMethod("CreateNotifier", BindingFlags.Instance | BindingFlags.NonPublic).MakeGenericMethod(eventParams);
				object[] name = new object[1] { closureCapture.Name };
				ev.AddEventHandler(viewModel, (Delegate)create.Invoke(this, name));
			}
			catch
			{
				Debugger.Break();
			}
		}
	}

	private EventHandler<T2> CreateNotifier<T2>(string eventName)
	{
		return (object sender, T2 e) =>
		{
			EventNotifications.Add(eventName);
		};
	}

	private void Collect(object sender, PropertyChangedEventArgs e)
	{
		PropertyNotifications.Add(e.PropertyName);
	}
}
