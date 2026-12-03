using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public interface IToolTrayViewModel : IReadOnlyList<IToolViewModel>, IEnumerable<IToolViewModel>, IEnumerable, IReadOnlyCollection<IToolViewModel>, INotifyPropertyChanged
{
	int SelectedIndex { get; set; }

	IToolViewModel SelectedTool { get; set; }

	ICommand HideCommand { get; }

	ICommand StringToolCommand { get; }

	ICommand TableToolCommand { get; }

	ICommand CodeToolCommand { get; }

	ICommand SpriteToolCommand { get; }

	PCSTool? StringTool { get; }

	TableTool? TableTool { get; }

	CodeTool? CodeTool { get; }

	SpriteTool? SpriteTool { get; }

	LogTool? LogTool { get; }

	IDisposable DeferUpdates { get; }

	event EventHandler<string> OnError;

	event EventHandler<string> OnMessage;

	void Schedule(Action action);

	void RefreshContent();
}
