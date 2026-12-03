using System;
using System.Collections.Generic;
using System.Globalization;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The built-in pictures of the main-menu buttons, used when the ROM and its metadata give a button no picture of its own.
///
/// An unedited game has no picture for some buttons (the Sound editor, the overworld sprites...): before these pictures the button showed a dark grey one-colour glyph that almost disappeared on the dark
/// background. Now every button always has a coloured sprite in the style of the others (an outline, a few shades, a highlight): a Poke Flute (the Sound button shows the Poke Flute item of the ROM, this is the one for a ROM that has none), an egg, a lightning bolt, a potion, a map, a trainer's head, a
/// character in the overworld, a flower tile, a cartridge. They are drawn for this program (see ShortcutFallbackIcons.Art.cs); all but the Intro Manager's bag are original art. The bag is Professor Birch's bag of Emerald's starter screen cut down to a few colours.
///
/// A picture that comes from the loaded ROM always wins: the fallback is only asked for when the button has no picture at all (<see cref="M:HavenSoft.HexManiac.Core.ViewModels.ShortcutFallbackIcons.Attach(HavenSoft.HexManiac.Core.ViewModels.GotoShortcutViewModel,System.String)" />).
/// The pixels are decoded once, the first time a picture is used; a button gets its own small view model with a copy of the pixels, so nothing is shared between buttons
/// (a view model that outlives the dialog would keep the dialog's images alive) and nothing runs per frame.
/// </summary>
public static class ShortcutFallbackIcons
{
	private class Sprite
	{
		public int Width { get; }

		public int Height { get; }

		public short[] Pixels { get; }

		public Sprite(int width, int height, short[] pixels)
		{
			Width = width;
			Height = height;
			Pixels = pixels;
		}
	}

	private const string GenericLegend = "k=24242c a=b8b8c8 A=8888a0 w=e8e8f0 l=f8f8f8 r=e04040 d=4868c8 y=e8c040";

	private static readonly string[] GenericRows = new string[24]
	{
		"...kkkkkkkkkkkkkkk......", "..kwaaaaaaaaaaaaaAk.....", "..kwaaaaaaaaaaaaaAk.....", "..kwaaaaaaaaaaaaaAkkk...", "..kwaaaaaaaaaaaaaaaaAk..", "..kwaarrrrrrrrrrrraaAk..", "..kwaarrrrrrrrrrrraaAk..", "..kwaallllllllllllaaAk..", "..kwaallllllllllllaaAk..", "..kwaallddddddddllaaAk..",
		"..kwaallllllllllllaaAk..", "..kwaallddddddllllaaAk..", "..kwaallllllllllllaaAk..", "..kwaallllllllllllaaAk..", "..kwaaaaaaaaaaaaaaaaAk..", "..kwaaaaaaaaaaaaaaaaAk..", "..kwaaaaaaaaaaaaaaaaAk..", "..kwaaaaaaaaaaaaaaaaAk..", "..kAAAaaaaaaaaaaaaAAAk..", "...kkkwaaaaaaaaaaAkkk...",
		".....kwyayayayayaAk.....", ".....kwyayayayayaAk.....", ".....kAyAyAyAyAyAAk.....", "......kkkkkkkkkkkk......"
	};

	private const string PokemonLegend = "k=2c2438 c=fcf4d4 s=d8c8a0 g=58b858 G=307838 w=ffffff";

	private static readonly string[] PokemonRows = new string[24]
	{
		"........................", "...........kk...........", ".........kkcskk.........", "........kcccccsk........", ".......kwwcccccsk.......", "......kwwccgccccsk......", ".....kcwccgggcccsk......", ".....kccccgggccccsk.....", "....kccccccgcccccsk.....", "....kcccccccccgggcsk....",
		"....kccccccccggggcsk....", "...kcccccccccggggcsk....", "...kccccgggccggggcsk....", "...kcccgggggccccccsk....", "...kcccgggggccccccsk....", "...kcccgggggccccccsk....", "...kscccgggccgggccsk....", "....kccccccccgggcssk....", "....kscccccccgggcsk.....", ".....kscccccccgcssk.....",
		"......ksccccccsssk......", ".......kssssssskk.......", "........kkkkkkk.........", "........................"
	};

	private const string TrainersLegend = "k=2c1c20 r=e03838 R=a82020 w=f8f8f8 f=f8c8a0 F=d89870 h=703818 s=c06848";

