using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels.Visitors;

/// <summary>
/// Displays a single context item that has a submenu
/// </summary>
public class ContextItemGroup : List<IContextItem>, IContextItem
{
	public string Text { get; }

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

	public ContextItemGroup(string label)
	{
		Text = label;
	}
}
