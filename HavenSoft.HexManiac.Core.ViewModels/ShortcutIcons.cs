using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.PokemonAnimations;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Map;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The pictures on the big buttons of the Goto dialog (the main menu): which sprite each one shows and where it is found in the ROM.
///
///   Pokemon              the front picture of Cradily (found by name in the species names; the button keeps the ROM metadata's picture if there is no Cradily),
///                        and the place where its battle animation plugs in (<see cref="M:HavenSoft.HexManiac.Core.ViewModels.ShortcutIcons.CreatePokemonButtonAnimation(HavenSoft.HexManiac.Core.Models.IDataModel,System.Int32)" />)
///   Items                a Poke Ball (found by name in the items table, with the icon the item table points to)
///   Sound                the Poke Flute (the item is found by its name in the items table; its picture is the 'icon' of the items table or, in the unedited games, the item picture table)
///   OW Sprites           the first picture of overworld sprite 235 (the RS Brendan of CUBE and Emerald); sprite 0 (the player) when the table has no sprite 235 or it has no picture
///   Intro Manager        Professor Birch's bag, found through the code of the starter-choosing screen
///   Anim Tiles           the General tileset's flower, animated with the frames and the speed of the game's own animation table
///   Character Customization   Brendan's trainer front picture with a dark skin tone and the blue clothes row
///
/// Every picture is found through the ROM's metadata, never through addresses, so it follows the data when tables move. Every function returns null when the ROM
/// doesn't have the pieces (and never throws), and the caller then keeps the picture the button had before. Pictures are only drawn when a button is first shown.
/// A button that ends up with no picture at all (an unedited game has none for Sound or OW Sprites) gets a built-in sprite from <see cref="T:HavenSoft.HexManiac.Core.ViewModels.ShortcutFallbackIcons" />.
/// </summary>
public static class ShortcutIcons
{
	/// <summary>The species the Pokemon button shows. The user asked for it by name.</summary>
	public const string PokemonButtonSpecies = "Cradily";

	/// <summary>The pause between two plays of the Pokemon button's battle animation (the user asked for 3 seconds).</summary>
	public const int PokemonButtonIdleMilliseconds = 3000;

	/// <summary>Pokemon front pictures are 64x64.</summary>
	public const int PokemonButtonCanvasSize = 64;

	private static readonly string[] DarkSkinNames = new string[4] { "Dark Brown", "Dark", "Ebony", "Brown" };

	private const string BlueClothesName = "Blue";

	/// <summary>How long the GBA takes to draw one game frame: the animations of the tilesets count in these.</summary>
	public const double GameFramesPerSecond = 59.7275;

	/// <summary>The number of ITEM_POKE_FLUTE in Emerald, FireRed and LeafGreen (the unedited games have it at the same place, in every language).</summary>
	public const int OriginalPokeFluteItem = 350;

	/// <summary>The overworld sprite the OW Sprites button shows: 235, the Ruby/Sapphire Brendan of CUBE and Emerald. A table with fewer sprites, or a sprite without a picture, falls back to sprite 0.</summary>
	public const int ButtonSpriteIndex = 235;

	private static readonly CharacterColorRow FixedDarkSkin = new CharacterColorRow(1, "Dark", new ushort[3]
	{
		GbaColor.Pack(15, 9, 5),
		GbaColor.Pack(11, 6, 3),
		GbaColor.Pack(19, 12, 8)
	});

	private static readonly CharacterColorRow FixedBlueClothes = new CharacterColorRow(1, "Blue", new ushort[3]
	{
		GbaColor.Pack(6, 14, 30),
		GbaColor.Pack(3, 8, 20),
		GbaColor.Pack(6, 14, 30)
	});

	/// <summary>
	/// Called for every shortcut the ROM's metadata lists. The Pokemon and the Items buttons get their new pictures here; every other button is left alone.
	/// The buttons are recognized by the place they go to (the pokemon table, the items table): that is what the metadata of every game and hack has in common.
	/// </summary>
	public static void CustomizeMenuButton(IDataModel model, GotoShortcutViewModel shortcut, string gotoAnchor, string imageAnchor)
	{
		if (model == null || shortcut == null || string.IsNullOrEmpty(gotoAnchor))
		{
			return;
		}
		try
		{
			if (gotoAnchor.StartsWith("data.pokemon.stats", StringComparison.OrdinalIgnoreCase))
			{
				CustomizePokemonButton(model, shortcut, imageAnchor);
			}
			else if (string.Equals(gotoAnchor.Trim(), "data.items.stats", StringComparison.OrdinalIgnoreCase))
			{
				shortcut.PreferImage(() => PokeBall(model));
			}
		}
		catch (Exception)
		{
		}
	}

