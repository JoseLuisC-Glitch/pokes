using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// A very small Thumb reader, just enough for the Intro Manager to find the numbers that the game's intro code uses
/// (the Pokémon of the speech, the songs...) without knowing where the code is: it follows calls and looks at how a register is filled before a call.
/// Everything here works on the raw bytes of the ROM and never throws for addresses outside of it.
/// </summary>
public static class IntroThumb
{
	public const int RomBase = 134217728;

	public static int Half(byte[] data, int address)
	{
		if (address < 0 || address + 1 >= data.Length)
		{
			return 0;
		}
		return data[address] | (data[address + 1] << 8);
	}

	public static int Word(byte[] data, int address)
	{
		if (address < 0 || address + 3 >= data.Length)
		{
			return 0;
		}
		return data[address] | (data[address + 1] << 8) | (data[address + 2] << 16) | (data[address + 3] << 24);
	}

	/// <summary>The destination of the 32-bit BL instruction at an address, or false if there is no BL there.</summary>
	public static bool TryBranchLink(byte[] data, int address, out int target)
	{
		target = -1;
		if (address < 0 || address + 3 >= data.Length)
		{
			return false;
		}
		int high = Half(data, address);
		if ((high & 0xF800) != 61440)
		{
			return false;
		}
		int low = Half(data, address + 2);
		if ((low & 0xF800) != 63488)
		{
			return false;
		}
		int offset = ((high & 0x7FF) << 12) | ((low & 0x7FF) << 1);
		if ((offset & 0x400000) != 0)
		{
			offset -= 8388608;
		}
		target = address + 4 + offset;
		return true;
	}

	/// <summary>The address of the literal that the 'ldr rX, [pc, #imm]' at an address loads, or -1 if the instruction is something else.</summary>
	public static int LiteralAddress(byte[] data, int address)
	{
		int half = Half(data, address);
		if ((half & 0xF800) != 18432)
		{
			return -1;
		}
		return ((address + 4) & -4) + (half & 0xFF) * 4;
	}

	/// <summary>The 'ldr rX, [pc, #imm]' instructions (up to 1 KB before the literal) that load the literal at an address.</summary>
	public static List<int> FindLiteralLoads(byte[] data, int literalAddress)
	{
		List<int> result = new List<int>();
		for (int address = Math.Max(0, literalAddress - 1024); address < literalAddress; address += 2)
		{
			if (LiteralAddress(data, address) == literalAddress)
			{
				result.Add(address);
			}
		}
		return result;
	}

	/// <summary>
	/// The first address of the function that contains an address: the closest 'push {..., lr}' before it.
	/// A compiler that has to save the high registers pushes twice (push {r4-r7, lr}, mov..., push {r7, lr}): then the first push counts.
	/// Returns -1 if there is none within 4 KB.
	/// </summary>
	public static int FunctionStart(byte[] data, int address)
	{
		address &= -2;
		int p = address;
		while (p >= 512 && p > address - 4096)
		{
			if ((Half(data, p) & 0xFF00) == 46336)
			{
				while (true)
				{
					int earlier = -1;
					int[] array = new int[4] { 2, 4, 6, 8 };
					foreach (int back in array)
					{
						if ((Half(data, p - back) & 0xFF00) == 46336)
						{
							earlier = p - back;
							break;
						}
					}
					if (earlier < 0)
					{
						break;
					}
					p = earlier;
				}
				return p;
			}
			p -= 2;
		}
		return -1;
	}

