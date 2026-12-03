using System;
using System.Runtime.CompilerServices;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Where a new game starts in Emerald and the games made from it, without any table: the game sends the player to the truck with a call to SetWarpDestination (WarpToTruck), starts the
/// truck scene (the field callback of CB2_NewGame) and runs a script that resets the map flags (NewGameInitData). A start somewhere else changes these three things, found by their code:
/// <list type="bullet">
/// <item>the map, X and Y of the call (X and Y are one byte each there, so a tile from 0 to 127);</item>
/// <item>the field callback, from the truck scene to the normal fade in;</item>
/// <item>the script, which gets a new first part that runs the old script and then sets what the truck scene and the walk into the house set (Mom's moving in scene is next to play).</item>
/// </list>
/// The new script and the old values are kept together in one block of free space, so that choosing the truck again puts the game back as it was.
/// Nothing here knows an address: the code is found by its shape, and a game whose start scripts are not the original ones (other flags) is refused.
/// </summary>
public static class EmeraldSpawnPatch
{
	/// <summary>Where the pieces are in the code.</summary>
	public class Layout
	{
		/// <summary>The first of the 6 instructions of WarpToTruck that make the arguments.</summary>
		public int Warp;

		/// <summary>The literal of NewGameInitData that holds the pointer of the script that resets the map flags.</summary>
		public int ScriptLiteral;

		/// <summary>The literal of CB2_NewGame that holds the field callback.</summary>
		public int CallbackLiteral;

		/// <summary>The normal fade in callback (FieldCB_WarpExitFadeFromBlack), as a thumb address.</summary>
		public int FadeCallback;

		/// <summary>How many bytes the arguments of the call take (12 in the original code of Emerald, a little more or less elsewhere).</summary>
		public int WarpLength = 12;

		/// <summary>FireRed and LeafGreen: the game only walks into the player's room, there is no truck scene or script to change, so only the call is written.</summary>
		public bool Simple;

		/// <summary>False if the place was found and can be read, but the code around it is not the one that this class knows how to rewrite.</summary>
		public bool CanWrite = true;
	}

	private sealed class Cache
	{
		public Layout Layout;

		public bool Searched;
	}

	public const int MaxTile = 127;

	public const string BlockMagic = "CUBHMASP";

	private const int BlockCallback = 8;

	private const int BlockScript = 12;

	private const int BlockWarp = 16;

	private const int BlockBody = 28;

	private static readonly byte[] OriginalMale = Hex("9f0100169240010029f70229fa0229100329df02293103168c4001003f0009ff03000a006b02");

	private static readonly byte[] OriginalFemale = Hex("9f0200169240020029f60229f90229110329e00229320316824001003f0009ff0c000a006b02");

	private static readonly byte[] ScriptTemplate = Hex("04de152708a0210d8000000601f31727089f020029f60229110329e00229320316824001003f0009ff0c000a00050f1827089f010029f70229100329df02293103168c4001003f0009ff03000a0029fa0229f90229f00216924003002a640303");

	private const int ScriptCallAt = 1;

	private const int ScriptMaleAt = 13;

	private const int ScriptCommonAt = 46;

	private const int ScriptMaleOffset = 50;

	private const int ScriptCommonOffset = 78;

	private static readonly ConditionalWeakTable<IDataModel, Cache> cache = new ConditionalWeakTable<IDataModel, Cache>();

	private static byte[] Hex(string text)
	{
		byte[] result = new byte[text.Length / 2];
		for (int i = 0; i < result.Length; i++)
		{
			result[i] = Convert.ToByte(text.Substring(i * 2, 2), 16);
		}
		return result;
	}

	/// <summary>The places of the pieces, or null if this ROM's start code is not the one of Emerald. The answer stays the same when the ROM is edited here (the places don't move).</summary>
	public static Layout Find(IDataModel model)
	{
		if (model == null || model.Count < 4096)
		{
			return null;
		}
		Cache entry = cache.GetValue(model, (IDataModel key) => new Cache());
		if (!entry.Searched)
		{
			entry.Searched = true;
			try
			{
				entry.Layout = Search(model.RawData);
			}
			catch (Exception)
			{
				entry.Layout = null;
			}
		}
		return entry.Layout;
	}

	private static int Half(byte[] data, int address)
	{
		return IntroThumb.Half(data, address);
	}

