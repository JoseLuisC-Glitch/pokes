using System.ComponentModel;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class ExtendedPropertyChangedEventArgs<T> : PropertyChangedEventArgs
{
	public T OldValue { get; }

	public ExtendedPropertyChangedEventArgs(T oldValue, string propertyName)
		: base(propertyName)
	{
		OldValue = oldValue;
	}
}
