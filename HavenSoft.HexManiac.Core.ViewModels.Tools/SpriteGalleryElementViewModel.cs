using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

/// <summary>
/// Shown in the table tool under an overworld sprite's fields: the first frame of every overworld sprite, so you can
/// see what you're editing and jump to another sprite with one click. Also lets you rename the current sprite:
/// the names live in the 'objecteventgfx' list, which is saved with the ROM's .toml.
/// </summary>
public class SpriteGalleryElementViewModel : ViewModelCore, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	public const string NameListName = "objecteventgfx";

	private readonly ViewPort viewPort;

	private readonly IDataModel model;

	private string theme;

	private bool visible = true;

	private readonly ObservableCollection<SpriteGalleryItem> elements = new ObservableCollection<SpriteGalleryItem>();

	private bool loaded;

	private ObservableCollection<SpriteGalleryRow> rows = new ObservableCollection<SpriteGalleryRow>();

	private int columnCount = 6;

	/// <summary>The room one sprite takes up in a row: its 44-wide picture plus the button's margin, border and padding.</summary>
	public const double ItemOuterWidth = 54.0;

	private string currentName = string.Empty;

	private string filter = string.Empty;

	private double spriteScale = 2.0;

	private string status = string.Empty;

	private SpriteGalleryItem selectedItem;

	private OverworldSpriteRenderer renderer;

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

	public int CurrentIndex { get; private set; }

	/// <summary>
	/// The sprites that pass the filter, in rows of <see cref="P:HavenSoft.HexManiac.Core.ViewModels.Tools.SpriteGalleryElementViewModel.ColumnCount" />. The view shows rows rather than sprites
	/// because a list of rows can be virtualized: only the rows on screen get any controls (there are over a thousand sprites).
	/// </summary>
	public ObservableCollection<SpriteGalleryRow> Rows
	{
		get
		{
			if (!loaded)
			{
				Load();
			}
			return rows;
		}
	}

	public int ColumnCount => columnCount;

	/// <summary>The current sprite's name. Changing it updates the name list that every dropdown and the gallery use.</summary>
	public string CurrentName
	{
		get
		{
			return currentName;
		}
		set
		{
			if (!(currentName == value))
			{
				currentName = value ?? string.Empty;
				NotifyPropertyChanged("CurrentName");
				RenameCurrent(currentName);
			}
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
			if (loaded)
			{
				UpdateRows();
			}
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
			Set(ref spriteScale, value.LimitToRange(1.0, 3.0), (double old) =>
			{
				foreach (SpriteGalleryItem element in elements)
				{
					element.SpriteScale = spriteScale;
				}
			}, "SpriteScale");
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

	public ICommand OpenGallery { get; }

	public ICommand Refresh { get; }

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

	/// <summary>The view tells us how wide the list is so we know how many sprites fit in a row.</summary>
	public void SetAvailableWidth(double width)
	{
		if (double.IsNaN(width) || double.IsInfinity(width) || width <= 0.0)
		{
			return;
		}
		int columns = SpriteGalleryRow.ColumnsFor(width, 54.0);
		if (columns != columnCount)
		{
			columnCount = columns;
			if (loaded)
			{
				UpdateRows();
			}
		}
	}

	private void UpdateRows()
	{
		rows = new ObservableCollection<SpriteGalleryRow>(SpriteGalleryRow.Chunk(elements, columnCount));
		NotifyPropertyChanged("Rows");
	}

	public SpriteGalleryElementViewModel(ViewPort viewPort, int index)
	{
		SpriteGalleryElementViewModel spriteGalleryElementViewModel = this;
		this.viewPort = viewPort;
		model = viewPort.Model;
		CurrentIndex = index;
		OpenGallery = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				viewPort.OpenSpriteGalleryTab();
			}
		};
		Refresh = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				spriteGalleryElementViewModel.model.ClearCacheScope();
				spriteGalleryElementViewModel.Load();
				spriteGalleryElementViewModel.NotifyPropertyChanged("Rows");
			}
		};
		SelectCommand = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				spriteGalleryElementViewModel.Select(arg as SpriteGalleryItem);
			}
		};
		IReadOnlyList<string> names = model.GetOptions("graphics.overworld.sprites");
		currentName = ((names != null && index < names.Count) ? names[index] : string.Empty);
	}

	/// <summary>
	/// List every sprite. Nothing is drawn here: each picture is drawn when the view first asks for it (see <see cref="T:HavenSoft.HexManiac.Core.ViewModels.OverworldSpriteRenderer" />),
	/// and with the rows virtualized that's only the ones on screen.
	/// </summary>
	private void Load()
	{
		loaded = true;
		elements.Clear();
		selectedItem = null;
		ITableRun ows = model.GetTable("graphics.overworld.sprites");
		if (ows == null)
		{
			rows = new ObservableCollection<SpriteGalleryRow>();
			return;
		}
		IReadOnlyList<string> names = model.GetOptions("graphics.overworld.sprites");
		OverworldSpriteRenderer sprites = (renderer = OverworldSpriteRenderer.Get(model));
		for (int i = 0; i < ows.ElementCount; i++)
		{
			int index = i;
			string name = ((names != null && i < names.Count) ? names[i] : string.Empty);
			SpriteGalleryItem item = new SpriteGalleryItem(i, ows.Start + ows.ElementLength * i, name, () => sprites.Get(index))
			{
				SpriteScale = spriteScale,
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
		currentName = ((names != null && CurrentIndex < names.Count) ? names[CurrentIndex] : string.Empty);
		NotifyPropertyChanged("CurrentName");
		Status = $"{ows.ElementCount} sprites";
		rows = new ObservableCollection<SpriteGalleryRow>(SpriteGalleryRow.Chunk(elements, columnCount));
	}

	/// <summary>Jump the table tool to another sprite.</summary>
	public void Select(SpriteGalleryItem item)
	{
		if (item != null)
		{
			viewPort.Goto.Execute($"{"graphics.overworld.sprites"}/{item.Index}");
		}
	}

	private void RenameCurrent(string name)
	{
		name = (name ?? string.Empty).Trim();
		if (!model.TryGetList("objecteventgfx", out ValidationList list))
		{
			return;
		}
		List<string> names = list.ToList();
		while (names.Count <= CurrentIndex)
		{
			names.Add(names.Count.ToString());
		}
		if (string.IsNullOrEmpty(name))
		{
			name = CurrentIndex.ToString();
		}
		name = name.Replace(' ', '_');
		if (!(names[CurrentIndex] == name))
		{
			names[CurrentIndex] = name;
			model.SetList(viewPort.CurrentChange, "objecteventgfx", names, list.Comments, StoredList.GenerateHash(names));
			model.ClearCacheScope();
			viewPort.ChangeHistory.ChangeCompleted();
			SpriteGalleryItem item = elements.FirstOrDefault((SpriteGalleryItem element) => element.Index == CurrentIndex);
			if (item != null)
			{
				item.Name = name;
			}
			if (currentName != name)
			{
				currentName = name;
				NotifyPropertyChanged("CurrentName");
			}
		}
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is SpriteGalleryElementViewModel gallery))
		{
			return false;
		}
		if (gallery.model != model)
		{
			return false;
		}
		CurrentIndex = gallery.CurrentIndex;
		if (loaded)
		{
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
		}
		IReadOnlyList<string> names = model.GetOptions("graphics.overworld.sprites");
		currentName = ((names != null && CurrentIndex < names.Count) ? names[CurrentIndex] : string.Empty);
		NotifyPropertyChanged("CurrentName");
		NotifyPropertyChanged("CurrentIndex");
		if (selectedItem != null && selectedItem.IsRendered)
		{
			(IPixelViewModel, bool)? redrawn = renderer?.Redraw(CurrentIndex);
			if (redrawn.HasValue)
			{
				selectedItem.Replace(redrawn.Value.Item1, redrawn.Value.Item2);
			}
		}
		Visible = other.Visible;
		return true;
	}
}
