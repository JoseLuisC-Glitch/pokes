using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

/// <summary>
/// Shown in the table tool under a field effect's fields (grass rustle, shadows, ripples, dust, sparkles...): the effect's name, every frame of its picture
/// drawn with the palette the game uses for it, which palette that is (with a button that jumps to it, to edit its colours), and a gallery
/// of all the field effects to jump to another one with a click.
/// It is also the Field Effects half of the secondary overworld panel next to the overworld sprites (<see cref="T:HavenSoft.HexManiac.Core.ViewModels.Tools.OverworldSecondaryElementViewModel" />): there it is
/// <see cref="P:HavenSoft.HexManiac.Core.ViewModels.Tools.FieldEffectElementViewModel.IsEmbedded" />, picks effects without leaving the sprite table and lets the tags of the effect be typed in.
/// </summary>
public class FieldEffectElementViewModel : ViewModelCore, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	/// <summary>The room a picture gets in the gallery, in screen pixels (the pictures are drawn as big as fit, 1x to 3x).</summary>
	public const double CellWidth = 64.0;

	/// <summary>The room a picture gets in the gallery, in screen pixels (the pictures are drawn as big as fit, 1x to 3x).</summary>
	public const double CellHeight = 40.0;

	private readonly ViewPort viewPort;

	private readonly IDataModel model;

	private string theme;

	private bool visible = true;

	private string title = string.Empty;

	private string info = string.Empty;

	private string paletteTitle = string.Empty;

	private IPixelViewModel paletteImage;

	private FieldEffectPalette palette;

	private readonly ObservableCollection<SpriteGalleryItem> elements = new ObservableCollection<SpriteGalleryItem>();

	private bool loaded;

	private string filter = string.Empty;

	private string status = string.Empty;

	private SpriteGalleryItem selectedItem;

	private FieldEffectRenderer renderer;

	private long shownAtEdit = -1L;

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

	public bool IsInError => false;

	public string ErrorText => string.Empty;

	public int ZIndex => 0;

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

	public int CurrentIndex { get; private set; }

	/// <summary>"4: TALL_GRASS"</summary>
	public string Title
	{
		get
		{
			return title;
		}
		private set
		{
			Set(ref title, value, "Title");
		}
	}

	/// <summary>Size, number of frames and the tags, in a few lines.</summary>
	public string Info
	{
		get
		{
			return info;
		}
		private set
		{
			Set(ref info, value, "Info");
		}
	}

	/// <summary>Which palette the effect is drawn with and where it is stored.</summary>
	public string PaletteTitle
	{
		get
		{
			return paletteTitle;
		}
		private set
		{
			Set(ref paletteTitle, value, "PaletteTitle");
		}
	}

	/// <summary>The palette's sixteen colours as a strip, or null if the effect has no palette to show.</summary>
	public IPixelViewModel PaletteImage
	{
		get
		{
			return paletteImage;
		}
		private set
		{
			paletteImage = value;
			NotifyPropertyChanged("PaletteImage");
		}
	}

	public bool HasPalette => palette != null;

	/// <summary>Every frame of the picture, as the game draws it.</summary>
	public ObservableCollection<IPixelViewModel> Frames { get; } = new ObservableCollection<IPixelViewModel>();

	public bool HasFrames => Frames.Count > 0;

	/// <summary>Listed on first use: the table tool creates and discards these as the cursor moves.</summary>
	public ObservableCollection<SpriteGalleryItem> Elements
	{
		get
		{
			if (!loaded)
			{
				Load();
			}
			return elements;
		}
	}

	public string Filter
	{
		get
		{
			return filter;
		}
		set
		{
			if (!TryUpdate(ref filter, value ?? string.Empty, "Filter"))
			{
				return;
			}
			foreach (SpriteGalleryItem element in elements)
			{
				element.MatchToFilter(filter);
			}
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
			Set(ref status, value, "Status");
		}
	}

	/// <summary>True when this is shown inside the overworld sprites view: picking an effect there stays in that view, and the tags can be edited.</summary>
	public bool IsEmbedded { get; }

	/// <summary>The tile tag and the palette tag of the effect, to type in (only for an embedded view: the table tool has the real fields).</summary>
	public ObservableCollection<FieldEffectTagItem> Fields { get; } = new ObservableCollection<FieldEffectTagItem>();

	public ICommand OpenPalette { get; }

	public ICommand Refresh { get; }

	/// <summary>Shows the effect in the table tool, with all of its fields.</summary>
	public ICommand OpenTable { get; }

	/// <summary>Shows the Reflection Palettes section of the overworld sprites view (the table tool of the field effects links to it).</summary>
	public ICommand OpenReflectionPalettes { get; }

	/// <summary>Parameter: the SpriteGalleryItem that was clicked.</summary>
	public ICommand SelectCommand { get; }

	event EventHandler IArrayElementViewModel.DataChanged
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler IArrayElementViewModel.DataSelected
	{
		add
		{
		}
		remove
		{
		}
	}

	public FieldEffectElementViewModel(ViewPort viewPort, int index, bool embedded = false)
	{
		FieldEffectElementViewModel fieldEffectElementViewModel = this;
		this.viewPort = viewPort;
		model = viewPort.Model;
		IsEmbedded = embedded;
		OpenPalette = new StubCommand
		{
			CanExecute = (object arg) => fieldEffectElementViewModel.palette != null,
			Execute = (object arg) =>
			{
				if (fieldEffectElementViewModel.palette != null)
				{
					viewPort.Goto.Execute(fieldEffectElementViewModel.palette.GotoDestination);
				}
			}
		};
		OpenTable = new StubCommand
		{
			CanExecute = (object arg) => FieldEffects.IsSupported(fieldEffectElementViewModel.model),
			Execute = (object arg) =>
			{
				string text = FieldEffects.FindTableName(fieldEffectElementViewModel.model);
				if (text != null)
				{
					viewPort.Goto.Execute($"{text}/{fieldEffectElementViewModel.CurrentIndex}");
				}
			}
		};
		OpenReflectionPalettes = new StubCommand
		{
			CanExecute = (object arg) => !fieldEffectElementViewModel.IsEmbedded && ReflectionPaletteTab.IsSupported(fieldEffectElementViewModel.model),
			Execute = (object arg) =>
			{
				viewPort.OpenOverworldSpritesEditor(OverworldSecondarySection.Reflections);
			}
		};
		Refresh = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				fieldEffectElementViewModel.model.ClearCacheScope();
				fieldEffectElementViewModel.Load();
				fieldEffectElementViewModel.ShowEffect(fieldEffectElementViewModel.CurrentIndex);
			}
		};
		SelectCommand = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				fieldEffectElementViewModel.Select(arg as SpriteGalleryItem);
			}
		};
		ShowEffect(index);
	}

	/// <summary>Fills in the name, the info, the palette and the frames of the effect.</summary>
	private void ShowEffect(int index)
	{
		CurrentIndex = index;
		NotifyPropertyChanged("CurrentIndex");
		FieldEffectInfo effect = FieldEffects.Describe(model, index);
		Title = ((effect == null || string.IsNullOrEmpty(effect.Name)) ? $"Field effect {index}" : $"{index}: {effect.Name}");
		Info = DescribeInfo(effect);
		palette = effect?.Palette;
		PaletteTitle = DescribePalette(effect);
		PaletteImage = ((palette == null) ? null : FieldEffects.CreatePaletteStrip(palette.Colors));
		NotifyPropertyChanged("HasPalette");
		Frames.Clear();
		if (effect != null)
		{
			int scale = ((effect.Width > 0) ? Math.Max(1, Math.Min(3, (int)(192.0 / (double)effect.Width))) : 2);
			foreach (IPixelViewModel frame in FieldEffects.RenderFrames(model, effect, scale))
			{
				Frames.Add(frame);
			}
		}
		NotifyPropertyChanged("HasFrames");
		StubCommand obj = OpenPalette as StubCommand;
		if (obj != null)
		{
			obj.RaiseCanExecuteChanged();
		}
		if (IsEmbedded && effect != null && effect.Template >= 0)
		{
			if (Fields.Count != 2)
			{
				Fields.Clear();
				Fields.Add(new FieldEffectTagItem(this, "Tile tag", 0, -1));
				Fields.Add(new FieldEffectTagItem(this, "Palette tag", 0, -1));
			}
			Fields[0].Reset(effect.Template, effect.TileTag);
			Fields[1].Reset(effect.Template + 2, effect.PaletteTag);
		}
		else
		{
			Fields.Clear();
		}
	}

	/// <summary>Writes a tag the person typed into the effect's template and draws the effect again. Returns false after saying why if it can't be done.</summary>
	internal bool WriteTag(int address, int value)
	{
		if (address < 0 || address + 2 > model.Count)
		{
			Status = "That field is not inside the ROM.";
			return false;
		}
		model.WriteMultiByteValue(address, 2, viewPort.CurrentChange, value);
		viewPort.ChangeHistory.ChangeCompleted();
		Resync(CurrentIndex);
		return true;
	}

	private static string DescribeInfo(FieldEffectInfo effect)
	{
		if (effect == null)
		{
			return string.Empty;
		}
		if (!effect.HasPicture)
		{
			return "This effect has no picture (an empty template).";
		}
		string frames = ((effect.FrameCount == 1) ? "1 frame" : $"{effect.FrameCount} frames");
		return $"{effect.Width}x{effect.Height} pixels, {frames}\nTile tag {((effect.TileTag < 0) ? "?" : effect.TileTag.ToString("X4"))}, palette tag {effect.PaletteTagText}";
	}

	private static string DescribePalette(FieldEffectInfo effect)
	{
		if (effect == null || !effect.HasPicture)
		{
			return string.Empty;
		}
		FieldEffectPalette palette = effect.Palette;
		if (palette == null)
		{
			if (effect.PaletteTag != 65535)
			{
				return "Palette " + effect.PaletteTagText + " is not in any palette table.";
			}
			return "No palette of its own: the game draws it with the palette of the object it belongs to.";
		}
		string place = $"{palette.TableName} #{palette.Index}";
		if (!palette.IsPreviewOnly)
		{
			return $"Palette {palette.Tag:X4}: the {palette.Title}, {place}.";
		}
		return $"No palette of its own (the game uses the palette of the object it belongs to). Drawn here with the {palette.Title}, {place}.";
	}

	/// <summary>
	/// List every effect. Nothing is drawn here: each picture is drawn when the view first asks for it (see <see cref="T:HavenSoft.HexManiac.Core.ViewModels.FieldEffectRenderer" />).
	/// </summary>
	private void Load()
	{
		loaded = true;
		elements.Clear();
		selectedItem = null;
		string tableName = FieldEffects.FindTableName(model);
		int count = FieldEffects.Count(model);
		if (tableName == null)
		{
			Status = string.Empty;
			return;
		}
		FieldEffectRenderer pictures = (renderer = FieldEffectRenderer.Get(model));
		ITableRun table = model.GetTable(tableName);
		for (int i = 0; i < count; i++)
		{
			int index = i;
			(int width, int height) tuple = FieldEffects.FrameSize(model, index);
			int width = tuple.width;
			int height = tuple.height;
			int scale = ((width > 0 && height > 0) ? Math.Max(1, Math.Min(3, (int)Math.Min(64.0 / (double)width, 40.0 / (double)height))) : 2);
			SpriteGalleryItem item = new SpriteGalleryItem(index, table.Start + table.ElementLength * index, FieldEffects.NameOf(model, index), () => pictures.Get(index))
			{
				SpriteScale = scale,
				SelectCommand = SelectCommand
			};
			item.MatchToFilter(filter);
			elements.Add(item);
		}
		if (CurrentIndex >= 0 && CurrentIndex < elements.Count)
		{
			selectedItem = elements[CurrentIndex];
			selectedItem.Selected = true;
		}
		Status = $"{count} field effects";
	}

	/// <summary>Jump the table tool to another effect.</summary>
	public void Select(SpriteGalleryItem item)
	{
		if (item == null)
		{
			return;
		}
		if (IsEmbedded)
		{
			Resync(item.Index);
			return;
		}
		string tableName = FieldEffects.FindTableName(model);
		if (tableName != null)
		{
			viewPort.Goto.Execute($"{tableName}/{item.Index}");
		}
	}

	/// <summary>Draws the effect again if the ROM has been edited since (and only then): the table tool refreshes its elements whenever anything changes.</summary>
	public void UpdateIfEdited()
	{
		if (shownAtEdit != ModelEditStamp.Current)
		{
			Resync(CurrentIndex);
		}
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is FieldEffectElementViewModel next))
		{
			return false;
		}
		if (next.model != model)
		{
			return false;
		}
		Resync(next.CurrentIndex);
		Visible = other.Visible;
		return true;
	}

	/// <summary>Shows this effect. It (and its palette, and its frames) may have been edited, so it is drawn again, but only this one.</summary>
	private void Resync(int index)
	{
		shownAtEdit = ModelEditStamp.Current;
		ShowEffect(index);
		if (!loaded)
		{
			return;
		}
		SpriteGalleryItem current = ((CurrentIndex >= 0 && CurrentIndex < elements.Count) ? elements[CurrentIndex] : null);
		if (selectedItem != current)
		{
			if (selectedItem != null)
			{
				selectedItem.Selected = false;
			}
			selectedItem = current;
			if (current != null)
			{
				current.Selected = true;
			}
		}
		if (selectedItem != null && selectedItem.IsRendered)
		{
			(IPixelViewModel, bool)? redrawn = renderer?.Redraw(CurrentIndex);
			if (redrawn.HasValue)
			{
				selectedItem.Replace(redrawn.Value.Item1, redrawn.Value.Item2);
			}
		}
	}
}
