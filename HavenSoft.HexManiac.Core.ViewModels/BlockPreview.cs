using System;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class BlockPreview : ViewModelCore, IPixelViewModel, INotifyPropertyChanged
{
	private int width;

	private int height;

	private double scale;

	private bool enabled;

	public short Transparent => -1;

	public int PixelWidth
	{
		get
		{
			return width;
		}
		private set
		{
			Set(ref width, value, "PixelWidth");
		}
	}

	public int PixelHeight
	{
		get
		{
			return height;
		}
		private set
		{
			Set(ref height, value, "PixelHeight");
		}
	}

	public short[] PixelData { get; private set; }

	public double SpriteScale
	{
		get
		{
			return scale;
		}
		set
		{
			Set(ref scale, value, "SpriteScale");
		}
	}

	public bool Enabled
	{
		get
		{
			return enabled;
		}
		private set
		{
			Set(ref enabled, value, "Enabled");
		}
	}

	public void Set(short[] full, int fullWidth, Point start, int width, int height)
	{
		Enabled = true;
		PixelWidth = width;
		PixelHeight = height;
		short[] data = new short[width * height];
		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				data[y * width + x] = full[fullWidth * (start.Y + y) + start.X + x];
			}
		}
		PixelData = data;
		NotifyPropertyChanged("PixelData");
		SpriteScale = Math.Max(1, Math.Min(64 / width, 64 / height));
	}

	public void Clear()
	{
		Enabled = false;
	}
}
