using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels.Visitors;

/// <summary>
/// Displays a set of contex items inline
/// </summary>
public class CompositeContextItem : List<IContextItem>, IContextItem
{
	public string Text
	{
		get
		{
			throw new NotImplementedException();
		}
	}

	public ICommand Command
	{
		get
		{
			throw new NotImplementedException();
		}
	}

	public object Parameter
	{
		get
		{
			throw new NotImplementedException();
		}
	}

	public string ShortcutText
	{
		get
		{
			throw new NotImplementedException();
		}
	}

	public CompositeContextItem(Action<object> command, params string[] text)
	{
		foreach (string item in text)
		{
			Add(new ContextItem(item, command, item));
		}
	}
}