	private static readonly string[] TrainersRows = new string[24]
	{
		"........................", "........................", "........kkkkkkkk........", "......kkrrrrrrrrkk......", ".....krrrrrrrrrrrrk.....", ".....krrrwwrrrrrrrk.....", "....krrrrwwrrrrrrrRk....", "....kRRRRRRRRRRRRRRk....", "....kRRRRRRRRRRRRRRRk...", "....khfffffffffffFhk....",
		".....kfffffffffffFk.....", ".....kffkffffffkffFk....", ".....kffkffffffkffFk....", ".....kffffffffffffFk....", "......kffffssffffFk.....", ".......kFFffffFFFk......", "....kkkkkkkFFFFkkkkkk...", "...krrrrrkwwwwwkrrrrrk..", "..krrrrrrkwwwwwkrrrrrrk.", "..krrrrrrrkwwwkrrrrrrRk.",
		"..krrrrrrrrkkkrrrrrrrRk.", "..krrrrrrrrrrrrrrrrrrRk.", "..kkkkkkkkkkkkkkkkkkkkk.", "........................"
	};

	private const string MovesLegend = "k=3a2008 y=f8d838 o=e08818 O=b05808 w=fff8b0 h=fffce0";

	private static readonly string[] MovesRows = new string[24]
	{
		"...............kk.......", "..............kwok......", ".............khyok......", "............khyok.......", "...........khyyok.......", "..........kwyyok........", ".........kwyyyok........", "........kwyyyok.........", "........kwyyyok.........", ".......kwyyyokkkkkk.....",
		"......kwyyyyyOyyyyok....", ".....kwyyyyyyOOyyok.....", "....kooooooyyyyyok......", ".....kkkkkkwyyyok.......", ".........kwyyyok........", ".........kwyyok.........", ".........kwyok..........", "........kwOok...........", "........kwyOk...........", "........kwok............",
		".......kwok.............", ".......kok..............", "........k...............", "........................"
	};

	private const string ItemsLegend = "k=24203c l=d8ecf8 e=a8c0e0 p=a068e0 P=7040b8 w=ffffff n=c89050 N=a07030";

	private static readonly string[] ItemsRows = new string[24]
	{
		"........knnnnnnk........", "........knNnnnnk........", "........knnnnNnk........", ".......klnnnnnnek.......", ".......klllllllek.......", "........klllllek........", "........klwlllek........", "........klwlllek........", "........klwlllek........", ".......klllllllekk......",
		"......kllllllllllek.....", ".....klllllllllllek.....", "....klllllllllllllek....", "....kppppppppppppppPk...", "....kppwpppppppppppPk...", "....kpwppppppppppppPk...", "....kwwppppppppppppPk...", "....kppppppppppppppPk...", "....kPppppppppppppPk....", ".....kPpppppppppppPk....",
		"......kPpppppppppPk.....", ".......kPPpppppPPk......", "........kkPPPPPkk.......", "..........kkkkk........."
	};

	private const string MapsLegend = "k=2c2018 e=f4e4b0 f=d8c488 g=60b860 b=58a0e8 n=a06830 r=e83030 w=ffffff";

	private static readonly string[] MapsRows = new string[24]
	{
		"........................", "........................", ".kkkkkkkkkkkkkkkkkkkkkk.", "kggggggggggbbbbbbbbbbbek", "kgggggggggebbbbbbbbbbbek", "kgggggggggebbbbbbbbbbbek", "kgggggggggeebbbbbbbbbbek", "kgggnggggeeebbbbbbbbbbek", "kggggngggeeebbbbeebbbbek", "kgggggnggeeeebbfeeeeebek",
		"kggggggnggeeeeefeeeeeeek", "kgggggggngeeeeefeeeeeeek", "kggggggggngeeeeferrreeek", "kgggggggggngeeefrrrrreek", "kgggggggggggneefrrwrreek", "kggggggggggeeenfrrrrreek", "kgggggggggeeeeefnrrreeek", "kggggggggeeeeeefeeeeeeek", "kgggggggfeeeeeefeeeeeeek", "kggggggefeeeeeefeeeeeeek",
		"keeeeeeeeeeeeeeeeeeeeeek", ".kkkkkkkkkkkkkkkkkkkkkk.", "........................", "........................"
	};

	private const string SoundLegend = "k=2c1c24 w=ece8d8 W=ffffff s=b0b4cc y=f0c030 Y=b88818 L=ffe888 r=e04030 R=a02020 h=ff9880 z=303040";

