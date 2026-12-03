using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Finds the intro's settings by reading the game's code. Nothing here knows an address: every place is found from what the code does, so it keeps working when the code moved (expanded ROMs, patched games).
/// The shapes it looks for were checked against Emerald, the CUBE hack (built with a newer compiler), FireRed and LeafGreen (1.0 and 1.1) and Ruby and Sapphire (1.0, 1.1 and 1.2).
/// </summary>
internal static class IntroFinder
{
	private const int MaxSpecies = 2000;

	private static IntroConstant Const(byte[] data, int use, int register)
	{
		IntroConstant introConstant = IntroThumb.FindConstant(data, use, register);
		if (introConstant is IntroLiteral literal)
		{
			literal.Loads = Math.Max(1, IntroThumb.FindLiteralLoads(data, literal.Address).Count);
		}
		return introConstant;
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

	private static int Target(byte[] data, int address)
	{
		return IntroThumb.Word(data, address) - 134217728;
	}

	private static bool Contains(byte[] data, int start, int length, params int[] halves)
	{
		foreach (int half in halves)
		{
			bool found = false;
			for (int p = start; p < start + length; p += 2)
			{
				if (found)
				{
					break;
				}
				found = IntroThumb.Half(data, p) == half;
			}
			if (!found)
			{
				return false;
			}
		}
		return true;
	}

	private static int FirstCall(byte[] data, int start, int length, out int target)
	{
		target = -1;
		for (int p = start; p < start + length; p += 2)
		{
			if (IntroThumb.TryBranchLink(data, p, out target))
			{
				return p;
			}
		}
		return -1;
	}

	/// <summary>PlayBGM(song): a small function that calls the sound engine and compares with 0xFFFF ("no music").</summary>
	private static bool IsPlayBgm(byte[] data, int function)
	{
		if (function < 512 || function + 64 > data.Length || (function & 1) != 0)
		{
			return false;
		}
		if (IntroThumb.Half(data, function) != 46336)
		{
			return false;
		}
		if (FirstCall(data, function + 2, 32, out var _) < 0)
		{
			return false;
		}
		if (IntroThumb.Half(data, function + 2) == 1024 && IntroThumb.Half(data, function + 4) == 3073)
		{
			return true;
		}
		for (int p = function + 16; p < function + 48; p += 4)
		{
			int word = IntroThumb.Word(data, p);
			if (word == 65535 || word == -65535)
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>PlayCry(species, mode): a function that sets up the volume (85) and pitch values of the sound engine.</summary>
	private static bool IsPlayCry(byte[] data, int function)
	{
		if (function < 512 || function + 64 > data.Length || (function & 1) != 0)
		{
			return false;
		}
		if ((IntroThumb.Half(data, function) & 0xFF00) != 46336)
		{
			return false;
		}
		if (Contains(data, function, 64, 8789) && (Contains(data, function, 64, 8824) || Contains(data, function, 64, 8829)))
		{
			if (!Contains(data, function, 64, 8970))
			{
				return Contains(data, function, 64, 13066);
			}
			return true;
		}
		return false;
	}

	private static IEnumerable<int> CallsTo(byte[] data, int target, int from, int to)
	{
		from = Math.Max(512, from) & -2;
		to = Math.Min(data.Length - 4, to);
		for (int p = from; p < to; p += 2)
		{
			if (IntroThumb.TryBranchLink(data, p, out var t) && t == target)
			{
				yield return p;
			}
		}
	}

	private static IntroSetting Setting(string id, string title, string description, IntroValueKind kind, params IntroConstant[] constants)
	{
		return new IntroSetting(id, title, description, kind, constants.Where((IntroConstant constant) => constant != null));
	}

	/// <summary>
	/// The professor's music is started right after the function that creates the professor's Pokémon objects returns to its caller, with a call to PlayBGM.
	/// The title music is the one call of the sound engine's 'start song' function, from the title screen function, whose number is a song (not a sound effect).
	/// </summary>
	private static void FindMusic(IntroManager manager, byte[] data, int speechFunction, string professor, List<string> problems, out IntroSetting professorMusic, out IntroSetting titleMusic, out List<int> callers, out int titleCall)
	{
		professorMusic = null;
		titleMusic = null;
		titleCall = -1;
		callers = CallsTo(data, speechFunction, speechFunction - 262144, speechFunction + 262144).ToList();
		int m4a = -1;
		foreach (int caller in callers)
		{
			for (int q = caller + 4; q < caller + 128; q += 2)
			{
				if (IntroThumb.TryBranchLink(data, q, out var target) && IsPlayBgm(data, target))
				{
					IntroConstant constant = Const(data, q, 0);
					if (constant != null && constant.Read(data) >= 256 && constant.Read(data) <= 65535)
					{
						professorMusic = Setting("professorMusic", "Music during " + professor + "'s speech", "The song that plays while " + professor + " talks, from his first words until the player has a name.", IntroValueKind.Song, constant);
						FirstCall(data, target + 2, 32, out m4a);
						break;
					}
				}
			}
			if (professorMusic != null)
			{
				break;
			}
		}
		if (professorMusic == null)
		{
			problems.Add("The music of " + professor + "'s speech was not found.");
			return;
		}
		if (m4a < 0)
		{
			problems.Add("The sound engine call was not found, so the title music can't be found.");
			return;
		}
		List<(int, IntroConstant)> candidates = new List<(int, IntroConstant)>();
		for (int p = 512; p < data.Length - 4; p += 2)
		{
			if (!IntroThumb.TryBranchLink(data, p, out var target2) || target2 != m4a)
			{
				continue;
			}
			IntroConstant constant2 = Const(data, p, 0);
			if (constant2 != null)
			{
				int value = constant2.Read(data);
				if (value >= 256 && value <= 32767 && (AfterReadsMainState(data, p) || PrologueReadsMainState(data, p) || AfterSetsMainStateFromLiteral(data, p)))
				{
					candidates.Add((p, constant2));
				}
			}
		}
		if (candidates.Count == 1)
		{
			titleCall = candidates[0].Item1;
			titleMusic = Setting("titleMusic", "Title screen music", "The song that plays on the title screen, the screen with the game's logo that waits for the player to press Start.", IntroValueKind.Song, candidates[0].Item2);
		}
		else
		{
			problems.Add((candidates.Count == 0) ? "The title screen music was not found." : "More than one place looked like the title screen music, so none was used.");
		}
	}

	private static bool HasStateOffset(byte[] data, int start, int length)
	{
		bool movs = false;
		for (int p = start; p < start + length; p += 2)
		{
			int half = IntroThumb.Half(data, p);
			if ((half & 0xF8FF) == 8327)
			{
				movs = true;
			}
			else if (movs && (half & 0xFFC0) == 192)
			{
				return true;
			}
		}
		return false;
	}

	private static bool AfterReadsMainState(byte[] data, int call)
	{
		if (!HasStateOffset(data, call + 4, 28))
		{
			return false;
		}
		for (int p = call + 4; p < call + 32; p += 2)
		{
			if ((IntroThumb.Half(data, p) & 0xF8FF) == 8197)
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>Ruby and Sapphire: right after the song starts, the title screen sets gMain.state to 5 with the offset of 'state' loaded from a literal (0x438 or 0x43C) instead of built with 'movs ; lsls'.</summary>
	private static bool AfterSetsMainStateFromLiteral(byte[] data, int call)
	{
		bool offset = false;
		bool five = false;
		for (int p = call + 4; p < call + 32; p += 2)
		{
			if ((IntroThumb.Half(data, p) & 0xF8FF) == 8197)
			{
				five = true;
			}
			int literal = IntroThumb.LiteralAddress(data, p);
			if (literal >= 0)
			{
				int value = IntroThumb.Word(data, literal);
				if (value == 1080 || value == 1084)
				{
					offset = true;
				}
			}
		}
		return offset & five;
	}

	private static bool PrologueReadsMainState(byte[] data, int call)
	{
		int start = IntroThumb.FunctionStart(data, call);
		if (start >= 0)
		{
			return HasStateOffset(data, start, 32);
		}
		return false;
	}

	/// <summary>The new game speech creates Birch's object with AddNewGameBirchObject(136, 60, 1): three 'movs' in any order, then the call. Returns the address of each call.</summary>
	private static List<int> FindBirchAnchors(byte[] data)
	{
		List<int> anchors = new List<int>();
		for (int p = 512; p < data.Length - 8; p += 2)
		{
			int a = IntroThumb.Half(data, p);
			if (a == 8328 || a == 8508 || a == 8705)
			{
				int b = IntroThumb.Half(data, p + 2);
				int c = IntroThumb.Half(data, p + 4);
				if (a != b && b != c && a != c && (b == 8328 || b == 8508 || b == 8705) && (c == 8328 || c == 8508 || c == 8705) && IntroThumb.TryBranchLink(data, p + 6, out var _))
				{
					anchors.Add(p + 6);
				}
			}
		}
		return anchors;
	}

	public static bool FindEmerald(IntroManager manager, byte[] data, List<string> problems)
	{
		List<int> anchors = FindBirchAnchors(data);
		if (anchors.Count != 1)
		{
			problems.Add((anchors.Count == 0) ? "Professor Birch's speech code was not found." : "Professor Birch's speech code was found more than once, so none was used.");
			return false;
		}
		int anchor = anchors[0];
		IntroThumb.TryBranchLink(data, anchor, out var addBirch);
		int function = IntroThumb.FunctionStart(data, anchor);
		if (function < 0)
		{
			problems.Add("The start of Professor Birch's speech function was not found.");
			return false;
		}
		IntroSetting species = FindEmeraldSpecies(manager, data, anchor, function, problems);
		FindMusic(manager, data, function, "Birch", problems, out IntroSetting professorMusic, out IntroSetting titleMusic, out List<int> _, out int _);
		IntroPicture picture = FindBirchPicture(data, addBirch, problems);
		manager.Set(IntroGame.Emerald, species, professorMusic, titleMusic, null, picture);
		return true;
	}

	private static IntroSetting FindEmeraldSpecies(IntroManager manager, byte[] data, int anchor, int function, List<string> problems)
	{
		IntroConstant first = null;
		IntroConstant second = null;
		int call = FirstCall(data, anchor + 4, 768, out var helper);
		if (call >= 0)
		{
			if (Contains(data, call - 12, 12, 8292, 8523))
			{
				for (int p = helper; p < helper + 32; p += 2)
				{
					if (first != null)
					{
						break;
					}
					int literal = IntroThumb.LiteralAddress(data, p);
					if (literal >= 0)
					{
						int value = IntroThumb.Word(data, literal);
						if (value >= 1 && value <= 2000)
						{
							first = new IntroLiteral(literal, p)
							{
								Loads = Math.Max(1, IntroThumb.FindLiteralLoads(data, literal).Count)
							};
						}
					}
				}
			}
			else
			{
				IntroConstant constant = Const(data, call, 0);
				if (constant != null && constant.Read(data) >= 1 && constant.Read(data) <= 2000)
				{
					first = constant;
				}
			}
		}
		List<IntroConstant> matches = new List<IntroConstant>();
		int num = Math.Max(512, function - 12288);
		int hi = Math.Min(data.Length - 4, function + 12288);
		for (int i = num; i < hi; i += 2)
		{
			int half = IntroThumb.Half(data, i);
			if ((half & 0xF8FF) != 36868)
			{
				continue;
			}
			int next = FirstCall(data, i + 2, 28, out var _);
			if (next < 0)
			{
				continue;
			}
			int window = Math.Max(0, next - 32);
			if (Contains(data, window, next - window, 8816) && (Contains(data, window, next - window, 9018) || Contains(data, window, next - window, 13082)))
			{
				IntroConstant constant2 = Const(data, i, (half >> 8) & 7);
				if (constant2 != null && constant2.Read(data) >= 1 && constant2.Read(data) <= 2000)
				{
					matches.Add(constant2);
				}
			}
		}
		second = ((first == null) ? matches.FirstOrDefault() : (matches.FirstOrDefault((IntroConstant m) => m.Read(data) == first.Read(data) && m.Address != first.Address) ?? matches.FirstOrDefault((IntroConstant m) => m.Address != first.Address)));
		if (first == null)
		{
			problems.Add("The picture of Birch's Pokémon was not found.");
		}
		if (second == null)
		{
			problems.Add("The Poké Ball of Birch's Pokémon was not found.");
		}
		if (first == null && second == null)
		{
			return null;
		}
		return Setting("species", "Pokémon in Birch's speech", "The Pokémon that Professor Birch shows in the speech: its picture appears next to Birch and its cry plays when it is released from the Poké Ball.", IntroValueKind.Species, first, second);
	}

	/// <summary>Birch's sprite template (tags 0xFFFF and 0x1006) is next to the data that AddNewGameBirchObject loads a pointer to. It points at a frame (pixels, 0x800 bytes) and a palette structure.</summary>
	private static IntroPicture FindBirchPicture(byte[] data, int addBirch, List<string> problems)
	{
		for (int p = addBirch; p < addBirch + 96; p += 2)
		{
			int literal = IntroThumb.LiteralAddress(data, p);
			if (literal < 0 || !IsPointer(data, literal))
			{
				continue;
			}
			int baseAddress = Target(data, literal);
			for (int offset = -128; offset <= 384; offset += 4)
			{
				int template = baseAddress + offset;
				if (template < 512 || template + 32 > data.Length || IntroThumb.Word(data, template) != 268894207)
				{
					continue;
				}
				int frame = Target(data, template + 12);
				if (!IsPointer(data, template + 12) || frame < 0 || frame + 8 > data.Length || !IsPointer(data, frame) || IntroThumb.Word(data, frame + 4) != 2048)
				{
					continue;
				}
				for (int palette = template - 4; palette >= template - 64; palette -= 4)
				{
					if (IntroThumb.Word(data, palette + 4) == 4102 && IsPointer(data, palette))
					{
						return new BirchPicture(frame, palette);
					}
				}
			}
		}
		problems.Add("Professor Birch's picture was not found.");
		return null;
	}

	/// <summary>
	/// Ruby and Sapphire: AddBirchSpeechObjects creates Birch's object with (136, 60, 1) and then calls a helper that makes the Pokémon's sprite (Azurill). That helper holds the Pokémon's number in a register
	/// (also for the sprite template), points at its entry of the picture and palette tables with two literals and at its position data with a literal plus an offset.
	/// </summary>
	public static bool FindRubySapphire(IntroManager manager, byte[] data, List<string> problems)
	{
		List<int> anchors = FindBirchAnchors(data);
		if (anchors.Count != 1)
		{
			problems.Add((anchors.Count == 0) ? "Professor Birch's speech code was not found." : "Professor Birch's speech code was found more than once, so none was used.");
			return false;
		}
		int anchor = anchors[0];
		IntroThumb.TryBranchLink(data, anchor, out var addBirch);
		int function = IntroThumb.FunctionStart(data, anchor);
		if (function < 0)
		{
			problems.Add("The start of Professor Birch's speech function was not found.");
			return false;
		}
		IntroSetting species = FindRubySapphireSpecies(manager, data, anchor, problems);
		if (species == null)
		{
			return false;
		}
		FindMusic(manager, data, function, "Birch", problems, out IntroSetting professorMusic, out IntroSetting titleMusic, out List<int> _, out int _);
		IntroPicture picture = FindBirchPicture(data, addBirch, problems);
		manager.Set(IntroGame.RubySapphire, species, professorMusic, titleMusic, null, picture);
		return true;
	}

	private static IntroSetting FindRubySapphireSpecies(IntroManager manager, byte[] data, int anchor, List<string> problems)
	{
		if (FirstCall(data, anchor + 4, 768, out var helper) < 0 || helper < 512 || helper + 128 > data.Length)
		{
			problems.Add("The picture of Birch's Pokémon was not found.");
			return null;
		}
		List<int> calls = new List<int>();
		for (int p = helper; p < helper + 128; p += 2)
		{
			if (calls.Count >= 4)
			{
				break;
			}
			if (IntroThumb.TryBranchLink(data, p, out var _))
			{
				calls.Add(p);
			}
		}
		if (calls.Count < 3)
		{
			problems.Add("The picture of Birch's Pokémon was not found.");
			return null;
		}
		int register = -1;
		int p2 = calls[0] - 2;
		while (p2 >= Math.Max(helper, calls[0] - 24) && register < 0)
		{
			int half = IntroThumb.Half(data, p2);
			if ((half & 0xF8FF) == 36865)
			{
				register = (half >> 8) & 7;
			}
			p2 -= 2;
		}
		IntroImmediate number = ((register < 0) ? null : (IntroThumb.FindConstant(data, calls[0], register) as IntroImmediate));
		if (number == null)
		{
			problems.Add("The number of Birch's Pokémon was not found.");
			return null;
		}
		int value = number.Read(data);
		if (value < 1 || value > 2000)
		{
			problems.Add("The number of Birch's Pokémon looked wrong.");
			return null;
		}
		int pictureLiteral = -1;
		int paletteLiteral = -1;
		int p3 = calls[0] - 2;
		while (p3 >= helper && pictureLiteral < 0)
		{
			if ((IntroThumb.Half(data, p3) & 0xFF00) == 18432)
			{
				int literal = IntroThumb.LiteralAddress(data, p3);
				if (literal >= 0 && IsPointer(data, literal))
				{
					pictureLiteral = literal;
				}
			}
			p3 -= 2;
		}
		int paletteLoad = calls[1] - 2;
		if ((IntroThumb.Half(data, paletteLoad) & 0xFF00) == 18432)
		{
			int literal2 = IntroThumb.LiteralAddress(data, paletteLoad);
			if (literal2 >= 0 && IsPointer(data, literal2))
			{
				paletteLiteral = literal2;
			}
		}
		if (pictureLiteral < 0 || paletteLiteral < 0)
		{
			problems.Add("The picture of Birch's Pokémon was not found.");
			return null;
		}
		int count = 440;
		ITableRun front = manager.Model.GetTable("graphics.pokemon.sprites.front");
		if (front != null && front.ElementLength == 8 && front.ElementCount > value)
		{
			count = front.ElementCount;
		}
		List<IntroConstant> constants = new List<IntroConstant>
		{
			number,
			new IntroTablePointer(pictureLiteral, Target(data, pictureLiteral) - 8 * value, 8, count),
			new IntroTablePointer(paletteLiteral, Target(data, paletteLiteral) - 8 * value, 8, count)
		};
		int sum = -1;
		for (int i = helper; i < calls[0]; i += 2)
		{
			if (sum >= 0)
			{
				break;
			}
			if (IntroThumb.Half(data, i) == 6353)
			{
				sum = i;
			}
		}
		IntroImmediate offset = ((sum < 0) ? null : (IntroThumb.FindConstant(data, sum, 3) as IntroImmediate));
		int coordsLiteral = -1;
		int p4 = sum - 2;
		while (sum >= 0 && p4 >= Math.Max(helper, sum - 16) && coordsLiteral < 0)
		{
			if (IntroThumb.Half(data, p4) == 18944 || (IntroThumb.Half(data, p4) & 0xFF00) == 18944)
			{
				int literal3 = IntroThumb.LiteralAddress(data, p4);
				if (literal3 >= 0 && IsPointer(data, literal3))
				{
					coordsLiteral = literal3;
				}
			}
			p4 -= 2;
		}
		if (offset != null && coordsLiteral >= 0)
		{
			constants.Add(new IntroOffsetTablePointer(coordsLiteral, Target(data, coordsLiteral) + offset.Read(data) - 4 * value, 4, count, offset));
		}
		else
		{
			problems.Add("The position of Birch's Pokémon picture was not found, so another Pokémon may sit a little off.");
		}
		for (int j = Math.Max(512, helper - 12288); j < Math.Min(data.Length - 4, helper + 12288); j += 2)
		{
			if (IntroThumb.TryBranchLink(data, j, out var target2) && IsPlayCry(data, target2) && Const(data, j, 0) is IntroImmediate cry && cry.Read(data) == value)
			{
				constants.Add(cry);
			}
		}
		return Setting("species", "Pokémon in Birch's speech", "The Pokémon that Professor Birch shows in the speech: its picture appears next to Birch and its cry plays.", IntroValueKind.Species, (from c in constants
			group c by c.Address into g
			select g.First()).ToArray());
	}

	public static bool FindFireRed(IntroManager manager, byte[] data, List<string> problems)
	{
		IDataModel model = manager.Model;
		ITableRun front = model.GetTable("graphics.pokemon.sprites.front");
		ITableRun palettes = model.GetTable("graphics.pokemon.palettes.normal");
		if (front == null || palettes == null)
		{
			problems.Add("The Pokémon picture tables were not found.");
			return false;
		}
		int count = Math.Min(front.ElementCount, palettes.ElementCount);
		List<int> literals = new List<int>();
		for (int a = 512; a < data.Length - 8; a += 4)
		{
			int value = IntroThumb.Word(data, a) - 134217728 - front.Start;
			if (value >= front.ElementLength && value % front.ElementLength == 0)
			{
				int entry = value / front.ElementLength;
				if (entry < count && IntroThumb.Word(data, a + 4) - 134217728 - palettes.Start == entry * palettes.ElementLength && IntroThumb.FindLiteralLoads(data, a).Count != 0)
				{
					literals.Add(a);
				}
			}
		}
		int frontStart = front.Start;
		int frontStride = front.ElementLength;
		int paletteStart = palettes.Start;
		int paletteStride = palettes.ElementLength;
		if (literals.Count == 0 && FindOriginalPictureTables(data, out var oldLiteral, out var oldFront, out var oldPalettes, out var oldCount))
		{
			literals.Add(oldLiteral);
			frontStart = oldFront;
			frontStride = 8;
			paletteStart = oldPalettes;
			paletteStride = 8;
			count = oldCount;
		}
		if (literals.Count != 1)
		{
			problems.Add((literals.Count == 0) ? "Professor Oak's speech code was not found." : "Professor Oak's speech code was found more than once, so none was used.");
			return false;
		}
		int pictureLiteral = literals[0];
		int speciesNumber = (IntroThumb.Word(data, pictureLiteral) - 134217728 - frontStart) / frontStride;
		List<int> loads = IntroThumb.FindLiteralLoads(data, pictureLiteral);
		int function = IntroThumb.FunctionStart(data, loads[0]);
		if (function < 0)
		{
			problems.Add("The start of Professor Oak's speech function was not found.");
			return false;
		}
		List<IntroConstant> constants = new List<IntroConstant>
		{
			new IntroTablePointer(pictureLiteral, frontStart, frontStride, count),
			new IntroTablePointer(pictureLiteral + 4, paletteStart, paletteStride, count)
		};
		if (speciesNumber <= 255)
		{
			for (int p = function; p < function + 256; p += 2)
			{
				int half = IntroThumb.Half(data, p);
				int target;
				if (half == (0x2200 | speciesNumber))
				{
					constants.Add(new IntroImmediate(p, 2, -1, 0));
				}
				else if (half == (0x2000 | speciesNumber) && IntroThumb.Half(data, p + 2) == 8448 && IntroThumb.TryBranchLink(data, p + 4, out target))
				{
					constants.Add(new IntroImmediate(p, 0, -1, 0));
				}
			}
			for (int i = Math.Max(512, function - 8192); i < Math.Min(data.Length - 4, function + 4096); i += 2)
			{
				if (IntroThumb.Half(data, i) == (0x2000 | speciesNumber) && IntroThumb.Half(data, i + 2) == 8448 && IntroThumb.TryBranchLink(data, i + 4, out var target2) && IsPlayCry(data, target2))
				{
					constants.Add(new IntroImmediate(i, 0, -1, 0));
				}
			}
		}
		IntroSetting species = Setting("species", "Pokémon in Oak's speech", "The Pokémon that Professor Oak shows in the speech: its picture appears next to Oak and its cry plays. Only the first 255 Pokémon work here: the game's code can't store a bigger number.", IntroValueKind.Species, (from c in constants
			group c by c.Address into g
			select g.First()).ToArray());
		FindMusic(manager, data, function, "Oak", problems, out IntroSetting professorMusic, out IntroSetting titleMusic, out List<int> callers, out int titleCall);
		IntroSetting titleCry = FindTitleCry(data, titleCall, problems);
		IntroPicture picture = FindOakPicture(data, callers, problems);
		manager.Set(IntroGame.FireRed, species, professorMusic, titleMusic, titleCry, picture);
		return true;
	}

	/// <summary>
	/// The picture and palette tables of the original FireRed/LeafGreen: 8-byte entries whose last numbers are the Pokémon's number (picture: pointer, size, number; palette: pointer, number, 0).
	/// They are found from the pair of literals instead of from the tables' names, so it works when the named tables are the hack's own, newer, ones.
	/// </summary>
	private static bool FindOriginalPictureTables(byte[] data, out int literal, out int front, out int palettes, out int count)
	{
		literal = (front = (palettes = (count = -1)));
		int found = 0;
		for (int a = 512; a < data.Length - 8; a += 4)
		{
			if (!IsPointer(data, a) || !IsPointer(data, a + 4))
			{
				continue;
			}
			int picture = Target(data, a);
			int palette = Target(data, a + 4);
			if (picture + 8 > data.Length || palette + 8 > data.Length)
			{
				continue;
			}
			int n = IntroThumb.Half(data, picture + 6);
			if (n < 1 || n > 1500 || IntroThumb.Half(data, palette + 4) != n || IntroThumb.Half(data, picture + 4) < 256)
			{
				continue;
			}
			int pictureBase = picture - 8 * n;
			int paletteBase = palette - 8 * n;
			if (pictureBase >= 512 && paletteBase >= 512 && IsPointer(data, pictureBase) && IsPointer(data, paletteBase) && data[Target(data, pictureBase)] == 16 && data[Target(data, paletteBase)] == 16 && IntroThumb.FindLiteralLoads(data, a).Count != 0)
			{
				int length;
				for (length = 0; length < 2000 && pictureBase + 8 * (length + 1) <= data.Length && paletteBase + 8 * (length + 1) <= data.Length && IntroThumb.Half(data, pictureBase + 8 * length + 6) == length && IntroThumb.Half(data, paletteBase + 8 * length + 4) == length; length++)
				{
				}
				if (length > n)
				{
					found++;
					literal = a;
					front = pictureBase;
					palettes = paletteBase;
					count = length;
				}
			}
		}
		return found == 1;
	}

	private static IntroSetting FindTitleCry(byte[] data, int titleCall, List<string> problems)
	{
		if (titleCall < 0)
		{
			return null;
		}
		List<IntroConstant> found = new List<IntroConstant>();
		for (int p = Math.Max(512, titleCall - 4096); p < Math.Min(data.Length - 4, titleCall + 4096); p += 2)
		{
			if (IntroThumb.TryBranchLink(data, p, out var target) && IsPlayCry(data, target))
			{
				IntroConstant constant = Const(data, p, 0);
				if (constant is IntroImmediate immediate && immediate.Read(data) >= 1 && immediate.Read(data) <= 255)
				{
					found.Add(constant);
				}
			}
		}
		if (found.Count != 1)
		{
			problems.Add((found.Count == 0) ? "The title screen cry was not found." : "More than one place looked like the title screen cry, so none was used.");
			return null;
		}
		return Setting("titleCry", "Title screen cry", "The cry of the Pokémon that is heard when the title screen appears. Only the first 255 Pokémon work here.", IntroValueKind.Species, found[0]);
	}

	/// <summary>The speech shows trainer picture 3. LoadTrainerPic is called with (3, 0) near the speech's music. Its case for 3 loads the palette and then the compressed pixels from two literals.</summary>
	private static IntroPicture FindOakPicture(byte[] data, List<int> callers, List<string> problems)
	{
		foreach (int caller in callers)
		{
			for (int q = caller + 4; q < caller + 128; q += 2)
			{
				if (IntroThumb.Half(data, q - 4) == 8195 && IntroThumb.Half(data, q - 2) == 8448 && IntroThumb.TryBranchLink(data, q, out var loader))
				{
					IntroPicture picture = ReadOakCase(data, loader);
					if (picture != null)
					{
						return picture;
					}
				}
			}
		}
		problems.Add("Professor Oak's picture was not found.");
		return null;
	}

	private static IntroPicture ReadOakCase(byte[] data, int loader)
	{
		for (int p = loader; p < loader + 128; p += 2)
		{
			if (IntroThumb.Half(data, p) != 10755)
			{
				continue;
			}
			int branch = IntroThumb.Half(data, p + 2);
			if ((branch & 0xFF00) != 53248)
			{
				continue;
			}
			int block = p + 2 + 4 + (sbyte)(branch & 0xFF) * 2;
			List<int> literals = new List<int>();
			for (int q = block; q < block + 16; q += 2)
			{
				if (literals.Count >= 2)
				{
					break;
				}
				int literal = IntroThumb.LiteralAddress(data, q);
				if (literal >= 0 && IsPointer(data, literal))
				{
					literals.Add(literal);
				}
			}
			if (literals.Count < 2)
			{
				continue;
			}
			(int, int)[] array = new (int, int)[2]
			{
				(literals[0], literals[1]),
				(literals[1], literals[0])
			};
			for (int i = 0; i < array.Length; i++)
			{
				(int, int) tuple = array[i];
				int palette = tuple.Item1;
				int tiles = tuple.Item2;
				byte[] pixels = LZRun.Decompress(data, Target(data, tiles));
				if (pixels != null && pixels.Length == 6144 && Target(data, palette) + 64 <= data.Length)
				{
					return new OakPicture(palette, tiles);
				}
			}
		}
		return null;
	}
}
