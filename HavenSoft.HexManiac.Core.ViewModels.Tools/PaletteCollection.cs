using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class PaletteCollection : ViewModelCore
{
	private readonly IRaiseMessageTab tab;

	private readonly IDataModel model;

	private readonly ChangeHistory<ModelDelta> history;

	private int sourcePalettePointer;

	private int preferredColumns;

	private int selectionStart;

	private int selectionEnd;

	private int page;

	private int hoverIndex;

	private bool hasMultiplePages;

	private StubCommand copy;

	private StubCommand paste;

	private StubCommand createGradient;

	private StubCommand singleReduce;

	private StubCommand deleteColor;

	public int SourcePalettePointer
	{
		get
		{
			return sourcePalettePointer;
		}
		set
		{
			Set(ref sourcePalettePointer, value, "SourcePalettePointer");
		}
	}

	public ObservableCollection<SelectableColor> Elements { get; } = new ObservableCollection<SelectableColor>();

	/// <summary>0 lays the colors out as a square. A number lays them out that many to a row (a palette of three colors that should be a single row).</summary>
	public int PreferredColumns
	{
		get
		{
			return preferredColumns;
		}
		set
		{
			if (TryUpdate(ref preferredColumns, Math.Max(0, value), "PreferredColumns"))
			{
				NotifyPropertyChanged("ColorWidth");
				NotifyPropertyChanged("ColorHeight");
			}
		}
	}

	public int ColorWidth
	{
		get
		{
			if (preferredColumns <= 0)
			{
				return Elements.Count / ColorHeight;
			}
			return Math.Max(1, Math.Min(preferredColumns, Elements.Count));
		}
	}

	public int ColorHeight
	{
		get
		{
			if (preferredColumns <= 0)
			{
				return (int)Math.Ceiling(Math.Sqrt(Elements.Count));
			}
			return (int)Math.Ceiling((double)Elements.Count / (double)ColorWidth);
		}
	}

	public bool CanEditColors
	{
		get
		{
			if (SourcePalettePointer >= 0 && page >= 0)
			{
				if (model != null)
				{
					return SourcePalettePointer <= model.Count - 4;
				}
				return true;
			}
			return false;
		}
	}

	public int SpriteBitsPerPixel { get; set; }

	public int SelectionStart
	{
		get
		{
			return selectionStart;
		}
		set
		{
			if ((Elements.Count > value && Elements[value].Selected) || !TryUpdate(ref selectionStart, value, "SelectionStart"))
			{
				SelectionSet?.Invoke(this, EventArgs.Empty);
				return;
			}
			SelectionEnd = selectionStart;
			history?.ChangeCompleted();
		}
	}

	public int SelectionEnd
	{
		get
		{
			return selectionEnd;
		}
		set
		{
			TryUpdate(ref selectionEnd, value, "SelectionEnd");
			int first = Math.Min(selectionStart, selectionEnd);
			int last = Math.Max(selectionStart, selectionEnd);
			for (int i = 0; i < Elements.Count; i++)
			{
				Elements[i].Selected = first <= i && i <= last;
			}
			createGradient.RaiseCanExecuteChanged();
			singleReduce.RaiseCanExecuteChanged();
			SelectionSet?.Invoke(this, EventArgs.Empty);
		}
	}

	public int Page
	{
		get
		{
			return page;
		}
		set
		{
			Set(ref page, value, "Page");
		}
	}

	public int HoverIndex
	{
		get
		{
			return hoverIndex;
		}
		set
		{
			Set(ref hoverIndex, value, HoverChanged, "HoverIndex");
		}
	}

	public bool HasMultiplePages
	{
		get
		{
			return hasMultiplePages;
		}
		set
		{
			Set(ref hasMultiplePages, value, "HasMultiplePages");
		}
	}

	public ICommand Copy => StubCommand<IFileSystem>(ref copy, ExecuteCopy, CanExecuteCopy);

	public ICommand Paste => StubCommand<IFileSystem>(ref paste, ExecutePaste, CanExecutePaste);

	public ICommand CreateGradient => StubCommand(ref createGradient, ExecuteCreateGradient, CanExecuteCreateGradient);

	public ICommand SingleReduce => StubCommand(ref singleReduce, ExecuteSingleReduce, CanExecuteSingleReduce);

	public ICommand DeleteColor => StubCommand(ref deleteColor, ExecuteDelete);

	public event EventHandler SelectionSet;

	public event EventHandler<int> RequestPageSet;

	public event EventHandler<int> PaletteRepointed;

	public event EventHandler ColorsChanged;

	private void HoverChanged(int obj)
	{
		copy?.RaiseCanExecuteChanged();
		paste?.RaiseCanExecuteChanged();
	}

	/// <summary>
	/// Create a palette collection that's tied to data in a model.
	/// This collection can pull/push data from the model, raise notifications, and supports undo/redo.
	/// </summary>
	/// <param name="tab"></param>
	/// <param name="model"></param>
	/// <param name="history"></param>
	public PaletteCollection(IRaiseMessageTab tab, IDataModel model, ChangeHistory<ModelDelta> history)
	{
		this.tab = tab;
		this.model = model;
		this.history = history;
	}

	/// <summary>
	/// Create a palette collection that holds spare colors.
	/// This collection is not tied to the model.
	/// </summary>
	public PaletteCollection()
	{
	}

	public IList<(int index, int direction)> HandleMove(int originalIndex, int newIndex)
	{
		List<(int, int)> otherMovedElements = new List<(int, int)>();
		if (originalIndex == newIndex)
		{
			return otherMovedElements;
		}
		int first = Math.Min(selectionStart, selectionEnd);
		int last = Math.Max(selectionStart, selectionEnd);
		newIndex = Math.Max(newIndex, originalIndex - first);
		newIndex = Math.Min(newIndex, Elements.Count - 1 - last + originalIndex);
		List<int> targetElements = Enumerable.Range(first, last - first + 1).ToList();
		if (originalIndex < newIndex)
		{
			targetElements.Reverse();
		}
		foreach (int index in targetElements)
		{
			SelectableColor element = Elements[index];
			Elements.RemoveAt(index);
			Elements.Insert(newIndex - originalIndex + index, element);
		}
		for (int i = first; i < newIndex - (originalIndex - first); i++)
		{
			otherMovedElements.Add((i, last - first + 1));
		}
		for (int i2 = last; i2 > newIndex + (last - originalIndex); i2--)
		{
			otherMovedElements.Add((i2, first - last - 1));
		}
		selectionStart += newIndex - originalIndex;
		SelectionEnd += newIndex - originalIndex;
		return otherMovedElements;
	}

	public void ToggleSelection(int index)
	{
		Elements[index].Selected = !Elements[index].Selected;
		createGradient.RaiseCanExecuteChanged();
		singleReduce.RaiseCanExecuteChanged();
		SelectableColor first = Elements.Where((SelectableColor e) => e.Selected).FirstOrDefault();
		SelectableColor last = Elements.Where((SelectableColor e) => e.Selected).LastOrDefault();
		if (first != null && last != null && last != first)
		{
			bool allSelected = true;
			for (int i = first.Index + 1; (i < last.Index) & allSelected; i++)
			{
				allSelected = Elements[i].Selected;
			}
			if (allSelected)
			{
				selectionStart = first.Index;
				selectionEnd = last.Index;
				NotifyPropertyChanged("SelectionStart");
				NotifyPropertyChanged("SelectionEnd");
			}
		}
		SelectionSet?.Invoke(this, EventArgs.Empty);
	}

	public void CompleteCurrentInteraction()
	{
		ReorderPalette();
		history?.ChangeCompleted();
	}

	public void SetContents(IReadOnlyList<short> colors)
	{
		int num = Math.Min(SelectionStart, SelectionEnd);
		int num2 = Math.Max(SelectionStart, SelectionEnd);
		int left = num;
		int right = num2;
		List<SelectableColor> toAdd = (from num3 in colors.Count.Range()
			select new SelectableColor
			{
				Color = colors[num3],
				Index = num3,
				Selected = (left <= num3 && num3 <= right)
			}).ToList();
		ClearSilentChildren();
		foreach (SelectableColor child in toAdd)
		{
			AddSilentChild(child);
		}
		for (int i = 0; i < toAdd.Count; i++)
		{
			if (Elements.Count > i)
			{
				Elements[i] = toAdd[i];
			}
			else
			{
				Elements.Add(toAdd[i]);
			}
		}
		while (Elements.Count > toAdd.Count)
		{
			Elements.RemoveAt(Elements.Count - 1);
		}
		NotifyPropertyChanged("ColorWidth");
		NotifyPropertyChanged("ColorHeight");
	}

	/// <summary>
	/// Shows another palette. If it has as many colors as the current one, the color boxes stay and only change their color
	/// (the view repaints the boxes that changed, instead of throwing every box away and making a new one).
	/// Otherwise this is the same as <see cref="M:HavenSoft.HexManiac.Core.ViewModels.Tools.PaletteCollection.SetContents(System.Collections.Generic.IReadOnlyList{System.Int16})" />.
	/// Unlike SetContents, nobody that watches a color box sees it get replaced: only use this where nobody watches the boxes (the table tool).
	/// </summary>
	public void UpdateContents(IReadOnlyList<short> colors)
	{
		if (Elements.Count != colors.Count)
		{
			SetContents(colors);
			return;
		}
		int num = Math.Min(SelectionStart, SelectionEnd);
		int num2 = Math.Max(SelectionStart, SelectionEnd);
		int left = num;
		int right = num2;
		for (int i = 0; i < colors.Count; i++)
		{
			SelectableColor selectableColor = Elements[i];
			selectableColor.Color = colors[i];
			selectableColor.Selected = left <= i && i <= right;
		}
	}

	public void PushColorsToModel()
	{
		if (model == null)
		{
			ColorsChanged?.Invoke(this, EventArgs.Empty);
		}
		else
		{
			if (!CanEditColors)
			{
				return;
			}
			int sourcePalette = model.ReadPointer(sourcePalettePointer);
			if (!(model.GetNextRun(sourcePalette) is IPaletteRun source))
			{
				return;
			}
			if (page < 0)
			{
				tab.RaiseMessage("Cannot edit colors for a default palette page!");
				return;
			}
			List<short> colors = Elements.Select((SelectableColor e) => e.Color).ToList();
			IPaletteRun source2 = RepointIfBadData(source, sourcePalettePointer);
			IPaletteRun newPalette = source2;
			newPalette = newPalette.SetPalette(model, history.CurrentChange, page, colors);
			if (source2.Start != newPalette.Start)
			{
				tab.RaiseMessage($"Palette was moved to {newPalette.Start:X6}. Pointers were updated.");
				PaletteRepointed?.Invoke(this, newPalette.Start);
			}
			(int, int) valueTuple = (selectionStart, selectionEnd);
			bool[] selections = Elements.Select((SelectableColor e) => e.Selected).ToArray();
			Refresh();
			(int, int) tuple = valueTuple;
			int num = (SelectionStart = tuple.Item1);
			num = (SelectionEnd = tuple.Item2);
			for (int i = 0; i < Elements.Count; i++)
			{
				Elements[i].Selected = selections[i];
			}
		}
	}

	/// <summary>
	/// If multiple colors are selected, reduce to just a single color selected.
	/// </summary>
	public void SingleSelect()
	{
		if (SelectionEnd != SelectionStart)
		{
			SelectionEnd = SelectionStart;
			return;
		}
		for (int i = 0; i < Elements.Count; i++)
		{
			Elements[i].Selected = SelectionStart == i;
		}
		createGradient.RaiseCanExecuteChanged();
		singleReduce.RaiseCanExecuteChanged();
		SelectionSet?.Invoke(this, EventArgs.Empty);
	}

	private void ReorderPalette()
	{
		if (model == null || !CanEditColors || sourcePalettePointer < 0 || sourcePalettePointer > model.Count - 4)
		{
			return;
		}
		int sourcePalette = model.ReadPointer(sourcePalettePointer);
		if (!(model.GetNextRun(sourcePalette) is IPaletteRun source))
		{
			return;
		}
		int[] oldToNew = (from num in Elements.Count.Range()
			select Elements.IndexOf(Elements.Single((SelectableColor element) => element.Index == num))).ToArray();
		List<SelectableColor> newElements = (from index in Elements.Count.Range()
			select new SelectableColor
			{
				Index = index,
				Color = Elements[Elements[index].Index].Color,
				Selected = Elements[index].Selected
			}).ToList();
		if (Elements.Count.Range().All((int index) => Elements[index].Index == newElements[index].Index))
		{
			return;
		}
		List<IPaletteRun> palettesToUpdate = new List<IPaletteRun> { source };
		foreach (ISpriteRun sprite in source.FindDependentSprites(model).Distinct().ToList())
		{
			ISpriteRun newSprite = sprite;
			if (sprite is LzTilesetRun tileset)
			{
				foreach (ITilemapRun tilemap in tileset.FindDependentTilemaps(model))
				{
					int[,] pixels = tilemap.GetPixels(model, 0, -1);
					for (int y = 0; y < pixels.GetLength(1); y++)
					{
						for (int x = 0; x < pixels.GetLength(0); x++)
						{
							int tilesetPalettePage = source.PaletteFormat.InitialBlankPages;
							if (hasMultiplePages)
							{
								tilesetPalettePage = pixels[x, y] >> 4;
							}
							if (tilesetPalettePage - source.PaletteFormat.InitialBlankPages == this.page)
							{
								int oldPaletteColorIndex = pixels[x, y] - (tilesetPalettePage << 4);
								int tilesetPageOffset = 0;
								while (oldPaletteColorIndex < 0)
								{
									oldPaletteColorIndex += 16;
									tilesetPageOffset += 16;
								}
								while (oldPaletteColorIndex >= oldToNew.Length)
								{
									oldPaletteColorIndex -= 16;
									tilesetPageOffset -= 16;
								}
								int newPaletteColorIndex = oldToNew[oldPaletteColorIndex];
								pixels[x, y] = newPaletteColorIndex + (tilesetPalettePage << 4) - tilesetPageOffset;
							}
						}
					}
					ISpriteRun newTileMap = tilemap.SetPixels(model, history.CurrentChange, 0, pixels);
					if (newTileMap.Start != tilemap.Start)
					{
						tab.RaiseMessage($"Tilemap was moved to {newTileMap.Start:X6}. Pointers were updated.");
						if (DataIsSelected(tilemap.Start))
						{
							tab.Goto?.Execute(newTileMap.Start);
						}
					}
				}
				newSprite = (model.GetNextRun(model.ReadPointer(sprite.PointerSources[0])) as ISpriteRun) ?? sprite;
			}
			else
			{
				for (int page = 0; page < newSprite.Pages; page++)
				{
					if (hasMultiplePages)
					{
						page += this.page;
					}
					int[,] pixels2 = newSprite.GetPixels(model, page % newSprite.Pages, -1);
					for (int y2 = 0; y2 < pixels2.GetLength(1); y2++)
					{
						for (int x2 = 0; x2 < pixels2.GetLength(0); x2++)
						{
							int pixelPage = pixels2[x2, y2] / oldToNew.Length;
							pixels2[x2, y2] -= pixelPage * oldToNew.Length;
							pixels2[x2, y2] = oldToNew[pixels2[x2, y2]] + pixelPage * oldToNew.Length;
						}
					}
					newSprite = newSprite.SetPixels(model, history.CurrentChange, page % newSprite.Pages, pixels2);
					if (hasMultiplePages)
					{
						break;
					}
				}
				if (newSprite.Start != sprite.Start)
				{
					tab.RaiseMessage($"Sprite was moved to {newSprite.Start:X6}. Pointers were updated.");
					if (DataIsSelected(sprite.Start))
					{
						tab.Goto?.Execute(newSprite.Start);
					}
				}
			}
			palettesToUpdate.AddRange(newSprite.FindRelatedPalettes(model, -1, null, includeAllTableIndex: true));
		}
		foreach (IPaletteRun item in palettesToUpdate.Distinct())
		{
			IPaletteRun newPalette = item;
			IReadOnlyList<short> colors = newPalette.GetPalette(model, this.page);
			List<short> newColors = (from index in Elements.Count.Range()
				select colors[Elements[index].Index]).ToList();
			if (newPalette.PointerSources != null && newPalette.PointerSources.Count > 0)
			{
				newPalette = RepointIfBadData(newPalette, newPalette.PointerSources[0]);
			}
			newPalette = newPalette.SetPalette(model, history.CurrentChange, this.page, newColors);
			if (item.Start != newPalette.Start)
			{
				tab.RaiseMessage($"Palette was moved to {newPalette.Start:X6}. Pointers were updated.");
			}
		}
		for (int i = 0; i < Elements.Count; i++)
		{
			Elements[i].Selected = newElements[i].Selected;
			Elements[i].Index = newElements[i].Index;
		}
		Refresh();
	}

	private bool DataIsSelected(int runStart)
	{
		if (!(tab is ViewPort viewPort))
		{
			return false;
		}
		int selectedAddress = viewPort.ConvertViewPointToAddress(viewPort.SelectionStart);
		return model.GetNextRun(selectedAddress).Start == runStart;
	}

	private void Refresh()
	{
		if (tab != null)
		{
			int currentPage = page;
			tab.Refresh();
			if (hasMultiplePages)
			{
				RequestPageSet?.Invoke(this, currentPage);
			}
			ColorsChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	private T RepointIfBadData<T>(T run, int pointerSource)
	{
		if (!(run is LZRun lz))
		{
			return run;
		}
		if (!lz.HasLengthErrors)
		{
			return run;
		}
		ModelDelta token = history.CurrentChange;
		IReadOnlyList<byte> newCompressed = LZRun.Compress(LZRun.Decompress(model, lz.Start, allowLengthErrors: true));
		int newDestination = model.FindFreeSpace(lz.Start, newCompressed.Count);
		if (newDestination == -1)
		{
			newDestination = model.Count;
			model.ExpandData(token, model.Count + newCompressed.Count);
		}
		history.CurrentChange.ChangeData(model, newDestination, newCompressed);
		IFormattedRun newRun = lz.Duplicate(newDestination, new SortedSpan<int>(pointerSource));
		model.ClearPointer(token, pointerSource, lz.Start);
		model.WritePointer(token, pointerSource, newDestination);
		model.ObserveRunWritten(token, newRun);
		return (T)newRun;
	}

	private void ExecuteCopy(IFileSystem fileSystem)
	{
		List<string> copied = new List<string>();
		foreach (SelectableColor element in Elements)
		{
			if (element.Selected)
			{
				copied.Add(UncompressedPaletteColor.Convert(element.Color));
			}
		}
		fileSystem.CopyText = " ".Join(copied);
	}

	private bool CanExecuteCopy(IFileSystem fileSystem)
	{
		if (0 <= selectionStart)
		{
			return selectionStart < Elements.Count;
		}
		return false;
	}

	public static IReadOnlyList<short> ParseColor(string stream)
	{
		List<short> results = new List<short>();
		string[] parts = stream.Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length == 64 && 16.Range().All((int k) => parts[k * 4 + 3] == "00") && 64.Range().All((int k) => parts[k].Length == 2))
		{
			for (int i = 0; i < 16; i++)
			{
				if (!byte.TryParse(parts[i * 4], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var blue))
				{
					return null;
				}
				if (!byte.TryParse(parts[i * 4 + 1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var green))
				{
					return null;
				}
				if (!byte.TryParse(parts[i * 4 + 2], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var red))
				{
					return null;
				}
				results.Add(UncompressedPaletteColor.Pack(red >> 3, green >> 3, blue >> 3));
			}
			return results;
		}
		for (int i2 = 0; i2 < parts.Length; i2++)
		{
			if (parts[i2].Contains(":"))
			{
				string[] channels = parts[i2].Split(':');
				if (channels.Length != 3)
				{
					return null;
				}
				if (!int.TryParse(channels[0], out var red2) || !int.TryParse(channels[1], out var green2) || !int.TryParse(channels[2], out var blue2))
				{
					return null;
				}
				results.Add(UncompressedPaletteColor.Pack(red2, green2, blue2));
				continue;
			}
			if (parts[i2].Length == 4)
			{
				if (!short.TryParse(parts[i2], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var color))
				{
					return null;
				}
				results.Add(color);
				continue;
			}
			if (parts[i2].Length == 2 && i2 + 1 < parts.Length && parts[i2 + 1].Length == 2)
			{
				if (!byte.TryParse(parts[i2], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var low))
				{
					return null;
				}
				if (!byte.TryParse(parts[i2 + 1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var high))
				{
					return null;
				}
				i2++;
				results.Add((short)((high << 8) | low));
				continue;
			}
			return null;
		}
		return results;
	}

	private void ExecutePaste(IFileSystem fileSystem)
	{
		if (model != null)
		{
			int sourcePalette = model.ReadPointer(sourcePalettePointer);
			if (!(model.GetNextRun(sourcePalette) is IPaletteRun))
			{
				return;
			}
		}
		IReadOnlyList<short> colors = ParseColor(fileSystem.CopyText);
		if (colors == null)
		{
			return;
		}
		int start = Math.Min(selectionStart, selectionEnd);
		for (int i = 0; i < colors.Count; i++)
		{
			Elements[start].Color = colors[i];
			if (start < Elements.Count - 1)
			{
				start++;
			}
		}
		PushColorsToModel();
		SelectionStart = start;
	}

	private bool CanExecutePaste(IFileSystem fileSystem)
	{
		if (CanExecuteCopy(fileSystem))
		{
			return ParseColor(fileSystem.CopyText) != null;
		}
		return false;
	}

	private void ExecuteCreateGradient()
	{
		int left = Elements.Count.Range().First((int index) => Elements[index].Selected);
		int right = Elements.Count.Range().Last((int index) => Elements[index].Selected);
		(int r, int g, int b) tuple = UncompressedPaletteColor.ToRGB(Elements[left].Color);
		int r = tuple.r;
		int g = tuple.g;
		int b = tuple.b;
		(double, double, double) leftLAB = Theme.ToOklab((byte)(r * 33 >> 2), (byte)(g * 33 >> 2), (byte)(b * 33 >> 2));
		(int, int, int) rightRGB = UncompressedPaletteColor.ToRGB(Elements[right].Color);
		(double lightness, double a, double b) tuple2 = Theme.ToOklab((byte)(rightRGB.Item1 * 33 >> 2), (byte)(rightRGB.Item2 * 33 >> 2), (byte)(rightRGB.Item3 * 33 >> 2));
		double deltaLight = tuple2.lightness - leftLAB.Item1;
		double deltaA = tuple2.a - leftLAB.Item2;
		double deltaB = tuple2.b - leftLAB.Item3;
		int distance = right - left;
		for (int i = 1; i < distance; i++)
		{
			if (Elements[left + i].Selected)
			{
				double part = (double)i / (double)distance;
				double lightness = leftLAB.Item1 + deltaLight * part;
				double a_ = leftLAB.Item2 + deltaA * part;
				double b_ = leftLAB.Item3 + deltaB * part;
				var (red, green, blue) = Theme.FromOklab(lightness, a_, b_);
				Elements[left + i].Color = UncompressedPaletteColor.Pack(red >> 3, green >> 3, blue >> 3);
			}
		}
		PushColorsToModel();
	}

	private bool CanExecuteCreateGradient()
	{
		return Enumerable.Count(Elements, (SelectableColor element) => element.Selected) > 2;
	}

	private void ExecuteSingleReduce()
	{
		if (model == null)
		{
			return;
		}
		int sourcePalette = model.ReadPointer(sourcePalettePointer);
		if (!(model.GetNextRun(sourcePalette) is IPaletteRun { PaletteFormat: var paletteFormat } paletteRun))
		{
			return;
		}
		int pageOffset = paletteFormat.InitialBlankPages + Page << 4;
		List<ColorMass> masses = new List<ColorMass>();
		for (int i = 0; i < Elements.Count; i++)
		{
			if (!Elements[i].Selected)
			{
				continue;
			}
			int count = 0;
			foreach (ISpriteRun dependent in paletteRun.FindDependentSprites(model))
			{
				List<ISpriteRun> items = new List<ISpriteRun> { dependent };
				if (dependent is LzTilesetRun tileset)
				{
					items.Clear();
					items.AddRange(tileset.FindDependentTilemaps(model));
				}
				foreach (ISpriteRun sprite in items)
				{
					for (int j = 0; j < sprite.Pages; j++)
					{
						int[,] pixels = sprite.GetPixels(model, j, -1);
						int upperBound = pixels.GetUpperBound(0);
						int upperBound2 = pixels.GetUpperBound(1);
						for (int k = pixels.GetLowerBound(0); k <= upperBound; k++)
						{
							for (int l = pixels.GetLowerBound(1); l <= upperBound2; l++)
							{
								if (pixels[k, l] == pageOffset + i)
								{
									count++;
								}
							}
						}
					}
				}
			}
			masses.Add(new ColorMass(Elements[i].Color, count));
		}
		(int a, int b) tuple = WeightedPalette.CheapestMerge(masses, out var _);
		int keepIndex = tuple.a;
		int mergeIndex = tuple.b;
		int elementKeepIndex = Elements.Where((SelectableColor e) => e.Selected).Skip(keepIndex).First()
			.Index;
		int elementMergeIndex = Elements.Where((SelectableColor e) => e.Selected).Skip(mergeIndex).First()
			.Index;
		foreach (ISpriteRun dependent2 in paletteRun.FindDependentSprites(model))
		{
			List<ISpriteRun> items2 = new List<ISpriteRun> { dependent2 };
			if (dependent2 is LzTilesetRun tileset2)
			{
				items2.Clear();
				items2.AddRange(tileset2.FindDependentTilemaps(model));
			}
			foreach (ISpriteRun sprite2 in items2)
			{
				ISpriteRun newSprite = sprite2;
				for (int j2 = 0; j2 < newSprite.Pages; j2++)
				{
					int[,] pixels2 = newSprite.GetPixels(model, j2, -1);
					for (int x = 0; x < pixels2.GetLength(0); x++)
					{
						for (int y = 0; y < pixels2.GetLength(1); y++)
						{
							if (pixels2[x, y] == elementMergeIndex + pageOffset)
							{
								pixels2[x, y] = elementKeepIndex + pageOffset;
							}
						}
					}
					newSprite = newSprite.SetPixels(model, history.CurrentChange, j2, pixels2);
				}
				if (newSprite.Start != sprite2.Start)
				{
					tab.RaiseMessage($"Sprite was moved to {newSprite.Start:X6}. Pointers were updated.");
					if (tab is IViewPort viewPort)
					{
						viewPort.Goto.Execute(newSprite.Start);
					}
				}
			}
		}
		Elements[elementKeepIndex].Color = (masses[keepIndex] + masses[mergeIndex]).ResultColor;
		Elements[elementMergeIndex].Color = 0;
		PushColorsToModel();
	}

	private bool CanExecuteSingleReduce()
	{
		if (model != null)
		{
			return Enumerable.Count(Elements, (SelectableColor element) => element.Selected) > 1;
		}
		return false;
	}

	private void ExecuteDelete()
	{
		for (int i = 0; i < Elements.Count; i++)
		{
			if (Elements[i].Selected)
			{
				Elements[i].Color = 0;
			}
		}
		PushColorsToModel();
	}
}