	/// <summary>
	/// What an instruction does: the registers it reads and writes (bit masks, bit 0 is r0) and whether it can change the flow of the program (branches, calls, returns).
	/// Returns false for an instruction that isn't understood.
	/// </summary>
	public static bool Describe(int half, out int reads, out int writes, out bool flow)
	{
		reads = (writes = 0);
		flow = false;
		int t = half >> 11;
		int rd = half & 7;
		int rs = (half >> 3) & 7;
		int rn = (half >> 6) & 7;
		int rd8 = (half >> 8) & 7;
		int list = half & 0xFF;
		switch (t)
		{
		case 0:
		case 1:
		case 2:
			reads = 1 << rs;
			writes = 1 << rd;
			return true;
		case 3:
			if ((half & 0x400) != 0)
			{
				reads = 1 << rs;
			}
			else
			{
				reads = (1 << rs) | (1 << rn);
			}
			writes = 1 << rd;
			return true;
		case 4:
			writes = 1 << rd8;
			return true;
		case 5:
			reads = 1 << rd8;
			return true;
		case 6:
		case 7:
			reads = (writes = 1 << rd8);
			return true;
		case 8:
			if ((half & 0xFC00) == 16384)
			{
				switch ((half >> 6) & 0xF)
				{
				case 8:
				case 10:
				case 11:
					reads = (1 << rd) | (1 << rs);
					return true;
				case 9:
				case 15:
					reads = 1 << rs;
					writes = 1 << rd;
					return true;
				default:
					reads = (1 << rd) | (1 << rs);
					writes = 1 << rd;
					return true;
				}
			}
			if ((half & 0xFC00) == 17408)
			{
				int op = (half >> 8) & 3;
				int rdh = (half & 7) | ((half >> 4) & 8);
				int rsh = (half >> 3) & 0xF;
				switch (op)
				{
				case 3:
					reads = 1 << rsh;
					flow = true;
					return true;
				case 1:
					reads = (1 << rdh) | (1 << rsh);
					return true;
				case 2:
					reads = 1 << rsh;
					writes = 1 << rdh;
					if (rdh == 15)
					{
						flow = true;
					}
					return true;
				default:
					reads = (1 << rdh) | (1 << rsh);
					writes = 1 << rdh;
					if (rdh == 15)
					{
						flow = true;
					}
					return true;
				}
			}
			return false;
		case 9:
			writes = 1 << rd8;
			return true;
		case 10:
			if (((half >> 9) & 7) == 3)
			{
				reads = (1 << rs) | (1 << rn);
				writes = 1 << rd;
			}
			else
			{
				reads = (1 << rd) | (1 << rs) | (1 << rn);
			}
			return true;
		case 11:
			reads = (1 << rs) | (1 << rn);
			writes = 1 << rd;
			return true;
		case 12:
		case 14:
		case 16:
			reads = (1 << rd) | (1 << rs);
			return true;
		case 13:
		case 15:
		case 17:
			reads = 1 << rs;
			writes = 1 << rd;
			return true;
		case 18:
			reads = 1 << rd8;
			return true;
		case 19:
			writes = 1 << rd8;
			return true;
		case 20:
		case 21:
			writes = 1 << rd8;
			return true;
		case 22:
		case 23:
			if ((half & 0xFF00) == 45056)
			{
				return true;
			}
			if ((half & 0xFE00) == 46080)
			{
				reads = list;
				return true;
			}
			if ((half & 0xFE00) == 48128)
			{
				writes = list;
				flow = (half & 0x100) != 0;
				return true;
			}
			return false;
		case 24:
			reads = (1 << rd8) | list;
			writes = 1 << rd8;
			return true;
		case 25:
			reads = 1 << rd8;
			writes = (1 << rd8) | list;
			return true;
		case 26:
		case 27:
			flow = true;
			return true;
		case 28:
		case 29:
			flow = true;
			return true;
		case 30:
		case 31:
			reads = (writes = 15);
			flow = true;
			return true;
		default:
			return false;
		}
	}

	/// <summary>
	/// What register 'register' holds when the instruction at 'use' runs, if it is a plain constant: 'movs r, #imm' (optionally followed, anywhere before the use, by 'lsls r, r, #k' or 'adds r, #imm'),
	/// or 'ldr r, [pc, #imm]'. Looks back up to 'maxInstructions' instructions and gives up (null) at the first call, branch or anything it does not understand.
	/// </summary>
	public static IntroConstant FindConstant(byte[] data, int use, int register, int maxInstructions = 48)
	{
		if (register < 0 || register > 7)
		{
			return null;
		}
		int secondAddress = -1;
		int secondKind = 0;
		int p = use - 2;
		int n = 0;
		while (n < maxInstructions && p >= 0)
		{
			int half = Half(data, p);
			if (!Describe(half, out var reads, out var writes, out var flow))
			{
				return null;
			}
			if (flow)
			{
				return null;
			}
			if ((writes & (1 << register)) != 0)
			{
				int type = half >> 11;
				if (type == 4 && ((half >> 8) & 7) == register)
				{
					return new IntroImmediate(p, register, secondAddress, secondKind);
				}
				if (type == 9 && ((half >> 8) & 7) == register)
				{
					if (secondKind != 0)
					{
						return null;
					}
					int literal = LiteralAddress(data, p);
					if (literal >= 0)
					{
						return new IntroLiteral(literal, p);
					}
					return null;
				}
				if (secondKind != 0)
				{
					return null;
				}
				if (type == 0 && ((half >> 3) & 7) == register && (half & 7) == register && ((half >> 6) & 0x1F) > 0)
				{
					secondKind = 1;
					secondAddress = p;
				}
				else
				{
					if (type != 6 || ((half >> 8) & 7) != register)
					{
						return null;
					}
					secondKind = 2;
					secondAddress = p;
				}
			}
			else if (secondKind != 0 && (reads & (1 << register)) != 0)
			{
				return null;
			}
			n++;
			p -= 2;
		}
		return null;
	}
}
