using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>The boy or the girl: standing in the overworld (facing down, up and left, no walking frames), the trainer front picture and the back picture, all wearing the chosen colours.</summary>
public class CharacterPreviewPanel : ViewModelCore
{
	private readonly CharacterCustomizationTab tab;

	private CharacterSprites sprites;

	private string note = string.Empty;

	public int Gender { get; }

	public string Title
	{
		get
		{
			if (Gender != 0)
			{
				return "Girl (May)";
			}
			return "Boy (Brendan)";
		}
	}

	/// <summary>The overworld frames the preview shows, in order: standing facing down, facing up, facing left (<see cref="F:HavenSoft.HexManiac.Core.ViewModels.CharacterSprites.OverworldFrameNumbers" />).</summary>
	public IReadOnlyList<CharacterFramePreview> OverworldFrames { get; } = CharacterSprites.OverworldFrameLabels.Select((string label) => new CharacterFramePreview(label)).ToArray();

	/// <summary>Standing still, facing down (the first of <see cref="P:HavenSoft.HexManiac.Core.ViewModels.CharacterPreviewPanel.OverworldFrames" />).</summary>
	public PixelPreview Standing => OverworldFrames[0].Image;

	public PixelPreview Front { get; } = new PixelPreview();

	public PixelPreview Back { get; } = new PixelPreview();

	public bool HasOverworld => sprites?.HasOverworld ?? false;

	public bool HasFront => sprites?.HasFront ?? false;

	public bool HasBack => sprites?.HasBack ?? false;

	/// <summary>Empty, or what could not be shown (a picture the ROM doesn't have).</summary>
	public string Note
	{
		get
		{
			return note;
		}
		private set
		{
			if (TryUpdate(ref note, value, "Note"))
			{
				NotifyPropertyChanged("HasNote");
			}
		}
	}

	public bool HasNote => note.Length > 0;

	public ICommand EditOverworld { get; }

	public ICommand EditFront { get; }

	public ICommand EditBack { get; }

	public string EditOverworldText => "Edit " + ((Gender == 0) ? "boy's" : "girl's") + " overworld sprites";

	public string EditFrontText => "Edit " + ((Gender == 0) ? "boy's" : "girl's") + " front picture";

	public string EditBackText => "Edit " + ((Gender == 0) ? "boy's" : "girl's") + " back picture";

	public CharacterSprites Sprites => sprites;

	public CharacterPreviewPanel(CharacterCustomizationTab tab, int gender)
	{
		CharacterPreviewPanel characterPreviewPanel = this;
		this.tab = tab;
		Gender = gender;
		EditOverworld = new StubCommand
		{
			CanExecute = (object arg) => characterPreviewPanel.HasOverworld,
			Execute = (object arg) =>
			{
				tab.EditOverworldSprites(characterPreviewPanel);
			}
		};
		EditFront = new StubCommand
		{
			CanExecute = (object arg) => characterPreviewPanel.HasFront,
			Execute = (object arg) =>
			{
				tab.EditPicture(characterPreviewPanel.sprites.FrontAddress, characterPreviewPanel.Title + " front picture");
			}
		};
		EditBack = new StubCommand
		{
			CanExecute = (object arg) => characterPreviewPanel.HasBack,
			Execute = (object arg) =>
			{
				tab.EditPicture(characterPreviewPanel.sprites.BackAddress, characterPreviewPanel.Title + " back picture");
			}
		};
	}

	/// <summary>Reads the graphics again (they can have been edited in the image editor).</summary>
	public void LoadSprites(IDataModel model)
	{
		sprites = CharacterSprites.Load(model, Gender);
		Note = string.Join(" ", sprites.Problems);
		NotifyPropertyChanged("HasOverworld");
		NotifyPropertyChanged("HasFront");
		NotifyPropertyChanged("HasBack");
		StubCommand obj = EditOverworld as StubCommand;
		if (obj != null)
		{
			obj.RaiseCanExecuteChanged();
		}
		StubCommand obj2 = EditFront as StubCommand;
		if (obj2 != null)
		{
			obj2.RaiseCanExecuteChanged();
		}
		StubCommand obj3 = EditBack as StubCommand;
		if (obj3 != null)
		{
			obj3.RaiseCanExecuteChanged();
		}
	}

	public void SetScale(double scale)
	{
		foreach (PixelPreview item in OverworldFrames.Select((CharacterFramePreview frame) => frame.Image).Concat(new PixelPreview[2] { Front, Back }))
		{
			item.SpriteScale = scale;
		}
	}

	public void Redraw(CharacterRole overworld, CharacterRole trainer, CharacterColorRow skin, CharacterColorRow clothes, CharacterColorRow secondary = null)
	{
		if (sprites != null)
		{
			for (int i = 0; i < OverworldFrames.Count; i++)
			{
				OverworldFrames[i].Image.Replace(sprites.DrawOverworld(i, overworld, skin, clothes, secondary));
			}
			Front.Replace(sprites.DrawFront(trainer, skin, clothes, secondary));
			Back.Replace(sprites.DrawBack(trainer, skin, clothes, secondary));
		}
	}

	/// <summary>The standing picture (facing down) for the grids, or null if the ROM doesn't have the sprite.</summary>
	public IPixelViewModel DrawStanding(CharacterRole overworld, CharacterColorRow skin, CharacterColorRow clothes, CharacterColorRow secondary = null)
	{
		return sprites?.DrawOverworld(0, overworld, skin, clothes, secondary);
	}
}
