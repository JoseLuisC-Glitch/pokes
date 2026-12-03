using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The "Character Customization" editor. After choosing the boy or the girl the player picks a skin tone, a clothes colour and a secondary colour (the red parts); the game paints those colours over
/// chosen slots of the character's palettes wherever the character is drawn. This tab edits the lists of colours (rename, recolour, add, copy, remove, move),
/// shows the boy and the girl wearing the selected colours, and opens the character's pictures in the image editor.
/// A ROM from before the secondary colour has only two lists: the secondary list, its grid and its buttons are hidden then.
/// </summary>
public class CharacterCustomizationTab : ViewModelCore, ITabContent, INotifyPropertyChanged, IRaiseMessageTab
{
	private readonly ViewPort viewPort;

	private readonly IDataModel model;

	private readonly CharacterCustomization customization;

	private readonly StubCommand close = new StubCommand();

	private IReadOnlyList<CharacterRole> roles = Array.Empty<CharacterRole>();

	public const string UnsupportedMessage = "This ROM has no character customization tables (the graphics.characterCustomization.* anchors in its metadata), so there is nothing to edit here. The CUBE ROM has them.";

	public const string Intro = "Choose what the player can look like. After picking the boy or the girl in the new game intro, the player picks a skin tone, a clothes colour and a secondary colour (the red parts of the clothes) from these three lists, and the game paints them over the character's sprites everywhere: walking around, in battles, on the trainer card. Click a row to edit it, press Add for a new one, and watch the previews. Row 0 of each list is the original look and always stays.";

	/// <summary>What the top of the tab says for a ROM that has no secondary colour (it was made before that existed).</summary>
	public const string IntroWithoutSecondary = "Choose what the player can look like. After picking the boy or the girl in the new game intro, the player picks a skin tone and a clothes colour from these two lists, and the game paints them over the character's sprites everywhere: walking around, in battles, on the trainer card. Click a row to edit it, press Add for a new one, and watch the previews. Row 0 of each list is the original look and always stays.";

	/// <summary>
	/// The tab shows the colour lists on the left and the previews on the right when it is at least this wide (in device-independent pixels):
	/// a list card is 440 wide plus margins, and the previews need about 400 to show the overworld frames and a trainer picture side by side.
	/// Narrower, the previews go below the lists and the whole tab scrolls as one.
	/// </summary>
	public const double TwoColumnMinWidth = 880.0;

	private IReadOnlyList<string> roleLines = Array.Empty<string>();

	private string pictureHint = string.Empty;

	private string highlightNote = string.Empty;

	private double zoom = 3.0;

	private bool showAllPreviews = true;

	private StubCommand refresh;

	private StubCommand openSkin;

	private StubCommand openClothes;

	private StubCommand openSecondary;

	private StubCommand openRoles;

	private readonly Dictionary<int, ImageEditorViewModel> sheetEditors = new Dictionary<int, ImageEditorViewModel>();

	public string Name => "Character Customization";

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

	/// <summary>The sentence at the top of the tab (a property, so the view can bind to it).</summary>
	public string Introduction
	{
		get
		{
			if (!HasSecondary)
			{
				return "Choose what the player can look like. After picking the boy or the girl in the new game intro, the player picks a skin tone and a clothes colour from these two lists, and the game paints them over the character's sprites everywhere: walking around, in battles, on the trainer card. Click a row to edit it, press Add for a new one, and watch the previews. Row 0 of each list is the original look and always stays.";
			}
			return "Choose what the player can look like. After picking the boy or the girl in the new game intro, the player picks a skin tone, a clothes colour and a secondary colour (the red parts of the clothes) from these three lists, and the game paints them over the character's sprites everywhere: walking around, in battles, on the trainer card. Click a row to edit it, press Add for a new one, and watch the previews. Row 0 of each list is the original look and always stays.";
		}
	}

	/// <summary>The sentence above the previews.</summary>
	public string PreviewHint
	{
		get
		{
			if (!HasSecondary)
			{
				return "The selected skin tone and clothes colour on the boy and the girl, painted the way the game paints them: in the overworld (facing down, up and left), on the trainer picture and from behind.";
			}
			return "The selected skin tone, clothes colour and secondary colour on the boy and the girl, painted the way the game paints them: in the overworld (facing down, up and left), on the trainer picture and from behind.";
		}
	}

