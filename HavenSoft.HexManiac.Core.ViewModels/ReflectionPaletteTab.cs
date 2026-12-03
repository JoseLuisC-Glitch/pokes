using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The Reflection Palettes editor (the second section of the secondary overworld panel in the overworld sprites view, see OverworldSecondaryElementViewModel): lists every palette the game uses for reflections (in water, on ice and under a high bridge), lets the person recolour it with the normal palette editor,
/// and shows the sprites it affects next to their reflections. A game that works its reflections out while it runs (pokeemerald-expansion) is described instead: its three colour rules are shown read-only
/// on the sprites, and the palettes it still carries but does not read are listed as such.
/// </summary>
public class ReflectionPaletteTab : ViewModelCore, ITabContent, INotifyPropertyChanged, IRaiseMessageTab
{
	private readonly ViewPort viewPort;

	private readonly IDataModel model;

	private readonly StubCommand close = new StubCommand();

	private bool refreshing;

	private ReflectionCatalog catalog;

	public const string UnsupportedMessage = "This ROM has no overworld sprite table and overworld palette table that the Reflection Palettes editor can read, so there is nothing to show here.";

	private string selectedKey;

	private string title = string.Empty;

	private string description = string.Empty;

	private string where = string.Empty;

	private string colorSummary = string.Empty;

	private string playerNote = string.Empty;

	private string spriteSummary = string.Empty;

	private bool showAllSprites;

	private int totalSprites;

	public const int MaxShown = 24;

	private double zoom = 2.0;

	private StubCommand refresh;

	private StubCommand openPalettes;

	private long readAtEdit = -1L;

	public string Name => "Reflection Palettes";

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

	public ReflectionCatalog Catalog => catalog;

	public ObservableCollection<ReflectionPaletteRowItem> Entries { get; } = new ObservableCollection<ReflectionPaletteRowItem>();

	/// <summary>The sprites of the selected palette with their reflections.</summary>
	public ObservableCollection<ReflectionSpriteItem> Sprites { get; } = new ObservableCollection<ReflectionSpriteItem>();

	/// <summary>The colours of the selected palette, edited with the normal palette editor. Only a stored palette can be edited.</summary>
	public PaletteCollection Palette { get; }

	public bool ComputesReflections
	{
		get
		{
			ReflectionCatalog reflectionCatalog = catalog;
			if (reflectionCatalog == null)
			{
				return false;
			}
			return reflectionCatalog.Mode == ReflectionMode.Computed;
		}
	}

	/// <summary>The sentence at the top of the tab.</summary>
	public string Introduction
	{
		get
		{
			if (!ComputesReflections)
			{
				return "Reflections (the upside-down copy of a sprite in water, on ice and under a bridge) are drawn with palettes that are stored in the ROM. Pick one to recolour it and see the sprites it is used for, each next to its reflection.";
			}
			return "This game works the colours of a reflection out while it runs, from the colours of the sprite itself. The first three entries are the rules it uses (nothing in the ROM to edit: change the sprite's own palette to change its reflection). The palettes below them are still in the ROM, but this game never reads them.";
		}
	}

	/// <summary>The <see cref="P:HavenSoft.HexManiac.Core.Models.ReflectionPalette.Key" /> of the selected entry.</summary>
	public string SelectedKey
	{
		get
		{
			return selectedKey;
		}
		set
		{
			Select(value);
		}
	}

	public ReflectionPaletteRowItem SelectedEntry => Entries.FirstOrDefault((ReflectionPaletteRowItem entry) => entry.Key == selectedKey);

	public bool HasSelection => SelectedEntry != null;

	public bool IsEditable => SelectedEntry?.Palette.IsStored ?? false;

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

	/// <summary>What the selected entry is and how the game uses it.</summary>
	public string Description
	{
		get
		{
			return description;
		}
		private set
		{
			Set(ref description, value, "Description");
		}
	}

	/// <summary>Where the selected palette is stored (empty for a rule the game applies by itself).</summary>
	public string Where
	{
		get
		{
			return where;
		}
		private set
		{
			if (TryUpdate(ref where, value, "Where"))
			{
				NotifyPropertyChanged("HasWhere");
			}
		}
	}

	public bool HasWhere => where.Length > 0;

