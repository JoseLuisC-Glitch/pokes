using System;

namespace HavenSoft.HexManiac.Core.ViewModels.DataFormats;

public class Integer : IDataFormatInstance, IDataFormat, IEquatable<IDataFormat>
{
	public int Source { get; }

	public int Position { get; }

	public int Value { get; }

	public int Length { get; }

	public bool IsUnused { get; init; }

	public Integer(int source, int position, int value, int length)
	{
		Source = source;
		Position = position;
		Value = value;
		Length = length;
	}

	public virtual bool Equals(IDataFormat other)
	{
		if (!(other is Integer that))
		{
			return false;
		}
		if (Source == that.Source && Position == that.Position && Value == that.Value)
		{
			return Length == that.Length;
		}
		return false;
	}

	public virtual bool CanStartWithCharacter(char input)
	{
		if (!char.IsNumber(input))
		{
			return input == '-';
		}
		return true;
	}

	public virtual void Visit(IDataFormatVisitor visitor, byte data)
	{
		visitor.Visit(this, data);
	}
}