	private static readonly string[] SoundRows = new string[24]
	{
		".................kLYk...", "................kLyyYk..", "...............kLyyyyYk.", "..............kWyyyyyYk.", ".............kWwwyyyYk..", "............kWwwwwyYk...", "...........kWwzzwwsk....", "..........kWwwwwwsk.....", ".........kWwzzwwsk......", "........kWwwwwwsk.......",
		"......kkWwzzwwsk........", ".....kLwwwwwwsk.........", "....kLyywwwwsk..........", "...khyyyywwsk...........", "..khhryyyysk............", ".krhrrryyyYk............", ".krrrrrryyRk............", ".krrrrrrrrRk............", ".krrrrrrrrRk............", ".kRrrrrrrRRk............",
		"..kRrrrrRRk.............", "...kRRRRRk..............", "....kkkkk...............", "........................"
	};

	private const string OverworldSpritesLegend = "k=1c1c24 g=38a058 G=207040 w=e8f8e8 h=583018 f=f8c8a0 F=d89870 s=c06848 b=3060d8 B=2040a0 d=605048";

	private static readonly string[] OverworldSpritesRows = new string[24]
	{
		"................", "....kkkkkkkk....", "...kggggggggk...", "..kgggwwgggggk..", "..kggggggggggk..", "..kGGGGGGGGGGk..", ".kkhhhhhhhhhhkk.", ".khfffffffffffhk", ".kffkffffffkfffk", ".kffkffffffkffFk",
		"..kffffssffffFk.", "...kFFffffFFk...", "..kkkkkkkkkkkk..", ".kbbbkbbbbkbbbk.", "kbbbbkbbbbkbbbbk", "kfbbbkbbbbkbbbfk", "kffbbkBBBBkbbffk", ".kkbbbbbbbbbbkk.", "..kbbbbbbbbbbk..", "..kBBBBBBBBBBk..",
		"..kkdddkkdddkk..", "..kdddddkdddddk.", "..kdddkk.kdddk..", "..kkkk...kkkk..."
	};

	private const string AnimatedTilesLegend = "m=88d0a8 G=3c8c40 L=60b058 p=f06868 q=f8a8a0 y=f8f088";

	private static readonly string[] AnimatedTilesRows = new string[16]
	{
		"mmmmmmmmmmmmmmmm", "mmmmmmmmmmmmmmmm", "mmmmmmmmGGGGGLmm", "mmmmmmmGGLqpqGGm", "mmmmmmmGGGpypGGm", "mmmmmmmGLGqpqGGm", "mmmmmmmGGGGLGGGm", "mmGqpqmLGGGGGGLm", "mGGpypGGGGLGGGmm", "mGGqpqLGGGGGGLGm",
		"mGLGGGGGGqpqGGGm", "mGGGGLGGGpypLGGm", "mLGGGGGGLqpqGGGm", "mGGGLGGGGGGLGGGm", "mmGGGGGLGGGGGGLm", "mmmmmmmGGGLGGGmm"
	};

	private const string CharacterCustomizationLegend = "k=1c1418 h=382830 H=584848 d=8a5a3c D=6a3e28 m=a86848 w=ffffff b=3878e8 B=2050b0";

	private static readonly string[] CharacterCustomizationRows = new string[24]
	{
		"........................", "........................", "........kkkkkkkk........", "......kkhhhhhhhhkk......", ".....khhhHhhhhhhhhk.....", "....khhhhhhhhhhhhhhk....", "....khhhhhhhhhhhhhhk....", "....khhdddddddddddhk....", "....khddddddddddddhk....", ".....kddddddddddddk.....",
		".....kddwddddddwddk.....", ".....kddkddddddkddk.....", ".....kddddddddddddk.....", "......kddddmmddddDk.....", ".......kDDddddDDDk......", "....kkkkkkDDDDkkkkkk....", "...kbbbbbkddddkbbbbbk...", "..kbbbbbbkddddkbbbbbbk..", "..kbbbbbbbkddkbbbbbbBk..", "..kbbbbbbbbkkbbbbbbbBk..",
		"..kbbbbbbbbbbbbbbbbbBk..", "..kkkkkkkkkkkkkkkkkkkk..", "........................", "........................"
	};

	private const string IntroManagerLegend = "k=2e2428 d=5b403f D=4f585f b=84534a B=966f53 m=b18f61 h=bc9b5c H=d5a65b t=deac5a T=bdad95 s=dbd2cc";