	public string ColorSummary
	{
		get
		{
			return colorSummary;
		}
		private set
		{
			Set(ref colorSummary, value, "ColorSummary");
		}
	}

	/// <summary>Said when the selected palette is used by the player, whose colours Character Customization changes while the game runs.</summary>
	public string PlayerNote
	{
		get
		{
			return playerNote;
		}
		private set
		{
			if (TryUpdate(ref playerNote, value, "PlayerNote"))
			{
				NotifyPropertyChanged("HasPlayerNote");
			}
		}
	}

	public bool HasPlayerNote => playerNote.Length > 0;

	public string SpriteSummary
	{
		get
		{
			return spriteSummary;
		}
		private set
		{
			Set(ref spriteSummary, value, "SpriteSummary");
		}
	}

	/// <summary>Show every sprite that uses the palette, not just the first few.</summary>
	public bool ShowAllSprites
	{
		get
		{
			return showAllSprites;
		}
		set
		{
			if (TryUpdate(ref showAllSprites, value, "ShowAllSprites"))
			{
				BuildSprites();
			}
		}
	}

	/// <summary>True if there are more sprites than are shown.</summary>
	public bool CanShowMore => totalSprites > 24;

	public double Zoom
	{
		get
		{
			return zoom;
		}
		set
		{
			value = Math.Max(1.0, Math.Min(5.0, Math.Round(value)));
			if (!TryUpdate(ref zoom, value, "Zoom"))
			{
				return;
			}
			foreach (ReflectionSpriteItem sprite in Sprites)
			{
				sprite.SetScale(zoom);
			}
		}
	}

	/// <summary>True when the preview shows a third picture: how the game really draws a reflection that this ROM never reads a stored palette for.</summary>
	public bool ShowsInGame
	{
		get
		{
			if (ComputesReflections)
			{
				return SelectedEntry?.Palette.IsStored ?? false;
			}
			return false;
		}
	}

	public ICommand Refresh => StubCommand(ref refresh, Reload, () => true);

	public ICommand OpenPaletteTable => StubCommand(ref openPalettes, () =>
	{
		ShowInMainTab(model.GetTable("graphics.overworld.palettes")?.Start ?? (-1));
	}, () => model.GetTable("graphics.overworld.palettes") != null);

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event EventHandler Closed;

	public event EventHandler<TabChangeRequestedEventArgs> RequestTabChange
	{
		add
		{
		}
		remove
		{
		}
	}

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

	public static bool IsSupported(IDataModel model)
	{
		return ReflectionCatalog.IsSupported(model);
	}

	public ReflectionPaletteTab(ViewPort viewPort)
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
		Palette = new PaletteCollection(this, null, viewPort.ChangeHistory)
		{
			PreferredColumns = 8
		};
		Palette.SetContents(new short[16]);
		Palette.ColorsChanged += (object? sender, EventArgs e) =>
		{
			PaletteEdited();
		};
		Palette.Elements.CollectionChanged += (object? sender, NotifyCollectionChangedEventArgs e) =>
		{
			PaletteEdited();
		};
		Reload();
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

	/// <summary>Reads everything again, but only if something in a ROM changed since this editor last looked (the table tool asks whenever its cursor moves or anything is edited).</summary>
	public void ReloadIfEdited()
	{
		if (readAtEdit != ModelEditStamp.Current)
		{
			Reload();
		}
	}

	/// <summary>Reads everything from the ROM again and keeps the selection if the entry is still there.</summary>
	public void Reload()
	{
		readAtEdit = ModelEditStamp.Current;
		refreshing = true;
		try
		{
			catalog = ReflectionCatalog.Build(model);
			string keep = selectedKey;
			Entries.Clear();
			List<ReflectionPalette> stored = catalog.Stored.OrderBy((ReflectionPalette palette) => (!catalog.SpritesFor(palette).Any((ReflectionSprite sprite) => sprite.Slot == 0)) ? 1 : 0).ToList();
			foreach (ReflectionPalette entry in catalog.Computed.Concat(stored))
			{
				Entries.Add(MakeRow(entry));
			}
			selectedKey = (Entries.Any((ReflectionPaletteRowItem reflectionPaletteRowItem) => reflectionPaletteRowItem.Key == keep) ? keep : Entries.FirstOrDefault()?.Key);
			foreach (ReflectionPaletteRowItem entry2 in Entries)
			{
				entry2.Selected = entry2.Key == selectedKey;
			}
		}
		finally
		{
			refreshing = false;
		}
		NotifyPropertyChanged("Introduction");
		NotifyPropertyChanged("ComputesReflections");
		ShowSelection();
	}

