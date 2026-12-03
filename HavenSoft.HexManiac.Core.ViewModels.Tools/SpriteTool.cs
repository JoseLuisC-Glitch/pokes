using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class SpriteTool : ViewModelCore, IToolViewModel, INotifyPropertyChanged, IPixelViewModel
{
	public const int MaxSpriteWidth = 483;

	private readonly ViewPort viewPort;

	private readonly ChangeHistory<ModelDelta> history;

	private readonly IDataModel model;

	private double spriteScale;

	private int spritePages = 1;

	private int palPages = 1;

	private int spritePage;

	private int palPage;

	private int[,] pixels;

	private short[] palette;

	private PaletteFormat paletteFormat;

	private bool showNoSpriteAnchorMessage = true;

	private bool showSpriteProperties;

	private string spriteWidthHeight;

	private bool spriteIs256Color;

	private bool spriteIsTilemap;

	private string spritePaletteHint = string.Empty;

	private StubCommand gotoSpriteAddress;

	private StubCommand isSprite;

	private bool showNoPaletteAnchorMessage = true;

	private bool paletteIs256Color;

	private string palettePages;

	private StubCommand gotoPaletteAddress;

	private StubCommand isPalette;

	private StubCommand exportMany;

	private readonly StubCommand importPair = new StubCommand();

	private readonly StubCommand exportPair = new StubCommand();

	private readonly StubCommand prevSpritePage = new StubCommand();

	private readonly StubCommand nextSpritePage = new StubCommand();

	private readonly StubCommand prevPalPage = new StubCommand();

	private readonly StubCommand nextPalPage = new StubCommand();

	private int spriteAddress;

	private int paletteAddress;

	private static readonly char[] allowableCharacters = "0123456789ABCDEF<>NUL".ToCharArray();

	private static readonly char[] toLower = "NUL".ToCharArray();

	private string spriteAddressText;

	private string paletteAddressText;

	private StubCommand openInImageTab;

	private int importDepth;

	public const int OverworldNewPaletteOption = 1;

	public const int OverworldSharedPaletteOption = 2;

	public string Name => "Image";

	public int SpritePage
	{
		get
		{
			return spritePage;
		}
		set
		{
			Set(ref spritePage, value, (int arg) =>
			{
				LoadSprite();
			}, "SpritePage");
		}
	}

	public int PalettePage
	{
		get
		{
			return palPage;
		}
		set
		{
			Set(ref palPage, value, (int arg) =>
			{
				LoadPalette();
			}, "PalettePage");
		}
	}

	public double SpriteScale
	{
		get
		{
			return spriteScale;
		}
		set
		{
			TryUpdate(ref spriteScale, value, "SpriteScale");
		}
	}

	public bool ShowNoSpriteAnchorMessage
	{
		get
		{
			return showNoSpriteAnchorMessage;
		}
		set
		{
			Set(ref showNoSpriteAnchorMessage, value, "ShowNoSpriteAnchorMessage");
		}
	}

	public bool ShowSpriteProperties
	{
		get
		{
			return showSpriteProperties;
		}
		private set
		{
			Set(ref showSpriteProperties, value, "ShowSpriteProperties");
		}
	}

	public string SpriteWidthHeight
	{
		get
		{
			return spriteWidthHeight;
		}
		set
		{
			Set(ref spriteWidthHeight, value, (string oldValue) =>
			{
				UpdateSpriteFormat(read256ColorFlag: false);
			}, "SpriteWidthHeight");
		}
	}

	public bool SpriteIs256Color
	{
		get
		{
			return spriteIs256Color;
		}
		set
		{
			Set(ref spriteIs256Color, value, (bool oldValue) =>
			{
				UpdateSpriteFormat(read256ColorFlag: true);
			}, "SpriteIs256Color");
		}
	}

	public bool SpriteIsTilemap
	{
		get
		{
			return spriteIsTilemap;
		}
		set
		{
			Set(ref spriteIsTilemap, value, (bool oldValue) =>
			{
				string[] array = spriteWidthHeight.ToUpper().Trim().Split("X");
				if (array.Length == 2 && int.TryParse(array[0], out var result) && int.TryParse(array[1], out var result2))
				{
					if (spriteIsTilemap)
					{
						result *= 4;
						result2 *= 4;
					}
					else
					{
						result = Math.Max(1, result / 4);
						result2 = Math.Max(1, result2 / 4);
					}
					Set(ref spriteWidthHeight, $"{result}x{result2}", "SpriteWidthHeight");
				}
				UpdateSpriteFormat(read256ColorFlag: false);
			}, "SpriteIsTilemap");
		}
	}

	public string SpritePaletteHint
	{
		get
		{
			return spritePaletteHint;
		}
		set
		{
			Set(ref spritePaletteHint, value, (string oldValue) =>
			{
				UpdateSpriteFormat(read256ColorFlag: false);
			}, "SpritePaletteHint");
		}
	}

	public ICommand IsSprite => StubCommand(ref isSprite, ExecuteIsSprite);

	public ICommand GotoSpriteAddress => StubCommand(ref gotoSpriteAddress, ExecuteGotoSpriteAddress);

	public bool ShowNoPaletteAnchorMessage
	{
		get
		{
			return showNoPaletteAnchorMessage;
		}
		set
		{
			Set(ref showNoPaletteAnchorMessage, value, "ShowNoPaletteAnchorMessage");
		}
	}

	public bool ShowPaletteProperties => !showNoPaletteAnchorMessage;

	public bool PaletteIs256Color
	{
		get
		{
			return paletteIs256Color;
		}
		set
		{
			Set(ref paletteIs256Color, value, (bool oldValue) =>
			{
				UpdatePaletteFormat();
			}, "PaletteIs256Color");
		}
	}

	public string PalettePages
	{
		get
		{
			return palettePages;
		}
		set
		{
			Set(ref palettePages, value, (string oldValue) =>
			{
				UpdatePaletteFormat();
			}, "PalettePages");
		}
	}

	public ICommand IsPalette => StubCommand(ref isPalette, ExecuteIsPalette);

	public ICommand GotoPaletteAddress => StubCommand(ref gotoPaletteAddress, ExecuteGotoPaletteAddress);

	public bool CanExportMany
	{
		get
		{
			if (HasMultipleSpritePages)
			{
				return ExportPair.CanExecute(null);
			}
			return false;
		}
	}

	public ICommand ExportMany => StubCommand(ref exportMany, ExecuteExportMany, (IFileSystem fs) => CanExportMany);

	/// <summary>
	/// The address of the 'sprites' pointer (in a graphics-info table) that the current import command started from, or -1.
	/// The table tool sets it for the duration of an import, so that overworld sprites that share data with other sprites can be copied before they are changed.
	/// </summary>
	public int SpriteSourceAddress { get; set; } = -1;

	public int SpriteAddress
	{
		get
		{
			return spriteAddress;
		}
		set
		{
			ISpriteRun run = model.GetNextRun(value) as ISpriteRun;
			if (!TryUpdate(ref spriteAddress, value, "SpriteAddress") && !RunPropertiesChanged(run))
			{
				openInImageTab.RaiseCanExecuteChanged();
				return;
			}
			SpriteAddressText = spriteAddress.ToAddress();
			importPair.RaiseCanExecuteChanged();
			exportPair.RaiseCanExecuteChanged();
			openInImageTab.RaiseCanExecuteChanged();
			if (run == null || run.Start != spriteAddress)
			{
				spritePages = 1;
				spritePage = 0;
			}
			else
			{
				spritePages = run.Pages;
				if (spritePage >= spritePages)
				{
					spritePage = 0;
				}
				NotifyPropertyChanged("HasMultipleSpritePages");
			}
			UpdateSpriteProperties();
			LoadSprite();
			PaletteAddress = FindMatchingPalette(model, run, PaletteAddress);
		}
	}

	public int PaletteAddress
	{
		get
		{
			return paletteAddress;
		}
		set
		{
			if (!TryUpdate(ref paletteAddress, value, "PaletteAddress"))
			{
				return;
			}
			PaletteAddressText = paletteAddress.ToAddress();
			importPair.CanExecuteChanged.Invoke(importPair, EventArgs.Empty);
			exportPair.CanExecuteChanged.Invoke(exportPair, EventArgs.Empty);
			openInImageTab?.CanExecuteChanged.Invoke(openInImageTab, EventArgs.Empty);
			if (!(model.GetNextRun(value) is IPaletteRun paletteRun))
			{
				palPages = 1;
				palPage = 0;
			}
			else
			{
				palPages = paletteRun.Pages;
				if (palPage >= palPages)
				{
					palPage = 0;
				}
				NotifyPropertyChanged("HasMultiplePalettePages");
			}
			UpdatePaletteProperties();
			LoadPalette();
		}
	}

	public string SpriteAddressText
	{
		get
		{
			return spriteAddressText;
		}
		set
		{
			if (!(spriteAddressText == value))
			{
				string newSpriteAddressText = SanitizeAddressText(value);
				value = new string(newSpriteAddressText.Where((char c) => !c.IsAny("<>".ToCharArray())).ToArray());
				if (!int.TryParse(value, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var address))
				{
					address = -134217728;
				}
				if (SpriteAddress != address)
				{
					SpriteAddress = address;
				}
				spriteAddressText = newSpriteAddressText;
				NotifyPropertyChanged("SpriteAddressText");
			}
		}
	}

	public string PaletteAddressText
	{
		get
		{
			return paletteAddressText;
		}
		set
		{
			if (!(paletteAddressText == value))
			{
				string newPaletteAddressText = SanitizeAddressText(value);
				value = new string(newPaletteAddressText.Where((char c) => !c.IsAny("<>".ToCharArray())).ToArray());
				if (!int.TryParse(value, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var address))
				{
					address = -134217728;
				}
				if (PaletteAddress != address)
				{
					PaletteAddress = address;
				}
				paletteAddressText = newPaletteAddressText;
				NotifyPropertyChanged("PaletteAddressText");
			}
		}
	}

	public bool HasMultipleSpritePages => spritePages > 1;

	public bool HasMultiplePalettePages => palPages > 1;

	public ICommand ImportPair => importPair;

	public ICommand ExportPair => exportPair;

	public ICommand PreviousSpritePage => prevSpritePage;

	public ICommand NextSpritePage => nextSpritePage;

	public ICommand PreviousPalettePage => prevPalPage;

	public ICommand NextPalettePage => nextPalPage;

	public ICommand OpenInImageTab => StubCommand(ref openInImageTab, () =>
	{
		viewPort.OpenImageEditorTab(spriteAddress, spritePage, palPage);
	}, () =>
	{
		if (!(model.GetNextRun(spriteAddress) is ISpriteRun spriteRun))
		{
			return false;
		}
		if (!spriteRun.SupportsEdit)
		{
			return false;
		}
		if (spriteRun.Start != spriteAddress)
		{
			return false;
		}
		if (spriteRun.PointerSources == null || spriteRun.PointerSources.Count == 0)
		{
			return false;
		}
		if (!exportPair.CanExecute(null))
		{
			return false;
		}
		if (spriteRun.SpriteFormat.BitsPerPixel < 4)
		{
			return true;
		}
		if (!(model.GetNextRun(paletteAddress) is IPaletteRun paletteRun))
		{
			return false;
		}
		if (paletteRun.Start != paletteAddress)
		{
			return false;
		}
		return paletteRun.PointerSources != null && paletteRun.PointerSources.Count > 0;
	});

	public int PixelWidth { get; private set; }

	public int PixelHeight { get; private set; }

	public short Transparent => -1;

	public int PaletteWidth { get; private set; }

	public int PaletteHeight { get; private set; }

	public short[] PixelData { get; private set; }

	public PaletteCollection Colors { get; }

	public bool IsReadOnly => true;

	private void UpdateSpriteFormat(bool read256ColorFlag)
	{
		ISpriteRun spriteRun = model.GetNextRun(spriteAddress) as ISpriteRun;
		bool isDefault = false;
		if (spriteRun == null || spriteRun.Start != spriteAddress)
		{
			spriteRun = new SpriteRun(model, spriteAddress, ReadDefaultSpriteFormat());
			isDefault = true;
		}
		int bits = (SpriteIs256Color ? 8 : 4);
		if (spriteRun != null && !read256ColorFlag)
		{
			bits = spriteRun.SpriteFormat.BitsPerPixel;
		}
		if (spriteWidthHeight.ToLower().Trim() == "tiles")
		{
			if (spriteRun is LZRun lzRun && lzRun.DecompressedLength % (8 * bits) == 0)
			{
				model.ObserveRunWritten(history.CurrentChange, new LzTilesetRun(new TilesetFormat(bits, spritePaletteHint), model, spriteAddress));
				viewPort.Refresh();
				LoadSprite();
			}
			else
			{
				int tileSize = bits * 8;
				int tileCount = Math.Max(1, spriteRun.Length / tileSize);
				model.ObserveRunWritten(history.CurrentChange, new TilesetRun(new TilesetFormat(bits, tileCount, -1, spritePaletteHint), model, spriteAddress));
				viewPort.Refresh();
				LoadSprite();
			}
		}
		string[] split = spriteWidthHeight.ToUpper().Trim().Split("X");
		int availableLength = model.GetNextAnchor(spriteRun.Start + spriteRun.Length).Start - spriteRun.Start;
		if ((split.Length == 1 && !(spriteRun is LZRun) && int.TryParse(split[0], out var _)) || split.Length != 2 || !int.TryParse(split[0], out var width) || !int.TryParse(split[1], out var height))
		{
			return;
		}
		SpriteFormat newFormat = new SpriteFormat(bits, width, height, spritePaletteHint);
		int desiredUncompressedLength = newFormat.TileWidth * newFormat.TileHeight * 8 * newFormat.BitsPerPixel;
		if (spriteIsTilemap)
		{
			desiredUncompressedLength /= newFormat.BitsPerPixel * 4;
		}
		if (spriteRun is LZRun)
		{
			availableLength = LZRun.Decompress(model, spriteRun.Start).Length;
		}
		if (availableLength < desiredUncompressedLength)
		{
			viewPort.RaiseError($"Need {desiredUncompressedLength} bytes, but only {availableLength} bytes available.");
		}
		else if (spriteIsTilemap && spriteRun is LZRun)
		{
			split = spritePaletteHint.Split("|");
			string tileset = split[0];
			string tilesetTableMember = null;
			if (split.Length > 1)
			{
				tilesetTableMember = split[1];
			}
			TilemapFormat tilemapFormat = new TilemapFormat(bits, width, height, tileset, tilesetTableMember);
			model.ObserveRunWritten(history.CurrentChange, new LzTilemapRun(tilemapFormat, model, spriteRun.Start, spriteRun.PointerSources));
			viewPort.Refresh();
			LoadSprite();
		}
		else if (!spriteIsTilemap || spriteRun is LZRun)
		{
			if (!isDefault && !newFormat.Equals(spriteRun.SpriteFormat))
			{
				model.ObserveRunWritten(history.CurrentChange, spriteRun.Duplicate(newFormat));
				viewPort.Refresh();
			}
			LoadSprite();
		}
	}

	private void ExecuteGotoSpriteAddress()
	{
		IFormattedRun run = model.GetNextRun(spriteAddress);
		viewPort.Goto.Execute(spriteAddress);
		if (run is ISpriteRun && run.Start == spriteAddress)
		{
			LoadSprite();
			UpdateSpriteProperties();
		}
		if ((!(run is NoInfoRun) && !(run is PCSRun)) || run.Start != spriteAddress)
		{
			return;
		}
		byte[] decompressed = LZRun.Decompress(model, run.Start);
		if (decompressed == null)
		{
			int length = model.GetNextAnchor(spriteAddress + 1).Start - spriteAddress;
			if (length % 32 != 0)
			{
				viewPort.RaiseError("Could not autodetect an uncompressed sprite at that address.");
				return;
			}
			int width = (int)Math.Sqrt(length / 32);
			int height = width;
			SpriteRun newRun = new SpriteRun(model, spriteAddress, new SpriteFormat(4, width, height, null));
			if (string.IsNullOrEmpty(model.GetAnchorFromAddress(-1, spriteAddress)))
			{
				model.ObserveAnchorWritten(history.CurrentChange, $"{"graphics.new.sprite"}.{spriteAddress:X6}", newRun);
			}
			else
			{
				model.ObserveRunWritten(history.CurrentChange, newRun);
			}
		}
		else
		{
			int tileCount = decompressed.Length / 32;
			bool isTilemap = false;
			if (decompressed.Length % 32 != 0)
			{
				if (decompressed.Length % 2 != 0)
				{
					viewPort.RaiseError("Could not autodetect a compressed sprite at that address.");
					return;
				}
				tileCount = decompressed.Length / 2;
				isTilemap = true;
			}
			int width2 = (int)Math.Sqrt(tileCount);
			int height2 = width2;
			while (isTilemap && width2 * height2 != tileCount)
			{
				if (width2 * height2 < tileCount)
				{
					width2++;
				}
				else
				{
					height2--;
				}
				if (height2 == 1)
				{
					width2 = tileCount;
				}
			}
			string newRunName;
			ISpriteRun spriteRun;
			if (isTilemap)
			{
				newRunName = $"{"graphics.new.tilemap"}.{spriteAddress:X6}";
				spriteRun = new LzTilemapRun(new TilemapFormat(4, width2, height2, string.Empty), model, spriteAddress, run.PointerSources);
			}
			else if (IsMapTileset(run))
			{
				newRunName = $"{"graphics.new.tileset"}.{spriteAddress:X6}";
				spriteRun = new LzTilesetRun(new TilesetFormat(4, null), model, spriteAddress, run.PointerSources);
			}
			else
			{
				newRunName = $"{"graphics.new.sprite"}.{spriteAddress:X6}";
				spriteRun = new LzSpriteRun(new SpriteFormat(4, width2, height2, null), model, spriteAddress, run.PointerSources);
			}
			string existingName = model.GetAnchorFromAddress(-1, spriteAddress);
			if (!string.IsNullOrEmpty(existingName))
			{
				newRunName = existingName;
			}
			model.ClearFormat(history.CurrentChange, spriteRun.Start, spriteRun.Length);
			model.ObserveAnchorWritten(history.CurrentChange, newRunName, spriteRun);
		}
		viewPort.Refresh();
		LoadSprite();
		UpdateSpriteProperties();
	}

	/// <summary>
	/// True if the data is pointed to by the 'tileset' field of a map blockset.
	/// </summary>
	private bool IsMapTileset(IFormattedRun run)
	{
		if (run?.PointerSources == null)
		{
			return false;
		}
		foreach (int source in run.PointerSources)
		{
			if (model.GetNextRun(source) is ITableRun table && table.Start <= source)
			{
				ArrayOffset offsets = table.ConvertByteOffsetToArrayOffset(source);
				if (offsets.SegmentIndex >= 0 && offsets.SegmentIndex < table.ElementContent.Count && !(table.ElementContent[offsets.SegmentIndex].Name != "tileset") && table.ElementContent.Any((ArrayRunElementSegment segment) => segment.Name == "blockset"))
				{
					return true;
				}
			}
		}
		return false;
	}

	private void ExecuteIsSprite()
	{
		int initialStart = viewPort.ConvertViewPointToAddress(viewPort.SelectionStart);
		int checkAddress = initialStart;
		while (model.GetNextRun(checkAddress).Start > checkAddress && checkAddress > initialStart - 32)
		{
			checkAddress--;
		}
		SpriteAddress = checkAddress;
		ExecuteGotoSpriteAddress();
		viewPort.Tools.SelectedIndex = viewPort.Tools.IndexOf(this);
	}

	public void UpdateSpriteProperties()
	{
		if (model.GetNextRun(spriteAddress) is ISpriteRun run && run.Start == spriteAddress)
		{
			SpriteFormat format = run.SpriteFormat;
			ShowNoSpriteAnchorMessage = false;
			ShowSpriteProperties = true;
			spriteWidthHeight = format.TileWidth + "x" + format.TileHeight;
			if (run is ITilesetRun)
			{
				spriteWidthHeight = "tiles";
			}
			if (run is LzTilemapRun mapRun)
			{
				spriteIsTilemap = true;
				spritePaletteHint = mapRun.Format.MatchingTileset + (string.IsNullOrEmpty(mapRun.Format.TilesetTableMember) ? string.Empty : ("|" + mapRun.Format.TilesetTableMember));
			}
			else
			{
				spriteIsTilemap = false;
				spritePaletteHint = format.PaletteHint ?? string.Empty;
			}
			spriteIs256Color = format.BitsPerPixel == 8;
			NotifyPropertyChanged("SpriteWidthHeight");
			NotifyPropertyChanged("SpriteIs256Color");
			NotifyPropertyChanged("SpriteIsTilemap");
			NotifyPropertyChanged("SpritePaletteHint");
			importPair.RaiseCanExecuteChanged();
			exportPair.RaiseCanExecuteChanged();
			openInImageTab.RaiseCanExecuteChanged();
		}
		else
		{
			ShowNoSpriteAnchorMessage = true;
			ShowSpriteProperties = true;
			SpriteFormat format2 = ReadDefaultSpriteFormat();
			spriteIsTilemap = false;
			spritePaletteHint = format2.PaletteHint ?? string.Empty;
		}
		NotifyPropertyChanged("ShowSpriteProperties");
	}

	private void UpdatePaletteFormat()
	{
		if (model.GetNextRun(paletteAddress) is IPaletteRun palRun && palRun.Start == paletteAddress)
		{
			int bits = (paletteIs256Color ? 8 : 4);
			if (PaletteRun.TryParsePaletteFormat($"{bits}:{PalettePages}", out var newFormat))
			{
				model.ObserveRunWritten(history.CurrentChange, palRun.Duplicate(newFormat));
				viewPort.Refresh();
				LoadPalette();
			}
		}
	}

	private void ExecuteGotoPaletteAddress()
	{
		IFormattedRun run = model.GetNextRun(paletteAddress);
		viewPort.Goto.Execute(paletteAddress);
		if (run is IPaletteRun && run.Start == paletteAddress)
		{
			LoadPalette();
			UpdatePaletteProperties();
		}
		if ((!(run is NoInfoRun) && !(run is PCSRun)) || run.Start != paletteAddress)
		{
			return;
		}
		string existingName = model.GetAnchorFromAddress(-1, paletteAddress);
		string newName = $"{"graphics.new.palette"}.{paletteAddress:X6}";
		if (!string.IsNullOrEmpty(existingName))
		{
			newName = existingName;
		}
		byte[] decompressed = LZRun.Decompress(model, run.Start);
		if (decompressed == null)
		{
			int length = model.GetNextAnchor(paletteAddress + 1).Start - paletteAddress;
			if (length % 32 != 0)
			{
				viewPort.RaiseError("Could not autodetect an uncompressed palette at that address.");
				return;
			}
			int pages = Math.Min(length / 32, 16);
			for (int i = 0; i < pages * 16; i++)
			{
				if (model.ReadMultiByteValue(run.Start + i * 2, 2) >= 32768)
				{
					viewPort.RaiseError($"Palette colors only use 15 bits, but the high bit it set at {run.Start + i * 2 + 1:X6}.");
					return;
				}
			}
			model.ObserveAnchorWritten(history.CurrentChange, newName, new PaletteRun(paletteAddress, new PaletteFormat(4, pages)));
		}
		else
		{
			int byteCount = decompressed.Length;
			if (byteCount % 32 != 0)
			{
				viewPort.RaiseError("Could not autodetect a compressed sprite at that address.");
				return;
			}
			int pages2 = Math.Min(byteCount / 32, 16);
			model.ObserveAnchorWritten(history.CurrentChange, newName, new LzPaletteRun(new PaletteFormat(4, pages2), model, paletteAddress));
		}
		viewPort.Refresh();
		LoadPalette();
		UpdatePaletteProperties();
	}

	private void ExecuteIsPalette()
	{
		int initialStart = viewPort.ConvertViewPointToAddress(viewPort.SelectionStart);
		int checkAddress = initialStart;
		while (model.GetNextRun(checkAddress).Start > checkAddress && checkAddress > initialStart - 32)
		{
			checkAddress--;
		}
		PaletteAddress = checkAddress;
		ExecuteGotoPaletteAddress();
		viewPort.Tools.SelectedIndex = viewPort.Tools.IndexOf(this);
	}

	private void UpdatePaletteProperties()
	{
		if (model.GetNextRun(paletteAddress) is IPaletteRun palRun && palRun.Start == paletteAddress)
		{
			PaletteFormat format = palRun.PaletteFormat;
			Set(ref paletteIs256Color, format.Bits == 8, "PaletteIs256Color");
			Set(ref palettePages, PaletteRun.GetPalettePages(format), "PalettePages");
			ShowNoPaletteAnchorMessage = false;
		}
		else
		{
			ShowNoPaletteAnchorMessage = true;
		}
		NotifyPropertyChanged("ShowPaletteProperties");
	}

	private void ExecuteExportMany(IFileSystem fs)
	{
		int choice = fs.ShowOptions("Export Multi-Page Image", "How would you like to arrange the pages?", null, new VisualOption
		{
			Index = 0,
			Option = "Horizontal",
			ShortDescription = "Left-Right",
			Description = "Stack the pages from left to right."
		}, new VisualOption
		{
			Index = 1,
			Option = "Vertical",
			ShortDescription = "Up-Down",
			Description = "Stack the pages from top to bottom."
		});
		ExecuteExportMany(fs, (ImageExportMode)(choice + 1));
	}

	public void ExecuteExportMany(IFileSystem fs, ImageExportMode choice)
	{
		int[,] manyPixels;
		switch (choice)
		{
		case ImageExportMode.Horizontal:
			manyPixels = new int[PixelWidth * spritePages, PixelHeight];
			break;
		case ImageExportMode.Vertical:
			manyPixels = new int[PixelWidth, PixelHeight * spritePages];
			break;
		default:
			return;
		}
		ISpriteRun spriteRun = model.GetNextRun(spriteAddress) as ISpriteRun;
		IPaletteRun paletteRun = model.GetNextRun(paletteAddress) as IPaletteRun;
		IReadOnlyList<short> renderPalette = paletteRun.AllColors(model);
		for (int i = 0; i < spritePages; i++)
		{
			int xPageOffset;
			int yPageOffset;
			if (choice != ImageExportMode.Horizontal)
			{
				int num = i * PixelHeight;
				xPageOffset = 0;
				yPageOffset = num;
			}
			else
			{
				xPageOffset = i * PixelWidth;
				yPageOffset = 0;
			}
			int[,] pagePixels = spriteRun.GetPixels(model, i, -1);
			int palOffset = i % paletteRun.Pages * 16;
			for (int x = 0; x < PixelWidth; x++)
			{
				for (int y = 0; y < PixelHeight; y++)
				{
					int pixel = pagePixels[x, y] + palOffset;
					pixel = Math.Max(0, pixel - (paletteFormat.InitialBlankPages << 4));
					manyPixels[xPageOffset + x, yPageOffset + y] = pixel;
				}
			}
		}
		if (renderPalette.Count > 256)
		{
			short[] rendered = Render(manyPixels, renderPalette, 0, 0);
			fs.SaveImage(rendered, manyPixels.GetLength(0));
		}
		else
		{
			fs.SaveImage(manyPixels, renderPalette);
		}
	}

	private static string SanitizeAddressText(string address)
	{
		while (address.Contains("+"))
		{
			int index = address.IndexOf("+");
			if (index < 1 || !int.TryParse(address.Substring(0, index), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var parsed))
			{
				break;
			}
			parsed++;
			address = parsed.ToString("X" + index) + address.Substring(index + 1);
		}
		while (address.Contains("-"))
		{
			int index2 = address.IndexOf("-");
			if (index2 < 1 || !int.TryParse(address.Substring(0, index2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var parsed2))
			{
				break;
			}
			parsed2--;
			if (parsed2 < 0)
			{
				parsed2 = 0;
			}
			address = parsed2.ToString("X" + index2) + address.Substring(index2 + 1);
		}
		char[] characters = (from self in address.ToUpper()
			where self.IsAny(allowableCharacters)
			select self).ToArray();
		for (int i = 0; i < characters.Length; i++)
		{
			char[] array = toLower;
			foreach (char c in array)
			{
				if (characters[i] == c)
				{
					characters[i] += ' ';
				}
			}
		}
		return new string(characters);
	}

	public SpriteTool(ViewPort viewPort, ChangeHistory<ModelDelta> history)
	{
		this.viewPort = viewPort;
		this.history = history;
		Colors = new PaletteCollection(viewPort, viewPort.Model, history);
		Colors.ColorsChanged += (object? sender, EventArgs e) =>
		{
			LoadPalette();
			LoadSprite();
		};
		Colors.PaletteRepointed += (object? sender, int newPaletteAddress) =>
		{
			HandlePaletteRepoint(newPaletteAddress);
		};
		model = viewPort?.Model;
		spriteAddress = -134217728;
		paletteAddress = -134217728;
		importPair.CanExecute = (object arg) =>
		{
			if (spriteAddress < 0)
			{
				return false;
			}
			if (!(model.GetNextRun(spriteAddress) is ISpriteRun { SpriteFormat: var spriteFormat } spriteRun))
			{
				return false;
			}
			if (spriteFormat.BitsPerPixel < 4)
			{
				return spriteRun.SupportsImport;
			}
			return paletteAddress >= 0 && spriteRun.SupportsImport;
		};
		exportPair.CanExecute = (object arg) =>
		{
			if (spriteAddress < 0)
			{
				return false;
			}
			if (!(model.GetNextRun(spriteAddress) is ISpriteRun { SpriteFormat: var spriteFormat }))
			{
				return false;
			}
			if (spriteFormat.BitsPerPixel < 4)
			{
				return true;
			}
			return paletteAddress >= 0;
		};
		prevSpritePage.CanExecute = (object arg) => spritePage > 0;
		nextSpritePage.CanExecute = (object arg) => spritePage < spritePages - 1;
		prevPalPage.CanExecute = (object arg) => palPage > 0;
		nextPalPage.CanExecute = (object arg) => palPage < palPages - 1;
		importPair.Execute = (object arg) =>
		{
			ImportSpriteAndPalette((IFileSystem)arg);
		};
		exportPair.Execute = (object arg) =>
		{
			ExportSpriteAndPalette((IFileSystem)arg);
		};
		prevSpritePage.Execute = (object arg) =>
		{
			spritePage--;
			LoadSprite();
		};
		nextSpritePage.Execute = (object arg) =>
		{
			spritePage++;
			LoadSprite();
		};
		prevPalPage.Execute = (object arg) =>
		{
			palPage--;
			LoadPalette();
		};
		nextPalPage.Execute = (object arg) =>
		{
			palPage++;
			LoadPalette();
		};
		LoadPalette();
	}

	private void HandlePaletteRepoint(int address)
	{
		PaletteAddress = address;
		viewPort.RaiseMessage($"Palette moved to {address:X6}. Pointers were updated.");
	}

	public void DataForCurrentRunChanged()
	{
		LoadSprite();
		LoadPalette();
		UpdateSpriteProperties();
		UpdatePaletteProperties();
	}

	public static short[] Render(int[,] pixels, IReadOnlyList<short> palette, int initialBlankPages, int palettePage)
	{
		if (pixels == null)
		{
			return new short[0];
		}
		if (palette == null || palette.Count == 0)
		{
			palette = TileViewModel.CreateDefaultPalette(16);
		}
		short[] data = new short[pixels.Length];
		int width = pixels.GetLength(0);
		int initialPageOffset = initialBlankPages << 4;
		int palettePageOffset = (palettePage << 4) + initialPageOffset;
		for (int i = 0; i < data.Length; i++)
		{
			int pixel;
			for (pixel = pixels[i % width, i / width]; pixel < palettePageOffset; pixel += palettePageOffset)
			{
			}
			int pixelIntoPalette = Math.Max(0, pixel - initialPageOffset);
			data[i] = palette[pixelIntoPalette % palette.Count];
		}
		return data;
	}

	public static IReadOnlyList<short> CreatePaletteWithUniqueTransparentColor(IReadOnlyList<short> palette)
	{
		List<short> copy = palette.ToList();
		List<short> otherColors = palette.Skip(1).ToList();
		while (otherColors.Contains(copy[0]))
		{
			copy[0] = (short)((copy[0] + 1) % 32768);
		}
		return copy;
	}

	public ErrorInfo TryImport(string fullPath, string importType)
	{
		if (!Enum.TryParse<ImportType>(importType, ignoreCase: true, out var import))
		{
			return new ErrorInfo("Expected Cautious, Greedy, or Smart, but got " + importType + ".");
		}
		IFileSystem fileSystem = viewPort.MapEditor.FileSystem;
		try
		{
			var (image, width) = fileSystem.LoadImage(fullPath);
			if (image == null)
			{
				return new ErrorInfo("Unable to load image " + fullPath + ".");
			}
			ImportSpriteAndPalette(fileSystem, image, width, import);
			return ErrorInfo.NoError;
		}
		catch (IOException ex)
		{
			return new ErrorInfo(ex.Message);
		}
	}

	public ErrorInfo TryImport(IFileSystem fileSystem, string currentDirectory, int address, string filePath, ImportType importType)
	{
		try
		{
			string path = Path.Combine(currentDirectory, filePath);
			var (image, width) = fileSystem.LoadImage(path);
			if (image == null)
			{
				return new ErrorInfo("Unable to load image " + path + ".");
			}
			SpriteAddress = address;
			ImportSpriteAndPalette(fileSystem, image, width, importType);
			return ErrorInfo.NoError;
		}
		catch (IOException ex)
		{
			return new ErrorInfo(ex.Message);
		}
	}

	public ErrorInfo Export(IFileSystem fileSystem, string currentDirectory, int address, string filePath)
	{
		SpriteAddress = address;
		ISpriteRun spriteRun = model.GetNextRun(spriteAddress) as ISpriteRun;
		IPaletteRun paletteRun = model.GetNextRun(paletteAddress) as IPaletteRun;
		if (spriteRun != null && paletteRun != null && spriteRun.SpriteFormat.BitsPerPixel == 4 && paletteRun.AllColors(model).Count == 16)
		{
			int[,] pixels = spriteRun.GetPixels(model, SpritePage, -1);
			IReadOnlyList<short> palette = paletteRun.GetPalette(model, PalettePage);
			fileSystem.SaveImage(pixels, palette, Path.Combine(currentDirectory, filePath));
			return ErrorInfo.NoError;
		}
		return new ErrorInfo($"Could not export sprite at {address:X6}.");
	}

	private SpriteFormat ReadDefaultSpriteFormat()
	{
		if (spriteWidthHeight == null || !spriteWidthHeight.Contains("x"))
		{
			spriteWidthHeight = "4x4";
		}
		string[] parts = spriteWidthHeight.Split('x');
		if (!int.TryParse(parts[0], out var width))
		{
			width = 4;
		}
		if (parts.Length < 2 || !int.TryParse(parts[1], out var height))
		{
			height = 4;
		}
		return new SpriteFormat(4, width, height, null);
	}

	private void LoadSprite()
	{
		ISpriteRun run = model.GetNextRun(spriteAddress) as ISpriteRun;
		if (run == null || run.Start != spriteAddress)
		{
			SpriteFormat format = ReadDefaultSpriteFormat();
			run = new SpriteRun(model, spriteAddress, format);
			pixels = null;
			PixelWidth = 0;
			PixelHeight = 0;
		}
		if (0 <= spriteAddress && spriteAddress < model.Count)
		{
			pixels = run.GetPixels(model, spritePage, -1);
			PixelWidth = pixels?.GetLength(0) ?? 0;
			PixelHeight = pixels?.GetLength(1) ?? 0;
		}
		IReadOnlyList<short> renderPalette = GetRenderPalette(run);
		PixelData = Render(pixels, renderPalette, paletteFormat.InitialBlankPages, spritePage);
		NotifyPropertyChanged("PixelWidth");
		NotifyPropertyChanged("PixelHeight");
		prevSpritePage.RaiseCanExecuteChanged();
		nextSpritePage.RaiseCanExecuteChanged();
		NotifyPropertyChanged("PixelData");
		NotifyPropertyChanged("CanExportMany");
		exportMany.RaiseCanExecuteChanged();
		if (PixelWidth > 483)
		{
			SpriteScale = 0.5;
		}
		else if (PixelWidth * 2 < 483)
		{
			SpriteScale = 2.0;
		}
		else
		{
			SpriteScale = 1.0;
		}
	}

	private IReadOnlyList<short> GetRenderPalette(ISpriteRun sprite)
	{
		if (sprite == null)
		{
			return palette;
		}
		if (sprite.SpriteFormat.BitsPerPixel == 1)
		{
			return new short[2] { 0, 32767 };
		}
		if (sprite.SpriteFormat.BitsPerPixel == 2)
		{
			return TileViewModel.CreateDefaultPalette(4);
		}
		if (sprite.SpriteFormat.BitsPerPixel == 8 && model.GetNextRun(paletteAddress) is IPaletteRun paletteRun)
		{
			return paletteRun.AllColors(model);
		}
		if (!(sprite is LzTilemapRun tmRun))
		{
			return palette;
		}
		tmRun.FindMatchingTileset(model);
		if (model.GetNextRun(paletteAddress) is IPaletteRun palRun)
		{
			return palRun.AllColors(model);
		}
		return palette;
	}

	private void LoadPalette()
	{
		IPaletteRun run = model?.GetNextRun(paletteAddress) as IPaletteRun;
		if (run == null)
		{
			palette = TileViewModel.CreateDefaultPalette(16);
		}
		else
		{
			palPages = run.Pages;
			palPage = Math.Min(palPage, palPages - 1);
			palette = run.GetPalette(model, palPage).ToArray();
			paletteFormat = run.PaletteFormat;
		}
		PaletteWidth = (int)Math.Sqrt(palette.Length);
		PaletteHeight = (int)Math.Ceiling((double)palette.Length / (double)PaletteWidth);
		NotifyPropertyChanged("PaletteWidth");
		NotifyPropertyChanged("PaletteHeight");
		prevPalPage.CanExecuteChanged.Invoke(prevPalPage, EventArgs.Empty);
		nextPalPage.CanExecuteChanged.Invoke(nextPalPage, EventArgs.Empty);
		Colors.SourcePalettePointer = run?.PointerSources?.FirstOrDefault() ?? (-134217728);
		Colors.SetContents(palette);
		Colors.Page = palPage;
		Colors.HasMultiplePages = palPages > 1;
		PixelData = Render(pixels, GetRenderPalette(model?.GetNextRun(spriteAddress) as ISpriteRun), paletteFormat.InitialBlankPages, spritePage);
		NotifyPropertyChanged("HasMultiplePalettePages");
		NotifyPropertyChanged("PixelData");
	}

	public static int FindMatchingPalette(IDataModel model, ISpriteRun spriteRun, int defaultAddress)
	{
		IReadOnlyList<IPaletteRun> palettes = spriteRun.FindRelatedPalettes(model);
		if (palettes.Select((IPaletteRun run) => run.Start).Contains(defaultAddress))
		{
			return defaultAddress;
		}
		if (palettes.Count > 0)
		{
			return palettes[0].Start;
		}
		return defaultAddress;
	}

	private bool RunPropertiesChanged(ISpriteRun run)
	{
		if (run == null)
		{
			return false;
		}
		if (run.SpriteFormat.TileWidth * 8 != PixelWidth)
		{
			return true;
		}
		if (run.SpriteFormat.TileHeight * 8 != PixelHeight)
		{
			return true;
		}
		if (run.Pages != spritePages)
		{
			return true;
		}
		return false;
	}

	private static (short[] image, int width) Unindex(int[,] pixels, IReadOnlyList<short> palette)
	{
		int width = pixels.GetLength(0);
		int height = pixels.GetLength(1);
		short[] image = new short[width * height];
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				if (pixels[x, y].InRange(0, palette.Count))
				{
					image[y * width + x] = palette[pixels[x, y]];
				}
			}
		}
		return (image: image, width: width);
	}

	public void ImportSpriteAndPalette(IFileSystem fileSystem)
	{
		string filename = null;
		IPaletteRun paletteRun = model.GetNextRun(paletteAddress) as IPaletteRun;
		if (paletteRun != null && fileSystem.TryLoadIndexedImage(ref filename, out int[,] pixels, out IReadOnlyList<short> palette) && palette.Count <= paletteRun.Pages * 16)
		{
			ImportSpriteAndPalette(fileSystem, pixels, palette);
		}
		else if (filename != null || paletteRun == null)
		{
			var (image, width) = fileSystem.LoadImage(filename);
			ImportSpriteAndPalette(fileSystem, image, width);
		}
	}

	private void ImportSpriteAndPalette(IFileSystem fileSystem, int[,] pixels, IReadOnlyList<short> palette, ImportType importType = ImportType.Unknown)
	{
		if (pixels == null || (importDepth == 0 && (palette == null || pixels.GetLength(0) != PixelWidth || pixels.GetLength(1) != PixelHeight || !IsShowingImage(Unindex(pixels, palette).image)) && !PrepareOverworldSlot(fileSystem, importType)))
		{
			return;
		}
		importDepth++;
		try
		{
			ImportSpriteAndPaletteCore(fileSystem, pixels, palette, importType);
		}
		finally
		{
			importDepth--;
		}
	}

	private void ImportSpriteAndPaletteCore(IFileSystem fileSystem, int[,] pixels, IReadOnlyList<short> palette, ImportType importType)
	{
		if (!TryValidate(pixels, palette, out ISpriteRun spriteRun, out IPaletteRun paletteRun))
		{
			return;
		}
		IReadOnlyList<ISpriteRun> obj = paletteRun?.FindDependentSprites(model) ?? new List<ISpriteRun>();
		IReadOnlyList<IPaletteRun> relatedPalettes = spriteRun.FindRelatedPalettes(model);
		_ = obj.Count;
		_ = relatedPalettes.Count;
		if (pixels.GetLength(0) == PixelWidth && pixels.GetLength(1) == PixelHeight)
		{
			if (!IsShowingImage(Unindex(pixels, palette).image))
			{
				ImportSinglePageSpriteAndPalette(fileSystem, pixels, palette, spriteRun, paletteRun, importType);
				viewPort.Refresh();
			}
		}
		else
		{
			var (image, width) = Unindex(pixels, palette);
			ImportSpriteAndPalette(fileSystem, image, width, importType);
		}
	}

	private void ImportSpriteAndPalette(IFileSystem fileSystem, short[] image, int width, ImportType importType = ImportType.Unknown)
	{
		if (image == null || (importDepth == 0 && (width != PixelWidth || image.Length / Math.Max(1, width) != PixelHeight || !IsShowingImage(image)) && !PrepareOverworldSlot(fileSystem, importType)))
		{
			return;
		}
		importDepth++;
		try
		{
			ImportSpriteAndPaletteCore(fileSystem, image, width, importType);
		}
		finally
		{
			importDepth--;
		}
	}

	private void ImportSpriteAndPaletteCore(IFileSystem fileSystem, short[] image, int width, ImportType importType)
	{
		if (!TryValidate(image, out ISpriteRun spriteRun, out IPaletteRun paletteRun))
		{
			return;
		}
		int height = image.Length / width;
		IReadOnlyList<ISpriteRun> relatedSprites = paletteRun?.FindDependentSprites(model) ?? new List<ISpriteRun>();
		IReadOnlyList<IPaletteRun> relatedPalettes = spriteRun.FindRelatedPalettes(model);
		int relatedImageCount = relatedSprites.Count * relatedPalettes.Count;
		if (width == PixelWidth && height == PixelHeight)
		{
			if (IsShowingImage(image))
			{
				return;
			}
			ImportSinglePageSpriteAndPalette(fileSystem, image, spriteRun, paletteRun, importType);
		}
		else if (width == PixelWidth * spritePages && height == PixelHeight)
		{
			ImportWideSpriteAndPalette(fileSystem, image, spriteRun, paletteRun, importType);
		}
		else if (width == PixelWidth && height == PixelHeight * spritePages)
		{
			ImportTallSpriteAndPalette(fileSystem, image, spriteRun, paletteRun, importType);
		}
		else if (width == PixelWidth * relatedImageCount && height == PixelHeight)
		{
			short[][] images = SplitHorizontally(image, width, relatedImageCount);
			ImportType desiredImportType = ImportType.Greedy;
			for (int i = 0; i < relatedSprites.Count; i++)
			{
				bool allowSpriteEdits = true;
				for (int j = 0; j < relatedPalettes.Count; j++)
				{
					int imageIndex = relatedPalettes.Count * i + j;
					Point failurePoint = ImportSinglePageSpriteAndPalette(fileSystem, images[imageIndex], relatedSprites[i], relatedPalettes[j], desiredImportType, allowSpriteEdits);
					if (failurePoint.X < PixelWidth || failurePoint.Y < PixelHeight)
					{
						viewPort.RaiseError($"Failed multi-image import: Image {i}, Palette {j} didn't match at pixel {failurePoint}.");
					}
					spriteRun = model.GetNextRun(spriteAddress) as ISpriteRun;
					paletteRun = model.GetNextRun(paletteAddress) as IPaletteRun;
					relatedSprites = paletteRun.FindDependentSprites(model);
					relatedPalettes = spriteRun.FindRelatedPalettes(model);
					foreach (ISpriteRun item in relatedSprites)
					{
						_ = item;
					}
					foreach (IPaletteRun item2 in relatedPalettes)
					{
						_ = item2;
					}
					allowSpriteEdits = false;
				}
				desiredImportType = ImportType.Cautious;
			}
		}
		else
		{
			int displayWidth = PixelWidth;
			int displayHeight = PixelHeight;
			if (Math.Abs(displayWidth * spritePages - width) < Math.Abs(displayWidth - width))
			{
				displayWidth *= spritePages;
			}
			else if (Math.Abs(displayHeight * spritePages - height) < Math.Abs(displayHeight - height))
			{
				displayHeight *= spritePages;
			}
			viewPort.RaiseError($"The imported width/height ({width}/{height}) doesn't match the image ({displayWidth}/{displayHeight})!");
		}
		viewPort.Refresh();
	}

	/// <summary>
	/// Importing the picture that the tool already shows must not touch the ROM.
	/// Otherwise the sprite is recompressed (and moved if HexManiac's compressor does worse than the tool that made it),
	/// colors that this sprite doesn't use are blacked out, and every other sprite that shares the palette is re-indexed.
	/// The GBA only has 15 bits of color, so bit 15 is ignored.
	/// </summary>
	private bool IsShowingImage(short[] image)
	{
		if (image == null || PixelData == null || image.Length == 0 || image.Length != PixelData.Length)
		{
			return false;
		}
		for (int i = 0; i < image.Length; i++)
		{
			if ((image[i] & 0x7FFF) != (PixelData[i] & 0x7FFF))
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// An overworld sprite slot can share its pictures and its palette with other slots (the spare slots of CUBE all start out as copies of the Pikachu).
	/// If the import started from such a slot, the pictures are copied first so the other slots keep theirs, and the user can ask for a new palette
	/// (a new row in the overworld palette table) so that the other slots keep their colors too.
	/// Returns false if the import should not go on.
	/// </summary>
	private bool PrepareOverworldSlot(IFileSystem fileSystem, ImportType importType)
	{
		if (SpriteSourceAddress < 0)
		{
			return true;
		}
		OverworldSlot slot = OverworldSlotImport.Find(model, SpriteSourceAddress);
		if (slot == null || slot.List.Start != spriteAddress || !slot.NeedsChoice)
		{
			return true;
		}
		bool createPalette = false;
		if (importType == ImportType.Unknown)
		{
			int tag = (slot.CanCreatePalette ? OverworldSlotImport.FindFreeTag(slot) : (-1));
			int choice = AskAboutOverworldSlot(fileSystem, slot, tag);
			if (choice < 0)
			{
				return false;
			}
			createPalette = choice == 1;
		}
		if (!createPalette && !slot.SharesPictures)
		{
			return true;
		}
		OverworldSlotImportResult result = OverworldSlotImport.Prepare(slot, viewPort.CurrentChange, createPalette);
		if (!result.Success)
		{
			viewPort.RaiseError(result.Error);
			return false;
		}
		SpriteAddress = result.ListAddress;
		if (result.PaletteAddress >= 0)
		{
			PaletteAddress = result.PaletteAddress;
		}
		if (createPalette)
		{
			string reflection = ((slot.ReflectionTag >= 0 && slot.ReflectionTag != 4607) ? $" Its reflection palette ({slot.ReflectionTag:X4}) was not changed." : string.Empty);
			viewPort.RaiseMessage($"Created palette {result.PaletteId:X4} for this sprite. Other sprites keep their colors.{reflection}");
		}
		else if (result.CopiedPictures)
		{
			viewPort.RaiseMessage("This sprite now has its own copy of the pictures. Other sprites keep theirs.");
		}
		return true;
	}

	private int AskAboutOverworldSlot(IFileSystem fileSystem, OverworldSlot slot, int newTag)
	{
		List<string> prompt = new List<string>();
		if (slot.SharesPictures)
		{
			prompt.Add($"This sprite shares its pictures with {Math.Max(1, slot.OtherRowsOnList)} other sprite{((slot.OtherRowsOnList > 1) ? "s" : string.Empty)}.");
		}
		if (slot.SharesPalette)
		{
			prompt.Add($"Palette {slot.PaletteId:X4} is also used by {slot.OtherRowsOnPalette} other sprite{((slot.OtherRowsOnPalette > 1) ? "s" : string.Empty)}.");
		}
		prompt.Add("How do you want to import?");
		List<VisualOption> options = new List<VisualOption>();
		if (slot.CanCreatePalette && newTag >= 0)
		{
			options.Add(new VisualOption
			{
				Option = "New palette",
				Index = 1,
				ShortDescription = $"Create palette {newTag:X4} for this sprite",
				Description = (slot.SharesPictures ? "Give this sprite its own copy of the pictures and a new palette. " : "Give this sprite a new palette. ") + "No other sprite changes."
			});
		}
		options.Add(new VisualOption
		{
			Option = (slot.SharesPictures ? "Own pictures, shared palette" : "Shared palette"),
			Index = 2,
			ShortDescription = $"Keep using palette {slot.PaletteId:X4}",
			Description = (slot.SharesPictures ? "Give this sprite its own copy of the pictures, but keep the palette that the other sprites use. " : string.Empty) + "You can choose how the shared palette changes next."
		});
		return fileSystem.ShowOptions("Import Sprite", string.Join(" ", prompt), null, options.ToArray());
	}

	/// <summary>The frames of an overworld sprite list that is being imported into are not "other" images that the palette would break.</summary>
	private IReadOnlyList<ISpriteRun> ExcludeOwnFrames(ISpriteRun spriteRun, IReadOnlyList<ISpriteRun> dependentSprites)
	{
		OverworldSpriteListRun list = spriteRun as OverworldSpriteListRun;
		if (list == null)
		{
			return dependentSprites;
		}
		return dependentSprites.Where((ISpriteRun sprite) => !(sprite.PointerSources ?? SortedSpan<int>.None).Any((int source) => source >= list.Start && source < list.Start + list.Length)).ToList();
	}

	private short[][] SplitHorizontally(short[] image, int width, int count)
	{
		short[][] images = new short[count][];
		int newWidth = width / count;
		for (int i = 0; i < count; i++)
		{
			images[i] = new short[image.Length / count];
		}
		for (int j = 0; j < image.Length; j++)
		{
			int j2 = j / newWidth % count;
			int y = j / width;
			int x = j % newWidth;
			images[j2][newWidth * y + x] = image[j];
		}
		return images;
	}

	public static (int index, int page) GetTarget(IReadOnlyList<ISpriteRun> sprites, int target)
	{
		int num = target;
		int totalCount = 0;
		int initialTarget = num;
		for (int i = 0; i < sprites.Count; i++)
		{
			if (sprites[i].Pages > target)
			{
				return (index: i, page: target);
			}
			int pages = sprites[i].Pages;
			target -= pages;
			totalCount += pages;
		}
		throw new IndexOutOfRangeException($"Looking for page {initialTarget}, but there were only {totalCount} available pages among {sprites.Count} sprites!");
	}

	private ImportType GetImportType(IFileSystem fileSystem, int dependentPageCount, IReadOnlyList<ISpriteRun> dependentSprites, string imageType, IPaletteRun palette, ImportType type, out IReadOnlyList<int> usablePalettePages)
	{
		usablePalettePages = palette.Pages.Range().ToList();
		if (type != ImportType.Unknown)
		{
			return type;
		}
		PaletteFormat palFormat = palette.PaletteFormat;
		List<object> imageDetails = new List<object>();
		int detailsLength = Math.Min(3, dependentPageCount);
		for (int i = 0; i < detailsLength; i++)
		{
			int targetIndex = i * dependentPageCount / detailsLength;
			var (dependentIndex, dependentPage) = GetTarget(dependentSprites, targetIndex);
			imageDetails.Add(ToolTipContentVisitor.BuildContentForRun(model, -1, dependentSprites[dependentIndex].Start, dependentSprites[dependentIndex], palette.Start, dependentPage));
		}
		List<FlagViewModel> palDetails = new List<FlagViewModel>();
		for (int j = 0; j < palette.Pages; j++)
		{
			int n = j + palFormat.InitialBlankPages;
			palDetails.Add(new FlagViewModel($"Use palette {n}"));
		}
		List<List<object>> allDetails = new List<List<object>>();
		allDetails.Add(imageDetails);
		if (palDetails.Count > 1)
		{
			allDetails.Add(palDetails.Cast<object>().ToList());
		}
		int result = fileSystem.ShowOptions("Import Sprite", $"This palette is used by {dependentPageCount} {imageType}. How do you want to handle the import?", allDetails.ToArray(), new VisualOption
		{
			Option = "Smart",
			Index = 0,
			ShortDescription = "Fix Incompatibilites Automatically",
			Description = "Balance the look of the new image with other images already using this palette."
		}, new VisualOption
		{
			Option = "Greedy",
			Index = 1,
			ShortDescription = $"Break {dependentPageCount - 1} other sprite" + ((dependentPageCount > 2) ? "s" : string.Empty),
			Description = "Ignore other images that use this palette. They'll probably look broken and that's ok."
		}, new VisualOption
		{
			Option = "Cautious",
			Index = 2,
			ShortDescription = "Don't change palette",
			Description = "Match the new image to the existing palette as closely as possible."
		});
		usablePalettePages = (from index in palDetails.Count.Range()
			where palDetails[index].IsSet
			select index).ToList();
		return (ImportType)result;
	}

	private Point ImportSinglePageSpriteAndPalette(IFileSystem fileSystem, int[,] pixels, IReadOnlyList<short> palette, ISpriteRun spriteRun, IPaletteRun paletteRun, ImportType importType, bool allowSpriteEdits = true)
	{
		Point result = new Point(spriteRun.SpriteFormat.TileWidth * 8, spriteRun.SpriteFormat.TileHeight * 8);
		IReadOnlyList<ISpriteRun> dependentSprites = ExcludeOwnFrames(spriteRun, paletteRun?.FindDependentSprites(model) ?? new List<ISpriteRun>());
		if (dependentSprites.Count == 0 || (dependentSprites.Count == 1 && dependentSprites[0].Start == spriteRun.Start && (spriteRun.Pages == 1 || spriteRun.Pages == paletteRun.Pages)) || (dependentSprites.Count == 1 && dependentSprites[0] is ITilesetRun && spriteRun is ITilemapRun))
		{
			WriteSpriteAndPalette(spriteRun, paletteRun, pixels, palette, paletteRun?.Pages.Range().ToList());
			LoadSprite();
			LoadPalette();
			return result;
		}
		int dependentPageCount = dependentSprites.Sum((ISpriteRun s) => s.Pages);
		if (paletteRun.Pages > 1)
		{
			dependentPageCount = dependentSprites.Count;
		}
		string imageType = "images";
		if (dependentSprites.Any((ISpriteRun ds) => ds is ITilesetRun))
		{
			imageType = "tilesets";
		}
		ImportType choice = GetImportType(fileSystem, dependentPageCount, dependentSprites, imageType, paletteRun, importType, out IReadOnlyList<int> usablePalPages);
		if (choice != ImportType.Greedy)
		{
			short[] image = Unindex(pixels, palette).image;
			ImportSinglePageSpriteAndPalette(fileSystem, image, spriteRun, paletteRun, choice, allowSpriteEdits);
		}
		else
		{
			result = WriteSpriteAndPalette(spriteRun, paletteRun, pixels, palette, usablePalPages, !allowSpriteEdits);
			LoadSprite();
			LoadPalette();
		}
		return result;
	}

	private Point ImportSinglePageSpriteAndPalette(IFileSystem fileSystem, short[] image, ISpriteRun spriteRun, IPaletteRun paletteRun, ImportType importType, bool allowSpriteEdits = true)
	{
		Point result = new Point(spriteRun.SpriteFormat.TileWidth * 8, spriteRun.SpriteFormat.TileHeight * 8);
		IReadOnlyList<ISpriteRun> dependentSprites = ExcludeOwnFrames(spriteRun, paletteRun?.FindDependentSprites(model) ?? new List<ISpriteRun>());
		if (dependentSprites.Count == 0 || (dependentSprites.Count == 1 && dependentSprites[0].Start == spriteRun.Start && (spriteRun.Pages == 1 || spriteRun.Pages == paletteRun.Pages)) || (dependentSprites.Count == 1 && dependentSprites[0] is ITilesetRun && spriteRun is ITilemapRun))
		{
			WriteSpriteAndPalette(spriteRun, paletteRun, image, paletteRun?.Pages.Range().ToList());
			LoadSprite();
			LoadPalette();
			return result;
		}
		int dependentPageCount = dependentSprites.Sum((ISpriteRun s) => s.Pages);
		if (paletteRun.Pages > 1)
		{
			dependentPageCount = dependentSprites.Count;
		}
		string imageType = "images";
		if (dependentSprites.Any((ISpriteRun ds) => ds is ITilesetRun))
		{
			imageType = "tilesets";
		}
		IReadOnlyList<int> usablePalPages;
		switch (GetImportType(fileSystem, dependentPageCount, dependentSprites, imageType, paletteRun, importType, out usablePalPages))
		{
		case ImportType.Smart:
		{
			List<ISpriteRun> otherSprites = dependentSprites.Except(spriteRun).ToList();
			WriteSpriteAndBalancePalette(spriteRun, paletteRun, otherSprites, image, usablePalPages);
			break;
		}
		case ImportType.Greedy:
			result = WriteSpriteAndPalette(spriteRun, paletteRun, image, usablePalPages, !allowSpriteEdits);
			break;
		case ImportType.Cautious:
			WriteSpriteWithoutPalette(spriteRun, paletteRun, image, usablePalPages);
			break;
		}
		LoadSprite();
		LoadPalette();
		return result;
	}

	private void ImportWideSpriteAndPalette(IFileSystem fileSystem, short[] image, ISpriteRun spriteRun, IPaletteRun paletteRun, ImportType importType)
	{
		short[][] imageForPage = new short[spritePages][];
		for (int i = 0; i < spritePages; i++)
		{
			imageForPage[i] = new short[PixelWidth * PixelHeight];
			for (int y = 0; y < PixelHeight; y++)
			{
				int yStart = y * PixelWidth;
				Array.Copy(image, i * PixelWidth + yStart * spritePages, imageForPage[i], yStart, PixelWidth);
			}
		}
		IReadOnlyList<ISpriteRun> dependentSprites = ExcludeOwnFrames(spriteRun, paletteRun?.FindDependentSprites(model) ?? new List<ISpriteRun>());
		if (dependentSprites.Count == 0 || (dependentSprites.Count == 1 && dependentSprites[0].Start == spriteRun.Start) || (dependentSprites.Count == 1 && dependentSprites[0] is ITilesetRun && spriteRun is ITilemapRun))
		{
			WriteSpritesAndPalette(spriteRun, paletteRun, imageForPage, paletteRun?.Pages.Range().ToList());
			LoadSprite();
			LoadPalette();
			return;
		}
		int dependentPageCount = dependentSprites.Sum((ISpriteRun s) => s.Pages);
		if (paletteRun.Pages > 1)
		{
			dependentPageCount = dependentSprites.Count;
		}
		string imageType = "images";
		if (dependentSprites.Any((ISpriteRun ds) => ds is ITilesetRun))
		{
			imageType = "tilesets";
		}
		IReadOnlyList<int> usablePalPages;
		switch (GetImportType(fileSystem, dependentPageCount, dependentSprites, imageType, paletteRun, importType, out usablePalPages))
		{
		case ImportType.Smart:
		{
			List<ISpriteRun> otherSprites = dependentSprites.Except(spriteRun).ToList();
			WriteSpritesAndBalancePalette(spriteRun, paletteRun, otherSprites, imageForPage, usablePalPages);
			break;
		}
		case ImportType.Greedy:
			WriteSpritesAndPalette(spriteRun, paletteRun, imageForPage, usablePalPages);
			break;
		case ImportType.Cautious:
			WriteSpritesWithoutPalette(spriteRun, paletteRun, imageForPage, usablePalPages);
			break;
		}
		LoadSprite();
		LoadPalette();
	}

	private void ImportTallSpriteAndPalette(IFileSystem fileSystem, short[] image, ISpriteRun spriteRun, IPaletteRun paletteRun, ImportType importType)
	{
		short[][] imageForPage = new short[spritePages][];
		for (int i = 0; i < spritePages; i++)
		{
			imageForPage[i] = new short[PixelWidth * PixelHeight];
			Array.Copy(image, i * PixelWidth * PixelHeight, imageForPage[i], 0, PixelWidth * PixelHeight);
		}
		IReadOnlyList<ISpriteRun> dependentSprites = ExcludeOwnFrames(spriteRun, paletteRun?.FindDependentSprites(model) ?? new List<ISpriteRun>());
		if (dependentSprites.Count == 0 || (dependentSprites.Count == 1 && dependentSprites[0].Start == spriteRun.Start) || (dependentSprites.Count == 1 && dependentSprites[0] is ITilesetRun && spriteRun is ITilemapRun))
		{
			WriteSpritesAndPalette(spriteRun, paletteRun, imageForPage, paletteRun?.Pages.Range().ToList());
			LoadSprite();
			LoadPalette();
			return;
		}
		int dependentPageCount = dependentSprites.Sum((ISpriteRun s) => s.Pages);
		if (paletteRun.Pages > 1)
		{
			dependentPageCount = dependentSprites.Count;
		}
		string imageType = "images";
		if (dependentSprites.Any((ISpriteRun ds) => ds is ITilesetRun))
		{
			imageType = "tilesets";
		}
		IReadOnlyList<int> usablePalPages;
		switch (GetImportType(fileSystem, dependentPageCount, dependentSprites, imageType, paletteRun, importType, out usablePalPages))
		{
		case ImportType.Smart:
		{
			List<ISpriteRun> otherSprites = dependentSprites.Except(spriteRun).ToList();
			WriteSpritesAndBalancePalette(spriteRun, paletteRun, otherSprites, imageForPage, usablePalPages);
			break;
		}
		case ImportType.Greedy:
			WriteSpritesAndPalette(spriteRun, paletteRun, imageForPage, usablePalPages);
			break;
		case ImportType.Cautious:
			WriteSpritesWithoutPalette(spriteRun, paletteRun, imageForPage, usablePalPages);
			break;
		}
		LoadSprite();
		LoadPalette();
	}

	private bool TryValidate(int[,] pixels, IReadOnlyList<short> palette, out ISpriteRun spriteRun, out IPaletteRun paletteRun)
	{
		if (!TryValidate(out spriteRun, out paletteRun))
		{
			return false;
		}
		if (pixels != null)
		{
			return palette != null;
		}
		return false;
	}

	private bool TryValidate(short[] image, out ISpriteRun spriteRun, out IPaletteRun paletteRun)
	{
		if (!TryValidate(out spriteRun, out paletteRun))
		{
			return false;
		}
		return image != null;
	}

	private bool TryValidate(out ISpriteRun spriteRun, out IPaletteRun paletteRun)
	{
		spriteRun = model.GetNextRun(spriteAddress) as ISpriteRun;
		paletteRun = model.GetNextRun(paletteAddress) as IPaletteRun;
		if (spriteRun.SpriteFormat.BitsPerPixel < 4)
		{
			paletteRun = null;
		}
		if (spriteRun == null)
		{
			viewPort.RaiseError("The sprite address is not valid!");
			return false;
		}
		if (!spriteRun.SpriteFormat.BitsPerPixel.IsAny(1, 2) && paletteRun == null)
		{
			viewPort.RaiseError("The palette address is not valid!");
			return false;
		}
		if (!spriteRun.SupportsImport)
		{
			viewPort.RaiseError("This format does not support importing.");
			return false;
		}
		return true;
	}

	private void WriteSpritesAndPalette(ISpriteRun spriteRun, IPaletteRun paletteRun, short[][] images, IReadOnlyList<int> usablePalPages)
	{
		short[][][] tiles = images.Select((short[] image) => Tilize(image, PixelWidth)).ToArray();
		short[][] allTiles = tiles.SelectMany((short[][] tilesForImage) => tilesForImage).ToArray();
		int expectedPalettePages = usablePalPages?.Count ?? 1;
		if (expectedPalettePages == 0 && paletteRun != null)
		{
			viewPort.RaiseError("You must select at least one palette.");
			return;
		}
		IReadOnlyList<short>[] palettes = paletteRun?.Pages.Range().Select((int page2) => paletteRun.GetPalette(model, page2)).ToArray();
		if (palettes != null && usablePalPages.All((int upp) => palettes.Length > upp))
		{
			IReadOnlyList<short>[] newPalettes = usablePalPages.Select((int num) => palettes[num]).ToArray();
			newPalettes = DiscoverPalettes(allTiles.ToArray(), paletteRun?.PaletteFormat.Bits ?? 1, expectedPalettePages, newPalettes);
			for (int i = 0; i < usablePalPages.Count; i++)
			{
				palettes[usablePalPages[i]] = newPalettes[i];
			}
		}
		bool palettePerSprite = false;
		if (spriteRun.Pages == expectedPalettePages)
		{
			palettePerSprite = true;
		}
		ISpriteRun newSprite = spriteRun;
		for (int page = 0; page < images.Length; page++)
		{
			int[][,] indexedTiles = new int[tiles[page].Length][,];
			for (int i2 = 0; i2 < indexedTiles.Length; i2++)
			{
				indexedTiles[i2] = Index(tiles[page][i2], palettes, usablePalPages, spriteRun.SpriteFormat.BitsPerPixel, paletteRun?.PaletteFormat.InitialBlankPages ?? 0, palPage, palettePerSprite);
			}
			int[,] sprite = Detilize(indexedTiles, spriteRun.SpriteFormat.TileWidth);
			newSprite = newSprite.SetPixels(model, viewPort.CurrentChange, page, sprite);
			if (newSprite is ITilemapRun tilemap && model.GetNextRun(tilemap.FindMatchingTileset(model)) is ITilesetRun tileset && model.ReadMultiByteValue(tileset.Start + 1, 3) / (tileset.SpriteFormat.BitsPerPixel * 8) == 1024)
			{
				viewPort.RaiseError("Maxed out number of available tiles. Simplify your image.");
			}
		}
		IPaletteRun newPalette = paletteRun;
		if (newPalette != null)
		{
			if (palettes.Length == paletteRun.Pages)
			{
				for (int i3 = 0; i3 < palettes.Length; i3++)
				{
					newPalette = newPalette.SetPalette(model, viewPort.CurrentChange, i3, palettes[i3]);
				}
			}
			else
			{
				newPalette = newPalette.SetPalette(model, viewPort.CurrentChange, palPage, palettes[0]);
			}
		}
		ExplainMoves(spriteRun, newSprite, paletteRun, newPalette);
	}

	private void WriteSpritesAndBalancePalette(ISpriteRun spriteRun, IPaletteRun paletteRun, List<ISpriteRun> otherSprites, short[][] images, IReadOnlyList<int> usablePalPages)
	{
		short[][][] tiles = images.Select((short[] image) => Tilize(image, PixelWidth)).ToArray();
		short[][] allTiles = tiles.SelectMany((short[][] tilesForImage) => tilesForImage).ToArray();
		if (usablePalPages.Count == 0)
		{
			viewPort.RaiseError("You must select at least one palette.");
			return;
		}
		IReadOnlyList<short>[] palettes = (from page5 in paletteRun.Pages.Range()
			select paletteRun.GetPalette(model, page5)).ToArray();
		if (spriteRun.Pages != paletteRun.Pages && EveryTileFitsAPalette(allTiles, palettes, usablePalPages, spriteRun.SpriteFormat.BitsPerPixel))
		{
			WriteSpritesWithoutPalette(spriteRun, paletteRun, images, usablePalPages);
			return;
		}
		int initialBlankPages = paletteRun.PaletteFormat.InitialBlankPages;
		int bits = paletteRun.PaletteFormat.Bits;
		List<WeightedPalette> weightedPalettes = palettes.Select((IReadOnlyList<short> p) => new WeightedPalette(p, p.Count)).ToList();
		double cost;
		foreach (ISpriteRun spriteSet in otherSprites)
		{
			IReadOnlyList<ISpriteRun> spritesToWeigh = new List<ISpriteRun> { spriteSet };
			if (spriteSet is ITilesetRun tileset)
			{
				spritesToWeigh = tileset.FindDependentTilemaps(model);
			}
			foreach (ISpriteRun sprite in spritesToWeigh)
			{
				if (sprite.Pages == paletteRun.Pages)
				{
					weightedPalettes[0] = weightedPalettes[0].Merge(WeightedPalette.Weigh(sprite.GetPixels(model, palPage, -1), palettes[0], palettes[0].Count), out cost);
					continue;
				}
				for (int page = 0; page < sprite.Pages; page++)
				{
					IReadOnlyList<WeightedPalette> newWeights = WeightedPalette.Weigh(sprite.GetPixels(model, page, -1), palettes, bits, initialBlankPages);
					for (int j = 0; j < weightedPalettes.Count; j++)
					{
						weightedPalettes[j] = weightedPalettes[j].Merge(newWeights[j], out cost);
					}
				}
			}
		}
		if (spriteRun.Pages != paletteRun.Pages)
		{
			for (int page2 = 0; page2 < spriteRun.Pages; page2++)
			{
				if (page2 != spritePage)
				{
					IReadOnlyList<WeightedPalette> newWeights2 = WeightedPalette.Weigh(spriteRun.GetPixels(model, page2, -1), palettes, bits, initialBlankPages);
					for (int j2 = 0; j2 < weightedPalettes.Count; j2++)
					{
						weightedPalettes[j2] = weightedPalettes[j2].Merge(newWeights2[j2], out cost);
					}
				}
			}
		}
		_ = paletteRun.Pages;
		bool palettePerSprite = false;
		if (spriteRun.Pages == paletteRun.Pages)
		{
			palettePerSprite = true;
		}
		IReadOnlyList<short>[] newPalettes = new IReadOnlyList<short>[palettes.Length];
		IReadOnlyList<short>[] tempPalettes = usablePalPages.Select((int num) => palettes[num]).ToArray();
		tempPalettes = DiscoverPalettes(allTiles, bits, palettes.Length, tempPalettes);
		for (int i = 0; i < palettes.Length; i++)
		{
			if (i.IsAny(usablePalPages.ToArray()))
			{
				newPalettes[i] = tempPalettes[usablePalPages.IndexOf(i)];
			}
			else
			{
				newPalettes[i] = palettes[i];
			}
		}
		int[][,] allIndexedTiles = new int[allTiles.Length][,];
		for (int i2 = 0; i2 < allIndexedTiles.Length; i2++)
		{
			allIndexedTiles[i2] = Index(allTiles[i2], newPalettes, usablePalPages, spriteRun.SpriteFormat.BitsPerPixel, initialBlankPages, palPage, palettePerSprite);
		}
		int[,] spriteData = Detilize(allIndexedTiles, spriteRun.SpriteFormat.TileWidth);
		IReadOnlyList<WeightedPalette> newWeightedPalettes = WeightedPalette.Weigh(spriteData, newPalettes, bits, initialBlankPages);
		weightedPalettes = WeightedPalette.MergeLists(weightedPalettes, newWeightedPalettes).ToList();
		newPalettes = weightedPalettes.Select((WeightedPalette wp) => wp.Palette).ToArray();
		bool otherSpritesMoved = false;
		foreach (ISpriteRun spriteSet2 in otherSprites)
		{
			IReadOnlyList<ISpriteRun> spritesToWeigh2 = new List<ISpriteRun> { spriteSet2 };
			if (spriteSet2 is ITilesetRun tileset2)
			{
				spritesToWeigh2 = tileset2.FindDependentTilemaps(model);
			}
			foreach (ISpriteRun sprite2 in spritesToWeigh2)
			{
				if (sprite2 != spriteRun && WeightedPalette.Update(model, viewPort.CurrentChange, sprite2, palettes, newPalettes, initialBlankPages).Start != sprite2.Start)
				{
					otherSpritesMoved = true;
				}
			}
		}
		int spritePages = spriteRun.Pages;
		ISpriteRun currentSpriteRun = spriteRun;
		if (spritePages != paletteRun.Pages)
		{
			for (int page3 = 0; page3 < spritePages; page3++)
			{
				if (page3 != spritePage)
				{
					currentSpriteRun = WeightedPalette.Update(model, viewPort.CurrentChange, currentSpriteRun, palettes, newPalettes, initialBlankPages, page3);
				}
			}
		}
		for (int page4 = 0; page4 < images.Length; page4++)
		{
			int[][,] indexedTiles = new int[tiles[page4].Length][,];
			for (int i3 = 0; i3 < indexedTiles.Length; i3++)
			{
				indexedTiles[i3] = Index(tiles[page4][i3], newPalettes, usablePalPages, spriteRun.SpriteFormat.BitsPerPixel, initialBlankPages, palPage, palettePerSprite);
			}
			spriteData = Detilize(indexedTiles, spriteRun.SpriteFormat.TileWidth);
			currentSpriteRun = currentSpriteRun.SetPixels(model, viewPort.CurrentChange, page4, spriteData);
		}
		IPaletteRun newPalette = paletteRun;
		if (palettes.Length == paletteRun.Pages)
		{
			for (int i4 = 0; i4 < palettes.Length; i4++)
			{
				newPalette = newPalette.SetPalette(model, viewPort.CurrentChange, i4, newPalettes[i4]);
			}
		}
		else
		{
			newPalette = newPalette.SetPalette(model, viewPort.CurrentChange, palPage, palettes[0]);
		}
		if (otherSpritesMoved)
		{
			viewPort.RaiseMessage("Other sprites using this palette were moved. Pointers have been updated.");
		}
		ExplainMoves(spriteRun, currentSpriteRun, paletteRun, newPalette);
	}

	private void WriteSpritesWithoutPalette(ISpriteRun spriteRun, IPaletteRun paletteRun, short[][] images, IReadOnlyList<int> usablePalPages)
	{
		if (usablePalPages.Count == 0 && paletteRun != null)
		{
			viewPort.RaiseError("You must select at least one palette.");
			return;
		}
		short[][][] tiles = images.Select((short[] image) => Tilize(image, PixelWidth)).ToArray();
		IReadOnlyList<short>[] palettes;
		if (spriteRun.Pages == paletteRun.Pages)
		{
			palettes = new IReadOnlyList<short>[1] { paletteRun.GetPalette(model, palPage) };
		}
		else
		{
			palettes = new IReadOnlyList<short>[paletteRun.Pages];
			for (int i = 0; i < palettes.Length; i++)
			{
				palettes[i] = paletteRun.GetPalette(model, i);
			}
		}
		ISpriteRun newSprite = spriteRun;
		for (int page = 0; page < images.Length; page++)
		{
			int[][,] indexedTiles = new int[tiles[page].Length][,];
			for (int i2 = 0; i2 < indexedTiles.Length; i2++)
			{
				indexedTiles[i2] = Index(tiles[page][i2], palettes, usablePalPages, spriteRun.SpriteFormat.BitsPerPixel, paletteRun.PaletteFormat.InitialBlankPages, palPage);
			}
			int[,] sprite = Detilize(indexedTiles, spriteRun.SpriteFormat.TileWidth);
			newSprite = newSprite.SetPixels(model, viewPort.CurrentChange, page, sprite);
		}
		ExplainMoves(spriteRun, newSprite, paletteRun, paletteRun);
	}

	private Point WriteSpriteAndPalette(ISpriteRun spriteRun, IPaletteRun paletteRun, int[,] pixels, IReadOnlyList<short> palette, IReadOnlyList<int> usablePalPages, bool noSpriteEdits = false)
	{
		if (noSpriteEdits || spriteRun is ITilemapRun || paletteRun == null || paletteRun.Pages != 1)
		{
			short[] image = Unindex(pixels, palette).image;
			return WriteSpriteAndPalette(spriteRun, paletteRun, image, usablePalPages, noSpriteEdits);
		}
		ISpriteRun newSprite = spriteRun.SetPixels(model, viewPort.CurrentChange, spritePage, pixels);
		IPaletteRun newPalette = paletteRun.SetPalette(model, viewPort.CurrentChange, 0, palette);
		ExplainMoves(spriteRun, newSprite, paletteRun, newPalette);
		if (spriteRun.Start != newSprite.Start)
		{
			spriteAddress = newSprite.Start;
			NotifyPropertyChanged("SpriteAddress");
		}
		if (newPalette != null && paletteRun.Start != newPalette.Start)
		{
			paletteAddress = newPalette.Start;
			NotifyPropertyChanged("PaletteAddress");
		}
		return new Point(PixelWidth, PixelHeight);
	}

	private Point WriteSpriteAndPalette(ISpriteRun spriteRun, IPaletteRun paletteRun, short[] image, IReadOnlyList<int> usablePalPages, bool noSpriteEdits = false)
	{
		short[][] tiles = Tilize(image, PixelWidth);
		int expectedPalettePages = paletteRun?.Pages ?? 1;
		bool palettePerSprite = false;
		if (spriteRun.Pages == expectedPalettePages && expectedPalettePages > 1)
		{
			palettePerSprite = true;
			expectedPalettePages = 1;
		}
		if (expectedPalettePages == 0 && paletteRun != null)
		{
			viewPort.RaiseError("You must select at least one palette.");
			return new Point(PixelWidth, PixelHeight);
		}
		IReadOnlyList<short>[] palettes = paletteRun?.Pages.Range().Select((int page) => paletteRun.GetPalette(model, page)).ToArray();
		if (palettes != null)
		{
			IReadOnlyList<short>[] newPalettes = usablePalPages.Select((int num) => palettes[num]).ToArray();
			List<short> allColors = palettes.SelectMany((IReadOnlyList<short> p) => p).ToList();
			if (spriteRun.SpriteFormat.BitsPerPixel != 8 || paletteRun.PaletteFormat.Bits != 4 || usablePalPages.Count != palettes.Length || !Enumerable.All(image, allColors.Contains))
			{
				newPalettes = DiscoverPalettes(tiles, spriteRun.SpriteFormat.BitsPerPixel, usablePalPages.Count, newPalettes);
				for (int i = 0; i < usablePalPages.Count; i++)
				{
					palettes[usablePalPages[i]] = newPalettes[i];
				}
			}
		}
		bool needWriteSpriteData = true;
		IReadOnlyList<short>[] matchPalettes = palettes;
		int matchingPage = 0;
		if (spriteRun.Pages == 1 && palettes != null && palettes.Length > 1)
		{
			matchPalettes = palettes.Take(1).ToArray();
		}
		bool reorderAllowed = matchPalettes == palettes || usablePalPages.Contains(matchingPage);
		int[,] currentPixels = spriteRun.GetPixels(model, spritePage, -1);
		if (matchPalettes != palettes && !UsesOnlyFirstPalettePage(currentPixels, paletteRun?.PaletteFormat.InitialBlankPages ?? 0))
		{
			reorderAllowed = false;
		}
		Point problemPixel = (reorderAllowed ? TryReorderPalettesFromMatchingSprite(matchPalettes, image, currentPixels) : new Point(-1, -1));
		if (problemPixel.X == PixelWidth && problemPixel.Y == PixelHeight)
		{
			needWriteSpriteData = false;
			if (matchPalettes != palettes)
			{
				palettes[matchingPage] = matchPalettes[0];
			}
		}
		else if (noSpriteEdits)
		{
			return problemPixel;
		}
		int[][,] indexedTiles = new int[tiles.Length][,];
		for (int i2 = 0; i2 < indexedTiles.Length; i2++)
		{
			indexedTiles[i2] = Index(tiles[i2], palettes, usablePalPages, spriteRun.SpriteFormat.BitsPerPixel, paletteRun?.PaletteFormat.InitialBlankPages ?? 0, palPage, palettePerSprite);
		}
		int[,] sprite = Detilize(indexedTiles, spriteRun.SpriteFormat.TileWidth);
		ISpriteRun newSprite = (needWriteSpriteData ? spriteRun.SetPixels(model, viewPort.CurrentChange, spritePage, sprite) : spriteRun);
		if (newSprite is ITilemapRun tilemap && model.GetNextRun(tilemap.FindMatchingTileset(model)) is ITilesetRun tileset && model.ReadMultiByteValue(tileset.Start + 1, 3) / (tileset.SpriteFormat.BitsPerPixel * 8) == 1024)
		{
			viewPort.RaiseError("Maxed out number of available tiles. Simplify your image.");
		}
		IPaletteRun newPalette = paletteRun;
		if (newPalette != null)
		{
			if (palettes.Length == paletteRun.Pages)
			{
				for (int i3 = 0; i3 < palettes.Length; i3++)
				{
					newPalette = newPalette.SetPalette(model, viewPort.CurrentChange, i3, palettes[i3]);
				}
			}
			else
			{
				newPalette = newPalette.SetPalette(model, viewPort.CurrentChange, palPage, palettes[0]);
			}
		}
		ExplainMoves(spriteRun, newSprite, paletteRun, newPalette);
		if (spriteRun.Start != newSprite.Start)
		{
			spriteAddress = newSprite.Start;
			NotifyPropertyChanged("SpriteAddress");
		}
		if (newPalette != null && paletteRun.Start != newPalette.Start)
		{
			paletteAddress = newPalette.Start;
			NotifyPropertyChanged("PaletteAddress");
		}
		return new Point(PixelWidth, PixelHeight);
	}

	private void WriteSpriteWithoutPalette(ISpriteRun spriteRun, IPaletteRun paletteRun, short[] image, IReadOnlyList<int> usablePalPages)
	{
		if (usablePalPages.Count == 0 && paletteRun != null)
		{
			viewPort.RaiseError("You must select at least one palette.");
			return;
		}
		short[][] tiles = Tilize(image, PixelWidth);
		IReadOnlyList<short>[] palettes;
		if (spriteRun.Pages == paletteRun.Pages)
		{
			palettes = new IReadOnlyList<short>[1] { paletteRun.GetPalette(model, palPage) };
		}
		else
		{
			palettes = new IReadOnlyList<short>[paletteRun.Pages];
			for (int i = 0; i < palettes.Length; i++)
			{
				palettes[i] = paletteRun.GetPalette(model, i);
			}
		}
		int[][,] indexedTiles = new int[tiles.Length][,];
		for (int j = 0; j < indexedTiles.Length; j++)
		{
			indexedTiles[j] = Index(tiles[j], palettes, usablePalPages, spriteRun.SpriteFormat.BitsPerPixel, paletteRun.PaletteFormat.InitialBlankPages, palPage);
		}
		int[,] sprite = Detilize(indexedTiles, spriteRun.SpriteFormat.TileWidth);
		ISpriteRun newSprite = spriteRun.SetPixels(model, viewPort.CurrentChange, spritePage, sprite);
		ExplainMoves(spriteRun, newSprite, paletteRun, paletteRun);
	}

	private void WriteSpriteAndBalancePalette(ISpriteRun spriteRun, IPaletteRun paletteRun, IList<ISpriteRun> otherSprites, short[] image, IReadOnlyList<int> usablePalPages)
	{
		if (usablePalPages.Count == 0)
		{
			viewPort.RaiseError("You must select at least one palette.");
			return;
		}
		short[][] tiles = Tilize(image, PixelWidth);
		IReadOnlyList<short>[] palettes = (from page4 in paletteRun.Pages.Range()
			select paletteRun.GetPalette(model, page4)).ToArray();
		if (spriteRun.Pages == paletteRun.Pages)
		{
			palettes = new IReadOnlyList<short>[1] { palettes[palPage] };
			usablePalPages = new List<int> { 0 };
		}
		if (EveryTileFitsAPalette(tiles, palettes, usablePalPages, spriteRun.SpriteFormat.BitsPerPixel))
		{
			WriteSpriteWithoutPalette(spriteRun, paletteRun, image, usablePalPages);
			return;
		}
		int initialBlankPages = paletteRun.PaletteFormat.InitialBlankPages;
		int bits = paletteRun.PaletteFormat.Bits;
		List<WeightedPalette> weightedPalettes = palettes.Select((IReadOnlyList<short> p) => new WeightedPalette(p, p.Count)).ToList();
		double cost;
		foreach (ISpriteRun spriteSet in otherSprites)
		{
			IReadOnlyList<ISpriteRun> spritesToWeigh = new List<ISpriteRun> { spriteSet };
			if (spriteSet is ITilesetRun tileset)
			{
				spritesToWeigh = tileset.FindDependentTilemaps(model);
			}
			foreach (ISpriteRun sprite in spritesToWeigh)
			{
				if (sprite.Pages == paletteRun.Pages)
				{
					weightedPalettes[0] = weightedPalettes[0].Merge(WeightedPalette.Weigh(sprite.GetPixels(model, palPage, -1), palettes[0], palettes[0].Count), out cost);
					continue;
				}
				for (int page = 0; page < sprite.Pages; page++)
				{
					IReadOnlyList<WeightedPalette> newWeights = WeightedPalette.Weigh(sprite.GetPixels(model, page, -1), palettes, bits, initialBlankPages);
					for (int j = 0; j < weightedPalettes.Count; j++)
					{
						weightedPalettes[j] = weightedPalettes[j].Merge(newWeights[j], out cost);
					}
				}
			}
		}
		if (spriteRun.Pages != paletteRun.Pages)
		{
			for (int page2 = 0; page2 < spriteRun.Pages; page2++)
			{
				if (page2 != spritePage)
				{
					IReadOnlyList<WeightedPalette> newWeights2 = WeightedPalette.Weigh(spriteRun.GetPixels(model, page2, -1), palettes, bits, initialBlankPages);
					for (int j2 = 0; j2 < weightedPalettes.Count; j2++)
					{
						weightedPalettes[j2] = weightedPalettes[j2].Merge(newWeights2[j2], out cost);
					}
				}
			}
		}
		_ = paletteRun.Pages;
		_ = spriteRun.Pages;
		_ = paletteRun.Pages;
		IReadOnlyList<short>[] newPalettes = new IReadOnlyList<short>[palettes.Length];
		IReadOnlyList<short>[] tempPalettes = usablePalPages.Select((int num) => palettes[num]).ToArray();
		tempPalettes = DiscoverPalettes(tiles, bits, palettes.Length, tempPalettes);
		for (int i = 0; i < palettes.Length; i++)
		{
			if (i.IsAny(usablePalPages.ToArray()))
			{
				newPalettes[i] = tempPalettes[usablePalPages.IndexOf(i)];
			}
			else
			{
				newPalettes[i] = palettes[i];
			}
		}
		TryReorderPalettesFromMatchingSprite(newPalettes, image, spriteRun.GetPixels(model, spritePage, -1));
		int[][,] indexedTiles = new int[tiles.Length][,];
		for (int i2 = 0; i2 < indexedTiles.Length; i2++)
		{
			indexedTiles[i2] = Index(tiles[i2], newPalettes, usablePalPages, spriteRun.SpriteFormat.BitsPerPixel, initialBlankPages, palPage);
		}
		int[,] spriteData = Detilize(indexedTiles, spriteRun.SpriteFormat.TileWidth);
		IReadOnlyList<WeightedPalette> newWeightedPalettes = WeightedPalette.Weigh(spriteData, newPalettes, bits, initialBlankPages);
		weightedPalettes = WeightedPalette.MergeLists(weightedPalettes, newWeightedPalettes).ToList();
		newPalettes = weightedPalettes.Select((WeightedPalette wp) => wp.Palette).ToArray();
		bool otherSpritesMoved = false;
		foreach (ISpriteRun spriteSet2 in otherSprites)
		{
			IReadOnlyList<ISpriteRun> spritesToWeigh2 = new List<ISpriteRun> { spriteSet2 };
			if (spriteSet2 is ITilesetRun tileset2)
			{
				spritesToWeigh2 = tileset2.FindDependentTilemaps(model);
			}
			foreach (ISpriteRun sprite2 in spritesToWeigh2)
			{
				if (sprite2 == spriteRun)
				{
					continue;
				}
				if (sprite2.Pages == paletteRun.Pages)
				{
					if (WeightedPalette.Update(model, viewPort.CurrentChange, sprite2, palettes, newPalettes, initialBlankPages, palPage).Start != sprite2.Start)
					{
						otherSpritesMoved = true;
					}
				}
				else if (WeightedPalette.Update(model, viewPort.CurrentChange, sprite2, palettes, newPalettes, initialBlankPages).Start != sprite2.Start)
				{
					otherSpritesMoved = true;
				}
			}
		}
		ISpriteRun currentSpriteRun = spriteRun;
		if (spriteRun.Pages != paletteRun.Pages)
		{
			for (int page3 = 0; page3 < currentSpriteRun.Pages; page3++)
			{
				if (page3 != spritePage)
				{
					currentSpriteRun = WeightedPalette.Update(model, viewPort.CurrentChange, currentSpriteRun, palettes, newPalettes, initialBlankPages, page3);
				}
			}
		}
		for (int i3 = 0; i3 < indexedTiles.Length; i3++)
		{
			indexedTiles[i3] = Index(tiles[i3], newPalettes, usablePalPages, spriteRun.SpriteFormat.BitsPerPixel, initialBlankPages, palPage);
		}
		spriteData = Detilize(indexedTiles, spriteRun.SpriteFormat.TileWidth);
		currentSpriteRun = currentSpriteRun.SetPixels(model, viewPort.CurrentChange, spritePage, spriteData);
		IPaletteRun newPalette = paletteRun;
		if (palettes.Length == paletteRun.Pages)
		{
			for (int i4 = 0; i4 < palettes.Length; i4++)
			{
				newPalette = newPalette.SetPalette(model, viewPort.CurrentChange, i4, newPalettes[i4]);
			}
		}
		else
		{
			newPalette = newPalette.SetPalette(model, viewPort.CurrentChange, palPage, newPalettes[0]);
		}
		if (otherSpritesMoved)
		{
			viewPort.RaiseMessage("Other sprites using this palette were moved. Pointers have been updated.");
		}
		ExplainMoves(spriteRun, currentSpriteRun, paletteRun, newPalette);
	}

	/// <summary>
	/// True if each tile can be drawn with the colors of one of the usable palettes without any difference.
	/// Uses the same choice of palette (and the same combining of the pages of a 256 color sprite) as <see cref="M:HavenSoft.HexManiac.Core.ViewModels.Tools.SpriteTool.Index(System.Int16[],System.Collections.Generic.IReadOnlyList{System.Int16}[],System.Collections.Generic.IReadOnlyList{System.Int32},System.Int32,System.Int32,System.Int32,System.Boolean)" />.
	/// </summary>
	private static bool EveryTileFitsAPalette(short[][] tiles, IReadOnlyList<short>[] palettes, IReadOnlyList<int> usablePalPages, int bitness)
	{
		if (bitness < 4 || palettes == null || palettes.Length == 0 || usablePalPages == null)
		{
			return false;
		}
		if (bitness == 8 && usablePalPages.Count == palettes.Length)
		{
			palettes = new IReadOnlyList<short>[1] { palettes.SelectMany((IReadOnlyList<short> pal) => pal).ToList() };
			usablePalPages = new int[1];
		}
		List<int> usable = usablePalPages.Where((int i) => i >= 0 && i < palettes.Length).Distinct().ToList();
		if (usable.Count == 0)
		{
			return false;
		}
		return Enumerable.All(tiles, (short[] tile) => usable.Any((int i) => WeightedPalette.CostToUse(tile, palettes[i]) == 0.0));
	}

	private static IReadOnlyList<short>[] DiscoverPalettes(short[][] tiles, int bitness, int paletteCount, IReadOnlyList<short>[] existingPalettes)
	{
		switch (bitness)
		{
		case 1:
			return new short[1][] { TileViewModel.CreateDefaultPalette(2) };
		case 2:
			return new short[1][] { TileViewModel.CreateDefaultPalette(4) };
		default:
		{
			int targetColors = Math.Min((int)Math.Pow(2.0, bitness), existingPalettes.Sum((IReadOnlyList<short> pal) => pal.Count));
			bool allTilesFitExistingPalettes = true;
			foreach (short[] tile in tiles)
			{
				if (existingPalettes == null || !existingPalettes.Any((IReadOnlyList<short> pal) => Enumerable.All(tile, pal.Contains)))
				{
					allTilesFitExistingPalettes = false;
					break;
				}
			}
			if (allTilesFitExistingPalettes && paletteCount == existingPalettes.Length)
			{
				return existingPalettes;
			}
			int palettePageCount = paletteCount;
			if (bitness == 8)
			{
				paletteCount = 1;
			}
			WeightedPalette[] palettes = new WeightedPalette[paletteCount];
			for (int i = 0; i < paletteCount; i++)
			{
				palettes[i] = WeightedPalette.Reduce(tiles[i], targetColors);
			}
			for (int i2 = paletteCount; i2 < tiles.Length; i2++)
			{
				WeightedPalette newPalette = WeightedPalette.Reduce(tiles[i2], targetColors);
				var (a, b) = WeightedPalette.CheapestMerge(palettes, newPalette);
				double cost;
				if (b < paletteCount)
				{
					palettes[a] = palettes[a].Merge(palettes[b], out cost);
					palettes[b] = newPalette;
				}
				else
				{
					palettes[a] = palettes[a].Merge(newPalette, out cost);
				}
			}
			if (bitness == 8 && palettePageCount > 1)
			{
				List<IReadOnlyList<short>> result = new List<IReadOnlyList<short>>();
				for (int i3 = 0; i3 < palettePageCount; i3++)
				{
					result.Add(palettes[0].Palette.Skip(16 * i3).Take(16).ToList());
				}
				return result.ToArray();
			}
			return palettes.Select((WeightedPalette p) => p.Palette).ToArray();
		}
		}
	}

	public static int[,] Index(short[] tile, IReadOnlyList<short>[] palettes, IReadOnlyList<int> usablePalPages, int bitness, int initialPageIndex, int palettePage, bool palettePerSprite = false)
	{
		int cheapestIndex = palettePage;
		if (bitness == 8 && (usablePalPages == null || usablePalPages.Count == palettes.Length))
		{
			IReadOnlyList<short>[] array = new List<short>[1] { palettes.SelectMany((IReadOnlyList<short> pal) => pal).ToList() };
			palettes = array;
			usablePalPages = new int[1];
		}
		else if (bitness < 4)
		{
			IReadOnlyList<short>[] array = new short[1][] { TileViewModel.CreateDefaultPalette(bitness * 2) };
			palettes = array;
		}
		double cheapest = ((usablePalPages != null && usablePalPages.Contains(palettePage) && palettes != null && palettes.Length > palettePage) ? WeightedPalette.CostToUse(tile, palettes[palettePage]) : double.PositiveInfinity);
		for (int i = 0; i < palettes.Length; i++)
		{
			if (cheapest == 0.0)
			{
				break;
			}
			if (usablePalPages == null || usablePalPages.Contains(i))
			{
				double cost = WeightedPalette.CostToUse(tile, palettes[i]);
				if (!(cost >= cheapest))
				{
					cheapest = cost;
					cheapestIndex = i;
				}
			}
		}
		int[,] index = WeightedPalette.Index(tile, palettes[cheapestIndex]);
		for (int x = 0; x < index.GetLength(0); x++)
		{
			for (int y = 0; y < index.GetLength(1); y++)
			{
				if ((bitness != 8 || index[x, y] != 0) && !palettePerSprite)
				{
					index[x, y] += initialPageIndex + cheapestIndex << 4;
				}
			}
		}
		return index;
	}

	private void ExplainMoves(ISpriteRun originalSprite, ISpriteRun newSprite, IPaletteRun originalPalette, IPaletteRun newPalette)
	{
		bool spriteMoved = originalSprite.Start != newSprite.Start;
		bool paletteMoved = originalPalette?.Start != newPalette?.Start;
		if (spriteMoved && !paletteMoved)
		{
			viewPort.Goto.Execute(newSprite.Start);
			viewPort.RaiseMessage($"Sprite moved to {newSprite.Start:X6}. Pointers have been updated.");
		}
		else if (paletteMoved && !spriteMoved)
		{
			viewPort.Goto.Execute(newPalette.Start);
			viewPort.RaiseMessage($"Palette moved to {newPalette.Start:X6}. Pointers have been updated.");
		}
		else if (spriteMoved & paletteMoved)
		{
			viewPort.Goto.Execute(newSprite.Start);
			viewPort.RaiseMessage($"Sprite and palette moved to {newSprite.Start:X6} and {newPalette.Start:X6}.");
		}
		else
		{
			viewPort.Refresh();
		}
	}

	public static short[][] Tilize(short[] image, int width)
	{
		int height = image.Length / width;
		if (width % 8 != 0 || height % 8 != 0)
		{
			throw new NotSupportedException("You can only tilize an image if width/height are multiples of 8!");
		}
		int tileWidth = width / 8;
		int tileHeight = height / 8;
		short[][] result = new short[tileWidth * tileHeight][];
		for (int y = 0; y < tileHeight; y++)
		{
			for (int x = 0; x < tileWidth; x++)
			{
				int tileIndex = y * tileWidth + x;
				result[tileIndex] = new short[64];
				for (int yy = 0; yy < 8; yy++)
				{
					for (int xx = 0; xx < 8; xx++)
					{
						int num = y * 8 + yy;
						int xIndex = x * 8 + xx;
						int index = num * width + xIndex;
						result[tileIndex][yy * 8 + xx] = image[index];
					}
				}
			}
		}
		return result;
	}

	public static int[,] Detilize(int[][,] tiles, int tileWidth)
	{
		int tileHeight = tiles.Length / tileWidth;
		int[,] result = new int[tileWidth * 8, tiles.Length / tileWidth * 8];
		for (int y = 0; y < tileHeight; y++)
		{
			int yStart = y * 8;
			for (int x = 0; x < tileWidth; x++)
			{
				int[,] tile = tiles[y * tileWidth + x];
				int xStart = x * 8;
				for (int yy = 0; yy < 8; yy++)
				{
					for (int xx = 0; xx < 8; xx++)
					{
						result[xStart + xx, yStart + yy] = tile[xx, yy];
					}
				}
			}
		}
		return result;
	}

	/// <summary>True if every pixel is an index into the first page of the palette (tiles that are mapped to no palette count as the first page too).</summary>
	private static bool UsesOnlyFirstPalettePage(int[,] pixels, int initialBlankPages)
	{
		int upperBound = pixels.GetUpperBound(0);
		int upperBound2 = pixels.GetUpperBound(1);
		for (int i = pixels.GetLowerBound(0); i <= upperBound; i++)
		{
			for (int j = pixels.GetLowerBound(1); j <= upperBound2; j++)
			{
				int page = pixels[i, j] >> 4;
				if (page != 0 && page != initialBlankPages)
				{
					return false;
				}
			}
		}
		return true;
	}

	/// <summary>
	/// Given a set of indexed pixels and a new image,
	/// Edit a palette to be equal to the colors needed to map
	/// the indexed pixels into the new image.
	/// Note that if the image doesn't fit the indexed pixels, this method will return the pixels that caused the failure.
	/// This method will return (-1, -1) if some other issue is encountered, and return (width, height) if everything worked.
	/// </summary>
	public static Point TryReorderPalettesFromMatchingSprite(IReadOnlyList<short>[] palettes, short[] image, int[,] pixels)
	{
		if (palettes == null || palettes.Length != 1)
		{
			return new Point(-1, -1);
		}
		if (palettes[0].Count > 16)
		{
			return new Point(-1, -1);
		}
		short[] newPalette = new short[16];
		for (int i = 0; i < newPalette.Length; i++)
		{
			newPalette[i] = -1;
		}
		int width = pixels.GetLength(0);
		int height = pixels.GetLength(1);
		for (int x = 0; x < width; x++)
		{
			for (int y = 0; y < height; y++)
			{
				short currentColor = image[y * width + x];
				int currentIndex = pixels[x, y] % newPalette.Length;
				if (newPalette[currentIndex] == -1)
				{
					newPalette[currentIndex] = currentColor;
				}
				if (newPalette[currentIndex] != currentColor)
				{
					return new Point(x, y);
				}
			}
		}
		for (int j = 0; j < newPalette.Length; j++)
		{
			if (newPalette[j] == -1)
			{
				newPalette[j] = 0;
			}
		}
		palettes[0] = newPalette;
		return new Point(width, height);
	}

	public void ExportSpriteAndPalette(IFileSystem fileSystem)
	{
		ISpriteRun spriteRun = model.GetNextRun(spriteAddress) as ISpriteRun;
		IReadOnlyList<short> palette = GetRenderPalette(spriteRun);
		if (palette.Count > 256)
		{
			fileSystem.SaveImage(PixelData, PixelWidth);
			return;
		}
		int[,] pixels = spriteRun.GetPixels(model, SpritePage, -1);
		if (paletteFormat.InitialBlankPages > 0)
		{
			for (int x = 0; x < pixels.GetLength(0); x++)
			{
				for (int y = 0; y < pixels.GetLength(1); y++)
				{
					if (pixels[x, y] >= 16)
					{
						pixels[x, y] = Math.Max(0, pixels[x, y] - (paletteFormat.InitialBlankPages << 4));
					}
				}
			}
		}
		try
		{
			fileSystem.SaveImage(pixels, palette);
		}
		catch (Exception)
		{
			fileSystem.SaveImage(PixelData, PixelWidth);
		}
	}
}