	private static Layout Search(byte[] data)
	{
		return SearchOriginal(data) ?? SearchGeneric(data);
	}

	private static Layout SearchOriginal(byte[] data)
	{
		int scriptLiteral = -1;
		int initData = -1;
		int legacy = FindWarpToTruck(data, out var warpFunction);
		int warp;
		int target2;
		if (legacy >= 0)
		{
			warp = legacy;
			if (!HasOriginalScripts(data))
			{
				return null;
			}
			for (int p = 512; p < data.Length - 12; p += 2)
			{
				if (!IntroThumb.TryBranchLink(data, p, out var target) || target != warpFunction || (Half(data, p + 4) & 0xF800) != 18432 || !IntroThumb.TryBranchLink(data, p + 6, out target2))
				{
					continue;
				}
				int literal = IntroThumb.LiteralAddress(data, p + 4);
				if (literal >= 0 && IsPointer(data, literal))
				{
					if (scriptLiteral != -1)
					{
						return null;
					}
					scriptLiteral = literal;
					initData = IntroThumb.FunctionStart(data, p);
				}
			}
		}
		else
		{
			warp = -1;
			if (!HasOriginalScripts(data))
			{
				return null;
			}
			for (int i = 512; i < data.Length - 32; i += 2)
			{
				if (!IsAnyArguments(data, i) || !IntroThumb.TryBranchLink(data, i + 12, out target2) || !IntroThumb.TryBranchLink(data, i + 16, out target2) || (Half(data, i + 20) & 0xF800) != 18432 || !IntroThumb.TryBranchLink(data, i + 22, out target2))
				{
					continue;
				}
				int literal2 = IntroThumb.LiteralAddress(data, i + 20);
				if (literal2 >= 0 && IsPointer(data, literal2))
				{
					if (warp != -1)
					{
						return null;
					}
					warp = i;
					scriptLiteral = literal2;
					initData = IntroThumb.FunctionStart(data, i);
				}
			}
		}
		if (warp < 0 || scriptLiteral < 0 || initData < 0)
		{
			return null;
		}
		int callbackLiteral = -1;
		for (int j = 512; j < data.Length - 64; j += 2)
		{
			if (!IntroThumb.TryBranchLink(data, j, out var target3) || (target3 != initData && target3 != initData - 2 && target3 != initData - 4))
			{
				continue;
			}
			for (int q = j + 4; q < j + 48; q += 2)
			{
				if ((Half(data, q) & 0xF800) != 18432 || (Half(data, q + 2) & 0xF800) != 18432 || Half(data, q + 4) != (0x6000 | (((Half(data, q) >> 8) & 7) << 3) | ((Half(data, q + 2) >> 8) & 7)))
				{
					continue;
				}
				int literal3 = IntroThumb.LiteralAddress(data, q + 2);
				if (literal3 >= 0 && (IntroThumb.Word(data, literal3) & 1) != 0)
				{
					if (callbackLiteral != -1)
					{
						return null;
					}
					callbackLiteral = literal3;
					break;
				}
			}
		}
		if (callbackLiteral < 0)
		{
			return null;
		}
		int fade = FindFadeCallback(data);
		if (fade < 0)
		{
			return null;
		}
		return new Layout
		{
			Warp = warp,
			ScriptLiteral = scriptLiteral,
			CallbackLiteral = callbackLiteral,
			FadeCallback = fade
		};
	}

