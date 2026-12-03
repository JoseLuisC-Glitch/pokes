using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class MatchedWord : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position { get; }

	public string Name { get; }

	public int Length => 4;

	public MatchedWord(int source, int position, string name)
	{
		Source = source;
		Position = position;
		Name = name;
	}

	public bool Equals(IDataFormat other)
	{
		if (!(other is MatchedWord that))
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