	private static readonly string[] IntroManagerRows = new string[22]
	{
		"...........sht........................", ".........stttttht.........dkkd........", ".....dddBtttttttttht..dddddddddddb....", "....dddhtttttttttthHhmbddddddkk...Bd..", "...ddbHtttttttttHHHHthhhmbdk.......B..", "...kBtmhtttttttthHHttHhhhhhh........d.", "...bttthmmHtttthHHtttHhhhhhhm.......b.", "..tHHHtHTsmmmHHHHttttHhhhhhhBd.....mb.", ".hhttthssTsssTmmtttttHhhhhhBbd.....bbd", "hBmhHtHTsTTsssssTmhtHHhhhhBbbd....bbbb",
		"mBBBmhHHhssTsssssssTmhhhhBbbbd..Bbbbd.", ".dbbbBmhhmTsTsssssssmBBhbbbdbbbbbbBbd.", ".kkdbbbbBhhmsTssssTBhhmbdbbdbbbbbbbd..", ".dbdkddbbbBmmTTssTbmhhBddbbdbbbbbbd...", "..dbdkkkdbbbBBmTTmhmmBbddbdbbbdddD....", "....dkkbkkddbbbBhhhhBbkbddkdDkDD......", ".....kdbbdkDdbbbbmhmbdkbdkDDDT........", ".....kkkdbDDDDDbbbbbbkdbkDD...........", "......kkkkkDDDDDdbbdkdddDD............", "........kkkDDDDDDkkkdbdDD.............",
		"...........BDDDkddbbbdDD..............", "...............DddddkDT..............."
	};

	/// <summary>The colour that stands for 'see through' in the pictures (magenta; no colour of the art is this one).</summary>
	public const short Transparent = 31775;

	private static readonly object cacheLock = new object();

	private static readonly Dictionary<ShortcutKind, Sprite> decoded = new Dictionary<ShortcutKind, Sprite>();

	private static readonly (string prefix, ShortcutKind kind)[] DestinationPrefixes = new (string, ShortcutKind)[14]
	{
		("data.pokemon.moves", ShortcutKind.Moves),
		("graphics.moves", ShortcutKind.Moves),
		("data.moves", ShortcutKind.Moves),
		("graphics.overworld", ShortcutKind.OverworldSprites),
		("data.pokemon", ShortcutKind.Pokemon),
		("graphics.pokemon", ShortcutKind.Pokemon),
		("data.trainers", ShortcutKind.Trainers),
		("graphics.trainers", ShortcutKind.Trainers),
		("data.items", ShortcutKind.Items),
		("graphics.items", ShortcutKind.Items),
		("data.maps", ShortcutKind.Maps),
		("graphics.maps", ShortcutKind.Maps),
		("maps.", ShortcutKind.Maps),
		("sound.", ShortcutKind.Sound)
	};

	private static readonly (string word, ShortcutKind kind)[] NameWords = new (string, ShortcutKind)[16]
	{
		("MOVE", ShortcutKind.Moves),
		("POKEMON", ShortcutKind.Pokemon),
		("TRAINER", ShortcutKind.Trainers),
		("ITEM", ShortcutKind.Items),
		("MAP", ShortcutKind.Maps),
		("SOUND", ShortcutKind.Sound),
		("MUSIC", ShortcutKind.Sound),
		("SONG", ShortcutKind.Sound),
		("CRIES", ShortcutKind.Sound),
		("CRY", ShortcutKind.Sound),
		("SPRITE", ShortcutKind.OverworldSprites),
		("OVERWORLD", ShortcutKind.OverworldSprites),
		("ANIM", ShortcutKind.AnimatedTiles),
		("CUSTOM", ShortcutKind.CharacterCustomization),
		("CHARACTER", ShortcutKind.CharacterCustomization),
		("INTRO", ShortcutKind.IntroManager)
	};

	/// <summary>Every kind of button, in the order of the main menu.</summary>
	public static IReadOnlyList<ShortcutKind> AllKinds { get; } = new ShortcutKind[11]
	{
		ShortcutKind.Pokemon,
		ShortcutKind.Trainers,
		ShortcutKind.Moves,
		ShortcutKind.Items,
		ShortcutKind.Maps,
		ShortcutKind.Sound,
		ShortcutKind.OverworldSprites,
		ShortcutKind.AnimatedTiles,
		ShortcutKind.CharacterCustomization,
		ShortcutKind.IntroManager,
		ShortcutKind.Generic
	};

