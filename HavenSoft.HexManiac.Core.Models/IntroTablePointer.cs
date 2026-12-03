using System;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// An address in code that points into a table of fixed-size entries at the entry of the number (FireRed's intro points at the picture and the palette of its Pokémon by table entry).
/// The number is the entry's index; changing it moves the pointer to another entry.
/// </summary>
public class IntroTablePointer : IntroConstant
{
	public int TableStart { get; }

	public int Stride { get; }

	public int Count { get; }

	public override string Limit => $"0 to {Count - 1}";

	public override int MaxValue => Count - 1;

	public IntroTablePointer(int literalAddress, int tableStart, int stride, int count)
		: base(literalAddress)
	{
		TableStart = tableStart;
		Stride = stride;
		Count = count;
	}

	public override int Read(byte[] data)
	{
		int pointer = IntroThumb.Word(data, Address) - 134217728 - TableStart;
		if (pointer >= 0 && pointer % Stride == 0)
		{
			return pointer / Stride;
		}
		return -1;
	}

	public override bool CanHold(int value)
	{
		if (value >= 0)
		{
			return value < Count;
		}
		return false;
	}

	public override void Write(IDataModel model, ModelDelta token, int value)
	{
		if (!CanHold(value))
		{
			throw new ArgumentOutOfRangeException("value", $"{value} is not an entry of the table at {TableStart:X6}.");
		}
		IntroEdit.Repoint(model, token, Address, TableStart + Stride * value);
	}

	public override string Describe(byte[] data)
	{
		return $"pointer to table entry {Read(data)} at {Address:X6}";
	}
}
