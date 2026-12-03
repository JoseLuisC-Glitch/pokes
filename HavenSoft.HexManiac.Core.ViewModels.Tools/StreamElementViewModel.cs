using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public abstract class StreamElementViewModel : ViewModelCore, IStreamArrayElementViewModel, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private bool visible = true;

	private int usageCount;

	private readonly StubCommand repoint = new StubCommand();

	private readonly StubCommand repointAll = new StubCommand();

	private readonly StubCommand createNew = new StubCommand();

	private string theme;

	private string errorText;

	private int zIndex;

	private EventHandler<(int originalStart, int newStart)> dataMoved;

	private EventHandler dataChanged;

	private EventHandler dataSelected;

	private bool overrideCopyAttempt;

	public ViewPort ViewPort { get; }

	public IDataModel Model { get; }

	public int Start { get; protected set; }

	public string RunFormat { get; protected set; }

	public bool Visible
	{
		get
		{
			return visible;
		}
		set
		{
			Set(ref visible, value, "Visible");
		}
	}

	public ICommand Undo { get; }

	public ICommand Redo { get; }

	public bool ShowContent => UsageCount != 0;

	public SplitterArrayElementViewModel Parent { get; set; }

	public int UsageCount
	{
		get
		{
			return usageCount;
		}
		set
		{
			if (TryUpdate(ref usageCount, value, "UsageCount"))
			{
				NotifyPropertyChanged("ShowContent");
				NotifyPropertyChanged("CanRepoint");
				NotifyPropertyChanged("CanRepointAll");
				NotifyPropertyChanged("HasMultipleUses");
				NotifyPropertyChanged("CanCreateNew");
				repoint.CanExecuteChanged.Invoke(repoint, EventArgs.Empty);
				createNew.CanExecuteChanged.Invoke(createNew, EventArgs.Empty);
			}
		}
	}

	public bool HasMultipleUses => UsageCount > 1;

	public bool CanRepoint
	{
		get
		{
			if (!CanCreateNew)
			{
				if (UsageCount <= 1 && !DataIsValidButNoRun)
				{
					return DataIsNotValid;
				}
				return true;
			}
			return false;
		}
	}

	public bool CanRepointAll => UsageCount > 2;

	public bool DataIsValidButNoRun
	{
		get
		{
			int destination = Model.ReadPointer(Start);
			if (destination < 0 || destination >= Model.Count)
			{
				return false;
			}
			IFormattedRun run = Model.GetNextRun(destination);
			if (run.Start == destination)
			{
				return false;
			}
			run = new NoInfoRun(destination, new SortedSpan<int>(Start));
			return !Model.FormatRunFactory.GetStrategy(RunFormat).TryParseData(Model, string.Empty, destination, ref run).HasError;
		}
	}

	public bool DataIsNotValid
	{
		get
		{
			int destination = Model.ReadPointer(Start);
			if (destination < 0 || destination >= Model.Count)
			{
				return true;
			}
			IFormattedRun run = Model.GetNextRun(destination);
			if (run.Start != destination)
			{
				return true;
			}
			using (ModelCacheScope.CreateScope(Model))
			{
				return Model.FormatRunFactory.GetStrategy(RunFormat).TryParseData(Model, string.Empty, destination, ref run).HasError;
			}
		}
	}

	public ICommand Repoint => repoint;

	public ICommand RepointAll => repointAll;

	public bool CanCreateNew => UsageCount == 0;

	public ICommand CreateNew => createNew;

	public string Theme
	{
		get
		{
			return theme;
		}
		set
		{
			Set(ref theme, value, "Theme");
		}
	}

	public bool IsInError => !string.IsNullOrEmpty(ErrorText);

	public string ErrorText
	{
		get
		{
			return errorText;
		}
		set
		{
			TryUpdate(ref errorText, value, "ErrorText");
		}
	}

	public string ParentName { get; private set; }

	public int ZIndex
	{
		get
		{
			return zIndex;
		}
		private set
		{
			Set(ref zIndex, value, "ZIndex");
		}
	}

	public event EventHandler<(int originalStart, int newStart)> DataMoved
	{
		add
		{
			dataMoved = (EventHandler<(int, int)>)Delegate.Combine(dataMoved, value);
		}
		remove
		{
			dataMoved = (EventHandler<(int, int)>)Delegate.Remove(dataMoved, value);
		}
	}

	public event EventHandler DataChanged
	{
		add
		{
			dataChanged = (EventHandler)Delegate.Combine(dataChanged, value);
		}
		remove
		{
			dataChanged = (EventHandler)Delegate.Remove(dataChanged, value);
		}
	}

	public event EventHandler DataSelected
	{
		add
		{
			dataSelected = (EventHandler)Delegate.Combine(dataSelected, value);
		}
		remove
		{
			dataSelected = (EventHandler)Delegate.Remove(dataSelected, value);
		}
	}

	public IReadOnlyList<AutocompleteItem> GetAutoCompleteOptions(string line, int caretLineIndex, int caretCharacterIndex)
	{
		int destination = Model.ReadPointer(Start);
		if (Model.GetNextRun(destination) is IStreamRun streamRun)
		{
			IReadOnlyList<AutocompleteItem> options = streamRun.GetAutoCompleteOptions(line, caretLineIndex, caretCharacterIndex);
			if (options != null && options.Count > 0)
			{
				ZIndex = 1;
			}
			return options;
		}
		return new List<AutocompleteItem>();
	}

	public void ClearAutocomplete()
	{
		ZIndex = 0;
	}

	protected void RaiseDataMoved(int originalStart, int newStart)
	{
		dataMoved?.Invoke(this, (originalStart, newStart));
	}

	protected void RaiseDataChanged()
	{
		dataChanged?.Invoke(this, EventArgs.Empty);
	}

	protected void RaiseDataSelected()
	{
		dataSelected?.Invoke(this, EventArgs.Empty);
	}

	public StreamElementViewModel(ViewPort viewPort, string parentName, string runFormat, int start)
	{
		ViewPort = viewPort;
		Model = viewPort.Model;
		Start = start;
		RunFormat = runFormat;
		ParentName = parentName;
		Undo = ViewPort.Undo;
		Redo = ViewPort.Redo;
		repoint.CanExecute = (object arg) => CanRepoint;
		repoint.Execute = ExecuteRepoint;
		repointAll.CanExecute = (object arg) => CanRepointAll;
		repointAll.Execute = ExecuteRepointAll;
		createNew.CanExecute = (object arg) => CanCreateNew;
		createNew.Execute = ExecuteCreateNew;
		int destination = Model.ReadPointer(Start);
		if (destination == -134217728)
		{
			UsageCount = 0;
			return;
		}
		IFormattedRun run = Model.GetNextRun(destination);
		UsageCount = ((run is IStreamRun || run is ITableRun) ? (run.PointerSources?.Count ?? 0) : 0);
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is StreamElementViewModel that))
		{
			return false;
		}
		if (overrideCopyAttempt)
		{
			return true;
		}
		using (DeferPropertyNotifications())
		{
			if (!TryCopy(that))
			{
				return false;
			}
			UsageCount = that.UsageCount;
			ErrorText = that.ErrorText;
			dataMoved = that.dataMoved;
			dataChanged = that.dataChanged;
			dataSelected = that.dataSelected;
			Start = that.Start;
			RunFormat = that.RunFormat;
			Visible = that.Visible;
			ParentName = that.ParentName;
			NotifyPropertyChanged("CanRepoint");
			NotifyPropertyChanged("CanRepointAll");
			repoint.RaiseCanExecuteChanged();
			NotifyPropertyChanged("DataIsValidButNoRun");
			NotifyPropertyChanged("ParentName");
			return true;
		}
	}

	protected IDisposable PreventSelfCopy()
	{
		overrideCopyAttempt = true;
		return new StubDisposable
		{
			Dispose = () =>
			{
				overrideCopyAttempt = false;
			}
		};
	}

	protected abstract bool TryCopy(StreamElementViewModel other);

	private void ExecuteRepoint(object arg)
	{
		ViewPort.RepointToNewCopy(Start);
		RefreshCount();
	}

	private void ExecuteRepointAll(object arg)
	{
		int destination = Model.ReadPointer(Start);
		List<int> sources = Model.GetNextRun(destination).PointerSources.Skip(1).ToList();
		RepointAllAsync(sources).ContinueWith((Task<ErrorInfo> completedTask) =>
		{
			ViewPort.ClearProgress();
			RefreshCount();
		}, TaskContinuationOptions.ExecuteSynchronously);
	}

	private async Task<ErrorInfo> RepointAllAsync(IReadOnlyList<int> sources)
	{
		int buffer = ViewPort.Model.FreeSpaceBuffer;
		ViewPort.Model.FreeSpaceBuffer = 0;
		int groupSize = Math.Max(1, sources.Count / 100);
		for (int i = 0; i < sources.Count; i++)
		{
			ViewPort.RepointToNewCopy(sources[i]);
			if (i % groupSize == 0)
			{
				await ViewPort.UpdateProgress((double)(i + 1) / (double)sources.Count);
			}
		}
		ViewPort.Model.FreeSpaceBuffer = buffer;
		return ErrorInfo.NoError;
	}

	private void ExecuteCreateNew(object arg)
	{
		ViewPort.RepointToNewCopy(Start);
		RefreshCount();
	}

	private void RefreshCount()
	{
		ViewPort.Refresh();
		UsageCount = 1;
		dataChanged?.Invoke(this, EventArgs.Empty);
		if (ParentName != "layout" || !(Model.GetNextRun(Start) is TableStreamRun { ElementCount: 1, PointerSources: not null } mapRun) || mapRun.PointerSources.Count != 1 || !(Model.GetNextRun(mapRun.PointerSources[0]) is TableStreamRun { PointerSources: not null } bankRun) || bankRun.PointerSources.Count != 1)
		{
			return;
		}
		ITableRun mapTable = Model.GetNextRun(bankRun.PointerSources[0]) as ITableRun;
		if (mapTable == Model.GetNextAnchor("data.maps.banks"))
		{
			int bankNumber = mapTable.ConvertByteOffsetToArrayOffset(bankRun.PointerSources[0]).ElementIndex;
			int mapNumber = bankRun.ConvertByteOffsetToArrayOffset(mapRun.PointerSources[0]).ElementIndex;
			DataMovedEventArgs repointInfo = BlockMapViewModel.UpdateLayoutID(Model, bankNumber, mapNumber, () => ViewPort.CurrentChange);
			if (repointInfo != null)
			{
				ViewPort.RaiseMessage($"{repointInfo.Type} moved to {repointInfo.Address:X6}");
			}
		}
	}
}
