using System;
using System.Collections.Generic;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The 'New game spawn' card: the map, X and Y where the player appears after the speech, and (CUBE only) whether the truck shakes. It edits gCubeNewGameSpawn of CUBE
/// (<see cref="T:HavenSoft.HexManiac.Core.Models.CubeNewGameSpawnTable" />) or, in Emerald and the games made from it that have no such table, the game's start code (<see cref="T:HavenSoft.HexManiac.Core.Models.EmeraldSpawnPatch" />);
/// a ROM with neither gets a disabled card with a message.
/// </summary>
public class IntroSpawnEditor : ViewModelCore
{
	private readonly IntroManagerTab tab;

	public const string NeedsCubeMessage = "The start of this game was not recognized: it has neither the start code of Emerald nor the spawn table of the latest CUBE, so there is nothing to change here.";

	private bool isAvailable;

	private CubeNewGameSpawn current = CubeNewGameSpawn.Original;

	private CubeNewGameSpawn original = CubeNewGameSpawn.Original;

	private string xText = "-1";

	private string yText = "-1";

	private string status = string.Empty;

	private bool statusIsError;

	public string Title => "New game spawn";

	public string Description
	{
		get
		{
			if (!NewGameSpawn.HasTruck(tab.Model))
			{
				return "Where the player appears when a new game starts. The default is the player's room.";
			}
			return "Where the player appears after the Birch speech. The default is the moving truck.";
		}
	}

	public IntroOptionList Maps { get; } = new IntroOptionList();

	public bool IsAvailable
	{
		get
		{
			return isAvailable;
		}
		private set
		{
			if (TryUpdate(ref isAvailable, value, "IsAvailable"))
			{
				NotifyPropertyChanged("IsUnavailable");
			}
		}
	}

	public bool IsUnavailable => !isAvailable;

	public string UnavailableMessage => "The start of this game was not recognized: it has neither the start code of Emerald nor the spawn table of the latest CUBE, so there is nothing to change here.";

	public CubeNewGameSpawn Current => current;

	public string XText
	{
		get
		{
			return xText;
		}
		set
		{
			SetCoordinate(ref xText, value, "X", "XText", (CubeNewGameSpawn spawn, int number) => spawn with
			{
				X = number
			});
		}
	}

	public string YText
	{
		get
		{
			return yText;
		}
		set
		{
			SetCoordinate(ref yText, value, "Y", "YText", (CubeNewGameSpawn spawn, int number) => spawn with
			{
				Y = number
			});
		}
	}

	/// <summary>Only CUBE's table says whether the truck shakes.</summary>
	public bool HasShake
	{
		get
		{
			if (isAvailable)
			{
				return NewGameSpawn.Kind(tab.Model) == NewGameSpawnKind.CubeTable;
			}
			return false;
		}
	}

	public bool ShakeTruck => current.ShakeTruck;

	public string ShakeLabel
	{
		get
		{
			if (!current.ShakeTruck)
			{
				return "The truck does not shake";
			}
			return "The truck shakes";
		}
	}

	public string ToggleShakeText
	{
		get
		{
			if (!current.ShakeTruck)
			{
				return "Restore truck shaking";
			}
			return "Remove truck shaking";
		}
	}

	public string Status
	{
		get
		{
			return status;
		}
		private set
		{
			if (TryUpdate(ref status, value, "Status"))
			{
				NotifyPropertyChanged("HasStatus");
			}
		}
	}

	public bool HasStatus => status.Length > 0;

	public bool StatusIsError
	{
		get
		{
			return statusIsError;
		}
		private set
		{
			Set(ref statusIsError, value, "StatusIsError");
		}
	}

	public string Details => NewGameSpawn.Kind(tab.Model) switch
	{
		NewGameSpawnKind.CubeTable => $"X and Y are tile coordinates (-32768 to 32767); -1 and -1 is the default of the truck. Stored at {CubeNewGameSpawnTable.Find(tab.Model):X6}.", 
		NewGameSpawnKind.CodePatch => $"This game keeps no table for it, so the game's start code is changed (at {NewGameSpawn.Address(tab.Model):X6}, plus a small script in free space). X and Y are tile coordinates from 0 to {127}, or -1 and -1 for the middle of the map. Choosing the truck puts the original code back.", 
		_ => string.Empty, 
	};

	public ICommand Reset { get; }

	public ICommand ToggleShake { get; }

	public ICommand ShowInMainTab { get; }

	public IntroSpawnEditor(IntroManagerTab tab)
	{
		IntroSpawnEditor introSpawnEditor = this;
		this.tab = tab;
		Maps.SetOptions(BuildMapOptions(tab.Model));
		Maps.UserSelected += (object? sender, IntroOption option) =>
		{
			introSpawnEditor.Change((CubeNewGameSpawn spawn) => spawn with
			{
				MapGroup = option.Value / 256,
				MapNum = option.Value % 256
			});
		};
		Reset = new StubCommand
		{
			CanExecute = (object arg) => introSpawnEditor.isAvailable && introSpawnEditor.current != introSpawnEditor.original,
			Execute = (object arg) =>
			{
				introSpawnEditor.Change((CubeNewGameSpawn spawn) => introSpawnEditor.original);
			}
		};
		ToggleShake = new StubCommand
		{
			CanExecute = (object arg) => introSpawnEditor.HasShake,
			Execute = (object arg) =>
			{
				introSpawnEditor.Change((CubeNewGameSpawn spawn) => spawn with
				{
					ShakeTruck = !spawn.ShakeTruck
				});
			}
		};
		ShowInMainTab = new StubCommand
		{
			CanExecute = (object arg) => introSpawnEditor.isAvailable,
			Execute = (object arg) =>
			{
				tab.ShowInMainTab(NewGameSpawn.Address(tab.Model));
			}
		};
		Reload();
	}

