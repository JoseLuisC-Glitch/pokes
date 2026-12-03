using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>One setting of the intro, as the tab shows it: the Pokémon of the speech, a song... with its list, its number box, a picture for Pokémon, and what to do when it can't be changed.</summary>
public class IntroSettingEditor : ViewModelCore
{
	private readonly IntroManagerTab tab;

	private int currentValue = -1;

	private string status = string.Empty;

	private bool statusIsError;

	private string numberText = string.Empty;

	public IntroSetting Setting { get; }

	public string Title => Setting.Title;

	public string Description => Setting.Description;

	public bool IsSpecies => Setting.Kind == IntroValueKind.Species;

	public IntroOptionList Options { get; } = new IntroOptionList();

	/// <summary>The number from when the tab was opened: what 'Back to the original' writes.</summary>
	public int OriginalValue { get; private set; } = -1;

	public PixelPreview Preview { get; } = new PixelPreview();

	public bool HasPreview
	{
		get
		{
			if (IsSpecies)
			{
				return Preview.HasImage;
			}
			return false;
		}
	}

	/// <summary>The number the ROM has now (-1 if the places don't hold a number).</summary>
	public int Value => currentValue;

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

	/// <summary>"Highest number: 255" and where the number is stored, for the small print under the box.</summary>
	public string Details => $"The game's code can store 0 to {Setting.MaxValue} here. Stored at {string.Join(", ", Setting.Addresses.Select((int address) => address.ToString("X6")))}.";

	public string NumberLabel
	{
		get
		{
			if (!IsSpecies)
			{
				return "Song number";
			}
			return "Pokémon number";
		}
	}

	/// <summary>The number as text for the number box. Setting it (the box lost focus, or Enter) changes the ROM if the number is allowed.</summary>
	public string NumberText
	{
		get
		{
			return numberText;
		}
		set
		{
			value = (value ?? string.Empty).Trim();
			if (!(value == numberText))
			{
				if (!int.TryParse(value, out var parsed) || parsed < 0)
				{
					tab.ReportError($"'{value}' is not a number: type a whole number from 0 to {Setting.MaxValue}.");
					NotifyPropertyChanged("NumberText");
				}
				else
				{
					Apply(parsed);
				}
			}
		}
	}

	public ICommand Reset { get; }

	public ICommand ShowInMainTab { get; }

	public IntroSettingEditor(IntroManagerTab tab, IntroSetting setting, IReadOnlyList<string> names)
	{
		IntroSettingEditor introSettingEditor = this;
		this.tab = tab;
		Setting = setting;
		List<IntroOption> options = new List<IntroOption>();
		if (names != null)
		{
			for (int i = (IsSpecies ? 1 : 0); i < names.Count; i++)
			{
				string name = CleanName(names[i]);
				if (name.Length != 0)
				{
					bool available = setting.CanHold(i, out string reason);
					options.Add(new IntroOption(i, $"{name} ({i})", available, available ? string.Empty : reason));
				}
			}
		}
		Options.SetOptions(options);
		Options.UserSelected += (object? sender, IntroOption option) =>
		{
			introSettingEditor.Apply(option.Value);
		};
		Reset = new StubCommand
		{
			CanExecute = (object arg) => introSettingEditor.OriginalValue >= 0 && introSettingEditor.currentValue != introSettingEditor.OriginalValue,
			Execute = (object arg) =>
			{
				introSettingEditor.Apply(introSettingEditor.OriginalValue);
			}
		};
		ShowInMainTab = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				tab.ShowInMainTab(introSettingEditor.Setting.Addresses.First());
			}
		};
	}

	/// <summary>A name as the lists store it ("NIDORAN\sf"), written the way people read it ("NIDORAN♀").</summary>
	public static string CleanName(string name)
	{
		return (name ?? string.Empty).Trim('"').Replace("\\sf", "♀").Replace("\\sm", "♂")
			.Trim();
	}

	public void Capture(byte[] data)
	{
		OriginalValue = Setting.Read(data, out var _);
		Reload(data);
	}

	/// <summary>Reads the number from the ROM again and shows it.</summary>
	public void Reload(byte[] data)
	{
		currentValue = Setting.Read(data, out var consistent);
		IntroOption option = ((currentValue >= 0) ? Options.Select(currentValue, (int number) => $"{(IsSpecies ? "Pokémon" : "Song")} {number}") : null);
		numberText = ((currentValue >= 0) ? currentValue.ToString() : string.Empty);
		NotifyPropertyChanged("NumberText");
		NotifyPropertyChanged("Value");
		if (!consistent)
		{
			Status = "The game's code holds different numbers here (" + string.Join(", ", Setting.ReadAll(data).Distinct()) + "). Choose one to make them all the same.";
			StatusIsError = true;
		}
		else if (Setting.IsShared)
		{
			Status = "Other code of the game uses this same number too, so changing it also changes things outside the intro.";
			StatusIsError = true;
		}
		else if (option != null && !option.Available)
		{
			Status = option.Reason;
			StatusIsError = true;
		}
		else
		{
			Status = ((currentValue != OriginalValue && OriginalValue >= 0) ? ("Changed. The original was " + Describe(OriginalValue) + ".") : string.Empty);
			StatusIsError = false;
		}
		StubCommand obj = Reset as StubCommand;
		if (obj != null)
		{
			obj.RaiseCanExecuteChanged();
		}
		if (IsSpecies)
		{
			Preview.Replace((currentValue >= 0) ? tab.DrawPokemon(currentValue) : null);
			NotifyPropertyChanged("HasPreview");
		}
	}

	private string Describe(int number)
	{
		return Options.Find(number)?.Text ?? number.ToString();
	}

	private void Apply(int number)
	{
		if (!Setting.CanHold(number, out string reason))
		{
			tab.ReportError(reason);
			Reload(tab.Model.RawData);
		}
		else
		{
			tab.WriteSetting(this, number);
		}
	}
}
