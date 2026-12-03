using System;
using System.Collections.Generic;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class GotoShortcutViewModel : ViewModelCore
{
	private static readonly PropertyChangedEventArgs ImageChangedArgs = new PropertyChangedEventArgs("Image");

	private readonly GotoControlViewModel viewModel;

	private readonly IViewPort viewPort;

	private readonly string anchor;

	private IPixelViewModel image;

	private Func<IPixelViewModel> imageFactory;

	private Func<IPixelViewModel> fallbackFactory;

	private Func<ShortcutAnimation> animationSource;

	private ShortcutAnimation animation;

	private int frameIndex;

	private bool smallMode;

	private bool visible = true;

	public string DisplayText { get; }

	/// <summary>
	/// The picture on the button. A button made with a factory draws its picture the first time it is shown, not when the Goto dialog is prepared.
	/// An animated button replaces this picture with the next frame, and tells the view with PropertyChanged.
	/// </summary>
	public IPixelViewModel Image
	{
		get
		{
			if (image == null)
			{
				BuildAnimation();
				if (image == null && imageFactory != null)
				{
					Func<IPixelViewModel> factory = imageFactory;
					imageFactory = null;
					try
					{
						image = factory();
					}
					catch (Exception)
					{
						image = null;
					}
				}
				if (image == null && fallbackFactory != null)
				{
					Func<IPixelViewModel> fallback = fallbackFactory;
					fallbackFactory = null;
					try
					{
						image = fallback();
					}
					catch (Exception)
					{
						image = null;
					}
				}
			}
			return image;
		}
	}

	/// <summary>True if the button has an animation that the clock plays (a single picture is not an animation).</summary>
	public bool IsAnimated => animation != null;

	public bool SmallMode
	{
		get
		{
			return smallMode;
		}
		set
		{
			Set(ref smallMode, value, "SmallMode");
		}
	}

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

	public GotoShortcutViewModel(GotoControlViewModel parent, IViewPort viewPort, IPixelViewModel image, string anchor, string display)
	{
		viewModel = parent;
		this.viewPort = viewPort;
		this.image = image;
		this.anchor = anchor;
		DisplayText = display;
	}

	/// <summary>Same, but the picture is only drawn when the button is first shown (null from the factory is a button without a picture).</summary>
	public GotoShortcutViewModel(GotoControlViewModel parent, IViewPort viewPort, Func<IPixelViewModel> imageFactory, string anchor, string display)
		: this(parent, viewPort, (IPixelViewModel)null, anchor, display)
	{
		this.imageFactory = imageFactory;
	}

	/// <summary>
	/// The built-in picture for a button that has no picture of its own: the factory is only asked (once, when the button is first shown) if neither the picture the button was made with,
	/// nor <see cref="M:HavenSoft.HexManiac.Core.ViewModels.GotoShortcutViewModel.PreferImage(System.Func{HavenSoft.HexManiac.Core.ViewModels.Images.IPixelViewModel})" />, nor an animation gave it one. A picture from the ROM therefore always wins, and a button that has one never pays for the fallback.
	/// Use it before the dialog shows the button.
	/// </summary>
	public void SetFallbackImage(Func<IPixelViewModel> factory)
	{
		fallbackFactory = factory;
	}

	/// <summary>
	/// Use this picture instead of the one the button has, unless the factory has none (then the button keeps its old picture).
	/// The factory runs when the button is first shown. Use it before the dialog shows the button.
	/// </summary>
	public void PreferImage(Func<IPixelViewModel> factory)
	{
		if (factory == null)
		{
			return;
		}
		IPixelViewModel fallbackImage = image;
		Func<IPixelViewModel> fallbackFactory = imageFactory;
		image = null;
		imageFactory = () =>
		{
			IPixelViewModel pixelViewModel = null;
			try
			{
				pixelViewModel = factory();
			}
			catch (Exception)
			{
				pixelViewModel = null;
			}
			IPixelViewModel pixelViewModel2 = pixelViewModel;
			if (pixelViewModel2 == null)
			{
				pixelViewModel2 = fallbackImage;
				if (pixelViewModel2 == null)
				{
					Func<IPixelViewModel> func = fallbackFactory;
					if (func == null)
					{
						return (IPixelViewModel)null;
					}
					pixelViewModel2 = func();
				}
			}
			return pixelViewModel2;
		};
	}

	/// <summary>
	/// Make the button animated: show 'frames' one after the other, each for the matching number of milliseconds, and start again after the last.
	/// The shared clock (<see cref="T:HavenSoft.HexManiac.Core.ViewModels.ShortcutAnimationClock" />) plays it while the Goto dialog is shown. One frame, no frames, or times that don't match the frames leave the button without an animation.
	/// </summary>
	public void SetAnimation(IReadOnlyList<IPixelViewModel> frames, IReadOnlyList<int> durationsMilliseconds)
	{
		SetAnimation(ShortcutAnimation.Create(frames, durationsMilliseconds));
	}

	public void SetAnimation(ShortcutAnimation newAnimation)
	{
		animationSource = null;
		animation = ((newAnimation != null && newAnimation.FrameCount > 1) ? newAnimation : null);
		if (newAnimation != null)
		{
			ShowFrame(newAnimation, 0);
		}
		viewModel?.RaiseShortcutAnimationsChanged();
	}

	/// <summary>
	/// The animation is built the first time the clock starts (the first time the dialog is shown), not when the dialog is prepared for the tab.
	/// A source that returns null leaves the button as it is.
	/// </summary>
	public void SetAnimationSource(Func<ShortcutAnimation> source)
	{
		animationSource = source;
		viewModel?.RaiseShortcutAnimationsChanged();
	}

	/// <summary>Builds the animation if it was only promised (see <see cref="M:HavenSoft.HexManiac.Core.ViewModels.GotoShortcutViewModel.SetAnimationSource(System.Func{HavenSoft.HexManiac.Core.ViewModels.ShortcutAnimation})" />). Returns true if the button is animated.</summary>
	public bool PrepareAnimation()
	{
		IPixelViewModel pixelViewModel = image;
		BuildAnimation();
		if (pixelViewModel != image)
		{
			NotifyPropertyChanged(ImageChangedArgs);
		}
		return animation != null;
	}

	private void BuildAnimation()
	{
		Func<ShortcutAnimation> source = animationSource;
		if (source != null)
		{
			animationSource = null;
			ShortcutAnimation built = null;
			try
			{
				built = source();
			}
			catch (Exception)
			{
				built = null;
			}
			if (built != null)
			{
				animation = ((built.FrameCount > 1) ? built : null);
				frameIndex = 0;
				image = built.Frames[0];
				imageFactory = null;
			}
		}
	}

	/// <summary>
	/// Show the frame that belongs 'elapsedMilliseconds' after the animation started, and say how long until the frame changes again (long.MaxValue if the button isn't animated).
	/// Only changes the picture (and tells the view) when the frame really is a different one.
	/// </summary>
	public void ShowFrameAt(long elapsedMilliseconds, out long millisecondsUntilNextFrame)
	{
		ShortcutAnimation current = animation;
		if (current == null)
		{
			millisecondsUntilNextFrame = long.MaxValue;
			return;
		}
		int index = current.FrameIndexAt(elapsedMilliseconds, out millisecondsUntilNextFrame);
		if (index != frameIndex || image != current.Frames[index])
		{
			ShowFrame(current, index);
		}
	}

	private void ShowFrame(ShortcutAnimation source, int index)
	{
		frameIndex = index;
		image = source.Frames[index];
		imageFactory = null;
		NotifyPropertyChanged(ImageChangedArgs);
	}

	public void Goto()
	{
		viewModel.ControlVisible = false;
		viewModel.ShowAll = false;
		viewPort.Goto.Execute(anchor);
	}
}
