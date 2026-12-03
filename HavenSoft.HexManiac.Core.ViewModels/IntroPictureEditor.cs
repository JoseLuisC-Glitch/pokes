using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>The professor's picture: what it is now, a list of pictures that could replace it (any Pokémon's front picture or any trainer's), a preview of the choice, and the buttons that apply it or go back.</summary>
public class IntroPictureEditor : ViewModelCore
{
	private readonly IntroManagerTab tab;

	private int[] originalTargets;

	private IntroImage candidate;

	private readonly Dictionary<int, IntroPictureChoice> pokemonChoices = new Dictionary<int, IntroPictureChoice>();

	private readonly Dictionary<int, IntroPictureChoice> trainerChoices = new Dictionary<int, IntroPictureChoice>();

	private bool usePokemon = true;

	private string status = string.Empty;

	private bool statusIsError;

	public IntroPicture Picture { get; }

	public string Title => Picture.Title + "'s picture";

	public string Description
	{
		get
		{
			if (Picture.Width != 64 || Picture.Height != 64)
			{
				return "The picture of the professor in the speech. Choose any Pokémon's or trainer's picture to show instead; it is placed at the bottom of the professor's picture. The new picture is copied into free space of the ROM and the game is pointed at it.";
			}
			return "The picture of the professor in the speech. Choose any Pokémon's or trainer's picture to show instead. The new picture is copied into free space of the ROM and the game is pointed at it.";
		}
	}

	public PixelPreview Current { get; } = new PixelPreview(null, 3.0);

	public PixelPreview Candidate { get; } = new PixelPreview(null, 3.0);

	public bool HasCandidate => Candidate.HasImage;

	public IntroOptionList Pokemon { get; } = new IntroOptionList();

	public IntroOptionList Trainers { get; } = new IntroOptionList();

	public bool HasPokemon => pokemonChoices.Count > 0;

	public bool HasTrainers => trainerChoices.Count > 0;

	/// <summary>Choose from the Pokémon pictures (true) or from the trainer pictures.</summary>
	public bool UsePokemon
	{
		get
		{
			return usePokemon;
		}
		set
		{
			if (TryUpdate(ref usePokemon, value, "UsePokemon"))
			{
				NotifyPropertyChanged("UseTrainer");
				NotifyPropertyChanged("Active");
				ShowCandidate();
			}
		}
	}

	public bool UseTrainer
	{
		get
		{
			return !usePokemon;
		}
		set
		{
			UsePokemon = !value;
		}
	}

	/// <summary>The list that is shown now.</summary>
	public IntroOptionList Active
	{
		get
		{
			if (!usePokemon)
			{
				return Trainers;
			}
			return Pokemon;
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

	public string Details => "Stored by the pointers at " + string.Join(" and ", Picture.Addresses.Select((int address) => address.ToString("X6"))) + ".";

	public ICommand Apply { get; }

	public ICommand Restore { get; }

	public ICommand ShowInMainTab { get; }

	public IntroImage Original { get; private set; }

	public IntroPictureEditor(IntroManagerTab tab, IntroPicture picture, IDataModel model)
	{
		IntroPictureEditor introPictureEditor = this;
		this.tab = tab;
		Picture = picture;
		IReadOnlyList<IntroPictureChoice> pokemon = IntroPictureSources.Pokemon(model);
		IReadOnlyList<IntroPictureChoice> trainers = IntroPictureSources.Trainers(model);
		foreach (IntroPictureChoice choice in pokemon)
		{
			pokemonChoices[choice.Index] = choice;
		}
		foreach (IntroPictureChoice choice2 in trainers)
		{
			trainerChoices[choice2.Index] = choice2;
		}
		Pokemon.SetOptions(pokemon.Select((IntroPictureChoice introPictureChoice) => new IntroOption(introPictureChoice.Index, $"{introPictureChoice.Name} ({introPictureChoice.Index})")));
		Trainers.SetOptions(trainers.Select((IntroPictureChoice introPictureChoice) => new IntroOption(introPictureChoice.Index, $"{introPictureChoice.Name} ({introPictureChoice.Index})")));
		Pokemon.UserSelected += (object? sender, IntroOption option) =>
		{
			introPictureEditor.ShowCandidate();
		};
		Trainers.UserSelected += (object? sender, IntroOption option) =>
		{
			introPictureEditor.ShowCandidate();
		};
		Apply = new StubCommand
		{
			CanExecute = (object arg) => introPictureEditor.candidate != null,
			Execute = (object arg) =>
			{
				tab.ApplyPicture(introPictureEditor, introPictureEditor.candidate);
			}
		};
		Restore = new StubCommand
		{
			CanExecute = (object arg) => introPictureEditor.originalTargets != null && !Enumerable.SequenceEqual(introPictureEditor.CurrentTargets(), introPictureEditor.originalTargets),
			Execute = (object arg) =>
			{
				tab.RestorePicture(introPictureEditor, introPictureEditor.originalTargets);
			}
		};
		ShowInMainTab = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				tab.ShowInMainTab(introPictureEditor.Picture.Addresses.First());
			}
		};
	}

	private int[] CurrentTargets()
	{
		return Picture.CurrentTargets(tab.Model.RawData);
	}

	public void Capture(byte[] data)
	{
		originalTargets = Picture.CurrentTargets(data);
		Reload(data);
	}

	public void Reload(byte[] data)
	{
		IntroImage image = Picture.Read(data);
		Current.Replace((image == null) ? null : CharacterSprites.Draw(image.Pixels(), image.DisplayPalette()));
		if (image == null)
		{
			Status = "The picture in the ROM could not be read: the game's data here is not what the Intro Manager expects.";
			StatusIsError = true;
		}
		else if (originalTargets != null && !Enumerable.SequenceEqual(CurrentTargets(), originalTargets))
		{
			Status = "Changed. 'Back to the original' points the game at the first picture again.";
			StatusIsError = false;
		}
		else
		{
			Status = string.Empty;
			StatusIsError = false;
		}
		StubCommand obj = Restore as StubCommand;
		if (obj != null)
		{
			obj.RaiseCanExecuteChanged();
		}
		StubCommand obj2 = Apply as StubCommand;
		if (obj2 != null)
		{
			obj2.RaiseCanExecuteChanged();
		}
	}

	/// <summary>Loads the picture that is chosen in the shown list and draws it the way it will look in the game.</summary>
	public void ShowCandidate()
	{
		IntroOption option = Active.Selected;
		candidate = null;
		if (option != null && (usePokemon ? pokemonChoices : trainerChoices).TryGetValue(option.Value, out IntroPictureChoice choice))
		{
			candidate = choice.Load();
		}
		string reason;
		if (option != null && candidate == null)
		{
			Status = option.Text + " has no picture that can be used (it could not be read).";
			StatusIsError = true;
		}
		else if (candidate != null && !IntroPicture.CanUse(candidate, out reason))
		{
			Status = reason;
			StatusIsError = true;
			candidate = null;
		}
		else if (HasStatus && StatusIsError)
		{
			Status = string.Empty;
			StatusIsError = false;
		}
		IntroImage shown = ((candidate == null) ? null : Picture.Compose(candidate));
		Candidate.Replace((shown == null) ? null : CharacterSprites.Draw(shown.Pixels(), shown.DisplayPalette()));
		NotifyPropertyChanged("HasCandidate");
		StubCommand obj = Apply as StubCommand;
		if (obj != null)
		{
			obj.RaiseCanExecuteChanged();
		}
	}
}