	/// <summary>The value of a map in the list: group * 256 + map number.</summary>
	public static int MapValue(int group, int map)
	{
		return group * 256 + map;
	}

	/// <summary>Every map of the ROM as "Littleroot Town (0.9)". An empty list (a ROM whose map tables can't be read) is fine: the chosen map is then shown as "Map 25.40".</summary>
	public static List<IntroOption> BuildMapOptions(IDataModel model)
	{
		List<IntroOption> options = new List<IntroOption>();
		try
		{
			MapNameLookup lookup = new MapNameLookup(model);
			AllMapsModel banks = AllMapsModel.Create(model);
			for (int group = 0; group < banks.Count && group < 256; group++)
			{
				MapBankModel bank = banks[group];
				if (bank == null)
				{
					continue;
				}
				for (int map = 0; map < bank.Count && map < 256; map++)
				{
					string full = lookup.Text(group, map);
					string suffix = $".{group}-{map}";
					string name = (full.EndsWith(suffix) ? full.Substring(0, full.Length - suffix.Length) : string.Empty);
					if (name.Length == 0 || full == $"{group}-{map}")
					{
						name = "Map";
					}
					options.Add(new IntroOption(MapValue(group, map), $"{name} ({group}.{map})"));
				}
			}
		}
		catch (Exception)
		{
		}
		return options;
	}

	/// <summary>Reads the table again and shows it.</summary>
	public void Reload()
	{
		CubeNewGameSpawn spawn = NewGameSpawn.Read(tab.Model);
		IsAvailable = spawn != null;
		original = NewGameSpawn.Original(tab.Model);
		current = spawn ?? original;
		NotifyPropertyChanged("Description");
		Maps.Select(MapValue(current.MapGroup, current.MapNum), (int number) => $"Map {number / 256}.{number % 256}");
		(int, int)? centre = ((current.X == -1 && current.Y == -1) ? NewGameSpawn.CenterOf(tab.Model, current.MapGroup, current.MapNum) : (((int, int)?)null));
		xText = (centre?.Item1 ?? current.X).ToString();
		yText = (centre?.Item2 ?? current.Y).ToString();
		NotifyPropertyChanged("XText");
		NotifyPropertyChanged("YText");
		NotifyPropertyChanged("HasShake");
		NotifyPropertyChanged("ShakeTruck");
		NotifyPropertyChanged("ShakeLabel");
		NotifyPropertyChanged("ToggleShakeText");
		NotifyPropertyChanged("Details");
		if (!isAvailable)
		{
			Status = string.Empty;
			StatusIsError = false;
		}
		else if (!NewGameSpawn.CanWrite(tab.Model))
		{
			Status = "This game's start code was changed in a way that is not Emerald's, so the start is shown here but can't be changed from this card.";
			StatusIsError = true;
		}
		else if (!current.IsTruck && (current.X < 0 || current.Y < 0) && !NewGameSpawn.CenterOf(tab.Model, current.MapGroup, current.MapNum).HasValue)
		{
			Status = "This map starts the player at a negative position, which is outside the map. Type the X and Y of a tile to start on.";
			StatusIsError = true;
		}
		else if (current != original)
		{
			IntroSpawnEditor introSpawnEditor = this;
			string text;
			if (NewGameSpawn.HasTruck(tab.Model))
			{
				text = (current.IsTruck ? "Changed. 'Back to the original' puts the truck back." : "Changed. The new game starts on this map without the truck scene.");
			}
			else
			{
				text = "Changed. 'Back to the original' puts the player back in the room.";
			}
			introSpawnEditor.Status = text;
			StatusIsError = false;
		}
		else
		{
			Status = string.Empty;
			StatusIsError = false;
		}
		StubCommand obj = Reset as StubCommand;
		if (obj != null)
		{
			obj.RaiseCanExecuteChanged();
		}
		StubCommand obj2 = ToggleShake as StubCommand;
		if (obj2 != null)
		{
			obj2.RaiseCanExecuteChanged();
		}
		StubCommand obj3 = ShowInMainTab as StubCommand;
		if (obj3 != null)
		{
			obj3.RaiseCanExecuteChanged();
		}
	}

	private void SetCoordinate(ref string field, string value, string name, string property, Func<CubeNewGameSpawn, int, CubeNewGameSpawn> apply)
	{
		value = (value ?? string.Empty).Trim();
		if (value == field)
		{
			return;
		}
		int number;
		if (!isAvailable)
		{
			NotifyPropertyChanged(property);
		}
		else if (!int.TryParse(value, out number) || number < -32768 || number > 32767)
		{
			tab.ReportError($"'{value}' is not a valid {name}: type a whole number from {short.MinValue} to {short.MaxValue}.");
			NotifyPropertyChanged(property);
		}
		else
		{
			Change((CubeNewGameSpawn spawn) => apply(Materialize(spawn), number));
		}
	}

	/// <summary>X and Y of -1 stand for the middle of the map. Changing only one of the two needs the other as a tile.</summary>
	private CubeNewGameSpawn Materialize(CubeNewGameSpawn spawn)
	{
		if (spawn.X != -1 || spawn.Y != -1)
		{
			return spawn;
		}
		(int, int)? centre = NewGameSpawn.CenterOf(tab.Model, spawn.MapGroup, spawn.MapNum);
		if (centre.HasValue)
		{
			return spawn with
			{
				X = centre.Value.Item1,
				Y = centre.Value.Item2
			};
		}
		return spawn;
	}

	private void Change(Func<CubeNewGameSpawn, CubeNewGameSpawn> change)
	{
		if (isAvailable)
		{
			tab.WriteSpawn(this, change(current));
		}
	}
}
