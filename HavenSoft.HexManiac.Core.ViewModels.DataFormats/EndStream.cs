using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class EndStream : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position { get; }

	public int Length { get; }

	public EndStream(int source, int position, int length)
	{
		Source = source;
		Position = position;
		Length = length;
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is EndStream that))
		{
			return false;
		}
		int source = Source;
		int position = Position;
		int length = Length;
		int source2 = that.Source;
		int position2 = that.Position;
		int length2 = that.Length;
		if (source == source2 && position == position2)
		{
			return length == length2;
		}
		return false;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
