using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class EmptyToolTray : IToolTrayViewModel, IReadOnlyList<IToolViewModel>, IEnumerable<IToolViewModel>, IEnumerable, IReadOnlyCollection<IToolViewModel>, INotifyPropertyChanged
{
	public IToolViewModel this[int index] => EmptyTool.Instance;

	public int SelectedIndex
	{
		get
		{
			return -1;
		}
		set
		{
		}
	}

	public IToolViewModel SelectedTool
	{
		get
		{
			return EmptyTool.Instance;
		}
		set
		{
			throw new NotImplementedException();
		}
	}

	public ICommand HideCommand => new StubCommand();

	public ICommand StringToolCommand => new StubCommand();

	public ICommand TableToolCommand => new StubCommand();

	public ICommand CodeToolCommand => new StubCommand();

	public ICommand SpriteToolCommand => new StubCommand();

	public PCSTool? StringTool => null;

	public TableTool? TableTool => null;

	public CodeTool? CodeTool => null;

	public SpriteTool? SpriteTool => null;

	public LogTool? LogTool => null;

	public IDisposable DeferUpdates => new StubDisposable();

	public int Count => 0;

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event PropertyChangedEventHandler? PropertyChanged;

	public IEnumerator<IToolViewModel> GetEnumerator()
	{
		return Enumerable.Empty<IToolViewModel>().GetEnumerator();
	}

	public void RefreshContent()
	{
	}

	public void Schedule(Action action)
	{
		action();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}
}