	/// <summary>Reads what the instructions that make the arguments of SetWarpDestination(group, map, warpId, x, y) end up with: movs, negs, adds #0, mov and str [sp]. False for any other instruction or if something stays unknown.</summary>
	private static bool TryDecodeArguments(byte[] data, int start, int length, out int group, out int map, out int x, out int y)
	{
		group = (map = (x = (y = -1)));
		if (length < 4 || (length & 1) != 0 || start < 0 || start + length > data.Length)
		{
			return false;
		}
		int?[] regs = new int?[8];
		int? stack = null;
		for (int a = start; a < start + length; a += 2)
		{
			int h = Half(data, a);
			if (h == 18112)
			{
				continue;
			}
			if ((h & 0xF800) == 8192)
			{
				regs[(h >> 8) & 7] = h & 0xFF;
			}
			else if ((h & 0xFFC0) == 16960)
			{
				int num = h & 7;
				int? num2 = regs[(h >> 3) & 7];
				int? num3;
				if (num2.HasValue)
				{
					int v = num2.GetValueOrDefault();
					num3 = -v;
				}
				else
				{
					num3 = null;
				}
				regs[num] = num3;
			}
			else if ((h & 0xFE00) == 7168 && ((h >> 6) & 7) == 0)
			{
				regs[h & 7] = regs[(h >> 3) & 7];
			}
			else if ((h & 0xFFC0) == 0)
			{
				regs[h & 7] = regs[(h >> 3) & 7];
			}
			else
			{
				if ((h & 0xF8FF) != 36864)
				{
					return false;
				}
				stack = regs[(h >> 8) & 7];
			}
		}
		if (!regs[0].HasValue || !regs[1].HasValue || !regs[3].HasValue || !stack.HasValue)
		{
			return false;
		}
		int value = regs[0].Value;
		int value2 = regs[1].Value;
		int value3 = regs[3].Value;
		int value4 = stack.Value;
		group = value;
		map = value2;
		x = value3;
		y = value4;
		value4 = group;
		if (value4 >= 0 && value4 <= 255)
		{
			value4 = map;
			if (value4 >= 0)
			{
				return value4 <= 255;
			}
			return false;
		}
		return false;
	}

	/// <summary>The first instruction of the arguments that end right before the call at 'end': as few as it takes to know group, map, X and Y. -1 if the instructions before the call are not such arguments.</summary>
	private static int FindArgumentsStart(byte[] data, int end)
	{
		for (int length = 4; length <= 20; length += 2)
		{
			int h = Half(data, end - length);
			if ((h & 0xF800) != 8192 && (h & 0xFFC0) != 16960 && (h & 0xFE00) != 7168 && (h & 0xFFC0) != 0 && (h & 0xF8FF) != 36864)
			{
				return -1;
			}
			if (TryDecodeArguments(data, end - length, length, out var _, out var _, out var _, out var _))
			{
				return end - length;
			}
		}
		return -1;
	}

	private static bool IsFireRedOrLeafGreen(byte[] data)
	{
		if (data.Length > 176 && data[172] == 66 && data[173] == 80)
		{
			if (data[174] != 82)
			{
				return data[174] == 71;
			}
			return true;
		}
		return false;
	}

	/// <summary>
	/// The call of SetWarpDestination made with other instructions than the original (a tool or a hack changed the start), and the one of FireRed and LeafGreen.
	/// Either inside of NewGameInitData ("args; bl; bl; ldr r0, [script]; bl RunScriptImmediately") or in a function that it calls (push {lr} ; sub sp, #4 ; args ; bl ; bl ; add sp, #4 ; pop {r0} ; bx r0).
	/// </summary>
	private static Layout SearchGeneric(byte[] data)
	{
		int region = -1;
		int length = 0;
		int scriptLiteral = -1;
		int initData = -1;
		int found = 0;
		for (int p = 512; p < data.Length - 48; p += 2)
		{
			if (IntroThumb.TryBranchLink(data, p, out var target) && IntroThumb.TryBranchLink(data, p + 4, out target) && (Half(data, p + 8) & 0xF800) == 18432 && IntroThumb.TryBranchLink(data, p + 10, out target))
			{
				int literal = IntroThumb.LiteralAddress(data, p + 8);
				int start = FindArgumentsStart(data, p);
				if (start >= 0 && literal >= 0 && IsPointer(data, literal))
				{
					Candidate(start, p, literal, p);
				}
			}
			if (Half(data, p) != 46336 || Half(data, p + 2) != 45185)
			{
				continue;
			}
			for (int callAt = p + 6; callAt <= p + 26; callAt += 2)
			{
				if (!IntroThumb.TryBranchLink(data, callAt, out target) || !IntroThumb.TryBranchLink(data, callAt + 4, out target))
				{
					continue;
				}
				if (Half(data, callAt + 8) != 45057 || Half(data, callAt + 10) != 48129 || Half(data, callAt + 12) != 18176)
				{
					break;
				}
				int start2 = p + 4;
				if (!TryDecodeArguments(data, start2, callAt - start2, out target, out var _, out var _, out var y))
				{
					break;
				}
				for (int q = 512; q < data.Length - 12; q += 2)
				{
					if (IntroThumb.TryBranchLink(data, q, out var target2) && target2 == p && (Half(data, q + 4) & 0xF800) == 18432 && IntroThumb.TryBranchLink(data, q + 6, out y))
					{
						int literal2 = IntroThumb.LiteralAddress(data, q + 4);
						if (literal2 >= 0 && IsPointer(data, literal2))
						{
							Candidate(start2, callAt, literal2, q);
						}
					}
				}
				break;
			}
		}
		if (found != 1 || region < 0)
		{
			return null;
		}
		Layout layout = new Layout
		{
			Warp = region,
			WarpLength = length,
			ScriptLiteral = scriptLiteral
		};
		if (IsFireRedOrLeafGreen(data))
		{
			layout.Simple = true;
			layout.CanWrite = length >= 12;
			return layout;
		}
		layout.CanWrite = false;
		if (length != 12 || !HasOriginalScripts(data) || initData < 0)
		{
			return layout;
		}
		if (!FindCallback(data, initData, out var callbackLiteral))
		{
			return layout;
		}
		int fade = FindFadeCallback(data);
		if (fade < 0)
		{
			return layout;
		}
		layout.CallbackLiteral = callbackLiteral;
		layout.FadeCallback = fade;
		layout.CanWrite = true;
		return layout;
		void Candidate(int num, int end, int num2, int caller)
		{
			found++;
			region = num;
			length = end - num;
			scriptLiteral = num2;
			initData = IntroThumb.FunctionStart(data, caller);
		}
	}

