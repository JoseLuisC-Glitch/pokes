using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class UncompressedPaletteColor : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position { get; }

	public int Length => 2;

	public short Color { get; }

	public int R { get; }

	public int G { get; }

	public int B { get; }

	public UncompressedPaletteColor(int source, int position, short color)
	{
		short num = color;
		Source = source;
		Position = position;
		Color = num;
		(R, G, B) = ToRGB(color);
	}

	public static string Convert(short color)
	{
		var (r, g, b) = ToRGB(color);
		return $"{r}:{g}:{b}";
	}

	public static (int r, int g, int b) ToRGB(short color)
	{
		int item = (color >> 10) & 0x1F;
		int g = (color >> 5) & 0x1F;
		int b = color & 0x1F;
		return (r: item, g: g, b: b);
	}

	public static short Pack(int red, int green, int blue)
	{
		return (short)((red << 10) | (green << 5) | blue);
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is UncompressedPaletteColor that))
		{
			return false;
		}
		if (Source == that.Source && Position == that.Position)
		{
			return Color == that.Color;
		}
		return false;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}

	public override string ToString()
	{
		return Convert(Color);
	}
}