	/// <summary>The sentence above the 'everything at a glance' grids.</summary>
	public string GlanceHint
	{
		get
		{
			if (!HasSecondary)
			{
				return "Every skin tone with the selected clothes colour, and every clothes colour with the selected skin tone (the boy, then the girl). Click one to select it.";
			}
			return "Every skin tone, every clothes colour and every secondary colour, each one wearing the selected other two (the boy, then the girl). Click one to select it.";
		}
	}

	public CharacterColorList SkinTones { get; }

	public CharacterColorList Clothes { get; }

	/// <summary>The secondary colours (the red parts of the clothes). Only part of <see cref="P:HavenSoft.HexManiac.Core.ViewModels.CharacterCustomizationTab.Lists" /> if <see cref="P:HavenSoft.HexManiac.Core.ViewModels.CharacterCustomizationTab.HasSecondary" />.</summary>
	public CharacterColorList Secondary { get; }

	/// <summary>The lists the view shows: skin tones, clothes colours and, if the ROM has them, secondary colours.</summary>
	public IReadOnlyList<CharacterColorList> Lists { get; }

	/// <summary>True if the ROM has the secondary colour table. If not, nothing about it is shown.</summary>
	public bool HasSecondary => customization.HasSecondary;

	public CharacterPreviewPanel Boy { get; }

	public CharacterPreviewPanel Girl { get; }

	public IReadOnlyList<CharacterPreviewPanel> Panels { get; }

	/// <summary>Every skin tone with the selected clothes colour (the boy and the girl standing).</summary>
	public ObservableCollection<CharacterGridItem> SkinGrid { get; } = new ObservableCollection<CharacterGridItem>();

	/// <summary>Every clothes colour with the selected skin tone and secondary colour.</summary>
	public ObservableCollection<CharacterGridItem> ClothesGrid { get; } = new ObservableCollection<CharacterGridItem>();

	/// <summary>Every secondary colour with the selected skin tone and clothes colour (empty if the ROM has no secondary colours).</summary>
	public ObservableCollection<CharacterGridItem> SecondaryGrid { get; } = new ObservableCollection<CharacterGridItem>();

	/// <summary>One line per kind of picture the game paints: which of the palette's 16 slots get the skin, clothes and secondary colours. Read from the ROM's roles table.</summary>
	public IReadOnlyList<string> RoleLines
	{
		get
		{
			return roleLines;
		}
		private set
		{
			roleLines = value;
			NotifyPropertyChanged("RoleLines");
		}
	}

	/// <summary>A sentence for the image editor buttons: which palette slots to draw skin, clothes and the red parts with.</summary>
	public string PictureHint
	{
		get
		{
			return pictureHint;
		}
		private set
		{
			Set(ref pictureHint, value, "PictureHint");
		}
	}

	/// <summary>Says when no picture uses the highlight colour of the clothes or the secondary colour (the sprites only have two shades of each).</summary>
	public string HighlightNote
	{
		get
		{
			return highlightNote;
		}
		private set
		{
			Set(ref highlightNote, value, "HighlightNote");
		}
	}

	public double Zoom
	{
		get
		{
			return zoom;
		}
		set
		{
			value = Math.Max(1.0, Math.Min(6.0, Math.Round(value)));
			if (!TryUpdate(ref zoom, value, "Zoom"))
			{
				return;
			}
			foreach (CharacterPreviewPanel panel in Panels)
			{
				panel.SetScale(zoom);
			}
		}
	}

	/// <summary>Show the grids with every skin tone and every clothes colour.</summary>
	public bool ShowAllPreviews
	{
		get
		{
			return showAllPreviews;
		}
		set
		{
			if (TryUpdate(ref showAllPreviews, value, "ShowAllPreviews"))
			{
				RedrawGrids();
			}
		}
	}

	public ICommand Refresh => StubCommand(ref refresh, Reload, () => true);

	public ICommand OpenSkinTable => StubCommand(ref openSkin, () =>
	{
		OpenTable(SkinTones.Table);
	}, () => SkinTones.Table.Run != null);

	public ICommand OpenClothesTable => StubCommand(ref openClothes, () =>
	{
		OpenTable(Clothes.Table);
	}, () => Clothes.Table.Run != null);

	public ICommand OpenSecondaryTable => StubCommand(ref openSecondary, () =>
	{
		OpenTable(Secondary.Table);
	}, () => HasSecondary && Secondary.Table.Run != null);

	public ICommand OpenRolesTable => StubCommand(ref openRoles, OpenRoles, () => customization.RoleRun != null);