	private static (string legend, string[] rows) ArtFor(ShortcutKind kind)
	{
		return kind switch
		{
			ShortcutKind.Generic => (legend: "k=24242c a=b8b8c8 A=8888a0 w=e8e8f0 l=f8f8f8 r=e04040 d=4868c8 y=e8c040", rows: GenericRows), 
			ShortcutKind.Pokemon => (legend: "k=2c2438 c=fcf4d4 s=d8c8a0 g=58b858 G=307838 w=ffffff", rows: PokemonRows), 
			ShortcutKind.Trainers => (legend: "k=2c1c20 r=e03838 R=a82020 w=f8f8f8 f=f8c8a0 F=d89870 h=703818 s=c06848", rows: TrainersRows), 
			ShortcutKind.Moves => (legend: "k=3a2008 y=f8d838 o=e08818 O=b05808 w=fff8b0 h=fffce0", rows: MovesRows), 
			ShortcutKind.Items => (legend: "k=24203c l=d8ecf8 e=a8c0e0 p=a068e0 P=7040b8 w=ffffff n=c89050 N=a07030", rows: ItemsRows), 
			ShortcutKind.Maps => (legend: "k=2c2018 e=f4e4b0 f=d8c488 g=60b860 b=58a0e8 n=a06830 r=e83030 w=ffffff", rows: MapsRows), 
			ShortcutKind.Sound => (legend: "k=2c1c24 w=ece8d8 W=ffffff s=b0b4cc y=f0c030 Y=b88818 L=ffe888 r=e04030 R=a02020 h=ff9880 z=303040", rows: SoundRows), 
			ShortcutKind.OverworldSprites => (legend: "k=1c1c24 g=38a058 G=207040 w=e8f8e8 h=583018 f=f8c8a0 F=d89870 s=c06848 b=3060d8 B=2040a0 d=605048", rows: OverworldSpritesRows), 
			ShortcutKind.AnimatedTiles => (legend: "m=88d0a8 G=3c8c40 L=60b058 p=f06868 q=f8a8a0 y=f8f088", rows: AnimatedTilesRows), 
			ShortcutKind.CharacterCustomization => (legend: "k=1c1418 h=382830 H=584848 d=8a5a3c D=6a3e28 m=a86848 w=ffffff b=3878e8 B=2050b0", rows: CharacterCustomizationRows), 
			ShortcutKind.IntroManager => (legend: "k=2e2428 d=5b403f D=4f585f b=84534a B=966f53 m=b18f61 h=bc9b5c H=d5a65b t=deac5a T=bdad95 s=dbd2cc", rows: IntroManagerRows), 
			_ => (legend: "k=24242c a=b8b8c8 A=8888a0 w=e8e8f0 l=f8f8f8 r=e04040 d=4868c8 y=e8c040", rows: GenericRows), 
		};
	}

	/// <summary>
	/// Which kind of button this is, from the place it goes to (the metadata's 'Destination', or 'editor:sound' for the editor buttons) and, if that doesn't say, from its text.
	/// The destination is what every game and hack has in common ('data.pokemon.stats/1', 'data.items.stats', 'maps.bank0.littleroot town.0-9'); the text is only a second chance.
	/// A button that matches nothing is <see cref="F:HavenSoft.HexManiac.Core.ViewModels.ShortcutKind.Generic" />.
	/// </summary>
	public static ShortcutKind Identify(string gotoAnchor, string displayText)
	{
		string destination = (gotoAnchor ?? string.Empty).Trim().ToLowerInvariant();
		if (destination.StartsWith("editor:", StringComparison.Ordinal))
		{
			switch (destination.Substring("editor:".Length).Trim())
			{
			case "sound":
			case "music":
			case "cries":
				return ShortcutKind.Sound;
			case "animations":
			case "tiles":
				return ShortcutKind.AnimatedTiles;
			case "customization":
			case "character":
				return ShortcutKind.CharacterCustomization;
			case "intro":
				return ShortcutKind.IntroManager;
			case "sprites":
			case "gallery":
			case "fieldeffects":
			case "reflections":
			case "reflection":
				return ShortcutKind.OverworldSprites;
			}
		}
		if (destination.StartsWith("graphics.overworld.sprites", StringComparison.Ordinal))
		{
			return ShortcutKind.OverworldSprites;
		}
		(string, ShortcutKind)[] destinationPrefixes = DestinationPrefixes;
		for (int i = 0; i < destinationPrefixes.Length; i++)
		{
			var (prefix, kind) = destinationPrefixes[i];
			if (destination.StartsWith(prefix, StringComparison.Ordinal))
			{
				return kind;
			}
		}
		string name = ShortcutIcons.NormalizeName(displayText);
		(string, ShortcutKind)[] nameWords = NameWords;
		for (int i = 0; i < nameWords.Length; i++)
		{
			var (word, kind2) = nameWords[i];
			if (name.Contains(word, StringComparison.Ordinal))
			{
				return kind2;
			}
		}
		return ShortcutKind.Generic;
	}

