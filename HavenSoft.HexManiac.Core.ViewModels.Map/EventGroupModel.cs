using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class EventGroupModel
{
	private readonly ModelArrayElement events;

	public IReadOnlyList<ObjectEventViewModel> Objects { get; }

	public IReadOnlyList<WarpEventViewModel> Warps { get; }

	public IReadOnlyList<ScriptEventViewModel> Scripts { get; }

	public IReadOnlyList<SignpostEventViewModel> Signposts { get; }

	public IReadOnlyList<FlyEventViewModel> FlyEvents { get; }

	public IEnumerable<IEventViewModel> All => ((IEnumerable<IEventViewModel>)Objects).Concat((IEnumerable<IEventViewModel>)Warps).Concat(Scripts).Concat(Signposts)
		.Concat(FlyEvents);

	public event EventHandler<DataMovedEventArgs> DataMoved;

	public EventGroupModel(BlockMapViewModel parent, Action<int> gotoAddress, Action<int, int> gotoBankMap, ModelArrayElement events, EventTemplate eventTemplate, IReadOnlyList<IPixelViewModel> ows, IPixelViewModel defaultOW, BerryInfo berries, int bank, int map)
	{
		EventGroupModel eventGroupModel = this;
		this.events = events;
		int objectCount = events.GetValue("objectCount");
		ModelTable objects = events.GetSubTable("objects");
		List<ObjectEventViewModel> objectList = new List<ObjectEventViewModel>();
		if (objects != null)
		{
			for (int i = 0; i < objectCount; i++)
			{
				ObjectEventViewModel newEvent = new ObjectEventViewModel(parent, gotoAddress, objects[i], eventTemplate, ows, defaultOW, berries);
				newEvent.DataMoved += (object? sender, DataMovedEventArgs e) =>
				{
					eventGroupModel.DataMoved.Raise(eventGroupModel, e);
				};
				objectList.Add(newEvent);
			}
		}
		Objects = objectList;
		int warpCount = events.GetValue("warpCount");
		ModelTable warps = events.GetSubTable("warps");
		List<WarpEventViewModel> warpList = new List<WarpEventViewModel>();
		if (warps != null)
		{
			for (int i2 = 0; i2 < warpCount; i2++)
			{
				warpList.Add(new WarpEventViewModel(warps[i2], gotoBankMap));
			}
		}
		Warps = warpList;
		int scriptCount = events.GetValue("scriptCount");
		ModelTable scripts = events.GetSubTable("scripts");
		List<ScriptEventViewModel> scriptList = new List<ScriptEventViewModel>();
		if (scripts != null)
		{
			for (int i3 = 0; i3 < scriptCount; i3++)
			{
				scriptList.Add(new ScriptEventViewModel(gotoAddress, scripts[i3], eventTemplate));
			}
		}
		Scripts = scriptList;
		int signpostCount = events.GetValue("signpostCount");
		ModelTable signposts = events.GetSubTable("signposts");
		List<SignpostEventViewModel> signpostList = new List<SignpostEventViewModel>();
		if (signposts != null)
		{
			for (int i4 = 0; i4 < signpostCount; i4++)
			{
				SignpostEventViewModel newEvent2 = new SignpostEventViewModel(signposts[i4], gotoAddress);
				newEvent2.DataMoved += (object? sender, DataMovedEventArgs e) =>
				{
					eventGroupModel.DataMoved.Raise(eventGroupModel, e);
				};
				signpostList.Add(newEvent2);
			}
		}
		Signposts = signpostList;
		List<FlyEventViewModel> flyList = new List<FlyEventViewModel>();
		foreach (FlyEventViewModel flyEvent in FlyEventViewModel.Create(events.Model, bank, map, () => events.Token))
		{
			if (flyEvent.Valid)
			{
				flyList.Add(flyEvent);
			}
		}
		FlyEvents = flyList;
	}
}