	private static bool FindCallback(byte[] data, int initData, out int callbackLiteral)
	{
		callbackLiteral = -1;
		for (int p = 512; p < data.Length - 64; p += 2)
		{
			if (!IntroThumb.TryBranchLink(data, p, out var target) || (target != initData && target != initData - 2 && target != initData - 4))
			{
				continue;
			}
			for (int q = p + 4; q < p + 48; q += 2)
			{
				if ((Half(data, q) & 0xF800) != 18432 || (Half(data, q + 2) & 0xF800) != 18432 || Half(data, q + 4) != (0x6000 | (((Half(data, q) >> 8) & 7) << 3) | ((Half(data, q + 2) >> 8) & 7)))
				{
					continue;
				}
				int literal = IntroThumb.LiteralAddress(data, q + 2);
				if (literal >= 0 && (IntroThumb.Word(data, literal) & 1) != 0)
				{
					if (callbackLiteral != -1)
					{
						return false;
					}
					callbackLiteral = literal;
					break;
				}
			}
		}
		return callbackLiteral >= 0;
	}

	private static bool IsPointer(byte[] data, int address)
	{
		int value = IntroThumb.Word(data, address);
		if (value >= 134218240)
		{
			return value < 134217728 + data.Length;
		}
		return false;
	}

	/// <summary>
	/// WarpToTruck: push {lr} ; sub sp, #4 ; (6 instructions: the arguments) ; bl SetWarpDestination ; bl WarpIntoMap ; add sp, #4 ; pop {r0} ; bx r0.
	/// The arguments are either the original ones (-1 for X and Y) or the ones that this class writes for a start at a tile.
	/// </summary>
	private static int FindWarpToTruck(byte[] data, out int function)
	{
		int found = -1;
		function = -1;
		for (int p = 512; p < data.Length - 32; p += 2)
		{
			if (Half(data, p) == 46336 && Half(data, p + 2) == 45185 && Half(data, p + 24) == 45057 && Half(data, p + 26) == 48129 && Half(data, p + 28) == 18176 && IntroThumb.TryBranchLink(data, p + 16, out var target) && IntroThumb.TryBranchLink(data, p + 20, out target) && (IsOriginalArguments(data, p + 4) || IsTileArguments(data, p + 4)))
			{
				if (found != -1)
				{
					return -1;
				}
				found = p + 4;
				function = p;
			}
		}
		return found;
	}

	private static bool IsOriginalArguments(byte[] data, int a)
	{
		if (Half(data, a) == 8961 && Half(data, a + 2) == 16987 && Half(data, a + 4) == 37632 && (Half(data, a + 6) & 0xFF00) == 8192 && (Half(data, a + 8) & 0xFF00) == 8448)
		{
			return Half(data, a + 10) == 7194;
		}
		return false;
	}