	/// <summary>The size in pixels of the picture of a kind of button (the same as the pictures a ROM gives that button, so the button looks the same size).</summary>
	public static (int width, int height) SizeOf(ShortcutKind kind)
	{
		Sprite sprite = Decode(kind);
		if (sprite != null)
		{
			return (width: sprite.Width, height: sprite.Height);
		}
		return (width: 0, height: 0);
	}

	/// <summary>A new picture of this kind of button (null only if the built-in art is broken, which a unit test checks for; the button then simply has no picture, as before).</summary>
	public static IPixelViewModel Create(ShortcutKind kind)
	{
		Sprite sprite = Decode(kind);
		if (sprite == null)
		{
			return null;
		}
		return new ReadonlyPixelViewModel(sprite.Width, sprite.Height, (short[])sprite.Pixels.Clone(), 31775);
	}

	/// <summary>The picture of the button that goes to <paramref name="gotoAnchor" /> and says <paramref name="displayText" />.</summary>
	public static IPixelViewModel For(string gotoAnchor, string displayText)
	{
		return Create(Identify(gotoAnchor, displayText));
	}

	/// <summary>
	/// Gives the button its built-in picture for the case that nothing else gives it one. Nothing is drawn now: the picture is made when the button is first shown
	/// and only if the button still has no picture then (its own picture from the ROM, found when the button is shown, wins).
	/// </summary>
	public static void Attach(GotoShortcutViewModel shortcut, string gotoAnchor)
	{
		if (shortcut != null)
		{
			string text = shortcut.DisplayText;
			shortcut.SetFallbackImage(() => For(gotoAnchor, text));
		}
	}

	private static Sprite Decode(ShortcutKind kind)
	{
		lock (cacheLock)
		{
			if (decoded.TryGetValue(kind, out Sprite cached))
			{
				return cached;
			}
			Sprite sprite = null;
			try
			{
				(string legend, string[] rows) tuple = ArtFor(kind);
				string legend = tuple.legend;
				string[] rows = tuple.rows;
				sprite = Parse(legend, rows);
			}
			catch (Exception)
			{
				sprite = null;
			}
			decoded[kind] = sprite;
			return sprite;
		}
	}

	/// <summary>Turns the text rows and the legend ("k=1c1c48 m=4890f0") into GBA colours. Throws if a row is the wrong length or a character has no colour (the tests make sure none does).</summary>
	public static (int width, int height, short[] pixels) ParseArt(string legend, IReadOnlyList<string> rows)
	{
		Sprite sprite = Parse(legend, rows);
		return (width: sprite.Width, height: sprite.Height, pixels: sprite.Pixels);
	}

	private static Sprite Parse(string legend, IReadOnlyList<string> rows)
	{
		Dictionary<char, short> colors = new Dictionary<char, short>();
		string[] array = legend.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		foreach (string entry in array)
		{
			if (entry.Length != 8 || entry[1] != '=')
			{
				throw new FormatException("bad legend entry '" + entry + "'");
			}
			int rgb = int.Parse(entry.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
			colors[entry[0]] = UncompressedPaletteColor.Pack(((rgb >> 16) & 0xFF) >> 3, ((rgb >> 8) & 0xFF) >> 3, (rgb & 0xFF) >> 3);
		}
		int height = rows.Count;
		int width = ((height != 0) ? rows[0].Length : 0);
		if (width == 0)
		{
			throw new FormatException("no pixels");
		}
		short[] pixels = new short[width * height];
		for (int y = 0; y < height; y++)
		{
			if (rows[y].Length != width)
			{
				throw new FormatException($"row {y} has {rows[y].Length} pixels, not {width}");
			}
			for (int x = 0; x < width; x++)
			{
				char c = rows[y][x];
				if (c == '.')
				{
					pixels[y * width + x] = 31775;
					continue;
				}
				if (colors.TryGetValue(c, out var color))
				{
					pixels[y * width + x] = color;
					continue;
				}
				throw new FormatException($"'{c}' (row {y}) is not in the legend");
			}
		}
		return new Sprite(width, height, pixels);
	}
}
