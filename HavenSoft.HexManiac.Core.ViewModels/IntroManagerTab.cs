using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The Intro Manager: what happens at the start of a new game. Choose the Pokémon of the professor's speech from a list, the music of the title screen and of the speech from a list of songs,
/// and the picture of the professor. Works on Ruby, Sapphire, Emerald, FireRed, LeafGreen and the games made from them. Every change is a real change of the ROM and a normal undo step.
/// </summary>
public class IntroManagerTab : ViewModelCore, ITabContent, INotifyPropertyChanged, IRaiseMessageTab
{
	private readonly ViewPort viewPort;

	private readonly IDataModel model;

	private readonly StubCommand close = new StubCommand();

	public const string UnsupportedMessage = "The Intro Manager works on Pokémon Ruby, Sapphire, Emerald, FireRed and LeafGreen (and games made from them, like CUBE). It could not recognize this ROM's new game intro, so there is nothing to edit here.";

	private readonly Dictionary<int, IntroPictureChoice> pokemonPictures = new Dictionary<int, IntroPictureChoice>();

	private StubCommand refresh;

	public string Name => "Intro Manager";

	public bool SpartanMode { get; set; }

	public IDataModel Model => model;

	public bool IsMetadataOnlyChange => false;

	public ICommand Save { get; }

	public ICommand SaveAs { get; }

	public ICommand ExportBackup { get; } = new StubCommand();

	public ICommand Undo { get; }

	public ICommand Redo { get; }

	public ICommand Copy { get; } = new StubCommand();

	public ICommand DeepCopy { get; } = new StubCommand();

	public ICommand Diff => null;

	public ICommand DiffLeft => null;

	public ICommand DiffRight => null;

	public ICommand Clear { get; } = new StubCommand();

	public ICommand SelectAll { get; } = new StubCommand();

	public ICommand Goto { get; } = new StubCommand();

	public ICommand ResetAlignment { get; } = new StubCommand();

	public ICommand Back { get; } = new StubCommand();

	public ICommand Forward { get; } = new StubCommand();

	public ICommand Close => close;

	public bool CanDuplicate => false;

	public bool CanIpsPatchRight => false;

	public bool CanUpsPatchRight => false;

	public IntroManager Manager { get; private set; }

	public string Introduction
	{
		get
		{
			if (Manager.Game != IntroGame.FireRed)
			{
				return "Change what happens when a new game starts: the Pokémon and the picture of Professor Birch's speech and the music. Choose from the lists; the game's code is changed for you.";
			}
			return "Change what happens when a new game starts: the Pokémon and the picture of Professor Oak's speech, the music, and the cry on the title screen. Choose from the lists; the game's code is changed for you.";
		}
	}

	public IntroSettingEditor Species { get; private set; }

	public IntroSettingEditor ProfessorMusic { get; private set; }

	public IntroSettingEditor TitleMusic { get; private set; }

	public IntroSettingEditor TitleCry { get; private set; }

	public IntroPictureEditor Picture { get; private set; }

	public IntroSpawnEditor Spawn { get; private set; }

	/// <summary>Everything the tab shows as a card, in the order of the cards: the Pokémon, the professor's picture, the music, the title cry, the spawn. The view lays them out side by side.</summary>
	public IReadOnlyList<object> Cards { get; private set; } = Array.Empty<object>();

	public IReadOnlyList<IntroSettingEditor> MusicEditors { get; private set; } = Array.Empty<IntroSettingEditor>();

	public IReadOnlyList<IntroSettingEditor> Editors { get; private set; } = Array.Empty<IntroSettingEditor>();

	public bool HasSpecies => Species != null;

	public bool HasMusic => MusicEditors.Count > 0;

	public bool HasTitleCry => TitleCry != null;

	public bool HasPicture => Picture != null;

	/// <summary>The spawn card is shown for Emerald-based games (it is disabled with a message when the ROM has no spawn table).</summary>
	public bool HasSpawn => Spawn != null;

	public bool Found => Manager.Found;

	public bool NotFound => !Manager.Found;

	public string NotFoundMessage => "The Intro Manager works on Pokémon Ruby, Sapphire, Emerald, FireRed and LeafGreen (and games made from them, like CUBE). It could not recognize this ROM's new game intro, so there is nothing to edit here.";

	/// <summary>What could not be found (one sentence each), or empty.</summary>
	public IReadOnlyList<string> Problems => Manager.Problems;

	public bool HasProblems => Manager.Problems.Count > 0;

	public string ProfessorName => Manager.ProfessorName;