	/// <summary>The selected secondary colour, or null if the ROM has no secondary colours (the pictures then keep the sprites' own red).</summary>
	private CharacterColorRow SelectedSecondary
	{
		get
		{
			if (!HasSecondary)
			{
				return null;
			}
			return Secondary.SelectedData;
		}
	}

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

	/// <summary>True if the ROM's metadata has the skin tone and clothes colour tables, their counters and the roles table (the secondary colour table is optional).</summary>
	public static bool IsSupported(IDataModel model)
	{
		return CharacterCustomization.IsSupported(model);
	}

	/// <summary>True if a tab this wide shows the lists and the previews side by side (each column scrolling on its own).</summary>
	public static bool UseTwoColumns(double width)
	{
		if (!double.IsNaN(width))
		{
			return width >= 880.0;
		}
		return false;
	}

	public CharacterCustomizationTab(ViewPort viewPort)
	{
		CharacterCustomizationTab characterCustomizationTab = this;
		this.viewPort = viewPort;
		model = viewPort.Model;
		Save = viewPort.Save;
		SaveAs = viewPort.SaveAs;
		Undo = ReloadAfter(viewPort.Undo);
		Redo = ReloadAfter(viewPort.Redo);
		close.CanExecute = (object arg) => true;
		close.Execute = (object arg) =>
		{
			characterCustomizationTab.Closed?.Invoke(characterCustomizationTab, EventArgs.Empty);
		};
		customization = new CharacterCustomization(model, () => viewPort.CurrentChange);
		SkinTones = new CharacterColorList(this, customization.SkinTones, viewPort.ChangeHistory);
		Clothes = new CharacterColorList(this, customization.Clothes, viewPort.ChangeHistory);
		Secondary = new CharacterColorList(this, customization.Secondary, viewPort.ChangeHistory);
		Lists = ((!customization.HasSecondary) ? new CharacterColorList[2] { SkinTones, Clothes } : new CharacterColorList[3] { SkinTones, Clothes, Secondary });
		Boy = new CharacterPreviewPanel(this, 0);
		Girl = new CharacterPreviewPanel(this, 1);
		Panels = new CharacterPreviewPanel[2] { Boy, Girl };
		foreach (CharacterPreviewPanel panel in Panels)
		{
			panel.SetScale(zoom);
		}
		Reload();
	}

	/// <summary>
	/// Undo and redo change the ROM behind this tab's back: everything is read again afterwards.
	/// </summary>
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

	public void Reload()
	{
		roles = customization.ReadRoles();
		SkinTones.Reload();
		Clothes.Reload();
		if (HasSecondary)
		{
			Secondary.Reload();
		}
		foreach (CharacterPreviewPanel panel in Panels)
		{
			panel.LoadSprites(model);
		}
		DescribeRoles();
		RedrawPreviews();
	}

	private void DescribeRoles()
	{
		List<string> lines = new List<string>();
		foreach (IGrouping<string, CharacterRole> group in from role in roles
			group role by role.Describe())
		{
			List<string> genders = group.Select((CharacterRole role) => role.GenderName.ToLower()).Distinct().ToList();
			List<string> contexts = group.Select((CharacterRole role) => CharacterRole.ContextName(role.Context)).Distinct().ToList();
			lines.Add($"{Capitalize(JoinWords(contexts))} of the {JoinWords(genders)}: {group.Key}.");
		}
		RoleLines = lines;
		List<CharacterRole> overworld = roles.Where((CharacterRole role) => role.Context == 0).ToList();
		CharacterRole sample = ((overworld.Count > 0) ? overworld[0] : roles.FirstOrDefault());
		PictureHint = ((sample == null) ? "This ROM's roles table has no rows, so the game doesn't paint any slot." : $"The game paints these slots of the palette: {sample.DescribeSlots()} Draw {(sample.Secondary.Any((int slot) => slot >= 0) ? "skin, clothes and the red parts" : "skin and clothes")} with those slots; the other slots (hair, eyes, outlines...) keep their own colours.");
		bool clothesHighlightUnused = roles.Count > 0 && roles.All((CharacterRole role) => role.Clothes[2] < 0);
		bool secondaryHighlightUnused = HasSecondary && roles.Count > 0 && roles.All((CharacterRole role) => role.Secondary[2] < 0);
		CharacterCustomizationTab characterCustomizationTab = this;
		string text;
		if (clothesHighlightUnused & secondaryHighlightUnused)
		{
			text = "The sprites only have two shades of clothes and of the red parts, so the highlight colours of the clothes and of the secondary colours are saved but not used yet.";
		}
		else if (clothesHighlightUnused)
		{
			text = "The sprites only have two shades of clothes, so the clothes highlight is saved but not used yet.";
		}
		else
		{
			text = (secondaryHighlightUnused ? "The sprites only have two shades of the red parts, so the secondary highlight is saved but not used yet." : string.Empty);
		}
		characterCustomizationTab.HighlightNote = text;
	}

