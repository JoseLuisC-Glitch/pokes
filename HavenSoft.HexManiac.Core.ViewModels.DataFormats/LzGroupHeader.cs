using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class LzGroupHeader : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position => 0;

	public int Length => 1;

	public LzGroupHeader(int source)
	{
		Source = source;
	}

	public bool Equals(IDataFormat other)
	{
		return other is LzMagicIdentifier;
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
