using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class ToolTray : ViewModelCore, IToolTrayViewModel, IReadOnlyList<IToolViewModel>, IEnumerable<IToolViewModel>, IEnumerable, IReadOnlyCollection<IToolViewModel>, INotifyPropertyChanged
{
	private readonly IList<IToolViewModel> tools;

	private readonly StubCommand hideCommand;

	private readonly StubCommand stringToolCommand;

	private readonly StubCommand tableToolCommand;

	private readonly StubCommand codeToolCommand;

	private readonly StubCommand spriteToolCommand;

	private readonly StubCommand logToolCommand;

	private readonly HashSet<Action> deferredWork = new HashSet<Action>();

	private readonly IDataModel model;

	private readonly Selection selection;

	private int selectedIndex;

	private bool runningDeferredWork;

	private StubDisposable currentDeferralToken;

	public int SelectedIndex
	{
		get
		{
			return selectedIndex;
		}
		set
		{
			if (!TryUpdate(ref selectedIndex, value, "SelectedIndex"))
			{
				return;
			}
			hideCommand.CanExecuteChanged.Invoke(hideCommand, EventArgs.Empty);
			RequestMenuClose?.Invoke(this, EventArgs.Empty);
			using (ModelCacheScope.CreateScope(model))
			{
				if (SelectedTool == TableTool)
				{
					TableTool.DataForCurrentRunChanged();
				}
				if (SelectedTool == SpriteTool)
				{
					SpriteTool.DataForCurrentRunChanged();
				}
				if (SelectedTool == StringTool)
				{
					StringTool.DataForCurrentRunChanged();
				}
				if (SelectedTool == LogTool)
				{
					LogTool.DataForCurrentRunChanged();
				}
				CodeTool.IsSelected = SelectedTool == CodeTool;
			}
		}
	}

	public IToolViewModel SelectedTool
	{
		get
		{
			if (selectedIndex != -1)
			{
				return tools[selectedIndex];
			}
			return null;
		}
		set
		{
			SelectedIndex = this.IndexOf(value);
		}
	}

	public int Count => tools.Count;

	public IToolViewModel this[int index] => tools[index];

	public ICommand HideCommand => hideCommand;

	public ICommand StringToolCommand => stringToolCommand;

	public ICommand TableToolCommand => tableToolCommand;

	public ICommand CodeToolCommand => codeToolCommand;

	public ICommand SpriteToolCommand => spriteToolCommand;

	public ICommand LogToolCommand => logToolCommand;

	public PCSTool StringTool => (PCSTool)tools[1];

	public TableTool TableTool => (TableTool)tools[0];

	public CodeTool CodeTool => (CodeTool)tools[3];

	public SpriteTool SpriteTool => (SpriteTool)tools[2];

	public LogTool LogTool => (LogTool)tools[4];

	public IDisposable DeferUpdates
	{
		get
		{
			currentDeferralToken = new StubDisposable
			{
				Dispose = () =>
				{
					List<Action> list = deferredWork.ToList();
					runningDeferredWork = true;
					currentDeferralToken = null;
					using (new StubDisposable
					{
						Dispose = () =>
						{
							runningDeferredWork = false;
						}
					})
					{
						foreach (Action current in list)
						{
							current();
							deferredWork.Remove(current);
						}
					}
				}
			};
			return currentDeferralToken;
		}
	}

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event EventHandler RequestMenuClose;

	public ToolTray(Singletons singletons, IDataModel model, Selection selection, ChangeHistory<ModelDelta> history, ViewPort viewPort)
	{
		ToolTray toolTray = this;
		this.model = model;
		this.selection = selection;
		tools = new IToolViewModel[5]
		{
			new TableTool(model, selection, history, viewPort, this, singletons.WorkDispatcher),
			new PCSTool(viewPort, history, this),
			new SpriteTool(viewPort, history),
			new CodeTool(singletons, viewPort, selection, history, viewPort),
			new LogTool()
		};
		tableToolCommand = commandFor(0);
		stringToolCommand = commandFor(1);
		spriteToolCommand = commandFor(2);
		codeToolCommand = commandFor(3);
		logToolCommand = commandFor(4);
		hideCommand = new StubCommand
		{
			CanExecute = (object arg) => toolTray.SelectedIndex != -1,
			Execute = (object arg) =>
			{
				toolTray.SelectedIndex = -1;
			}
		};
		SelectedIndex = 0;
		StringTool.OnError += (object? sender, string e) =>
		{
			toolTray.OnError?.Invoke(toolTray, e);
		};
		TableTool.OnError += (object? sender, string e) =>
		{
			toolTray.OnError?.Invoke(toolTray, e);
		};
		TableTool.OnMessage += (object? sender, string e) =>
		{
			toolTray.OnMessage?.Invoke(toolTray, e);
		};
		TableTool.RequestMenuClose += (object? sender, EventArgs e) =>
		{
			toolTray.RequestMenuClose?.Invoke(toolTray, e);
		};
		StubCommand commandFor(int i)
		{
			return new StubCommand
			{
				CanExecute = ICommandExtensions.CanAlwaysExecute,
				Execute = (object arg) =>
				{
					using (ModelCacheScope.CreateScope(model))
					{
						toolTray.SelectedIndex = ((toolTray.selectedIndex == i) ? (-1) : i);
						toolTray.tools[i].DataForCurrentRunChanged();
					}
				}
			};
		}
	}

	public void Schedule(Action action)
	{
		if (currentDeferralToken != null)
		{
			deferredWork.Add(action);
		}
		else
		{
			action();
		}
	}

	public void RefreshContent()
	{
		selection.Scroll.DataLength = model.Count;
		StringTool.DataForCurrentRunChanged();
		TableTool.DataForCurrentRunChanged();
		SpriteTool.DataForCurrentRunChanged();
		CodeTool.DataForCurrentRunChanged();
		LogTool.DataForCurrentRunChanged();
	}

	public IEnumerator<IToolViewModel> GetEnumerator()
	{
		return tools.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}
}