	private static void CustomizePokemonButton(IDataModel model, GotoShortcutViewModel shortcut, string imageAnchor)
	{
		if (imageAnchor != null && imageAnchor.StartsWith("data.pokemon.stats/", StringComparison.OrdinalIgnoreCase) && imageAnchor.EndsWith("/"))
		{
			Lazy<int> species = new Lazy<int>(() => FindSpecies(model, "Cradily"));
			shortcut.PreferImage(() => (species.Value >= 0) ? SpeciesFront(model, imageAnchor, species.Value) : null);
			shortcut.SetAnimationSource(() => (species.Value >= 0) ? CreatePokemonButtonAnimation(model, species.Value) : null);
		}
	}

	public static ShortcutAnimation CreatePokemonButtonAnimation(IDataModel model, int speciesIndex)
	{
		try
		{
			if (!PokemonAnimationTimeline.TryBuild(model, speciesIndex, 64, 3000, out PokemonAnimationTimeline timeline))
			{
				return null;
			}
			return ShortcutAnimation.Create(timeline.Frames, timeline.DurationsMs);
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>The number of the species with this name (the names are compared without caring about capital letters), or -1.</summary>
	public static int FindSpecies(IDataModel model, string name)
	{
		try
		{
			IReadOnlyList<string> names = model.GetOptions(HardcodeTablesModel.GetSpeciesNameTable(model));
			if (names == null)
			{
				return -1;
			}
			for (int i = 0; i < names.Count; i++)
			{
				if (string.Equals(names[i]?.Trim('"', ' '), name, StringComparison.OrdinalIgnoreCase))
				{
					return i;
				}
			}
		}
		catch (Exception)
		{
		}
		return -1;
	}

	/// <summary>The front picture of a species, found the way the metadata's own button finds its picture: the same anchor with the species' number swapped in.</summary>
	public static IPixelViewModel SpeciesFront(IDataModel model, string imageAnchorOfAnySpecies, int species)
	{
		try
		{
			string[] parts = imageAnchorOfAnySpecies.Split('/');
			if (parts.Length < 3)
			{
				return null;
			}
			parts[1] = species.ToString();
			return FirstFrame(BuildPicture(model, string.Join("/", parts)));
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>
	/// A front picture holds two poses, one above the other (64x128): the button shows the top one, as the pokemon looks standing still.
	/// A picture that isn't twice as tall as it is wide is returned as it is.
	/// </summary>
	public static IPixelViewModel FirstFrame(IPixelViewModel picture)
	{
		if (picture == null)
		{
			return null;
		}
		int width = picture.PixelWidth;
		int height = picture.PixelHeight;
		short[] data = picture.PixelData;
		if (width <= 0 || height < width * 2 || data == null || data.Length < width * height)
		{
			return picture;
		}
		short[] top = new short[width * width];
		Array.Copy(data, top, top.Length);
		return new ReadonlyPixelViewModel(width, width, top, picture.Transparent);
	}

	/// <summary>The picture an image anchor that ends in a slash ('table/3/frontPic/') leads to, drawn with its palette.</summary>
	public static IPixelViewModel BuildPicture(IDataModel model, string imageAnchor)
	{
		int spriteAddress = model.GetAddressFromAnchor(new ModelDelta(), -1, imageAnchor);
		if (spriteAddress < 0 || spriteAddress >= model.Count)
		{
			return null;
		}
		if (!(model.GetNextRun(spriteAddress) is BaseRun run) || run.Start != spriteAddress)
		{
			return null;
		}
		int source = model.GetAddressFromAnchor(new ModelDelta(), -1, imageAnchor.Substring(0, imageAnchor.Length - 1));
		return ToolTipContentVisitor.BuildContentForRun(model, source, spriteAddress, run) as IPixelViewModel;
	}

	/// <summary>The icon of the Poke Ball from the items table (null if the ROM has no item with that name).</summary>
	public static IPixelViewModel PokeBall(IDataModel model)
	{
		return ItemIcon(model, new string[1] { "POKEBALL" }, exact: true) ?? ItemIcon(model, new string[1] { "POKEBALL" }, exact: false);
	}

	/// <summary>The icon of the first item whose name equals (or, not exact, contains) one of these names. Names are compared by their letters and digits only, without accents or capitals.</summary>
	public static IPixelViewModel ItemIcon(IDataModel model, IReadOnlyList<string> normalizedNames, bool exact)
	{
		try
		{
			ITableRun items = model.GetTable("data.items.stats");
			if (items == null)
			{
				return null;
			}
			ArrayRunElementSegment iconSegment = items.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == "icon" && segment is ArrayRunPointerSegment);
			if (iconSegment == null)
			{
				return null;
			}
			IReadOnlyList<string> names = model.GetOptions("data.items.stats");
			if (names == null)
			{
				return null;
			}
			int offset = items.ElementContent.Until((ArrayRunElementSegment segment) => segment == iconSegment).Sum((ArrayRunElementSegment segment) => segment.Length);
			foreach (string wanted in normalizedNames)
			{
				for (int i = 0; i < names.Count && i < items.ElementCount; i++)
				{
					string name = NormalizeName(names[i]);
					if (!(exact ? (name != wanted) : (!name.Contains(wanted, StringComparison.Ordinal))))
					{
						int iconAddress = model.ReadPointer(items.Start + items.ElementLength * i + offset);
						if (iconAddress >= 0 && iconAddress < model.Count && model.GetNextRun(iconAddress) is ISpriteRun spriteRun && spriteRun.Start == iconAddress)
						{
							return SpriteDecorator.BuildSprite(model, spriteRun, useTransparency: true);
						}
					}
				}
			}
		}
		catch (Exception)
		{
		}
		return null;
	}

	/// <summary>Upper case letters and digits only: 'POKe BALL' with an accent and 'Poke Ball' both become POKEBALL.</summary>
	public static string NormalizeName(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return string.Empty;
		}
		StringBuilder result = new StringBuilder(name.Length);
		string text = name.Normalize(NormalizationForm.FormD);
		foreach (char c in text)
		{
			if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c))
			{
				result.Append(char.ToUpperInvariant(c));
			}
		}
		return result.ToString();
	}

