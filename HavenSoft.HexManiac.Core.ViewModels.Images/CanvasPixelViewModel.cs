using System;
using System.ComponentModel;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels.Images;

public class CanvasPixelViewModel : ViewModelCore, IPixelViewModel, INotifyPropertyChanged
{
	private double spriteScale = 1.0;

	public short Transparent { get; init; } = -1;

	public int PixelWidth { get; }

	public int PixelHeight { get; }

	public short[] PixelData { get; private set; }

	public double SpriteScale
	{
		get
		{
			return spriteScale;
		}
		set
		{
			Set(ref spriteScale, value, (double old) =>
			{
				NotifyPropertyChanged("ScaledWidth");
				NotifyPropertyChanged("ScaledHeight");
			}, "SpriteScale");
		}
	}

	public double ScaledWidth => (double)PixelWidth * SpriteScale;

	public double ScaledHeight => (double)PixelHeight * SpriteScale;

	public CanvasPixelViewModel(int width, int height, short[] data = null)
	{
		PixelWidth = width;
		PixelHeight = height;
		PixelData = data ?? new short[width * height];
	}

	public void Fill(short[] pixelData)
	{
		if (pixelData.Length != PixelData.Length)
		{
			throw new NotSupportedException($"Need {PixelData.Length} pixels to fill, but was given {pixelData.Length} pixels.");
		}
		PixelData = pixelData;
		NotifyPropertyChanged("PixelData");
	}

	public void Draw(IPixelViewModel foreground, int x, int y)
	{
		if (foreground == null || x >= PixelWidth || y >= PixelHeight)
		{
			return;
		}
		int pixelWidth = foreground.PixelWidth;
		int pixelHeight = foreground.PixelHeight;
		short transparent = foreground.Transparent;
		int foregroundWidth = pixelWidth;
		int foregroundHeight = pixelHeight;
		short transparent2 = transparent;
		short[] foregroundData = foreground.PixelData;
		if (foregroundData == null || foregroundData.Length < foregroundWidth * foregroundHeight)
		{
			return;
		}
		pixelHeight = PixelWidth;
		pixelWidth = PixelHeight;
		short[] pixelData = PixelData;
		int width = pixelHeight;
		int height = pixelWidth;
		short[] data = pixelData;
		int start = Math.Max(x, 0);
		int end = Math.Min(x + foregroundWidth, width);
		if (end <= start)
		{
			return;
		}
		for (int yy = 0; yy < foregroundHeight; yy++)
		{
			if (y + yy < 0 || y + yy >= height)
			{
				continue;
			}
			if (transparent2 == -1)
			{
				Array.Copy(foregroundData, foregroundWidth * yy + start - x, data, width * (y + yy) + start, end - start);
				continue;
			}
			int sourceRow = foregroundWidth * yy;
			int destinationRow = width * (y + yy);
			for (int xx = start - x; xx < end - x; xx++)
			{
				short pixel = foregroundData[sourceRow + xx];
				if (pixel != transparent2)
				{
					data[destinationRow + x + xx] = pixel;
				}
			}
		}
		NotifyPropertyChanged("PixelData");
	}

	public void DrawBox(int x, int y, int size, short color)
	{
		DrawRect(x, y, size, size, color);
	}

	public void DrawRect(int x, int y, int width, int height, short color)
	{
		if (x + y * PixelWidth < PixelData.Length)
		{
			for (int i = 0; i < width - 1; i++)
			{
				PixelData[x + i + y * PixelWidth] = color;
				PixelData[x + width - 1 - i + (y + height - 1) * PixelWidth] = color;
			}
			for (int j = 0; j < height - 1; j++)
			{
				PixelData[x + (y + height - 1 - j) * PixelWidth] = color;
				PixelData[x + width - 1 + (y + j) * PixelWidth] = color;
			}
		}
	}

	public void DarkenRect(int x, int y, int width, int height, int darkness)
	{
		if (x + y * PixelWidth >= PixelData.Length)
		{
			return;
		}
		for (int i = 0; i < width - 1; i++)
		{
			int num = x + i + y * PixelWidth;
			int num2 = x + width - 1 - i + (y + height - 1) * PixelWidth;
			int p1 = num;
			int p2 = num2;
			if (p1 < PixelData.Length)
			{
				PixelData[p1] = Darken(PixelData[p1], darkness);
			}
			if (p2 < PixelData.Length)
			{
				PixelData[p2] = Darken(PixelData[p2], darkness);
			}
		}
		for (int j = 0; j < height - 1; j++)
		{
			int num = x + (y + height - 1 - j) * PixelWidth;
			int num3 = x + width - 1 + (y + j) * PixelWidth;
			int p3 = num;
			int p4 = num3;
			if (p3 < PixelData.Length)
			{
				PixelData[p3] = Darken(PixelData[p3], darkness);
			}
			if (p4 < PixelData.Length)
			{
				PixelData[p4] = Darken(PixelData[p4], darkness);
			}
		}
	}

	public static short Darken(short color, int amount)
	{
		int r = (color >> 10) & 0x1F;
		int g = (color >> 5) & 0x1F;
		int b = color & 0x1F;
		r = Math.Max(0, r - amount);
		g = Math.Max(0, g - amount);
		b = Math.Max(0, b - amount);
		return UncompressedPaletteColor.Pack(r, g, b);
	}

	public static short ShiftTowards(short color, (int r, int g, int b) targetColor, int amount)
	{
		(int, int, int) rgb = UncompressedPaletteColor.ToRGB(color);
		int dr = Math.Sign(targetColor.r - rgb.Item1);
		int dg = Math.Sign(targetColor.g - rgb.Item2);
		int db = Math.Sign(targetColor.b - rgb.Item3);
		rgb.Item1 = (rgb.Item1 + amount * dr).LimitToRange(0, 31);
		rgb.Item2 = (rgb.Item2 + amount * dg).LimitToRange(0, 31);
		rgb.Item3 = (rgb.Item3 + amount * db).LimitToRange(0, 31);
		return UncompressedPaletteColor.Pack(rgb.Item1, rgb.Item2, rgb.Item3);
	}
}