	private static string JoinWords(IReadOnlyList<string> words)
	{
		if (words.Count <= 1)
		{
			return string.Concat(words);
		}
		return string.Join(", ", words.Take(words.Count - 1)) + " and " + words[words.Count - 1];
	}

	private static string Capitalize(string text)
	{
		if (text.Length != 0)
		{
			return char.ToUpper(text[0]) + text.Substring(1);
		}
		return text;
	}

	public CharacterRole FindRole(int gender, int context)
	{
		return roles.FirstOrDefault((CharacterRole role) => role.Gender == gender && role.Context == context);
	}

	public void RedrawPreviews()
	{
		CharacterColorRow skin = SkinTones.SelectedData;
		CharacterColorRow clothes = Clothes.SelectedData;
		CharacterColorRow secondary = SelectedSecondary;
		foreach (CharacterPreviewPanel panel in Panels)
		{
			panel.Redraw(FindRole(panel.Gender, 0), FindRole(panel.Gender, 1), skin, clothes, secondary);
		}
		RedrawGrids();
	}

	private void RedrawGrids()
	{
		if (!showAllPreviews)
		{
			SkinGrid.Clear();
			ClothesGrid.Clear();
			SecondaryGrid.Clear();
			return;
		}
		CharacterColorRow skin = SkinTones.SelectedData;
		CharacterColorRow clothes = Clothes.SelectedData;
		CharacterColorRow secondary = SelectedSecondary;
		SyncGrid(SkinGrid, SkinTones, (CharacterColorRow row) => (skin: row, clothes: clothes, secondary: secondary), SkinTones.SelectedIndex);
		SyncGrid(ClothesGrid, Clothes, (CharacterColorRow row) => (skin: skin, clothes: row, secondary: secondary), Clothes.SelectedIndex);
		if (HasSecondary)
		{
			SyncGrid(SecondaryGrid, Secondary, (CharacterColorRow row) => (skin: skin, clothes: clothes, secondary: row), Secondary.SelectedIndex);
		}
		else
		{
			SecondaryGrid.Clear();
		}
	}

	private void SyncGrid(ObservableCollection<CharacterGridItem> grid, CharacterColorList list, Func<CharacterColorRow, (CharacterColorRow skin, CharacterColorRow clothes, CharacterColorRow secondary)> look, int selected)
	{
		for (int i = 0; i < list.Data.Count; i++)
		{
			if (i >= grid.Count)
			{
				grid.Add(new CharacterGridItem(i, (int index) =>
				{
					list.Select(index);
				}));
			}
			DrawGridItem(grid[i], list.Data[i], look(list.Data[i]), i == selected);
		}
		while (grid.Count > list.Data.Count)
		{
			grid.RemoveAt(grid.Count - 1);
		}
	}

	private void DrawGridItem(CharacterGridItem item, CharacterColorRow row, (CharacterColorRow skin, CharacterColorRow clothes, CharacterColorRow secondary) look, bool selected)
	{
		item.Name = row.Name;
		item.Selected = selected;
		item.Boy.Replace(Boy.DrawStanding(FindRole(0, 0), look.skin, look.clothes, look.secondary));
		item.Girl.Replace(Girl.DrawStanding(FindRole(1, 0), look.skin, look.clothes, look.secondary));
	}

	/// <summary>A colour of a row was edited: show it in the previews and in its tile.</summary>
	internal void ColorsEdited(CharacterColorList list, int index)
	{
		RedrawPreviews();
	}

	internal void SelectionChanged(CharacterColorList list)
	{
		viewPort.Refresh();
		RedrawPreviews();
	}

	/// <summary>Closes the current undo step: whatever is changed next can be undone on its own.</summary>
	internal void CompleteEdit()
	{
		viewPort.ChangeHistory.ChangeCompleted();
	}

	internal void ReportError(string message)
	{
		OnError?.Invoke(this, message);
	}