	private ReflectionPaletteRowItem MakeRow(ReflectionPalette entry)
	{
		ReflectionPaletteRowItem row = new ReflectionPaletteRowItem(this, entry, entry.Name);
		if (entry.IsStored)
		{
			int count = catalog.SpritesFor(entry).Count;
			row.Status = (ComputesReflections ? "stored, but this game doesn't read it" : $"used by {count} {((count == 1) ? "sprite" : "sprites")}");
			row.Colors = catalog.ColorsOf(entry) ?? Array.Empty<short>();
		}
		else
		{
			row.Status = "worked out by the game";
		}
		return row;
	}

	public void Select(string key)
	{
		if (refreshing || key == selectedKey || !Entries.Any((ReflectionPaletteRowItem entry) => entry.Key == key))
		{
			return;
		}
		CompleteEdit();
		selectedKey = key;
		foreach (ReflectionPaletteRowItem entry in Entries)
		{
			entry.Selected = entry.Key == key;
		}
		ShowSelection();
	}

	private void ShowSelection()
	{
		ReflectionPaletteRowItem row = SelectedEntry;
		bool wasRefreshing = refreshing;
		refreshing = true;
		try
		{
			IReadOnlyList<short> colors = ((row != null && row.Palette.IsStored) ? catalog.ColorsOf(row.Palette) : null);
			Palette.SetContents(colors ?? new short[16]);
		}
		finally
		{
			refreshing = wasRefreshing;
		}
		Describe(row);
		BuildSprites();
		NotifyPropertyChanged("SelectedKey");
		NotifyPropertyChanged("SelectedEntry");
		NotifyPropertyChanged("HasSelection");
		NotifyPropertyChanged("IsEditable");
		NotifyPropertyChanged("ShowsInGame");
	}

	private void Describe(ReflectionPaletteRowItem row)
	{
		if (row == null)
		{
			Title = "Nothing to show";
			Description = ((catalog != null && catalog.PaletteRowCount == 0) ? "The overworld palette table could not be read." : "This ROM has no reflection palettes.");
			Where = string.Empty;
			ColorSummary = string.Empty;
			return;
		}
		ReflectionPalette entry = row.Palette;
		Title = entry.Name;
		ColorSummary = string.Empty;
		switch (entry.Kind)
		{
		case ReflectionPaletteKind.Water:
			Description = "Reflections in water and puddles. The game copies the sprite's palette and adds 10 to the blue of every colour (to at most 31); the see-through colour 0 stays. Nothing is stored for this, so there is nothing to edit here: recolour the sprite's own palette (the button under each sprite) and its reflection follows.";
			Where = string.Empty;
			return;
		case ReflectionPaletteKind.Ice:
			Description = "Reflections on ice. The game copies the sprite's palette, takes 5 off the red of every colour and adds 3 to the green and 16 to the blue (all limited to 0 to 31); colour 0 stays. Nothing is stored for this: recolour the sprite's own palette to change its reflection.";
			Where = string.Empty;
			return;
		case ReflectionPaletteKind.Bridge:
			Description = "Reflections under a high bridge (Route 120). The game fills all 16 colours with one flat dark blue, whatever the sprite looks like, so it blends into the water underneath. Nothing is stored for this.";
			Where = string.Empty;
			return;
		}
		Where = $"Tag {entry.Tag:X4}, row {entry.RowIndex} of the overworld palette table, colours at {entry.Address:X6}";
		if (ComputesReflections)
		{
			Description = "This palette is part of the overworld palette table, but this game never loads it: it makes every reflection from the sprite's own colours (see the first three entries). You can still edit it (the third picture shows what it would look like), but the game will not show the change. To change a reflection in the game, edit the sprite's own palette.";
		}
		else
		{
			bool bridge = catalog.SpritesFor(entry).Any((ReflectionSprite sprite) => sprite.BridgeTag == entry.Tag);
			Description = "The game loads this palette for the reflection of the sprites below (in water, on ice and in puddles)" + (bridge ? ", and it is also what these sprites use on a bridge" : string.Empty) + ". Click a colour to change it; colours are saved the way the game stores them, 0 to 31 per channel. Colour 0 is the see-through colour.";
		}
		IReadOnlyList<short> summaryColors = catalog.ColorsOf(entry);
		ColorSummary = ((summaryColors == null) ? string.Empty : ("Colours: " + string.Join("  ", summaryColors.Select((short c, int i) => $"{i}={GbaColor.Describe(GbaColor.FromDisplay(c))}"))));
	}

