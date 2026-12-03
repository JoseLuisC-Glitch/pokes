using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// A browsable grid of every overworld sprite in the ROM (first frame, facing down), with its index and name.
/// Clicking an entry jumps the main tab to that entry of graphics.overworld.sprites.
/// </summary>
public class SpriteGalleryTab : ViewModelCore, ITabContent, INotifyPropertyChanged
{
	private readonly ViewPort viewPort;

	private readonly IDataModel model;

	private readonly StubCommand close = new StubCommand();

	private ObservableCollection<SpriteGalleryRow> rows = new ObservableCollection<SpriteGalleryRow>();

	private int columnCount = 8;

	private double availableWidth;

	private string filter = string.Empty;

	private double spriteScale = 2.0;

	private string status = string.Empty;

	private StubCommand refresh;

	private OverworldSpriteRenderer renderer;

	public ObservableCollection<SpriteGalleryItem> Elements { get; } = new ObservableCollection<SpriteGalleryItem>();

	/// <summary>
	/// The sprites that pass the filter, in rows of <see cref="P:HavenSoft.HexManiac.Core.ViewModels.SpriteGalleryTab.ColumnCount" />. The view shows rows rather than sprites
	/// because a list of rows can be virtualized: only the rows on screen get any controls.
	/// </summary>
	public ObservableCollection<SpriteGalleryRow> Rows => rows;

	public int ColumnCount => columnCount;

	/// <summary>The room one sprite takes up in a row: the picture, its label's room, and the margin, border and padding around it.</summary>
	public double ItemOuterWidth => 48.0 * SpriteScale + 28.0;

	public string Name => "Overworld Sprites";

	public bool SpartanMode { get; set; }

	public IDataModel Model => model;

	public string Filter
	{
		get
		{
			return filter;
		}
		set
		{
			if (!TryUpdate(ref filter, value, "Filter"))
			{
				return;
			}
			foreach (SpriteGalleryItem element in Elements)
			{
				element.MatchToFilter(filter);
			}
			UpdateRows();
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
			Set(ref spriteScale, value.LimitToRange(1.0, 4.0), (double old) =>
			{
				foreach (SpriteGalleryItem element in Elements)
				{
					element.SpriteScale = spriteScale;
				}
				NotifyPropertyChanged("ItemOuterWidth");
				UpdateColumns();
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

	public ICommand Refresh => StubCommand(ref refresh, Reload);

	public bool CanIpsPatchRight => false;

	public bool CanUpsPatchRight => false;

	public event EventHandler<string> OnError;

	public event EventHandler Closed;

	public event EventHandler<TabChangeRequestedEventArgs> RequestTabChange;

	event EventHandler<string> ITabContent.OnMessage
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

	/// <summary>The view tells us how wide the list is so we know how many sprites fit in a row.</summary>
	public void SetAvailableWidth(double width)
	{
		if (!double.IsNaN(width) && !double.IsInfinity(width) && !(width <= 0.0))
		{
			availableWidth = width;
			UpdateColumns();
		}
	}

	private void UpdateColumns()
	{
		if (!(availableWidth <= 0.0))
		{
			int columns = SpriteGalleryRow.ColumnsFor(availableWidth, ItemOuterWidth);
			if (columns != columnCount)
			{
				columnCount = columns;
				UpdateRows();
			}
		}
	}

	private void UpdateRows()
	{
		rows = new ObservableCollection<SpriteGalleryRow>(SpriteGalleryRow.Chunk(Elements, columnCount));
		NotifyPropertyChanged("Rows");
		NotifyPropertyChanged("ColumnCount");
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

	public SpriteGalleryTab(ViewPort viewPort)
	{
		this.viewPort = viewPort;
		model = viewPort.Model;
		Save = viewPort.Save;
		SaveAs = viewPort.SaveAs;
		Undo = viewPort.Undo;
		Redo = viewPort.Redo;
		close.CanExecute = (object arg) => true;
		close.Execute = (object arg) =>
		{
			Closed?.Invoke(this, EventArgs.Empty);
		};
		Build();
	}

	/// <summary>Draw everything again (the Refresh button).</summary>
	public void Reload()
	{
		model.ClearCacheScope();
		Build();
	}

	/// <summary>
	/// Lists every sprite. The pictures are drawn when the view first asks for them (see <see cref="T:HavenSoft.HexManiac.Core.ViewModels.OverworldSpriteRenderer" />),
	/// so this is quick no matter how many sprites there are.
	/// </summary>
	private void Build()
	{
		Elements.Clear();
		renderer = null;
		ITableRun ows = model.GetTable("graphics.overworld.sprites");
		if (ows == null)
		{
			Status = "This ROM has no graphics.overworld.sprites table.";
			UpdateRows();
			return;
		}
		OverworldSpriteRenderer sprites = (renderer = OverworldSpriteRenderer.Get(model));
		IReadOnlyList<string> names = model.GetOptions("graphics.overworld.sprites");
		for (int i = 0; i < ows.ElementCount; i++)
		{
			int index = i;
			string name = ((names != null && i < names.Count) ? names[i] : string.Empty);
			Elements.Add(new SpriteGalleryItem(i, ows.Start + ows.ElementLength * i, name, () => sprites.Get(index))
			{
				SpriteScale = SpriteScale
			});
		}
		foreach (SpriteGalleryItem element in Elements)
		{
			element.MatchToFilter(filter);
		}
		Status = $"{ows.ElementCount} overworld sprites";
		UpdateRows();
	}

	/// <summary>
	/// Jump the main tab to this sprite's entry in the overworld sprite table.
	/// </summary>
	public void Select(SpriteGalleryItem item)
	{
		if (item == null)
		{
			return;
		}
		foreach (SpriteGalleryItem element in Elements)
		{
			element.Selected = element == item;
		}
		viewPort.Goto.Execute($"{"graphics.overworld.sprites"}/{item.Index}");
		RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(viewPort));
	}

	/// <summary>
	/// The editor calls this every time the tab is selected. Nothing needs redoing unless the data changed in the meantime
	/// (the model hands out a new renderer then), so coming back to the gallery is instant.
	/// </summary>
	void ITabContent.Refresh()
	{
		if (renderer == null || Elements.Count <= 0 || renderer != OverworldSpriteRenderer.Get(model))
		{
			Build();
		}
	}

	public bool TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		return false;
	}
}
