using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class SearchResultsTools : IToolTrayViewModel, IReadOnlyList<IToolViewModel>, IEnumerable<IToolViewModel>, IEnumerable, IReadOnlyCollection<IToolViewModel>, INotifyPropertyChanged
{
	public ICommand HideCommand { get; } = new StubCommand();

	public ICommand StringToolCommand { get; } = new StubCommand();

	public ICommand TableToolCommand { get; } = new StubCommand();

	public ICommand SpriteToolCommand { get; } = new StubCommand();

	public ICommand CodeToolCommand { get; } = new StubCommand();

	public PCSTool? StringTool => null;

	public TableTool? TableTool => null;

	public SpriteTool? SpriteTool => null;

	public CodeTool? CodeTool => null;

	public LogTool? LogTool => null;

	public IDisposable DeferUpdates => new StubDisposable();

	public IToolViewModel this[int index] => null;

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
			return null;
		}
		set
		{
		}
	}

	public int Count => 0;

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event PropertyChangedEventHandler PropertyChanged;

	public void Schedule(Action action)
	{
		action();
	}

	public void RefreshContent()
	{
	}

	public IEnumerator<IToolViewModel> GetEnumerator()
	{
		return new List<IToolViewModel>().GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return new List<IToolViewModel>().GetEnumerator();
	}
}
