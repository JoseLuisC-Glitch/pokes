using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class MapScriptCollection : ViewModelCore
{
	private readonly IEditableViewPort viewPort;

	private readonly EventTemplate eventTemplate;

	private ModelArrayElement owner;

	private int address;

	public int Address => address;

	public bool Unloaded => address == 0;

	public ObservableCollection<MapScriptViewModel> Scripts { get; } = new ObservableCollection<MapScriptViewModel>();

	public bool CollectionExists => address > 0;

	public bool AllowAddMoreScripts { get; private set; } = true;

	public bool CanCreateCollection => address < 0;

	public event EventHandler<NewMapScriptsCreatedEventArgs> NewMapScriptsCreated;

	public MapScriptCollection(IEditableViewPort viewPort, EventTemplate eventTemplate)
	{
		this.viewPort = viewPort;
		this.eventTemplate = eventTemplate;
	}

	public void Load(ModelArrayElement owner)
	{
		foreach (MapScriptViewModel script in Scripts)
		{
			script.DeleteMe -= HandleDelete;
		}
		Scripts.Clear();
		this.owner = owner;
		if (owner == null)
		{
			return;
		}
		address = owner.GetAddress("mapscripts");
		if (address == -134217728)
		{
			return;
		}
		IDataModel model = viewPort.Model;
		int scriptStart = address;
		AllowAddMoreScripts = true;
		for (; model[scriptStart] != 0; scriptStart += 5)
		{
			if (Scripts.Count == 10)
			{
				Scripts.Add(new MapScriptViewModel(viewPort, eventTemplate, -134217728));
				AllowAddMoreScripts = false;
				break;
			}
			Scripts.Add(new MapScriptViewModel(viewPort, eventTemplate, scriptStart));
			AddDeleteHandler(Scripts.Count - 1);
		}
		NotifyPropertiesChanged("CollectionExists", "Unloaded", "Address", "AllowAddMoreScripts");
	}

	public void CreateCollection()
	{
		IDataModel model = viewPort.Model;
		ModelDelta currentChange = viewPort.ChangeHistory.CurrentChange;
		int start = model.FindFreeSpace(model.FreeSpaceStart, 1);
		currentChange.ChangeData(model, start, 0);
		address = start;
		owner.SetAddress("mapscripts", address);
		Scripts.Clear();
		NotifyPropertiesChanged("Unloaded", "CollectionExists", "Address");
	}

	public IReadOnlyList<int> GetScripts()
	{
		List<int> results = new List<int>();
		foreach (MapScriptViewModel child in Scripts)
		{
			results.AddRange(child.GetScripts());
		}
		return results;
	}

	public void AddScript()
	{
		ModelDelta token = viewPort.ChangeHistory.CurrentChange;
		IDataModel model = viewPort.Model;
		if (model.GetNextRun(address) is ITableRun run)
		{
			ITableRun originalRun = run;
			ITableRun run2 = model.RelocateForExpansion(token, run, run.Length + 5);
			if (originalRun.Start != run2.Start)
			{
				viewPort.RaiseMessage($"Repointed data from {originalRun.Start.ToAddress()} to {run2.Start.ToAddress()}.");
			}
			run2 = run2.Append(token, 1);
			address = run2.Start;
			int newScript = model.FindFreeSpace(model.FreeSpaceStart, 1);
			token.ChangeData(model, newScript, 2);
			token.ChangeData(model, run2.Start + run2.Length - 6, 1);
			model.UpdateArrayPointer(token, null, null, 0, run2.Start + run2.Length - 5, newScript);
			model.ObserveRunWritten(token, run2);
			model.ObserveRunWritten(token, new XSERun(newScript));
			viewPort.ChangeHistory.ChangeCompleted();
			Load(owner);
		}
	}

	private void AddDeleteHandler(int index)
	{
		Scripts[index].DeleteMe += HandleDelete;
	}

	private void HandleDelete(object sender, MapScriptDeleteEventArgs e)
	{
		IDataModel model = viewPort.Model;
		ModelDelta token = viewPort.ChangeHistory.CurrentChange;
		MapScriptViewModel script = (MapScriptViewModel)sender;
		int index = Scripts.IndexOf(script);
		if (model.GetNextRun(address) is ITableRun tableRun)
		{
			ModelTable table = new ModelTable(model, tableRun, () => token);
			for (int i = index; i < table.Count - 1; i++)
			{
				table[i].SetValue(0, table[i + 1].GetValue(0));
				table[i].SetAddress("pointer", table[i + 1].GetAddress("pointer"));
			}
			ITableRun tableRun2 = tableRun.Append(token, -1);
			model.ObserveRunWritten(token, tableRun2);
			e.Success = true;
			viewPort.ChangeHistory.ChangeCompleted();
			Load(owner);
		}
	}
}
