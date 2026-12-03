using System;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core;

/// <summary>
/// Represents a simple editable value with change notification.
/// </summary>
public class EditableValue<T> : ViewModelCore where T : IEquatable<T>
{
	private T field;

	public T Value
	{
		get
		{
			return this.field;
		}
		set
		{
			Set(ref this.field, value, "Value");
		}
	}
}
