using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace HavenSoft.HexManiac.Core.ViewModels;

public static class PropertyChangedEventHandlerExtensions
{
	public static void Notify(this PropertyChangedEventHandler handler, INotifyPropertyChanged sender, [CallerMemberName] string propertyName = null)
	{
		handler?.Invoke(sender, new PropertyChangedEventArgs(propertyName));
	}

	public static void Notify<T>(this PropertyChangedEventHandler handler, INotifyPropertyChanged sender, T oldValue, [CallerMemberName] string propertyName = null)
	{
		handler?.Invoke(sender, new ExtendedPropertyChangedEventArgs<T>(oldValue, propertyName));
	}

	public static void Notify(this PropertyChangedEventHandler handler, INotifyPropertyChanged sender, PropertyChangedEventArgs args)
	{
		handler?.Invoke(sender, args);
	}

	public static bool TryUpdate<T>(this PropertyChangedEventHandler handler, INotifyPropertyChanged sender, ref T field, T value, [CallerMemberName] string propertyName = null) where T : IEquatable<T>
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
		handler.Notify(sender, oldValue, propertyName);
		return true;
	}

	public static bool TryUpdateEnum<T>(this PropertyChangedEventHandler handler, INotifyPropertyChanged sender, ref T field, T value, [CallerMemberName] string propertyName = null) where T : Enum
	{
		if (field.Equals(value))
		{
			return false;
		}
		T oldValue = field;
		field = value;
		handler.Notify(sender, oldValue, propertyName);
		return true;
	}

	public static IDisposable Bind<T>(this T viewModel, string propertyName, Action<T, PropertyChangedEventArgs> handler) where T : INotifyPropertyChanged
	{
		PropertyChangedEventHandler watcher = (object? sender, PropertyChangedEventArgs e) =>
		{
			if (propertyName == e.PropertyName)
			{
				T arg = (T)sender;
				handler(arg, e);
			}
		};
		ref T reference = ref viewModel;
		PropertyChangedEventHandler value = watcher;
		reference.PropertyChanged += value;
		return new StubDisposable
		{
			Dispose = () =>
			{
				ref T reference2 = ref viewModel;
				PropertyChangedEventHandler value2 = watcher;
				reference2.PropertyChanged -= value2;
			}
		};
	}
}
