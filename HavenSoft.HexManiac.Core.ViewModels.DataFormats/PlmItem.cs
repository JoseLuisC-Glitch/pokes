using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class PlmItem : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position { get; }

	public int Length => 2;

	public int Level { get; }

	public int Move { get; }

	public string MoveName { get; }

	public override string ToString()
	{
		if (Level != 127 || Move != 511)
		{
			return $"{Level} {MoveName}";
		}
		return "[" + string.Empty + "]";
	}

	public PlmItem(int source, int position, int level, int move, string moveName)
	{
		int num = source;
		int num2 = position;
		Source = num;
		Position = num2;
		num2 = level;
		num = move;
		Level = num2;
		Move = num;
		MoveName = moveName;
	}

	public bool Equals(IDataFormat other)
	{
		return ToString() == other.ToString();
	}

	public void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
