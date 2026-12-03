using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

/// <summary>
/// Represents a token that can be changed into an end-of-stream character for a TableStream with an explicit End token.
/// End-of-stream tokens are always represented as []
/// </summary>
public class StreamEndDecorator : IDataFormatDecorator, IDataFormat, IEquatable<IDataFormat>
{
	public IDataFormat OriginalFormat { get; }

	public StreamEndDecorator(IDataFormat inner)
	{
		OriginalFormat = inner;
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is StreamEndDecorator that))
		{
			return false;
		}
		return that.OriginalFormat.Equals(OriginalFormat);
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