	private IReadOnlyList<ReflectionSprite> SpritesOfSelection(ReflectionPaletteRowItem row)
	{
		if (row == null)
		{
			return Array.Empty<ReflectionSprite>();
		}
		return (from sprite in row.Palette.IsStored ? catalog.SpritesFor(row.Palette) : catalog.Examples(showAllSprites ? 400 : 25)
			orderby (sprite.Slot != 0) ? 1 : 0, sprite.Index
			select sprite).ToList();
	}

	private void BuildSprites()
	{
		Sprites.Clear();
		ReflectionPaletteRowItem row = SelectedEntry;
		IReadOnlyList<ReflectionSprite> all = SpritesOfSelection(row);
		totalSprites = all.Count;
		NotifyPropertyChanged("CanShowMore");
		IReadOnlyList<ReflectionSprite> readOnlyList2;
		if (!showAllSprites)
		{
			IReadOnlyList<ReflectionSprite> readOnlyList = all.Take(24).ToList();
			readOnlyList2 = readOnlyList;
		}
		else
		{
			readOnlyList2 = all;
		}
		IReadOnlyList<ReflectionSprite> shown = readOnlyList2;
		PlayerNote = string.Empty;
		foreach (ReflectionSprite sprite in shown)
		{
			List<ReflectionFrameItem> frames = new List<ReflectionFrameItem>();
			IReadOnlyList<int> readOnlyList4;
			if (sprite.Slot != 0)
			{
				IReadOnlyList<int> readOnlyList3 = new int[1];
				readOnlyList4 = readOnlyList3;
			}
			else
			{
				readOnlyList4 = ReflectionPreview.PlayerFrames;
			}
			IReadOnlyList<int> wanted = readOnlyList4;
			string[] labels = new string[3] { "standing", "walking", "walking" };
			IReadOnlyList<int[,]> pixels = ReflectionPreview.ReadFrames(model, sprite.Index, wanted);
			for (int i = 0; i < pixels.Count; i++)
			{
				frames.Add(new ReflectionFrameItem((wanted.Count > 1 && i < labels.Length) ? labels[i] : string.Empty, pixels[i]));
			}
			string note = string.Empty;
			if (row != null && row.Palette.IsStored && !ComputesReflections && sprite.BridgeTag == row.Palette.Tag && sprite.ReflectionTag != row.Palette.Tag)
			{
				note = "on a bridge";
			}
			ReflectionSpriteItem item = new ReflectionSpriteItem(sprite, note, frames, OpenSpritePalette);
			item.SetScale(zoom);
			Sprites.Add(item);
		}
		if (shown.Any((ReflectionSprite reflectionSprite) => reflectionSprite.Slot == 0) && CharacterCustomization.IsSupported(model))
		{
			PlayerNote = (ComputesReflections ? "The player's colours are changed by Character Customization while the game runs. The game makes the reflection from those colours, so in game the player's reflection follows the chosen skin and clothes. This preview shows the unedited sprite palette." : "Character Customization changes the player's own colours while the game runs. This preview shows the unedited palettes.");
		}
		RedrawSprites();
		ReflectionPaletteTab reflectionPaletteTab = this;
		string text;
		if (row == null)
		{
			text = string.Empty;
		}
		else if (totalSprites != 0)
		{
			text = ((showAllSprites || totalSprites <= 24) ? $"{totalSprites} {((totalSprites == 1) ? "sprite" : "sprites")}" : $"the first {24} of {(row.Palette.IsStored ? totalSprites.ToString() : "many")} sprites");
		}
		else
		{
			text = "No sprite uses this palette.";
		}
		reflectionPaletteTab.SpriteSummary = text;
	}

