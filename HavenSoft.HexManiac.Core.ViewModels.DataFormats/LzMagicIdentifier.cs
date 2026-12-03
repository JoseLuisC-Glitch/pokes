using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class LzMagicIdentifier : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position => 0;

	public int Length => 1;

	public LzMagicIdentifier(int source)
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