	private static bool IsModernOriginalArguments(byte[] data, int a)
	{
		if (Half(data, a) != 8705 || Half(data, a + 2) != 16978 || Half(data, a + 4) != 19)
		{
			return false;
		}
		int groups = 0;
		int maps = 0;
		int stores = 0;
		for (int i = 6; i < 12; i += 2)
		{
			int half = Half(data, a + i);
			if ((half & 0xFF00) == 8192)
			{
				groups++;
			}
			else if ((half & 0xFF00) == 8448)
			{
				maps++;
			}
			else if (half == 37376)
			{
				stores++;
			}
		}
		if (groups == 1 && maps == 1)
		{
			return stores == 1;
		}
		return false;
	}

	private static bool IsAnyArguments(byte[] data, int a)
	{
		if (!IsOriginalArguments(data, a) && !IsModernOriginalArguments(data, a))
		{
			return IsTileArguments(data, a);
		}
		return true;
	}

	private static bool IsTileArguments(byte[] data, int a)
	{
		if (Half(data, a) == 8959 && (Half(data, a + 2) & 0xFF00) == 8960 && (Half(data, a + 4) & 0xFF00) == 8192 && Half(data, a + 6) == 36864 && (Half(data, a + 8) & 0xFF00) == 8192)
		{
			return (Half(data, a + 10) & 0xFF00) == 8448;
		}
		return false;
	}

	/// <summary>FieldCB_WarpExitFadeFromBlack: push {lr} ; bl OnTrainerHillEReaderChallengeFloor ; cmp r0, #0 ; bne ; bl ; bl FadeInFromBlack ; bl SetUpWarpExitTask ; bl LockPlayerFieldControls ; pop {r0} ; bx r0.</summary>
	private static int FindFadeCallback(byte[] data)
	{
		int found = -1;
		for (int p = 512; p < data.Length - 32; p += 2)
		{
			if (Half(data, p) == 46336 && Half(data, p + 6) == 10240 && Half(data, p + 8) == 53505 && Half(data, p + 26) == 48129 && Half(data, p + 28) == 18176 && IntroThumb.TryBranchLink(data, p + 2, out var target) && IntroThumb.TryBranchLink(data, p + 10, out target) && IntroThumb.TryBranchLink(data, p + 14, out target) && IntroThumb.TryBranchLink(data, p + 18, out target) && IntroThumb.TryBranchLink(data, p + 22, out target))
			{
				if (found != -1)
				{
					return -1;
				}
				found = p;
			}
		}
		if (found >= 0)
		{
			return found + 134217728 + 1;
		}
		return FindFadeCallbackOfNewerCompilers(data);
	}

	/// <summary>The same function made by a newer compiler: push {lr} ; (sub sp, #4) ; bl ; cmp r0, #0 ; b.. ; ... at least 5 calls ... pop {r0} ; bx r0. Only if there is exactly one.</summary>
	private static int FindFadeCallbackOfNewerCompilers(byte[] data)
	{
		int found = -1;
		for (int p = 512; p < data.Length - 96; p += 2)
		{
			if (Half(data, p) != 46336)
			{
				continue;
			}
			int o = ((Half(data, p + 2) == 45185) ? 4 : 2);
			if (!IntroThumb.TryBranchLink(data, p + o, out var target) || Half(data, p + o + 4) != 10240 || (Half(data, p + o + 6) & 0xF000) != 53248)
			{
				continue;
			}
			int end = -1;
			for (int q = p + o + 8; q < p + 80; q += 2)
			{
				if (Half(data, q) == 48129 && Half(data, q + 2) == 18176)
				{
					end = q;
					break;
				}
			}
			if (end < 0)
			{
				continue;
			}
			int calls = 0;
			for (int i = p; i < end; i += 2)
			{
				if (IntroThumb.TryBranchLink(data, i, out target))
				{
					calls++;
				}
			}
			if (calls >= 5)
			{
				if (found != -1)
				{
					return -1;
				}
				found = p;
			}
		}
		if (found >= 0)
		{
			return found + 134217728 + 1;
		}
		return -1;
	}

	private static bool HasOriginalScripts(byte[] data)
	{
		if (IndexOf(data, OriginalMale) >= 0)
		{
			return IndexOf(data, OriginalFemale) >= 0;
		}
		return false;
	}

