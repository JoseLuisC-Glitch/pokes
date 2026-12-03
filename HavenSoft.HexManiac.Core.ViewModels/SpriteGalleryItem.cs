using System;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class SpriteGalleryItem : ViewModelCore, IPixelViewModel, INotifyPropertyChanged
{
	private IPixelViewModel image;

	private bool isPlaceholder;

	private Func<(IPixelViewModel image, bool isPlaceholder)> render;

	private string name;

	private double spriteScale = 2.0;

	private bool isFilteredOut;

	private bool selected;

	public int Index { get; }

	public int Address { get; }

	/// <summary>The sprite's name from the objecteventgfx list (editable: see SpriteGalleryElementViewModel).</summary>
	public string Name
	{
		get
		{
			return name;
		}
		set
		{
			if (TryUpdate(ref name, value ?? string.Empty, "Name"))
			{
				NotifyPropertyChanged("Label");
			}
		}
	}

	/// <summary>True if the sprite has no usable graphics and the default sprite is shown instead.</summary>
	public bool IsPlaceholder
	{
		get
		{
			EnsureImage();
			return isPlaceholder;
		}
	}

	/// <summary>The original sprite number first, then the name in parentheses: "12 (MAY_NORMAL)".</summary>
	public string Label
	{
		get
		{
			if (!string.IsNullOrEmpty(Name) && !(Name == Index.ToString()))
			{
				return $"{Index} ({Name})";
			}
			return $"{Index}";
		}
	}

	/// <summary>Clicking the sprite runs this with the sprite as the parameter.</summary>
	public ICommand SelectCommand { get; set; }

	/// <summary>False until somebody has looked at the picture: a sprite nobody scrolled to is never drawn.</summary>
	public bool IsRendered => render == null;

	public short Transparent
	{
		get
		{
			EnsureImage();
			return image.Transparent;
		}
	}

	public int PixelWidth
	{
		get
		{
			EnsureImage();
			return image.PixelWidth;
		}
	}

	public int PixelHeight
	{
		get
		{
			EnsureImage();
			return image.PixelHeight;
		}
	}

	public short[] PixelData
	{
		get
		{
			EnsureImage();
			return image.PixelData;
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
			Set(ref spriteScale, value, "SpriteScale");
		}
	}

	public bool IsFilteredOut
	{
		get
		{
			return isFilteredOut;
		}
		set
		{
			TryUpdate(ref isFilteredOut, value, "IsFilteredOut");
		}
	}

	public bool Selected
	{
		get
		{
			return selected;
		}
		set
		{
			TryUpdate(ref selected, value, "Selected");
		}
	}

	/// <summary>Swap in a freshly rendered picture (after the sprite's graphics were edited).</summary>
	public void Replace(IPixelViewModel newImage, bool isPlaceholder)
	{
		render = null;
		image = newImage;
		this.isPlaceholder = isPlaceholder;
		NotifyPropertyChanged("PixelData");
		NotifyPropertyChanged("PixelWidth");
		NotifyPropertyChanged("PixelHeight");
		NotifyPropertyChanged("IsPlaceholder");
	}

	private void EnsureImage()
	{
		Func<(IPixelViewModel, bool)> factory = render;
		if (factory != null)
		{
			render = null;
			(image, isPlaceholder) = factory();
		}
	}

	public SpriteGalleryItem(int index, int address, string name, IPixelViewModel image, bool isPlaceholder)
	{
		Index = index;
		Address = address;
		this.name = name ?? string.Empty;
		this.image = image;
		this.isPlaceholder = isPlaceholder;
	}

	/// <summary>The picture is drawn by <paramref name="render" /> the first time it's needed.</summary>
	public SpriteGalleryItem(int index, int address, string name, Func<(IPixelViewModel image, bool isPlaceholder)> render)
	{
		Index = index;
		Address = address;
		this.name = name ?? string.Empty;
		this.render = render;
	}

	public void MatchToFilter(string filter)
	{
		if (string.IsNullOrWhiteSpace(filter))
		{
			IsFilteredOut = false;
			return;
		}
		string[] terms = filter.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		IsFilteredOut = !Enumerable.All(terms, (string term) => Index.ToString() == term || Name.Contains(term, StringComparison.OrdinalIgnoreCase));
	}
}
