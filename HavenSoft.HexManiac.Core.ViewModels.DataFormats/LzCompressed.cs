using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class LzCompressed : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position { get; }

	public int Length => 2;

	public int RunLength { get; }

	public int RunOffset { get; }

	public LzCompressed(int source, int position, int runLength, int runOffset)
	{
		Source = source;
		Position = position;
		RunLength = runLength;
		RunOffset = runOffset;
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is LzCompressed that))
		{
			return false;
		}
		if (Source == that.Source && Position == that.Position && RunLength == that.RunLength)
		{
			return RunOffset == that.RunOffset;
		}
		return false;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
