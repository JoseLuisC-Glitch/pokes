using System;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class SpriteIndicatorElementViewModel : ViewModelCore, IArrayElementViewModel, ICanSilencePropertyNotifications, INotifyPropertyChanged
{
	private bool visible;

	private string theme;

	public IPixelViewModel Image { get; private set; }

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

	public int ZIndex => 1;

	public event EventHandler DataChanged;

	public event EventHandler DataSelected;

	public SpriteIndicatorElementViewModel(IPixelViewModel image)
	{
		Image = image;
	}

	public bool TryCopy(IArrayElementViewModel other)
	{
		if (!(other is SpriteIndicatorElementViewModel indicator))
		{
			return false;
		}
		Image = indicator.Image;
		NotifyPropertyChanged("Image");
		return true;
	}
}
