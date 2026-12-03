using System;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Ruby and Sapphire read the position data of the Pokémon's picture (4 bytes per Pokémon) as 'table + offset': the table address is in a literal and the offset is built in a register
/// (the Pokémon number times 4). The number is the entry's index again. A new number is written by choosing an offset the instructions can hold and moving the literal by the rest,
/// so the sum is always the address of the entry.
/// </summary>
public class IntroOffsetTablePointer : IntroConstant
{
	public int TableStart { get; }

	public int Stride { get; }

	public int Count { get; }

	/// <summary>The 'movs' (and 'lsls' or 'adds') that builds the offset.</summary>
	public IntroImmediate Offset { get; }

	public override string Limit => $"0 to {Count - 1}";

	public override int MaxValue => Count - 1;

	public IntroOffsetTablePointer(int literalAddress, int tableStart, int stride, int count, IntroImmediate offset)
		: base(literalAddress)
	{
		TableStart = tableStart;
		Stride = stride;
		Count = count;
		Offset = offset;
	}

	public override int Read(byte[] data)
	{
		int sum = IntroThumb.Word(data, Address) - 134217728 + Offset.Read(data) - TableStart;
		if (sum >= 0 && sum % Stride == 0)
		{
			return sum / Stride;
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
		int offset = Math.Min(Stride * value, 508);
		Offset.Write(model, token, offset);
		IntroEdit.Repoint(model, token, Address, TableStart + Stride * value - offset);
	}

	public override string Describe(byte[] data)
	{
		return $"pointer plus offset to table entry {Read(data)} at {Address:X6}";
	}
}
