using System;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>A number in code made with 'movs r, #imm', optionally followed by 'lsls r, r, #k' (imm times a power of 2) or 'adds r, #imm' (a sum).</summary>
public class IntroImmediate : IntroConstant
{
	public const int SecondNone = 0;

	public const int SecondShift = 1;

	public const int SecondAdd = 2;

	public int Register { get; }

	/// <summary>The 'lsls' or 'adds' that follows the 'movs' (maybe with other instructions in between), or -1.</summary>
	public int SecondAddress { get; }

	public int SecondKind { get; }

	public override string Limit
	{
		get
		{
			if (SecondKind != 0)
			{
				return "0 to 510, or a number made from a byte times a power of two";
			}
			return "0 to 255";
		}
	}

	public override int MaxValue
	{
		get
		{
			if (SecondKind != 0)
			{
				return 510;
			}
			return 255;
		}
	}

	public IntroImmediate(int movAddress, int register, int secondAddress, int secondKind)
		: base(movAddress)
	{
		Register = register;
		SecondAddress = ((secondKind == 0) ? (-1) : secondAddress);
		SecondKind = secondKind;
	}

	public override int Read(byte[] data)
	{
		int first = IntroThumb.Half(data, Address) & 0xFF;
		if (SecondKind == 0)
		{
			return first;
		}
		int second = IntroThumb.Half(data, SecondAddress);
		if (!IsAdd(second))
		{
			return first << (second >> 6);
		}
		return first + (second & 0xFF);
	}

	/// <summary>
	/// Finds 'imm' and 'shift' with imm shifted left by shift equal to the number (the largest shift is used): not all numbers have one.
	/// </summary>
	public static bool TryShift(int value, out int imm, out int shift)
	{
		imm = 0;
		shift = 0;
		if (value < 0)
		{
			return false;
		}
		if (value == 0)
		{
			return true;
		}
		shift = 30;
		while (shift >= 0)
		{
			if ((value & ((1 << shift) - 1)) == 0 && value >> shift <= 255 && value >> shift > 0)
			{
				imm = value >> shift;
				return true;
			}
			shift--;
		}
		shift = 0;
		return false;
	}

	private static bool IsAdd(int half)
	{
		return half >> 11 == 6;
	}

	public override bool CanHold(int value)
	{
		if (value < 0)
		{
			return false;
		}
		if (SecondKind == 0)
		{
			return value <= 255;
		}
		if (value <= 510)
		{
			return true;
		}
		int imm;
		int shift;
		return TryShift(value, out imm, out shift);
	}

	public override void Write(IDataModel model, ModelDelta token, int value)
	{
		if (!CanHold(value))
		{
			throw new ArgumentOutOfRangeException("value", $"{value} does not fit in the instructions at {Address:X6}.");
		}
		int first;
		int second;
		if (SecondKind == 0)
		{
			first = value;
			second = 0;
		}
		else if (value <= 510)
		{
			first = Math.Min(value, 255);
			second = 0x3000 | (Register << 8) | (value - first);
		}
		else
		{
			TryShift(value, out first, out var shift);
			second = (shift << 6) | (Register << 3) | Register;
		}
		WriteHalf(model, token, Address, 0x2000 | (Register << 8) | first);
		if (SecondKind != 0)
		{
			WriteHalf(model, token, SecondAddress, second);
		}
	}

	private static void WriteHalf(IDataModel model, ModelDelta token, int address, int half)
	{
		token.ChangeData(model, address, new byte[2]
		{
			(byte)half,
			(byte)(half >> 8)
		});
	}

	public override string Describe(byte[] data)
	{
		string text = $"movs r{Register}, #{IntroThumb.Half(data, Address) & 0xFF} at {Address:X6}";
		if (SecondKind != 0)
		{
			int second = IntroThumb.Half(data, SecondAddress);
			text += (IsAdd(second) ? $", adds #{second & 0xFF} at {SecondAddress:X6}" : $", lsls #{(second >> 6) & 0x1F} at {SecondAddress:X6}");
		}
		return text;
	}
}
