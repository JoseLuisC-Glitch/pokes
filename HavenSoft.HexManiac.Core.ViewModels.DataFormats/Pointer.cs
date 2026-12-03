using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class Pointer : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	public const int NULL = -134217728;

	public int Source { get; }

	public int Position { get; }

	public int Destination { get; }

	public int OffsetValue { get; }

	public int Length => 4;

	public bool HasError { get; }

	public string DestinationName { get; }

	public string DestinationAsText
	{
		get
		{
			string destination = DestinationName;
			if (string.IsNullOrEmpty(destination))
			{
				destination = Destination.ToString("X6");
			}
			string offset = string.Empty;
			if (OffsetValue > 0)
			{
				offset = "+" + OffsetValue.ToString("X1");
			}
			if (OffsetValue < 0)
			{
				offset = "-" + (-OffsetValue).ToString("X1");
			}
			return "<" + destination + offset + ">";
		}
	}

	public Pointer(int source, int positionInPointer, int destination, int offset, string destinationName, bool hasError)
	{
		Source = source;
		Position = positionInPointer;
		Destination = destination;
		OffsetValue = offset;
		DestinationName = destinationName;
		HasError = hasError;
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is Pointer pointer))
		{
			return false;
		}
		if (pointer.Source == Source && pointer.Position == Position)
		{
			return pointer.Destination == Destination;
		}
		return false;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
