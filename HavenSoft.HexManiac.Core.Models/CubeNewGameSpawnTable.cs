using System;
using System.Runtime.CompilerServices;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// The 16 byte table of CUBE that says where a new game starts: char magic[8]="CUBESPWN"; u8 mapGroup; u8 mapNum; s16 x; s16 y; u8 shakeTruck; u8 padding.
/// Found by the anchor 'cube.newgame.spawn' first; a ROM whose metadata has no such anchor (an older .toml) is searched for the magic once, and the answer is kept.
/// Nothing is ever written to the metadata here. ROMs without the table (vanilla, FireRed, an older CUBE) answer "not found" (-1) and every other member is tolerant.
/// </summary>
public static class CubeNewGameSpawnTable
{
	private sealed class Box
	{
		public int Address;
	}

	public const string Anchor = "cube.newgame.spawn";

	public const string Magic = "CUBESPWN";

	public const int Length = 16;

	private const int MapGroupOffset = 8;

	private const int MapNumOffset = 9;

	private const int XOffset = 10;

	private const int YOffset = 12;

	private const int ShakeOffset = 14;

	private static readonly ConditionalWeakTable<IDataModel, Box> searched = new ConditionalWeakTable<IDataModel, Box>();

	/// <summary>The address of the table, or -1 if this ROM does not have it.</summary>
	public static int Find(IDataModel model)
	{
		if (model == null)
		{
			return -1;
		}
		try
		{
			int anchored = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "cube.newgame.spawn");
			if (anchored != -134217728 && anchored >= 0 && HasMagic(model.RawData, anchored))
			{
				return anchored;
			}
		}
		catch (Exception)
		{
		}
		Box box = searched.GetValue(model, (IDataModel key) => new Box
		{
			Address = Search(key.RawData)
		});
		if (box.Address == -1 || !HasMagic(model.RawData, box.Address))
		{
			return -1;
		}
		return box.Address;
	}

	public static bool IsAvailable(IDataModel model)
	{
		return Find(model) != -1;
	}

	/// <summary>The first place in the data where the magic is followed by room for the rest of the table, or -1.</summary>
	public static int Search(byte[] data)
	{
		if (data == null)
		{
			return -1;
		}
		byte first = (byte)"CUBESPWN"[0];
		for (int i = 0; i + 16 <= data.Length; i++)
		{
			if (data[i] == first && HasMagic(data, i))
			{
				return i;
			}
		}
		return -1;
	}

	private static bool HasMagic(byte[] data, int address)
	{
		if (address < 0 || address + 16 > data.Length)
		{
			return false;
		}
		for (int i = 0; i < "CUBESPWN".Length; i++)
		{
			if (data[address + i] != "CUBESPWN"[i])
			{
				return false;
			}
		}
		return true;
	}

	/// <summary>The spawn the ROM has, or null if there is no table.</summary>
	public static CubeNewGameSpawn Read(IDataModel model)
	{
		int address = Find(model);
		if (address == -1)
		{
			return null;
		}
		byte[] data = model.RawData;
		return new CubeNewGameSpawn(data[address + 8], data[address + 9], (short)(data[address + 10] | (data[address + 10 + 1] << 8)), (short)(data[address + 12] | (data[address + 12 + 1] << 8)), data[address + 14] != 0);
	}

	/// <summary>Writes the whole spawn (the caller closes the undo step). Returns false, changing nothing, if there is no table.</summary>
	public static bool Write(IDataModel model, ModelDelta token, CubeNewGameSpawn spawn)
	{
		int address = Find(model);
		if (address == -1)
		{
			return false;
		}
		int mapGroup = spawn.MapGroup;
		if (mapGroup >= 0 && mapGroup <= 255)
		{
			mapGroup = spawn.MapNum;
			if (mapGroup >= 0 && mapGroup <= 255)
			{
				mapGroup = spawn.X;
				if (mapGroup >= -32768 && mapGroup <= 32767)
				{
					mapGroup = spawn.Y;
					if (mapGroup >= -32768 && mapGroup <= 32767)
					{
						Put(8, spawn.MapGroup);
						Put(9, spawn.MapNum);
						Put(10, spawn.X);
						Put(11, spawn.X >> 8);
						Put(12, spawn.Y);
						Put(13, spawn.Y >> 8);
						Put(14, spawn.ShakeTruck ? 1 : 0);
						return true;
					}
				}
				throw new ArgumentOutOfRangeException("spawn", "X and Y must fit in a signed 16 bit number.");
			}
		}
		throw new ArgumentOutOfRangeException("spawn", "The map group and number must fit in a byte.");
		void Put(int offset, int value)
		{
			if (model.RawData[address + offset] != (byte)value)
			{
				token.ChangeData(model, address + offset, (byte)value);
			}
		}
	}
}
