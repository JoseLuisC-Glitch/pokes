using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class SpriteElementViewModel : PagedElementViewModel, IPixelViewModel, INotifyPropertyChanged
{
	private SpriteFormat format;

	private int currentPalette;

	private StubCommand openEditor;

	private StubCommand importImage;

	private StubCommand exportImage;

	private StubCommand exportImages;

	private StubCommand exportAllImages;

	private bool updatingPaletteSelection;

	private bool needsUpdate;

	private int[,] lastPixels;

	private IReadOnlyList<short> lastColors;

	private int announcedWidth;

	private int announcedHeight;

	private bool announcedOnce;

	public short[] PixelData { get; private set; }

	public short Transparent => -1;

	public int PixelWidth => format.TileWidth * 8;

	public int PixelHeight => format.TileHeight * 8;

	public double SpriteScale { get; private set; }

	public bool HasMultiplePalettes => MaxPalette > 0;

	public int CurrentPalette
	{
		get
		{
			return currentPalette;
		}
		set
		{
			Set(ref currentPalette, value, (int arg) =>
			{
				UpdateTiles(CurrentPage);
				foreach (IArrayElementViewModel child in ViewPort.Tools.TableTool.Children)
				{
					if (child is SpriteElementViewModel spriteElementViewModel && spriteElementViewModel != this && spriteElementViewModel.MaxPalette == MaxPalette)
					{
						spriteElementViewModel.CurrentPalette = CurrentPalette;
					}
				}
				UpdatePaletteSelection();
			}, "CurrentPalette");
		}
	}

	public int MaxPalette { get; private set; }

	public ICommand OpenEditor => StubCommand(ref openEditor, ExecuteOpenEditor, CanExecuteImageEditor);

	public bool CanExportMany
	{
		get
		{
			if (Pages > 1)
			{
				return ExportPair.CanExecute(null);
			}
			return false;
		}
	}

	public bool CanExportAll => CanExecuteExportAllImages(null);

	public bool CanExportManyOrAll
	{
		get
		{
			if (!CanExportMany)
			{
				return CanExportAll;
			}
			return true;
		}
	}

	public ICommand ImportPair => StubCommand<IFileSystem>(ref importImage, ExecuteImportImage, CanExecuteImportImage);

	public ICommand ExportPair => StubCommand<IFileSystem>(ref exportImage, ExecuteExportImage, CanExecuteExportImage);

	public ICommand ExportMany => StubCommand<IFileSystem>(ref exportImages, ExecuteExportImages, CanExecuteExportImages);

	public ICommand ExportAll => StubCommand<IFileSystem>(ref exportAllImages, ExecuteExportAllImages, CanExecuteExportAllImages);

	public override bool ShowPageControls
	{
		get
		{
			if (!base.ShowPageControls)
			{
				return CanExecuteImageEditor();
			}
			return true;
		}
	}

	public ObservableCollection<SelectionViewModel> PaletteSelection { get; } = new ObservableCollection<SelectionViewModel>();

	public ISpriteRun GetRun(int start = int.MinValue)
	{
		if (start == int.MinValue)
		{
			start = Start;
		}
		int destination = ViewPort.Model.ReadPointer(start);
		if (destination < 0 || destination >= ViewPort.Model.Count)
		{
			return null;
		}
		ISpriteRun run = ViewPort.Model.GetNextRun(destination) as ISpriteRun;
		if (run == null)
		{
			IFormattedRun tempRun = new NoInfoRun(destination, new SortedSpan<int>(Start));
			Model.FormatRunFactory.GetStrategy(RunFormat).TryParseData(Model, string.Empty, destination, ref tempRun);
			run = tempRun as ISpriteRun;
		}
		return run;
	}

	private bool CanExecuteImageEditor()
	{
		return GetRun()?.SupportsEdit ?? false;
	}

	private void ExecuteOpenEditor()
	{
		if (DataIsNotValid && CanRepoint)
		{
			Repoint.Execute();
		}
		int destination = ViewPort.Model.ReadPointer(Start);
		ViewPort.OpenImageEditorTab(destination, CurrentPage, CurrentPalette);
	}

	private bool CanExecuteImportImage(object arg)
	{
		int destination = ViewPort.Model.ReadPointer(Start);
		if (!(ViewPort.Model.GetNextRun(destination) is ISpriteRun spriteRun) || spriteRun.Start != destination)
		{
			return false;
		}
		if (spriteRun.SpriteFormat.BitsPerPixel < 4)
		{
			return spriteRun.SupportsImport;
		}
		if (MaxPalette < 0)
		{
			return false;
		}
		return spriteRun.SupportsImport;
	}

	private bool CanExecuteExportImage(object arg)
	{
		int destination = ViewPort.Model.ReadPointer(Start);
		if (!(ViewPort.Model.GetNextRun(destination) is ISpriteRun spriteRun) || spriteRun.Start != destination)
		{
			return false;
		}
		if (spriteRun.SpriteFormat.BitsPerPixel < 4)
		{
			return true;
		}
		if (MaxPalette < 0)
		{
			return false;
		}
		return true;
	}

	private bool CanExecuteExportImages(object arg)
	{
		return CanExportMany;
	}

	private bool CanExecuteExportAllImages(object arg)
	{
		if (Model.GetNextRun(Start) is ITableRun table)
		{
			return table.ElementCount > 1;
		}
		return false;
	}

	private void ExecuteImportImage(IFileSystem fs)
	{
		ExecuteSpriteToolCommand(fs, ViewPort.Tools.SpriteTool.ImportPair);
	}

	private void ExecuteExportImage(IFileSystem fs)
	{
		ExecuteSpriteToolCommand(fs, ViewPort.Tools.SpriteTool.ExportPair);
	}

	private void ExecuteExportImages(IFileSystem fs)
	{
		ExecuteSpriteToolCommand(fs, ViewPort.Tools.SpriteTool.ExportMany);
	}

	private void ExecuteExportAllImages(IFileSystem fs)
	{
		string folder = fs.OpenFolder();
		if (folder == null || !(Model.GetNextRun(Start) is ITableRun run))
		{
			return;
		}
		string tableName = Model.GetAnchorFromAddress(-1, run.Start);
		ArrayOffset offset = run.ConvertByteOffsetToArrayOffset(Start);
		for (int i = 0; i < run.ElementCount; i++)
		{
			int start = run.Start + run.ElementLength * i + run.ElementContent.Take(offset.SegmentIndex).Sum((ArrayRunElementSegment seg) => seg.Length);
			string shortname = ((run.ElementNames.Count > i) ? run.ElementNames[i] : $"Sprite {i}") ?? $"Sprite {i}";
			ISpriteRun sRun = GetRun(start);
			if (sRun == null)
			{
				continue;
			}
			List<IPaletteRun> palettes = sRun.FindRelatedPalettes(Model, start, sRun.SpriteFormat.PaletteHint ?? format.PaletteHint).ToList();
			IPaletteRun palette = palettes.FirstOrDefault();
			if (palettes.Count > 1 && palettes.Count > CurrentPalette)
			{
				palette = palettes[CurrentPalette];
			}
			char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
			foreach (char c in invalidFileNameChars)
			{
				shortname = shortname.Replace(c, '_');
			}
			string name = $"{folder}/{tableName}_{i}_{shortname}.png";
			if (!fs.Exists(name))
			{
				if (sRun is ITilemapRun tmRun)
				{
					tmRun.FindMatchingTileset(Model);
				}
				int[,] imagePixels = sRun.GetPixels(Model, (sRun.Pages > CurrentPage) ? CurrentPage : 0, -1);
				IReadOnlyList<short> colors = palette?.AllColors(Model) ?? TileViewModel.CreateDefaultPalette((int)Math.Pow(2.0, sRun.SpriteFormat.BitsPerPixel));
				if (imagePixels == null || imagePixels.Length == 0)
				{
					ViewPort.RaiseError($"Could not export image {i} ({shortname}).{Environment.NewLine}The sprite couldn't be recognized.");
					continue;
				}
				if (colors.Count > 256)
				{
					short[] pixels = SpriteTool.Render(imagePixels, colors, palette?.PaletteFormat.InitialBlankPages ?? 0, 0);
					fs.SaveImage(pixels, imagePixels.GetLength(0), name);
					continue;
				}
				int initialBlankPages = palette?.PaletteFormat.InitialBlankPages ?? 0;
				if (initialBlankPages > 0)
				{
					for (int x = 0; x < imagePixels.GetLength(0); x++)
					{
						for (int y = 0; y < imagePixels.GetLength(1); y++)
						{
							imagePixels[x, y] = Math.Max(0, imagePixels[x, y] - (initialBlankPages << 4));
						}
					}
				}
				fs.SaveImage(imagePixels, colors, name);
			}
			else
			{
				ViewPort.RaiseError($"Could not export image {i} ({shortname}).{Environment.NewLine}Another image with that named exists.");
			}
		}
	}

	private void ExecuteSpriteToolCommand(IFileSystem fs, ICommand command)
	{
		SpriteTool spriteTool = ViewPort.Tools.SpriteTool;
		ISpriteRun sRun = GetRun();
		if (sRun != null)
		{
			List<IPaletteRun> palettes = sRun.FindRelatedPalettes(Model, Start, format.PaletteHint).ToList();
			IPaletteRun palette = palettes.FirstOrDefault();
			if (palettes.Count > 1 && palettes.Count > CurrentPalette)
			{
				palette = palettes[CurrentPalette];
			}
			spriteTool.SpriteAddress = sRun.Start;
			spriteTool.SpritePage = CurrentPage;
			if (palette != null)
			{
				spriteTool.PaletteAddress = palette.Start;
			}
			spriteTool.PalettePage = CurrentPalette;
			if (palettes.Count > CurrentPalette && palettes[CurrentPalette].Pages == sRun.Pages)
			{
				spriteTool.PalettePage = CurrentPage;
			}
			spriteTool.SpriteSourceAddress = Start;
			try
			{
				command.Execute(fs);
			}
			finally
			{
				spriteTool.SpriteSourceAddress = -1;
			}
		}
	}

	public SpriteElementViewModel(ViewPort viewPort, string parentName, string runFormat, SpriteFormat format, int itemAddress)
		: base(viewPort, parentName, runFormat, itemAddress)
	{
		this.format = format;
		RunFormat = runFormat;
		ISpriteRun run = GetRun();
		Pages = run.Pages;
		UpdateAvailablePalettes(Start);
		this.Bind("Visible", (SpriteElementViewModel sender, PropertyChangedEventArgs args) =>
		{
			if (Visible && needsUpdate)
			{
				UpdateTiles(Start, CurrentPage, exitPaletteSearchEarly: false);
			}
		});
	}

	private void UpdateAvailablePalettes(int start)
	{
		ISpriteRun run = GetRun(start);
		int index = 0;
		foreach (IPaletteRun palette in run.FindRelatedPalettes(ViewPort.Model, start))
		{
			string name = HavenSoft.HexManiac.Core.ViewModels.ViewPort.BuildElementName(ViewPort.Model, palette.Start);
			if (index < PaletteSelection.Count)
			{
				SelectionViewModel existing = PaletteSelection[index];
				existing.Name = name;
				existing.Index = index;
				SetPaletteSelected(existing, index == currentPalette);
			}
			else
			{
				SelectionViewModel ps = new SelectionViewModel
				{
					Name = name,
					Selected = (index == currentPalette),
					Index = index
				};
				ps.Bind("Selected", (SelectionViewModel o, PropertyChangedEventArgs e) =>
				{
					if (!updatingPaletteSelection && o.Selected)
					{
						CurrentPalette = o.Index;
					}
				});
				PaletteSelection.Add(ps);
			}
			index++;
		}
		while (PaletteSelection.Count > index)
		{
			PaletteSelection.RemoveAt(PaletteSelection.Count - 1);
		}
		MaxPalette = PaletteSelection.Count - 1;
	}

	private void SetPaletteSelected(SelectionViewModel selection, bool selected)
	{
		bool original = updatingPaletteSelection;
		updatingPaletteSelection = true;
		try
		{
			selection.Selected = selected;
		}
		finally
		{
			updatingPaletteSelection = original;
		}
	}

	private void UpdatePaletteSelection()
	{
		for (int i = 0; i <= MaxPalette; i++)
		{
			SetPaletteSelected(PaletteSelection[i], i == currentPalette);
		}
	}

	/// <summary>
	/// Note that this method runs _before_ changes are copied from the baseclass
	/// So if we want to update tiles based on the new start point,
	/// Then UpdateColors can't rely on our internal start point
	/// </summary>
	protected override bool TryCopy(PagedElementViewModel other)
	{
		if (!(other is SpriteElementViewModel that))
		{
			return false;
		}
		format = that.format;
		RunFormat = that.RunFormat;
		UpdateAvailablePalettes(that.Start);
		Start = other.Start;
		Pages = that.Pages;
		NotifyPropertiesChanged("CanExportMany", "CanExportAll", "CanExportManyOrAll", "HasMultiplePalettes");
		importImage.RaiseCanExecuteChanged();
		exportImage.RaiseCanExecuteChanged();
		exportImages.RaiseCanExecuteChanged();
		ErrorText = string.Empty;
		return true;
	}

	protected override void PageChanged()
	{
		UpdateTiles(CurrentPage);
	}

	public void UpdateTiles(int? pageOption = null)
	{
		int page = pageOption ?? CurrentPage;
		if (GetRun() is LzTilemapRun mapRun)
		{
			mapRun.FindMatchingTileset(Model);
		}
		if (Visible)
		{
			UpdateTiles(Start, page, exitPaletteSearchEarly: false);
		}
		else
		{
			needsUpdate = true;
		}
	}

	protected override bool CanExecuteAddPage()
	{
		ViewPort.Model.ReadPointer(Start);
		ISpriteRun run = GetRun();
		if (run is LzSpriteRun && CurrentPage == run.Pages - 1)
		{
			return run.FindRelatedPalettes(Model).All((IPaletteRun pal) => pal.Pages == run.Pages && pal is LzPaletteRun);
		}
		return false;
	}

	protected override bool CanExecuteDeletePage()
	{
		ViewPort.Model.ReadPointer(Start);
		ISpriteRun run = GetRun();
		if (run is LzSpriteRun && Pages > 1)
		{
			return run.FindRelatedPalettes(Model).All((IPaletteRun pal) => pal.Pages == run.Pages && pal is LzPaletteRun);
		}
		return false;
	}

	private void UpdateTiles(int start, int page, bool exitPaletteSearchEarly)
	{
		needsUpdate = false;
		ISpriteRun run = GetRun();
		int tableIndex = -1;
		if (Model.GetNextRun(Start) is ITableRun tableRun)
		{
			tableIndex = tableRun.ConvertByteOffsetToArrayOffset(Start).ElementIndex;
		}
		int[,] pixels = run.GetPixels(ViewPort.Model, page, tableIndex);
		IReadOnlyList<short> palette = GetDesiredPalette(start, page, exitPaletteSearchEarly, out var paletteFormat);
		if (pixels != lastPixels || palette != lastColors)
		{
			lastPixels = pixels;
			lastColors = palette;
			if (!(run is LzTilemapRun))
			{
				paletteFormat = default;
			}
			PixelData = SpriteTool.Render(pixels, palette, paletteFormat.InitialBlankPages, CurrentPage);
			double scale;
			if (483 < PixelWidth)
			{
				scale = 0.5;
			}
			else
			{
				scale = ((483 <= PixelWidth * 2) ? 1.0 : 2.0);
			}
			bool scaleChanged = scale != SpriteScale || !announcedOnce;
			SpriteScale = scale;
			bool num = PixelWidth != announcedWidth || PixelHeight != announcedHeight || !announcedOnce;
			int pixelWidth = PixelWidth;
			int pixelHeight = PixelHeight;
			announcedWidth = pixelWidth;
			announcedHeight = pixelHeight;
			announcedOnce = true;
			if (scaleChanged)
			{
				NotifyPropertyChanged("SpriteScale");
			}
			if (num)
			{
				NotifyPropertyChanged("PixelWidth");
				NotifyPropertyChanged("PixelHeight");
			}
			NotifyPropertyChanged("PixelData");
		}
	}

	/// <summary>The colours the picture is drawn with right now (the selected palette).</summary>
	public IReadOnlyList<short> GetCurrentColors()
	{
		PaletteFormat paletteFormat;
		return GetDesiredPalette(Start, CurrentPage, exitEarly: false, out paletteFormat);
	}

	/// <summary>
	/// If the hint is a table name, only match palettes from that table.
	/// </summary>
	private IReadOnlyList<short> GetDesiredPalette(int start, int page, bool exitEarly, out PaletteFormat paletteFormat)
	{
		paletteFormat = default;
		ISpriteRun sRun = GetRun();
		if (sRun != null)
		{
			List<IPaletteRun> palettes = sRun.FindRelatedPalettes(Model, Start, format.PaletteHint).ToList();
			IPaletteRun palette = palettes.FirstOrDefault();
			if (palettes.Count > 1 && palettes.Count > CurrentPalette)
			{
				palette = palettes[CurrentPalette];
			}
			if (palette != null)
			{
				paletteFormat = palette.PaletteFormat;
				return palette.AllColors(Model);
			}
			if (sRun.SpriteFormat.BitsPerPixel == 2)
			{
				return TileViewModel.CreateDefaultPalette(4);
			}
			if (sRun.SpriteFormat.BitsPerPixel == 1)
			{
				return TileViewModel.CreateDefaultPalette(2);
			}
		}
		return TileViewModel.CreateDefaultPalette(16);
	}

	/// <summary>
	/// If the hint-name matches the name of a table of a combobox also loaded as a parallel table,
	/// then there isn't a 1-to-1 mapping between sprites and palettes.
	/// Instead, each sprite has an index (from the combobox) that matches a palette.
	/// In this case, the combobox will know which list of palettes it's pulling from.
	/// </summary>
	private bool TryGetPaletteFromComboBoxInMatchingTable(int start, ComboBoxArrayElementViewModel comboBox, int page, out IReadOnlyList<short> colors)
	{
		colors = null;
		ITableRun myRun = (ITableRun)Model.GetNextRun(start);
		int arrayIndex = (start - myRun.Start) / myRun.ElementLength;
		ITableRun indexRun = (ITableRun)Model.GetNextRun(comboBox.Start);
		ArrayOffset offsets = indexRun.ConvertByteOffsetToArrayOffset(comboBox.Start);
		if (offsets.SegmentOffset != 0)
		{
			return false;
		}
		if (!(indexRun.ElementContent[offsets.SegmentIndex] is ArrayRunEnumSegment segment))
		{
			return false;
		}
		string paletteTable = segment.EnumName;
		int paletteIndex = Model.ReadMultiByteValue(indexRun.Start + indexRun.ElementLength * arrayIndex, segment.Length);
		if (!(Model.GetNextRun(Model.GetAddressFromAnchor(ViewPort.CurrentChange, -1, paletteTable)) is ArrayRun array))
		{
			return false;
		}
		if (array.ElementContent[0].Type != ElementContentType.Pointer)
		{
			return false;
		}
		int pointer = array.Start + array.ElementLength * paletteIndex;
		int paletteAddress = Model.ReadPointer(pointer);
		if (!(Model.GetNextRun(paletteAddress) is IPaletteRun palRun))
		{
			return false;
		}
		colors = palRun.GetPalette(Model, page);
		return true;
	}
}