	/// <summary>
	/// Professor Birch's bag from the starter-choosing screen, cut out of the screen and halved in size (see <see cref="M:HavenSoft.HexManiac.Core.ViewModels.ShortcutIcons.BirchBag(HavenSoft.HexManiac.Core.Models.IDataModel)" />): found through the game's code, so it works on Emerald, CUBE and relocated data.
	/// Null if the ROM has no such screen (FireRed, Ruby, a changed screen); the button then shows the built-in bag.
	/// </summary>
	public static IPixelViewModel BirchBag(IDataModel model)
	{
		try
		{
			short[] pixels = HavenSoft.HexManiac.Core.Models.BirchBag.Draw(model.RawData, 31775, out var width, out var height);
			return (pixels == null) ? null : new ReadonlyPixelViewModel(width, height, pixels, 31775);
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>True for the name of the Poke Flute in any of the languages of the games (letters only, see <see cref="M:HavenSoft.HexManiac.Core.ViewModels.ShortcutIcons.NormalizeName(System.String)" />): 'POKE FLUTE', 'FLUTE POKE', 'POKEFLOTE', 'FLAUTA POKE', 'POKEFLAUTO'.</summary>
	public static bool IsPokeFluteName(string name)
	{
		string letters = NormalizeName(name);
		if (!letters.Contains("POKE", StringComparison.Ordinal))
		{
			return false;
		}
		if (!letters.Contains("FLUT", StringComparison.Ordinal) && !letters.Contains("FLAUT", StringComparison.Ordinal))
		{
			return letters.Contains("FLOT", StringComparison.Ordinal);
		}
		return true;
	}

	/// <summary>
	/// The number of the Poke Flute in the items table: the first item with the name of the Poke Flute. Only if the table has no names at all (or none for item 350) and the game is an unedited-looking
	/// Emerald, FireRed or LeafGreen, the original number 350 is used. -1 if the ROM has no Poke Flute.
	/// </summary>
	public static int FindPokeFluteItem(IDataModel model)
	{
		try
		{
			ITableRun items = model.GetTable("data.items.stats");
			if (items == null)
			{
				return -1;
			}
			IReadOnlyList<string> names = model.GetOptions("data.items.stats");
			int i = 0;
			while (names != null && i < names.Count && i < items.ElementCount)
			{
				if (IsPokeFluteName(names[i]))
				{
					return i;
				}
				i++;
			}
			string gameCode = model.GetGameCode() ?? string.Empty;
			bool num = gameCode.StartsWith("BPE", StringComparison.Ordinal) || gameCode.StartsWith("BPR", StringComparison.Ordinal) || gameCode.StartsWith("BPG", StringComparison.Ordinal);
			bool hasName = ((names != null && 350 < names.Count) ? NormalizeName(names[350]) : string.Empty).Any(char.IsLetter);
			return (num && !hasName && 350 < items.ElementCount) ? 350 : (-1);
		}
		catch (Exception)
		{
			return -1;
		}
	}

	/// <summary>
	/// The Poke Flute's item picture. Null if the ROM has no such item or no picture for it. The picture is the one the items table points to (pokeemerald-expansion, CUBE: the 'icon' field)
	/// or, in the unedited games, the entry of the item picture table (graphics.items.sprites, one entry per item) with the same number.
	/// </summary>
	public static IPixelViewModel PokeFlute(IDataModel model)
	{
		try
		{
			int item = FindPokeFluteItem(model);
			return (item < 0) ? null : ItemIconByNumber(model, item);
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>The picture of the item with this number: the 'icon' field of the items table if it has one, otherwise the same entry of the item picture table.</summary>
	public static IPixelViewModel ItemIconByNumber(IDataModel model, int item)
	{
		try
		{
			ITableRun items = model.GetTable("data.items.stats");
			if (items == null || item < 0 || item >= items.ElementCount)
			{
				return null;
			}
			ArrayRunElementSegment iconSegment = items.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == "icon" && segment is ArrayRunPointerSegment);
			if (iconSegment != null)
			{
				int offset = items.ElementContent.Until((ArrayRunElementSegment segment) => segment == iconSegment).Sum((ArrayRunElementSegment segment) => segment.Length);
				int iconAddress = model.ReadPointer(items.Start + items.ElementLength * item + offset);
				if (iconAddress >= 0 && iconAddress < model.Count && model.GetNextRun(iconAddress) is ISpriteRun spriteRun && spriteRun.Start == iconAddress)
				{
					return SpriteDecorator.BuildSprite(model, spriteRun, useTransparency: true);
				}
			}
			ITableRun pictures = model.GetTable("graphics.items.sprites");
			if (pictures != null && item < pictures.ElementCount)
			{
				return BuildPicture(model, $"{"graphics.items.sprites"}/{item}/sprite/");
			}
		}
		catch (Exception)
		{
		}
		return null;
	}

	/// <summary>
	/// The first picture of sprite 0 of the overworld sprite table (graphics.overworld.sprites), drawn with its own palette and with a transparent background: the player standing and facing down
	/// (Brendan in Ruby, Sapphire, Emerald and CUBE, Red in FireRed and LeafGreen). It is the picture the sprite gallery and the map editor show for the sprite, so the table is read the same way for every game.
	/// Null if the ROM has no such table or the sprite has no picture or palette.
	/// </summary>
	public static IPixelViewModel FirstOverworldSprite(IDataModel model)
	{
		try
		{
			ITableRun table = model.GetTable("graphics.overworld.sprites");
			if (table == null || table.ElementCount < 1)
			{
				return null;
			}
			ModelTable owTable = new ModelTable(model, table.Start);
			IPixelViewModel picture = null;
			if (table.ElementCount > 235)
			{
				try
				{
					picture = ObjectEventViewModel.Render(model, owTable, null, 235, 0, () => -1);
				}
				catch (Exception)
				{
					picture = null;
				}
			}
			return picture ?? ObjectEventViewModel.Render(model, owTable, null, 0, 0, () => -1);
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>Brendan standing in the overworld, facing down: the entry BRENDAN_NORMAL of the overworld sprite table, or if the ROM calls it something else, the first entry with BRENDAN in its name.</summary>
	public static IPixelViewModel BrendanStanding(IDataModel model)
	{
		try
		{
			IPixelViewModel icon = CharacterSprites.Load(model, 0).DrawOverworld(0, null, null, null);
			if (icon != null)
			{
				return icon;
			}
			IReadOnlyList<string> names = model.GetOptions("graphics.overworld.sprites");
			if (names == null)
			{
				return null;
			}
			List<string> candidates = names.Where((string name) => name?.Contains("BRENDAN", StringComparison.OrdinalIgnoreCase) ?? false).ToList();
			string chosen = candidates.FirstOrDefault((string name) => name.Contains("NORMAL", StringComparison.OrdinalIgnoreCase)) ?? candidates.FirstOrDefault();
			return (chosen == null) ? null : CharacterSprites.Load(model, 0, chosen).DrawOverworld(0, null, null, null);
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>
	/// Brendan's trainer front picture with a dark skin tone and the clothes in blue: the colours are the 'Dark Brown' row of the skin tone table and the 'Blue' row of the clothes table,
	/// painted on the picture the way the game paints them. If the tables don't have rows with those names, fixed colours with the same look are used instead.
	/// Null if the ROM has no customization tables, no roles for the front picture, or no front picture.
	/// </summary>
	public static IPixelViewModel CharacterFront(IDataModel model)
	{
		try
		{
			if (!CharacterCustomization.IsSupported(model))
			{
				return null;
			}
			CharacterSprites sprites = CharacterSprites.Load(model, 0);
			if (!sprites.HasFront)
			{
				return null;
			}
			CharacterCustomization customization = new CharacterCustomization(model, () => new NoDataChangeDeltaModel());
			CharacterRole role = customization.FindRole(0, 1);
			if (role == null)
			{
				return null;
			}
			CharacterColorRow skin = FindRow(customization.SkinTones.ReadRows(), DarkSkinNames) ?? FixedDarkSkin;
			CharacterColorRow clothes = FindRow(customization.Clothes.ReadRows(), "Blue") ?? FixedBlueClothes;
			return sprites.DrawFront(role, skin, clothes);
		}
		catch (Exception)
		{
			return null;
		}
	}

	/// <summary>The first row (never row 0, the original look) with one of the names, tried in the order of the names.</summary>
	public static CharacterColorRow FindRow(IReadOnlyList<CharacterColorRow> rows, params string[] names)
	{
		if (rows == null)
		{
			return null;
		}
		foreach (string name in names)
		{
			CharacterColorRow row = rows.FirstOrDefault((CharacterColorRow r) => r.Index != 0 && string.Equals(r.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase));
			if (row != null)
			{
				return row;
			}
		}
		return null;
	}

	/// <summary>
	/// The General tileset's flower, animated: the metatile whose top layer is the animated tiles, drawn once per frame of the game's own animation table
	/// (tileset animation 'General: Flower' in data.maps.tilesets.builtinanimations), in the table's frame order and at its speed.
	/// Null if the ROM has no such table, no such animation, or no metatile that uses the animated tiles.
	/// </summary>
	public static ShortcutAnimation FlowerAnimation(IDataModel model)
	{
		try
		{
			if (!TilesetAnimationConstants.TryRead(model, out TilesetAnimationConstants constants))
			{
				return null;
			}
			TilesetAnimations animations = new TilesetAnimations(model, null, null);
			if (!animations.HasBuiltInTable)
			{
				return null;
			}
			if (!TryFindFlower(model, animations, constants, out int tilesetStart, out TilesetAnimationEntry entry))
			{
				return null;
			}
			BlocksetModel blockset = new BlocksetModel(model, tilesetStart);
			if (blockset.IsSecondary)
			{
				return null;
			}
			int[][,] tiles = ReadTilesWithoutChangingTheModel(model, blockset, tilesetStart);
			short[][] palettes = blockset.ReadPalettes();
			byte[][] blocks = blockset.ReadBlocks(blockset.PrimaryBlocks);
			byte[][] attributes = blockset.ReadBlockAttributes(blockset.PrimaryBlocks);
			if (tiles == null || palettes == null || blocks == null || tiles.Length < entry.FirstTile + 4)
			{
				return null;
			}
			int block = FindBlockUsingTiles(blocks, entry.FirstTile);
			if (block < 0)
			{
				return null;
			}
			Dictionary<int, IPixelViewModel> rendered = new Dictionary<int, IPixelViewModel>();
			List<IPixelViewModel> frames = new List<IPixelViewModel>();
			List<int> durations = new List<int>();
			int milliseconds = Math.Max(1, (int)Math.Round((double)entry.FrameDelay * 1000.0 / 59.7275));
			for (int frame = 0; frame < entry.FrameCount; frame++)
			{
				int address = animations.FrameAddress(entry, frame);
				if (address < 0)
				{
					return null;
				}
				if (!rendered.TryGetValue(address, out var picture))
				{
					int[,] framePixels = animations.ReadFramePixels(entry, frame, 1);
					int[][,] frameTiles = (int[][,])tiles.Clone();
					for (int tile = 0; tile < entry.TileCount && entry.FirstTile + tile < frameTiles.Length; tile++)
					{
						frameTiles[entry.FirstTile + tile] = CutTile(framePixels, tile);
					}
					IReadOnlyList<short>[] palettes2 = palettes;
					picture = (rendered[address] = BlocksetModel.RenderBlock(block, blocks, attributes, frameTiles, palettes2));
				}
				frames.Add(picture);
				durations.Add(milliseconds);
			}
			return ShortcutAnimation.Create(frames, durations);
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static bool TryFindFlower(IDataModel model, TilesetAnimations animations, TilesetAnimationConstants constants, out int tilesetStart, out TilesetAnimationEntry entry)
	{
		tilesetStart = -1;
		entry = null;
		ITableRun table = model.GetTable("data.maps.tilesets.builtinanimations");
		if (table == null)
		{
			return false;
		}
		HashSet<int> tried = new HashSet<int>();
		for (int i = 0; i < table.ElementCount; i++)
		{
			int tileset = model.ReadPointer(table.Start + table.ElementLength * i);
			if (tileset >= 0 && tileset < model.Count && tried.Add(tileset))
			{
				bool isSecondary = model[tileset + 1] == 1;
				entry = animations.ReadBuiltInEntries(tileset, isSecondary, constants).FirstOrDefault((TilesetAnimationEntry e) => !isSecondary && e.Name != null && e.Name.Contains("flower", StringComparison.OrdinalIgnoreCase));
				if (entry != null)
				{
					tilesetStart = tileset;
					return true;
				}
			}
		}
		entry = null;
		return false;
	}

	/// <summary>
	/// The tiles of a (compressed or plain) tileset. Same as BlocksetModel.ReadTiles, which also quietly changes how the ROM's data is formatted when it finds an unformatted tileset:
	/// drawing a button must not change the file, so that part is left out.
	/// </summary>
	private static int[][,] ReadTilesWithoutChangingTheModel(IDataModel model, BlocksetModel blockset, int tilesetStart)
	{
		if (!blockset.IsCompressed)
		{
			return blockset.ReadTiles();
		}
		int start = model.ReadPointer(tilesetStart + 4);
		if (start < 0 || start >= model.Count)
		{
			return null;
		}
		int[,] all = new LzTilesetRun(new TilesetFormat(4, null), model, start).GetPixels(model, 0, 1);
		if (all == null)
		{
			return null;
		}
		int[][,] tiles = new int[all.GetLength(1) / 8][,];
		for (int i = 0; i < tiles.Length; i++)
		{
			tiles[i] = CutTile(all, i);
		}
		return tiles;
	}

	private static int[,] CutTile(int[,] column, int tile)
	{
		int[,] result = new int[8, 8];
		if (column == null || column.GetLength(0) < 8 || column.GetLength(1) < tile * 8 + 8)
		{
			return result;
		}
		for (int y = 0; y < 8; y++)
		{
			for (int x = 0; x < 8; x++)
			{
				result[x, y] = column[x, y + tile * 8];
			}
		}
		return result;
	}

	/// <summary>
	/// The first metatile with a layer made of the animated tiles in their natural order (top left, top right, bottom left, bottom right).
	/// A metatile is 8 tile entries of 2 bytes: 4 for the bottom layer, then 4 for the top layer. The low 10 bits of an entry are the tile number.
	/// </summary>
	public static int FindBlockUsingTiles(byte[][] blocks, int firstTile)
	{
		for (int i = 0; i < blocks.Length; i++)
		{
			byte[] block = blocks[i];
			if (block == null || block.Length < 16)
			{
				continue;
			}
			int[] array = new int[2] { 8, 0 };
			foreach (int layerStart in array)
			{
				bool matches = true;
				for (int k = 0; (k < 4) & matches; k++)
				{
					matches = ((block[layerStart + k * 2] | (block[layerStart + k * 2 + 1] << 8)) & 0x3FF) == firstTile + k;
				}
				if (matches)
				{
					return i;
				}
			}
		}
		return -1;
	}
}