	/// <summary>What can't be changed, shown at the bottom.</summary>
	public string Limits
	{
		get
		{
			if (Manager.Game != IntroGame.FireRed)
			{
				return "Limits: where the game's code builds a number from two instructions, it can store 0 to 510 (or a byte times a power of two). Pokémon and songs above that are greyed out; this matters only for hacks with many more Pokémon or songs than the original game.";
			}
			return "Limits: the game's code stores the Pokémon number of Oak's speech in one byte, so only Pokémon 1 to 255 can be chosen (the later ones are greyed out). Songs above 510 that are written as two instructions can't be chosen either.";
		}
	}

	public ICommand Refresh => StubCommand(ref refresh, Reload, () => true);

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event EventHandler Closed;

	public event EventHandler<TabChangeRequestedEventArgs> RequestTabChange;

	event EventHandler ITabContent.ClearMessage
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<Action> ITabContent.RequestDelayedWork
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler ITabContent.RequestMenuClose
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<Direction> ITabContent.RequestDiff
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<CanDiffEventArgs> ITabContent.RequestCanDiff
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<CanPatchEventArgs> ITabContent.RequestCanCreatePatch
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<CanPatchEventArgs> ITabContent.RequestCreatePatch
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler ITabContent.RequestRefreshGotoShortcuts
	{
		add
		{
		}
		remove
		{
		}
	}

	public void Duplicate()
	{
	}

	public void IpsPatchRight()
	{
	}

	public void UpsPatchRight()
	{
	}

	void ITabContent.Refresh()
	{
		Reload();
	}