	private IReadOnlyList<short> CurrentStoredColors()
	{
		return Palette.Elements.Select((SelectableColor element) => element.Color).ToList();
	}

	/// <summary>Draws every picture again with the colours as they are now (the palette editor may have changed them).</summary>
	public void RedrawSprites()
	{
		ReflectionPaletteRowItem row = SelectedEntry;
		if (row == null)
		{
			return;
		}
		IReadOnlyList<short> stored = (row.Palette.IsStored ? CurrentStoredColors() : null);
		foreach (ReflectionSpriteItem item in Sprites)
		{
			IReadOnlyList<short> normal = catalog.ColorsOfTag(item.Tag);
			IReadOnlyList<short> inGame = null;
			IReadOnlyList<short> reflection;
			if (stored != null)
			{
				reflection = stored;
				if (ComputesReflections)
				{
					inGame = ReflectionPreview.Filter(ReflectionPaletteKind.Water, normal);
				}
			}
			else
			{
				reflection = ReflectionPreview.Filter(row.Palette.Kind, normal);
			}
			foreach (ReflectionFrameItem frame in item.Frames)
			{
				frame.Redraw(normal, reflection, inGame);
			}
		}
	}

	private void OpenSpritePalette(ReflectionSpriteItem item)
	{
		int pointer = catalog.PointerOfTag(item.Tag);
		if (pointer < 0)
		{
			OnError?.Invoke(this, $"The palette of {item.Name} (tag {item.Tag:X4}) was not found in the overworld palette table.");
		}
		else
		{
			CompleteEdit();
			ShowInMainTab(pointer);
		}
	}

	internal void CompleteEdit()
	{
		viewPort.ChangeHistory.ChangeCompleted();
	}

	/// <summary>The palette editor changed a colour (or moved one): write what it shows into the ROM.</summary>
	private void PaletteEdited()
	{
		if (refreshing)
		{
			return;
		}
		ReflectionPaletteRowItem row = SelectedEntry;
		if (row == null || !row.Palette.IsStored || Palette.Elements.Count != 16)
		{
			return;
		}
		IReadOnlyList<short> colors = CurrentStoredColors();
		IReadOnlyList<short> existing = catalog.ColorsOf(row.Palette);
		if ((existing == null || !existing.SequenceEqual(colors)) && WriteColors(row.Palette, colors))
		{
			readAtEdit = ModelEditStamp.Current;
			row.Colors = colors;
			IEnumerable<string> summary = colors.Select((short c, int i) => $"{i}={GbaColor.Describe(GbaColor.FromDisplay(c))}");
			ColorSummary = "Colours: " + string.Join("  ", summary);
			RedrawSprites();
		}
	}

	/// <summary>Stores 16 colours (as pictures draw them) in the palette of an entry. Returns false after telling the person why if it can't be done.</summary>
	internal bool WriteColors(ReflectionPalette entry, IReadOnlyList<short> colors)
	{
		try
		{
			int address = catalog.AddressOfTag(entry.Tag);
			if (address < 0 || address + 32 > model.Count)
			{
				OnError?.Invoke(this, "The palette is not inside the ROM.");
				return false;
			}
			ModelDelta token = viewPort.CurrentChange;
			if (model.GetNextRun(address) is IPaletteRun run && run.Start == address && run.PaletteFormat.Bits == 4)
			{
				run.SetPalette(model, token, 0, colors);
			}
			else
			{
				for (int i = 0; i < 16; i++)
				{
					ushort color = GbaColor.FromDisplay(colors[i]);
					int top = model[address + i * 2 + 1] & 0x80;
					token.ChangeData(model, address + i * 2, (byte)(color & 0xFF));
					token.ChangeData(model, address + i * 2 + 1, (byte)(((color >> 8) & 0x7F) | top));
				}
			}
			return true;
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, "Could not change the palette: " + ex.Message);
			return false;
		}
	}

	private void ShowInMainTab(int address)
	{
		if (address >= 0)
		{
			viewPort.Goto.Execute(address);
		}
	}
}
