using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class BitArray : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	public static readonly string SharedFormatString = "|b[]";

	public int Source { get; }

	public int Position { get; }

	public int Length { get; }

	public string DisplayValue { get; }

	public BitArray(int source, int position, int length, string displayValue)
	{
		Source = source;
		Position = position;
		Length = length;
		DisplayValue = displayValue;
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is BitArray that))
		{
			return false;
		}
		if (Source == that.Source)
		{
			return Position == that.Position;
		}
		return false;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