	private static int IndexOf(byte[] data, byte[] pattern)
	{
		byte first = pattern[0];
		for (int i = 512; i < data.Length - pattern.Length; i++)
		{
			if (data[i] == first)
			{
				int j;
				for (j = 1; j < pattern.Length && data[i + j] == pattern[j]; j++)
				{
				}
				if (j == pattern.Length)
				{
					return i;
				}
			}
		}
		return -1;
	}

	/// <summary>The block that this class made (found by the script literal), or -1.</summary>
	private static int FindBlock(byte[] data, Layout layout)
	{
		if (!IsPointer(data, layout.ScriptLiteral))
		{
			return -1;
		}
		int block = IntroThumb.Word(data, layout.ScriptLiteral) - 134217728 - 28;
		if (block < 0 || block + 28 + ScriptTemplate.Length > data.Length)
		{
			return -1;
		}
		for (int i = 0; i < "CUBHMASP".Length; i++)
		{
			if (data[block + i] != "CUBHMASP"[i])
			{
				return -1;
			}
		}
		return block;
	}

	public static bool IsPatched(IDataModel model)
	{
		Layout layout = Find(model);
		if (layout != null)
		{
			return FindBlock(model.RawData, layout) != -1;
		}
		return false;
	}

	/// <summary>The spawn the code has now, or null if the start was not found. The truck shakes in every game that has the truck scene (it is not a setting here).</summary>
	public static CubeNewGameSpawn Read(IDataModel model)
	{
		Layout layout = Find(model);
		if (layout == null)
		{
			return null;
		}
		if (!TryDecodeArguments(model.RawData, layout.Warp, layout.WarpLength, out var group, out var map, out var x, out var y))
		{
			return null;
		}
		return new CubeNewGameSpawn(group, map, x, y, ShakeTruck: true);
	}

	/// <summary>False if the start was found and is shown, but this class can't rewrite the code around it.</summary>
	public static bool CanWrite(IDataModel model)
	{
		return Find(model)?.CanWrite ?? false;
	}

	/// <summary>True for FireRed and LeafGreen, which have no truck: the game starts in the player's room.</summary>
	public static bool IsSimple(IDataModel model)
	{
		return Find(model)?.Simple ?? false;
	}

	/// <summary>Why a spawn can't be written, or null.</summary>
	public static string Refuse(CubeNewGameSpawn spawn, bool simple = false)
	{
		int mapGroup = spawn.MapGroup;
		if (mapGroup >= 0 && mapGroup <= 255)
		{
			mapGroup = spawn.MapNum;
			if (mapGroup >= 0 && mapGroup <= 255)
			{
				if (spawn.IsTruck && !simple)
				{
					return null;
				}
				bool num = spawn.X == -1 && spawn.Y == -1;
				int max = 127;
				if (!num && (spawn.X < 0 || spawn.X > max || spawn.Y < 0 || spawn.Y > max))
				{
					return $"In this game, X and Y can be from 0 to {max} (or -1 and -1 for the middle of the map), because the game's code stores each in one byte.";
				}
				return null;
			}
		}
		return "The map group and number must fit in a byte.";
	}

	/// <summary>Writes the spawn (the caller closes the undo step). Returns false, changing nothing, if the code is not the one of Emerald.</summary>
	public static bool Write(IDataModel model, ModelDelta token, CubeNewGameSpawn spawn)
	{
		Layout layout = Find(model);
		if (layout == null)
		{
			return false;
		}
		if (!layout.CanWrite)
		{
			return false;
		}
		string refusal = Refuse(spawn, layout.Simple);
		if (refusal != null)
		{
			throw new ArgumentOutOfRangeException("spawn", refusal);
		}
		if (layout.Simple)
		{
			WriteArguments(model, token, layout, spawn.MapGroup, spawn.MapNum, spawn.X, spawn.Y);
			return true;
		}
		int block = FindBlock(model.RawData, layout);
		if (spawn.IsTruck)
		{
			if (block != -1)
			{
				Restore(model, token, layout, block);
			}
			else
			{
				WriteArguments(model, token, layout, spawn.MapGroup, spawn.MapNum, -1, -1);
			}
			return true;
		}
		if (block == -1)
		{
			block = MakeBlock(model, token, layout);
		}
		WriteArguments(model, token, layout, spawn.MapGroup, spawn.MapNum, spawn.X, spawn.Y);
		model.WriteValue(token, layout.CallbackLiteral, layout.FadeCallback);
		int scriptAddress = block + 28;
		if (IntroThumb.Word(model.RawData, layout.ScriptLiteral) - 134217728 != scriptAddress)
		{
			IntroEdit.Repoint(model, token, layout.ScriptLiteral, scriptAddress);
		}
		return true;
	}

