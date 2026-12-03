using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// CUBE (pokeemerald-expansion) checks its data while the game runs and shows a blue error screen when a check fails
/// ("invalid ability num 4 for species 25", "INVALID ITEM", ...). The checks are meant for the people who build the game from source:
/// a hacked ROM (a randomizer, data edited by hand) trips them for data the game can play with perfectly well.
///
/// The screen is drawn by one function (src/assertf.c). It is reached through two small wrappers: one for the checks the game can go on after
/// (level 0, nearly 1500 of them) and one for failures it can't survive (level 1: out of memory and the like, a handful). This finds the level-0 wrapper
/// by its shape and makes it return at once, so the checks still run but nothing is shown and the game simply goes on. The level-1 wrapper stays.
/// Nothing here knows an address: it is found again in every CUBE build. Apply CUBE and Update CUBE do this to every ROM they make.
/// </summary>
public static class CubeErrorScreen
{
	private static readonly byte[] sourceFile = Encoding.ASCII.GetBytes("src/assertf.c:");

	private const int RomBase = 134217728;

	private const ushort PushR1R2R3 = 46094;

	private const ushort BxLr = 18288;

	private static int Half(byte[] data, int p)
	{
		return data[p] | (data[p + 1] << 8);
	}

	private static int Word(byte[] data, int p)
	{
		return data[p] | (data[p + 1] << 8) | (data[p + 2] << 16) | (data[p + 3] << 24);
	}

	/// <summary>The address of the wrapper that shows the screen for the checks the game can go on after, or -1 when this is not a ROM with that code.</summary>
	public static int Find(byte[] data)
	{
		List<int> wrappers = FindAll(data);
		if (wrappers.Count <= 0)
		{
			return -1;
		}
		return wrappers[0];
	}

	/// <summary>Every wrapper that shows the screen for the checks the game can go on after (a build normally has one; a compiler may make two copies).</summary>
	public static List<int> FindAll(byte[] data)
	{
		List<int> wrappers = new List<int>();
		if (data == null || data.Length < 4096)
		{
			return wrappers;
		}
		int drawer = FindDrawer(data);
		if (drawer < 0)
		{
			return wrappers;
		}
		for (int p = 512; p < data.Length - 4; p += 2)
		{
			if (!TryBranchLink(data, p, out var target) || target > drawer || drawer - target > 64 || (Half(data, target) & 0xFF00) != 46336)
			{
				continue;
			}
			int level = -1;
			int start = -1;
			int q = p - 2;
			while (q >= p - 32 && q >= 0)
			{
				int half = Half(data, q);
				if ((half & 0xFF00) == 8192 && level < 0)
				{
					level = half & 0xFF;
				}
				if (half == 46094 || half == 18288)
				{
					start = q;
					break;
				}
				q -= 2;
			}
			if (start >= 0 && level == 0 && !wrappers.Contains(start))
			{
				wrappers.Add(start);
			}
		}
		return wrappers;
	}

	/// <summary>The function that draws the screen is the one that loads the pointer to its own "src/assertf.c:" text: this is the address of that load.</summary>
	private static int FindDrawer(byte[] data)
	{
		int text = new ReadOnlySpan<byte>(data).IndexOf(new ReadOnlySpan<byte>(sourceFile));
		if (text < 0)
		{
			return -1;
		}
		for (int lit = 512; lit < data.Length - 4; lit += 4)
		{
			if (Word(data, lit) != 134217728 + text)
			{
				continue;
			}
			for (int p = Math.Max(512, lit - 1024); p < lit; p += 2)
			{
				int half = Half(data, p);
				if ((half & 0xF800) == 18432 && ((p + 4) & -4) + (half & 0xFF) * 4 == lit)
				{
					return p;
				}
			}
		}
		return -1;
	}

	private static bool TryBranchLink(byte[] data, int p, out int target)
	{
		target = -1;
		int h1 = Half(data, p);
		int h2 = Half(data, p + 2);
		if ((h1 & 0xF800) != 61440 || (h2 & 0xF800) != 63488)
		{
			return false;
		}
		int offset = ((h1 & 0x7FF) << 12) | ((h2 & 0x7FF) << 1);
		if ((offset & 0x400000) != 0)
		{
			offset -= 8388608;
		}
		target = p + 4 + offset;
		if (target >= 512)
		{
			return target < data.Length - 2;
		}
		return false;
	}

	public static bool IsDisabled(byte[] data, int wrapper)
	{
		if (wrapper >= 0)
		{
			return Half(data, wrapper) == 18288;
		}
		return false;
	}

	/// <summary>True when the ROM has the screen's code and every way into it is off.</summary>
	public static bool IsDisabled(byte[] data)
	{
		List<int> all = FindAll(data);
		if (all.Count > 0)
		{
			return all.All((int wrapper) => IsDisabled(data, wrapper));
		}
		return false;
	}

	/// <summary>Makes every wrapper return at once. Returns false when the ROM has no such code or it is disabled already.</summary>
	public static bool Disable(IDataModel model, ModelDelta token)
	{
		bool changed = false;
		foreach (int wrapper in FindAll(model.RawData))
		{
			if (!IsDisabled(model.RawData, wrapper))
			{
				model.WriteMultiByteValue(wrapper, 2, token, 18288);
				changed = true;
			}
		}
		return changed;
	}

	/// <summary>The same on plain bytes (for a ROM that is being built).</summary>
	public static bool Disable(byte[] data)
	{
		bool changed = false;
		foreach (int wrapper in FindAll(data))
		{
			if (!IsDisabled(data, wrapper))
			{
				data[wrapper] = 112;
				data[wrapper + 1] = 71;
				changed = true;
			}
		}
		return changed;
	}
}
