using System;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// A picture the view shows that can be swapped for another one without the view noticing (the previews change as the colours are edited).
/// </summary>
public class PixelPreview : ViewModelCore, IPixelViewModel, INotifyPropertyChanged
{
	private IPixelViewModel image;

	private double spriteScale = 2.0;

	public short Transparent => image?.Transparent ?? (-1);

	public int PixelWidth => image?.PixelWidth ?? 0;

	public int PixelHeight => image?.PixelHeight ?? 0;

	public short[] PixelData => image?.PixelData ?? Array.Empty<short>();

	public bool HasImage
	{
		get
		{
			if (image != null && image.PixelWidth > 0)
			{
				return image.PixelHeight > 0;
			}
			return false;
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

	public PixelPreview(IPixelViewModel image = null, double scale = 2.0)
	{
		this.image = image;
		spriteScale = scale;
	}

	/// <summary>Swap the picture. The size is only announced if it changed: every announcement makes the view build the picture again.</summary>
	public void Replace(IPixelViewModel newImage)
	{
		bool num = PixelWidth != (newImage?.PixelWidth ?? 0) || PixelHeight != (newImage?.PixelHeight ?? 0);
		image = newImage;
		if (num)
		{
			NotifyPropertyChanged("PixelWidth");
			NotifyPropertyChanged("PixelHeight");
		}
		NotifyPropertyChanged("Transparent");
		NotifyPropertyChanged("HasImage");
		NotifyPropertyChanged("PixelData");
	}
}