	public bool TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		return false;
	}

	public void RaiseMessage(string message)
	{
		OnMessage?.Invoke(this, message);
	}

	/// <summary>True for Emerald, FireRed, LeafGreen and games made from them (by the game code in the header). Whether the intro's code can really be found is shown by the tab itself.</summary>
	public static bool IsSupported(IDataModel model)
	{
		return IntroManager.IsSupported(model);
	}

	public IntroManagerTab(ViewPort viewPort)
	{
		this.viewPort = viewPort;
		model = viewPort.Model;
		Save = viewPort.Save;
		SaveAs = viewPort.SaveAs;
		Undo = ReloadAfter(viewPort.Undo);
		Redo = ReloadAfter(viewPort.Redo);
		close.CanExecute = (object arg) => true;
		close.Execute = (object arg) =>
		{
			Closed?.Invoke(this, EventArgs.Empty);
		};
		Manager = IntroManager.Find(model);
		Build();
	}

	private ICommand ReloadAfter(ICommand command)
	{
		StubCommand wrapper = new StubCommand
		{
			CanExecute = (object arg) => command.CanExecute(arg),
			Execute = (object arg) =>
			{
				command.Execute(arg);
				Reload();
			}
		};
		command.CanExecuteChanged += (object? sender, EventArgs e) =>
		{
			wrapper.RaiseCanExecuteChanged();
		};
		return wrapper;
	}

	private void Build()
	{
		IntroManagerTab introManagerTab = this;
		byte[] data = model.RawData;
		IReadOnlyList<string> speciesNames = SpeciesNames();
		IReadOnlyList<string> songNames = SongNames();
		Species = Make(Manager.Species, speciesNames);
		ProfessorMusic = Make(Manager.ProfessorMusic, songNames);
		TitleMusic = Make(Manager.TitleMusic, songNames);
		TitleCry = Make(Manager.TitleCry, speciesNames);
		MusicEditors = new IntroSettingEditor[2] { ProfessorMusic, TitleMusic }.Where((IntroSettingEditor editor) => editor != null).ToList();
		Editors = new IntroSettingEditor[4] { Species, ProfessorMusic, TitleMusic, TitleCry }.Where((IntroSettingEditor editor) => editor != null).ToList();
		if (Manager.Picture != null)
		{
			Picture = new IntroPictureEditor(this, Manager.Picture, model);
			Picture.Capture(data);
		}
		if (Manager.Found)
		{
			IntroGame game = Manager.Game;
			if (game == IntroGame.Emerald || game == IntroGame.FireRed)
			{
				goto IL_0199;
			}
		}
		if (NewGameSpawn.Kind(model) != NewGameSpawnKind.None)
		{
			goto IL_0199;
		}
		goto IL_01a5;
		IL_01a5:
		Cards = new object[6] { Species, Picture, ProfessorMusic, TitleMusic, TitleCry, Spawn }.Where((object card) => card != null).ToList();
		foreach (IntroPictureChoice choice in IntroPictureSources.Pokemon(model))
		{
			pokemonPictures[choice.Index] = choice;
		}
		Species?.Reload(data);
		TitleCry?.Reload(data);
		return;
		IL_0199:
		Spawn = new IntroSpawnEditor(this);
		goto IL_01a5;
		IntroSettingEditor Make(IntroSetting setting, IReadOnlyList<string> names)
		{
			if (setting != null)
			{
				IntroSettingEditor introSettingEditor = new IntroSettingEditor(this, setting, names);
				introSettingEditor.Capture(data);
				return introSettingEditor;
			}
			return null;
		}
	}

	private IReadOnlyList<string> SpeciesNames()
	{
		try
		{
			return model.GetOptions(HardcodeTablesModel.GetSpeciesNameTable(model));
		}
		catch (Exception)
		{
			return null;
		}
	}

	private IReadOnlyList<string> SongNames()
	{
		try
		{
			ValidationList list;
			return model.TryGetList("songnames", out list) ? list : null;
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>Reads everything from the ROM again (after undo, redo or a change somewhere else).</summary>
	public void Reload()
	{
		byte[] data = model.RawData;
		foreach (IntroSettingEditor editor in Editors)
		{
			editor.Reload(data);
		}
		Picture?.Reload(data);
		Spawn?.Reload();
	}

	/// <summary>The front picture of a Pokémon for the previews, or null.</summary>
	internal IPixelViewModel DrawPokemon(int species)
	{
		if (!pokemonPictures.TryGetValue(species, out IntroPictureChoice choice))
		{
			return null;
		}
		IntroImage image = choice.Load();
		if (image != null)
		{
			return CharacterSprites.Draw(image.Pixels(), image.DisplayPalette());
		}
		return null;
	}

	internal void ReportError(string message)
	{
		OnError?.Invoke(this, message);
	}

	private void CompleteEdit()
	{
		viewPort.ChangeHistory.ChangeCompleted();
	}

	internal void WriteSetting(IntroSettingEditor editor, int value)
	{
		CompleteEdit();
		try
		{
			editor.Setting.Write(model, viewPort.CurrentChange, value);
		}
		catch (Exception ex)
		{
			CompleteEdit();
			ReportError("Could not change the ROM: " + ex.Message);
			Reload();
			return;
		}
		CompleteEdit();
		viewPort.Refresh();
		Reload();
		IntroOption now = editor.Options.Find(editor.Value);
		if (now != null)
		{
			OnMessage?.Invoke(this, editor.Title + ": " + now.Text + ".");
		}
	}

	internal void WriteSpawn(IntroSpawnEditor editor, CubeNewGameSpawn spawn)
	{
		CompleteEdit();
		try
		{
			if (NewGameSpawn.Kind(model) == NewGameSpawnKind.CodePatch)
			{
				string refusal = EmeraldSpawnPatch.Refuse(spawn, EmeraldSpawnPatch.IsSimple(model));
				if (refusal != null)
				{
					ReportError(refusal);
					Reload();
					return;
				}
			}
			if (!NewGameSpawn.Write(model, viewPort.CurrentChange, spawn))
			{
				ReportError((NewGameSpawn.Kind(model) == NewGameSpawnKind.None) ? "The start of this game was not recognized: it has neither the start code of Emerald nor the spawn table of the latest CUBE, so there is nothing to change here." : "This game's start code was changed in a way that is not Emerald's, so the start can be read but not changed from here.");
				Reload();
				return;
			}
		}
		catch (Exception ex)
		{
			CompleteEdit();
			ReportError("Could not change the ROM: " + ex.Message);
			Reload();
			return;
		}
		CompleteEdit();
		viewPort.Refresh();
		Reload();
		OnMessage?.Invoke(this, $"New game spawn: {editor.Maps.Selected?.Text ?? "changed"} at {spawn.X}, {spawn.Y}.");
	}

	internal void ApplyPicture(IntroPictureEditor editor, IntroImage source)
	{
		CompleteEdit();
		bool ok;
		string reason;
		try
		{
			ok = editor.Picture.Apply(model, viewPort.CurrentChange, source, out reason);
		}
		catch (Exception ex)
		{
			CompleteEdit();
			ReportError("Could not change the picture: " + ex.Message);
			Reload();
			return;
		}
		CompleteEdit();
		if (!ok)
		{
			ReportError(reason);
			return;
		}
		viewPort.Refresh();
		Reload();
		OnMessage?.Invoke(this, editor.Picture.Title + "'s picture was replaced.");
	}

	internal void RestorePicture(IntroPictureEditor editor, int[] targets)
	{
		CompleteEdit();
		try
		{
			editor.Picture.Restore(model, viewPort.CurrentChange, targets);
		}
		catch (Exception ex)
		{
			CompleteEdit();
			ReportError("Could not change the picture: " + ex.Message);
			Reload();
			return;
		}
		CompleteEdit();
		viewPort.Refresh();
		Reload();
	}

	internal void ShowInMainTab(int address)
	{
		if (address >= 0)
		{
			viewPort.Goto.Execute(address);
			RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(viewPort));
		}
	}
}
