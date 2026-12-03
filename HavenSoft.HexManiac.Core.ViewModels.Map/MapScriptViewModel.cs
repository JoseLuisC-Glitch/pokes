using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class MapScriptViewModel : ViewModelCore
{
	private readonly IEditableViewPort viewPort;

	private readonly EventTemplate eventTemplate;

	private readonly int start;

	private int scriptType;

	private int address;

	private string displayAddress;

	public bool HasSubScripts
	{
		get
		{
			if (scriptType != 2)
			{
				return scriptType == 4;
			}
			return true;
		}
	}

	public bool MoreScriptsTruncated { get; }

	public bool ShowMapScript => !MoreScriptsTruncated;

	public ObservableCollection<VisualOption> ScriptOptions { get; } = new ObservableCollection<VisualOption>();

	public ObservableCollection<MapSubScriptViewModel> SubScripts { get; } = new ObservableCollection<MapSubScriptViewModel>();

	public int ScriptTypeIndex
	{
		get
		{
			return scriptType - 1;
		}
		set
		{
			Set(ref scriptType, value + 1, (int arg) =>
			{
				NotifyPropertyChanged("HasSubScripts");
				IDataModel model = viewPort.Model;
				ModelDelta currentChange = viewPort.ChangeHistory.CurrentChange;
				if ((arg == 2 || arg == 4) && scriptType != 2 && scriptType != 4)
				{
					int num;
					if (SubScripts.Count == 0)
					{
						num = model.FindFreeSpace(model.FreeSpaceStart, 2);
						currentChange.ChangeData(model, num, 2);
						model.ObserveRunWritten(currentChange, new XSERun(num));
					}
					else
					{
						num = model.ReadPointer(SubScripts[0].Start + 4);
					}
					model.UpdateArrayPointer(currentChange, null, null, -1, start + 1, num);
					address = num;
					displayAddress = $"<{address:X6}>";
					NotifyPropertyChanged("Address");
					Load();
				}
				else if ((scriptType == 2 || scriptType == 4) && arg != 2 && arg != 4)
				{
					int num2 = model.FindFreeSpace(model.FreeSpaceStart, 10);
					model.WriteMultiByteValue(num2, 2, currentChange, 16384);
					model.WriteMultiByteValue(num2 + 2, 2, currentChange, 0);
					model.WritePointer(currentChange, num2 + 4, address);
					model.WriteMultiByteValue(num2 + 8, 2, currentChange, 0);
					model.UpdateArrayPointer(currentChange, null, null, -1, start + 1, num2);
					address = num2;
					displayAddress = $"<{address:X6}>";
					NotifyPropertyChanged("Address");
					Load();
				}
				viewPort.ChangeHistory.CurrentChange.ChangeData(viewPort.Model, start, (byte)scriptType);
				NotifyPropertyChanged("HasSubScripts");
				viewPort.ChangeHistory.ChangeCompleted();
			}, "ScriptTypeIndex");
		}
	}

	public string Address
	{
		get
		{
			return displayAddress;
		}
		set
		{
			Set(ref displayAddress, value, (string arg) =>
			{
				if (displayAddress.Trim('<', '>').TryParseHex(out var result))
				{
					address = result;
					viewPort.Model.UpdateArrayPointer(viewPort.ChangeHistory.CurrentChange, null, null, 0, start + 1, address);
					Load();
				}
			}, "Address");
		}
	}

	public int ScriptAddress => address;

	public event EventHandler<MapScriptDeleteEventArgs> DeleteMe;

	public MapScriptViewModel(IEditableViewPort viewPort, EventTemplate eventTemplate, int start)
	{
		this.viewPort = viewPort;
		this.eventTemplate = eventTemplate;
		IDataModel model = viewPort.Model;
		this.start = start;
		if (start == -134217728)
		{
			MoreScriptsTruncated = true;
			return;
		}
		scriptType = model[start];
		address = model.ReadPointer(start + 1);
		displayAddress = $"<{address:X6}>";
		Load();
		ScriptOptions.Add(new VisualOption
		{
			Option = "Load",
			ShortDescription = "Before layout is drawn",
			Description = "Almost exclusively used to set metatiles on the map before it's first drawn"
		});
		ScriptOptions.Add(new VisualOption
		{
			Option = "Per-Frame (Table)",
			ShortDescription = "Run every frame",
			Description = "Only the first script whose condition is satisfied is run. Used to trigger events."
		});
		ScriptOptions.Add(new VisualOption
		{
			Option = "Transition",
			ShortDescription = "Run when switching maps",
			Description = "Used to set map-specific flags/vars, update object positions/movement types, set weather, etc"
		});
		ScriptOptions.Add(new VisualOption
		{
			Option = "Warp into Map (Table)",
			ShortDescription = "Run after objects are loaded",
			Description = "Only the first script whose condition is satisfied is run. Used to update facing / visibility or to add objects to the scene."
		});
		ScriptOptions.Add(new VisualOption
		{
			Option = "Resume",
			ShortDescription = "Run after loading the map, or exiting the bag, or finishing a battle, etc",
			Description = "Used to hide defeated static pokemon, or maintain some map state"
		});
		ScriptOptions.Add(new VisualOption
		{
			Option = "Dive Warp",
			ShortDescription = "Run after the player dives or emerges",
			Description = "Only used to determine whether the player should emerge in the sealed chamber."
		});
		ScriptOptions.Add(new VisualOption
		{
			Option = "Return to Field",
			ShortDescription = "Run after exiting bag or finishing battle, but not when entering a map",
			Description = "Used rarely, when something must only happen on reload."
		});
	}

	private void Load()
	{
		IDataModel model = viewPort.Model;
		SubScripts.Clear();
		NoDataChangeDeltaModel token = new NoDataChangeDeltaModel();
		if (address < 0 || address >= model.Count)
		{
			return;
		}
		if (scriptType != 2 && scriptType != 4)
		{
			if (model.GetNextRun(address).Start >= address)
			{
				model.ObserveRunWritten(token, new XSERun(address));
			}
			return;
		}
		for (int destination = address; destination + 8 <= model.Count; destination += 8)
		{
			int currentValue = model.ReadMultiByteValue(destination, 2);
			if (currentValue == 0 || currentValue == 65535)
			{
				break;
			}
			MapSubScriptViewModel child = new MapSubScriptViewModel(viewPort, eventTemplate, destination);
			child.DeleteMe += HandleDelete;
			SubScripts.Add(child);
		}
		if (!ArrayRun.TryParse(model, "[variable:|h value: pointer<`xse`>]!0000", address, SortedSpan.One(start + 1), out ITableRun run).HasError)
		{
			model.ClearFormat(token, run.Start, run.Length);
			model.ObserveRunWritten(token, run);
		}
	}

	public IReadOnlyCollection<int> GetScripts()
	{
		List<int> results = new List<int>();
		foreach (MapSubScriptViewModel script in SubScripts)
		{
			results.Add(viewPort.Model.ReadPointer(script.Start + 4));
		}
		if (scriptType != 2 && scriptType != 4)
		{
			results.Add(address);
		}
		return results;
	}

	public void AddSubScript()
	{
		IDataModel model = viewPort.Model;
		ModelDelta token = viewPort.ChangeHistory.CurrentChange;
		IFormattedRun run = model.GetNextRun(address);
		if (run is ITableRun tableRun)
		{
			ITableRun originalRun = tableRun;
			ITableRun tableRun2 = tableRun.Append(token, 1);
			model.ObserveRunWritten(token, tableRun2);
			if (originalRun.Start != tableRun2.Start)
			{
				viewPort.RaiseMessage($"Repointed data from {originalRun.Start.ToAddress()} to {tableRun2.Start.ToAddress()}.");
			}
			int newScriptStart = model.FindFreeSpace(model.FreeSpaceStart, 1);
			token.ChangeData(model, newScriptStart, 2);
			model.UpdateArrayPointer(token, null, null, -1, tableRun2.Start + (tableRun2.ElementCount - 1) * tableRun2.ElementLength + 4, newScriptStart);
			model.ObserveRunWritten(token, new XSERun(newScriptStart));
			address = tableRun2.Start;
			displayAddress = $"<{address:X6}>";
			NotifyPropertyChanged("Address");
			if (run.Start != tableRun2.Start)
			{
				Load();
			}
			else
			{
				SubScripts.Append(new MapSubScriptViewModel(viewPort, eventTemplate, tableRun2.Start + tableRun2.ElementCount * tableRun2.ElementLength - 4));
			}
		}
	}

	public void Delete()
	{
		MapScriptDeleteEventArgs args = new MapScriptDeleteEventArgs();
		DeleteMe.Raise(this, args);
		_ = args.Success;
	}

	public void Goto()
	{
		BlockMapViewModel.GotoAddress(viewPort, address);
	}

	private void HandleDelete(object sender, MapScriptDeleteEventArgs e)
	{
		IDataModel model = viewPort.Model;
		ModelDelta token = viewPort.ChangeHistory.CurrentChange;
		MapSubScriptViewModel script = (MapSubScriptViewModel)sender;
		int index = SubScripts.IndexOf(script);
		if (index != -1 && model.GetNextRun(address) is ITableRun tableRun)
		{
			ModelTable table = new ModelTable(model, tableRun, () => token);
			for (int i = index; i < SubScripts.Count - 1; i++)
			{
				table[i].SetValue(0, table[i + 1].GetValue(0));
				table[i].SetValue(1, table[i + 1].GetValue(1));
				table[i].SetAddress("pointer", table[i + 1].GetAddress("pointer"));
			}
			ITableRun tableRun2 = tableRun.Append(token, -1);
			model.ObserveRunWritten(token, tableRun2);
			SubScripts[index].DeleteMe -= HandleDelete;
			SubScripts.RemoveAt(index);
			e.Success = true;
		}
	}
}
