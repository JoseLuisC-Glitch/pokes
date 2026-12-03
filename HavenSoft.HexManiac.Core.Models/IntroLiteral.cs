using System;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>A number in code that is loaded from the literal pool next to the function: 'ldr r, [pc, #imm]'. It can hold any number.</summary>
public class IntroLiteral : IntroConstant
{
	/// <summary>The 'ldr' that loads the literal.</summary>
	public int LoadAddress { get; }

	/// <summary>How many 'ldr' instructions load this literal (more than one means that other code shares the number).</summary>
	public int Loads { get; set; } = 1;

	public override string Limit => "0 to 65535";

	public override int MaxValue => 65535;

	public IntroLiteral(int literalAddress, int loadAddress)
		: base(literalAddress)
	{
		LoadAddress = loadAddress;
	}

	public override int Read(byte[] data)
	{
		return IntroThumb.Word(data, Address);
	}

	public override bool CanHold(int value)
	{
		if (value >= 0)
		{
			return value <= 65535;
		}
		return false;
	}

	public override void Write(IDataModel model, ModelDelta token, int value)
	{
		if (!CanHold(value))
		{
			throw new ArgumentOutOfRangeException("value", $"{value} does not fit in the literal at {Address:X6}.");
		}
		model.WriteValue(token, Address, value);
	}

	public override string Describe(byte[] data)
	{
		return $"literal {IntroThumb.Word(data, Address)} at {Address:X6} (loaded at {LoadAddress:X6})";
	}
}
