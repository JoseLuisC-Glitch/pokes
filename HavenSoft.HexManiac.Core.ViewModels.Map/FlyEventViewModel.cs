using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class FlyEventViewModel : ViewModelCore, IEventViewModel, IEquatable<IEventViewModel>, INotifyPropertyChanged
{
	private readonly ModelArrayElement flySpot;

	private readonly ModelArrayElement connectionEntry;

	private bool ignoreUpdateXY;

	private string xy;

	private StubCommand cycleEventCommand;

	public string EventType => "Fly";

	public string EventIndex => "1/1";

	public virtual int TopOffset => 0;

	public virtual int LeftOffset => 0;

	public ModelArrayElement Element => flySpot;

	public int X
	{
		get
		{
			if (Valid)
			{
				return flySpot.GetValue("x");
			}
			return -1;
		}
		set
		{
			if (Valid)
			{
				flySpot.SetValue("x", value);
				NotifyPropertyChanged("X");
				if (!ignoreUpdateXY)
				{
					xy = null;
				}
				NotifyPropertyChanged("XY");
				EventVisualUpdated.Raise(this);
			}
		}
	}

	public int Y
	{
		get
		{
			if (Valid)
			{
				return flySpot.GetValue("y");
			}
			return -1;
		}
		set
		{
			if (Valid)
			{
				flySpot.SetValue("y", value);
				NotifyPropertyChanged("Y");
				if (!ignoreUpdateXY)
				{
					xy = null;
				}
				NotifyPropertyChanged("XY");
				EventVisualUpdated.Raise(this);
			}
		}
	}

	public string XY
	{
		get
		{
			if (!Valid)
			{
				return "(-1, -1)";
			}
			if (xy == null)
			{
				xy = $"({X}, {Y})";
			}
			return xy;
		}
		set
		{
			if (!Valid)
			{
				return;
			}
			xy = value;
			string[] parts = value.Split(new char[4] { ',', ' ', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length == 2)
			{
				ignoreUpdateXY = true;
				if (parts[0].TryParseInt(out var x))
				{
					X = x;
				}
				if (parts[1].TryParseInt(out var y))
				{
					Y = y;
				}
				ignoreUpdateXY = false;
			}
		}
	}

	public IPixelViewModel EventRender { get; private set; }

	public bool Valid { get; }

	public ICommand CycleEventCommand => StubCommand(ref cycleEventCommand, (EventCycleDirection direction) =>
	{
		CycleEvent.Raise(this, direction);
	});

	public event EventHandler EventVisualUpdated;

	public event EventHandler<EventCycleDirection> CycleEvent;

	public static IEnumerable<FlyEventViewModel> Create(IDataModel model, int bank, int map, Func<ModelDelta> tokenFactory)
	{
		ModelTable flyTable = model.GetTableModel("data.maps.fly.spawn", tokenFactory);
		if (flyTable == null)
		{
			yield break;
		}
		for (int i = 0; i < flyTable.Count; i++)
		{
			ModelArrayElement flight = flyTable[i];
			if (flight.GetValue("bank") == bank && flight.GetValue("map") == map)
			{
				yield return new FlyEventViewModel(flight, bank, map, i + 1);
			}
		}
	}

	public FlyEventViewModel(ModelArrayElement flySpot, int bank, int map, int expectedFlight)
	{
		this.flySpot = flySpot;
		IDataModel model = flySpot.Model;
		Func<ModelDelta> tokenFactory = () => flySpot.Token;
		ModelTable banks = model.GetTableModel("data.maps.banks", tokenFactory);
		if (banks == null)
		{
			return;
		}
		ModelTable maps = banks[bank].GetSubTable("maps");
		if (maps == null)
		{
			return;
		}
		ModelTable table = maps[map].GetSubTable("map");
		if (table == null)
		{
			return;
		}
		int region = table[0].GetValue(Format.RegionSection);
		if (model.IsFRLG())
		{
			region -= 88;
		}
		if (region < 0)
		{
			return;
		}
		Valid = true;
		ModelTable flyIndexTable = model.GetTableModel("data.maps.fly.connections", tokenFactory);
		if (flyIndexTable != null && region < flyIndexTable.Count)
		{
			ModelArrayElement entry = flyIndexTable[region];
			if (entry.TryGetValue("flight", out var savedFlight) && savedFlight == expectedFlight)
			{
				connectionEntry = entry;
			}
		}
	}

	/// <returns>true if the event was deleted</returns>
	public bool Delete()
	{
		if (!Valid)
		{
			return false;
		}
		if (connectionEntry == null)
		{
			return false;
		}
		connectionEntry.SetValue("flight", 0);
		flySpot.SetValue("bank", 0);
		flySpot.SetValue("map", 0);
		flySpot.SetValue("x", 0);
		flySpot.SetValue("y", 0);
		return true;
	}

	public bool Equals(IEventViewModel? other)
	{
		if (!(other is FlyEventViewModel fly))
		{
			return false;
		}
		if (X == fly.X && Y == fly.Y)
		{
			return flySpot.Start == fly.flySpot.Start;
		}
		return false;
	}

	public void Render(IDataModel model, LayoutModel layout)
	{
		EventRender = BaseEventViewModel.BuildEventRender(UncompressedPaletteColor.Pack(31, 31, 0));
	}
}