	/// <summary>
	/// Runs one change of a table (add, remove, rename...) as a single undo step, then reads everything again.
	/// Returns false after telling the person why if the change was refused.
	/// </summary>
	internal bool RunEdit(CharacterColorList list, Func<CharacterEditResult> edit, int keepSelection = -1)
	{
		CompleteEdit();
		CharacterEditResult result;
		try
		{
			result = edit();
		}
		catch (Exception ex)
		{
			CompleteEdit();
			ReportError("Could not change the table: " + ex.Message);
			Reload();
			return false;
		}
		CompleteEdit();
		if (!result.Success)
		{
			ReportError(result.Message);
			return false;
		}
		viewPort.Refresh();
		list.Reload((result.Index >= 0) ? result.Index : keepSelection);
		DescribeRoles();
		RedrawPreviews();
		if (!string.IsNullOrEmpty(result.Message))
		{
			OnMessage?.Invoke(this, result.Message);
		}
		return true;
	}

	private void ShowInMainTab(int address)
	{
		if (address >= 0)
		{
			viewPort.Goto.Execute(address);
			RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(viewPort));
		}
	}

	internal void OpenTable(CharacterColorTable table)
	{
		ITableRun run = table.Run;
		if (run == null)
		{
			OnError?.Invoke(this, "This ROM has no " + table.Noun + " table.");
		}
		else
		{
			ShowInMainTab(run.Start);
		}
	}

	private void OpenRoles()
	{
		ITableRun run = customization.RoleRun;
		if (run == null)
		{
			OnError?.Invoke(this, "This ROM has no roles table.");
		}
		else
		{
			ShowInMainTab(run.Start);
		}
	}

	/// <summary>Opens a picture of the character in the image editor (a new tab). Its palette shows which slots the game paints over.</summary>
	internal void EditPicture(int address, string description)
	{
		if (address < 0)
		{
			OnError?.Invoke(this, "The " + description + " was not found in this ROM.");
			return;
		}
		CompleteEdit();
		ImageEditorViewModel editor;
		try
		{
			editor = viewPort.CreateImageEditor(address, 0, 0);
		}
		catch (ImageEditorViewModelCreationException ex)
		{
			OnError?.Invoke(this, ex.Message);
			return;
		}
		TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(editor);
		RequestTabChange?.Invoke(this, args);
		if (!args.RequestAccepted)
		{
			OnError?.Invoke(this, "The " + description + " could not be opened in the image editor.");
		}
	}

	internal void EditOverworldSprites(CharacterPreviewPanel panel)
	{
		CharacterSprites sprites = panel.Sprites;
		if (sprites == null || sprites.OverworldAddress < 0)
		{
			OnError?.Invoke(this, "The " + panel.Title + " overworld sprites were not found in this ROM.");
			return;
		}
		CompleteEdit();
		ImageEditorViewModel editor = GetSheetEditor(sprites);
		if (editor != null)
		{
			TabChangeRequestedEventArgs args = new TabChangeRequestedEventArgs(editor);
			RequestTabChange?.Invoke(this, args);
			if (args.RequestAccepted)
			{
				return;
			}
		}
		EditPicture(sprites.OverworldAddress, panel.Title + " overworld sprites");
	}

	/// <summary>The image editor with every picture of the sheet: the one already open for this character if there is one, otherwise a new one (null if the sheet can't be shown that way).</summary>
	private ImageEditorViewModel GetSheetEditor(CharacterSprites sprites)
	{
		int key = sprites.Gender;
		if (sheetEditors.TryGetValue(key, out ImageEditorViewModel existing))
		{
			existing.Frame = 0;
			if (sheetEditors.TryGetValue(key, out existing))
			{
				return existing;
			}
		}
		OverworldSheetFrameSource source = new OverworldSheetFrameSource(model, sprites.OverworldIndex, sprites.Title + " overworld sprites");
		if (!source.Prepare())
		{
			return null;
		}
		viewPort.ChangeHistory.ChangeCompleted();
		ImageEditorViewModel editor;
		try
		{
			editor = viewPort.CreateImageEditor(model.ReadPointer(source.SpritePointer(0)), 0, 0);
		}
		catch (ImageEditorViewModelCreationException)
		{
			return null;
		}
		editor.SetFrameSource(source);
		sheetEditors[key] = editor;
		editor.Closed += (object? sender, EventArgs e) =>
		{
			if (sheetEditors.TryGetValue(key, out ImageEditorViewModel value) && value == editor)
			{
				sheetEditors.Remove(key);
			}
		};
		return editor;
	}
}
