using System;
using System.Collections.Generic;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>One line of the list of reflection palettes.</summary>
public class ReflectionPaletteRowItem : ViewModelCore
{
	private readonly ReflectionPaletteTab tab;

	private string status = string.Empty;

	private IReadOnlyList<short> colors = Array.Empty<short>();

	private bool selected;

	public ReflectionPalette Palette { get; }

	public string Key => Palette.Key;

	public string Name { get; }

	public string Status
	{
		get
		{
			return status;
		}
		set
		{
			Set(ref status, value, "Status");
		}
	}

	/// <summary>The 16 colours (as pictures draw them) for the strip next to the name. Empty for a palette the game works out.</summary>
	public IReadOnlyList<short> Colors
	{
		get
		{
			return colors;
		}
		set
		{
			colors = value;
			NotifyPropertyChanged("Colors");
			NotifyPropertyChanged("HasColors");
		}
	}

	public bool HasColors => colors.Count > 0;

	public bool Selected
	{
		get
		{
			return selected;
		}
		set
		{
			Set(ref selected, value, "Selected");
		}
	}

	public ICommand Select { get; }

	public ReflectionPaletteRowItem(ReflectionPaletteTab tab, ReflectionPalette palette, string name)
	{
		ReflectionPaletteRowItem reflectionPaletteRowItem = this;
		this.tab = tab;
		Palette = palette;
		Name = name;
		Select = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				tab.SelectedKey = reflectionPaletteRowItem.Key;
			}
		};
	}
}