	private static void WriteArguments(IDataModel model, ModelDelta token, Layout layout, int group, int map, int x, int y)
	{
		int a = layout.Warp;
		if (x == -1 && y == -1 && layout.WarpLength == 12 && IsModernOriginalArguments(model.RawData, a))
		{
			for (int i = 6; i < 12; i += 2)
			{
				int num = Half(model.RawData, a + i);
				if ((num & 0xFF00) == 8192 && model.RawData[a + i] != group)
				{
					token.ChangeData(model, a + i, (byte)group);
				}
				if ((num & 0xFF00) == 8448 && model.RawData[a + i] != map)
				{
					token.ChangeData(model, a + i, (byte)map);
				}
			}
			return;
		}
		int[] halves = ((x != -1 || y != -1) ? new int[6]
		{
			8959,
			0x2300 | x,
			0x2000 | y,
			36864,
			0x2000 | group,
			0x2100 | map
		} : new int[6]
		{
			8961,
			16987,
			37632,
			0x2000 | group,
			0x2100 | map,
			7194
		});
		int[] all = new int[Math.Max(halves.Length, layout.WarpLength / 2)];
		for (int j = 0; j < all.Length; j++)
		{
			all[j] = ((j < halves.Length) ? halves[j] : 18112);
		}
		for (int k = 0; k < all.Length; k++)
		{
			int at = a + k * 2;
			byte[] bytes = new byte[2]
			{
				(byte)all[k],
				(byte)(all[k] >> 8)
			};
			if (model.RawData[at] != bytes[0] || model.RawData[at + 1] != bytes[1])
			{
				token.ChangeData(model, at, bytes);
			}
		}
	}

	/// <summary>Makes the block in free space: the magic, the old callback, the old script pointer, the old 12 bytes of arguments, and the new script.</summary>
	private static int MakeBlock(IDataModel model, ModelDelta token, Layout layout)
	{
		byte[] data = model.RawData;
		int oldScript = IntroThumb.Word(data, layout.ScriptLiteral);
		int length = 28 + ScriptTemplate.Length;
		length = (length + 3) & -4;
		int block = IntroEdit.AllocateData(model, token, length);
		byte[] bytes = new byte[length];
		for (int i = 0; i < bytes.Length; i++)
		{
			bytes[i] = byte.MaxValue;
		}
		for (int j = 0; j < "CUBHMASP".Length; j++)
		{
			bytes[j] = (byte)"CUBHMASP"[j];
		}
		PutWord(bytes, 8, IntroThumb.Word(data, layout.CallbackLiteral));
		PutWord(bytes, 12, oldScript);
		Array.Copy(data, layout.Warp, bytes, 16, 12);
		byte[] script = (byte[])ScriptTemplate.Clone();
		int start = 134217728 + block + 28;
		PutWord(script, 1, oldScript);
		PutWord(script, 13, start + 50);
		PutWord(script, 46, start + 78);
		Array.Copy(script, 0, bytes, 28, script.Length);
		token.ChangeData(model, block, bytes);
		return block;
	}

	private static void Restore(IDataModel model, ModelDelta token, Layout layout, int block)
	{
		byte[] rawData = model.RawData;
		int oldCallback = IntroThumb.Word(rawData, block + 8);
		int oldScript = IntroThumb.Word(rawData, block + 12) - 134217728;
		byte[] warp = new byte[12];
		Array.Copy(rawData, block + 16, warp, 0, 12);
		token.ChangeData(model, layout.Warp, warp);
		model.WriteValue(token, layout.CallbackLiteral, oldCallback);
		IntroEdit.Repoint(model, token, layout.ScriptLiteral, oldScript);
		byte[] free = new byte[28 + ScriptTemplate.Length];
		for (int i = 0; i < free.Length; i++)
		{
			free[i] = byte.MaxValue;
		}
		token.ChangeData(model, block, free);
	}

	private static void PutWord(byte[] bytes, int at, int value)
	{
		for (int i = 0; i < 4; i++)
		{
			bytes[at + i] = (byte)(value >> 8 * i);
		}
	}
}
