using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The graphics of one of the two player characters (the boy, Brendan, or the girl, May), read through the ROM's metadata:
/// the standing and walking pictures of the overworld sprite, the trainer front picture and the back picture, each with its palette.
/// The pixels are kept as palette indices, so drawing them again with other colours is just a lookup.
/// </summary>
public class CharacterSprites
{
	public const string TrainerSpritesTable = "data.trainers.sprites";

	public const string OverworldPicName = "objecteventgfx";

	/// <summary>
	/// The frames of the overworld sheet that the previews show: standing still facing down, facing up and facing left, with no walking frames.
	/// The player's walking sheet (and every standard sheet) starts with those three, in that order: pokeemerald's sAnim_FaceSouth, sAnim_FaceNorth and
	/// sAnim_FaceWest show frames 0, 1 and 2 (facing right is frame 2 flipped). Frames 3 to 8 are walking down, up and left, two of each.
	/// </summary>
	public static readonly IReadOnlyList<int> OverworldFrameNumbers = new int[3] { 0, 1, 2 };

	public static readonly IReadOnlyList<string> OverworldFrameLabels = new string[3] { "facing down", "facing up", "facing left" };

	private readonly string overworldNameOverride;

	public int Gender { get; }

	public string Title
	{
		get
		{
			if (Gender != 0)
			{
				return "Girl (May)";
			}
			return "Boy (Brendan)";
		}
	}

	public string OverworldName
	{
		get
		{
			string text = overworldNameOverride;
			if (text == null)
			{
				if (Gender != 0)
				{
					return "MAY_NORMAL";
				}
				text = "BRENDAN_NORMAL";
			}
			return text;
		}
	}

	public string TrainerPicName
	{
		get
		{
			if (Gender != 0)
			{
				return "MAY";
			}
			return "BRENDAN";
		}
	}

	public int OverworldIndex { get; private set; } = -1;

	public int TrainerPicIndex { get; private set; } = -1;

	/// <summary>Palette indices of the overworld frames (standing facing down, up and left: see <see cref="F:HavenSoft.HexManiac.Core.ViewModels.CharacterSprites.OverworldFrameNumbers" />), [x, y].</summary>
	public IReadOnlyList<int[,]> OverworldFrames { get; private set; } = Array.Empty<int[,]>();

	public IReadOnlyList<short> OverworldPalette { get; private set; }

	public int[,] Front { get; private set; }

	public IReadOnlyList<short> FrontPalette { get; private set; }

	public int[,] Back { get; private set; }

	public IReadOnlyList<short> BackPalette { get; private set; }

	/// <summary>Where each picture lives, for the buttons that open it in the image editor (-1 if it wasn't found).</summary>
	public int OverworldAddress { get; private set; } = -1;

	public int FrontAddress { get; private set; } = -1;

	public int BackAddress { get; private set; } = -1;

	/// <summary>The overworld sprite's own entry in the overworld sprite table, for the 'open the table' buttons.</summary>
	public int OverworldEntryAddress { get; private set; } = -1;

	public int TrainerEntryAddress { get; private set; } = -1;

	/// <summary>What went wrong, if some of the graphics could not be found.</summary>
	public IReadOnlyList<string> Problems { get; private set; } = Array.Empty<string>();

	public bool HasOverworld
	{
		get
		{
			if (OverworldFrames.Count > 0)
			{
				return OverworldPalette != null;
			}
			return false;
		}
	}

	public bool HasFront
	{
		get
		{
			if (Front != null)
			{
				return FrontPalette != null;
			}
			return false;
		}
	}

	public bool HasBack
	{
		get
		{
			if (Back != null)
			{
				return BackPalette != null;
			}
			return false;
		}
	}

	/// <summary>The frame of the sheet that shows the character standing still facing that way (right is not a frame of its own: the game flips left).</summary>
	public static int StandingFrame(OverworldFacing facing)
	{
		return facing switch
		{
			OverworldFacing.Down => 0, 
			OverworldFacing.Up => 1, 
			OverworldFacing.Left => 2, 
			OverworldFacing.Right => 2, 
			_ => 0, 
		};
	}

	/// <summary>
	/// The size, in tiles, of one frame of a sheet that stores its frames one after the other: frameBytes long, as wide as the sheet's picture.
	/// The sheet's picture can hold every frame stacked (the player's sheet is 2 tiles wide and 36 tiles tall: 9 frames of 2x4),
	/// so its own height is not the height of a frame. Returns the picture's own size when the frame size is unknown or doesn't fit the width.
	/// </summary>
	public static (int tileWidth, int tileHeight) FrameTileSize(int frameBytes, int sheetTileWidth, int sheetTileHeight, int bitsPerPixel)
	{
		if (frameBytes <= 0 || sheetTileWidth <= 0 || bitsPerPixel <= 0)
		{
			return (tileWidth: sheetTileWidth, tileHeight: sheetTileHeight);
		}
		int tileBytes = 8 * bitsPerPixel;
		if (frameBytes % tileBytes != 0)
		{
			return (tileWidth: sheetTileWidth, tileHeight: sheetTileHeight);
		}
		int tiles = frameBytes / tileBytes;
		if (tiles % sheetTileWidth != 0)
		{
			return (tileWidth: sheetTileWidth, tileHeight: sheetTileHeight);
		}
		return (tileWidth: sheetTileWidth, tileHeight: tiles / sheetTileWidth);
	}

	private CharacterSprites(int gender, string overworldName = null)
	{
		Gender = gender;
		overworldNameOverride = overworldName;
	}

	/// <param name="overworldName">The name of the entry of the overworld sprite table to show, when the ROM doesn't call the player's sprite BRENDAN_NORMAL / MAY_NORMAL (the default).</param>
	public static CharacterSprites Load(IDataModel model, int gender, string overworldName = null)
	{
		CharacterSprites sprites = new CharacterSprites(gender, overworldName);
		List<string> problems = new List<string>();
		try
		{
			sprites.LoadOverworld(model, problems);
		}
		catch (Exception ex)
		{
			problems.Add("The overworld sprite could not be read (" + ex.Message + ").");
		}
		try
		{
			sprites.LoadTrainerPics(model, problems);
		}
		catch (Exception ex2)
		{
			problems.Add("The trainer pictures could not be read (" + ex2.Message + ").");
		}
		sprites.Problems = problems;
		return sprites;
	}

	private static int IndexOf(IReadOnlyList<string> names, string name)
	{
		if (names == null)
		{
			return -1;
		}
		for (int i = 0; i < names.Count; i++)
		{
			if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase))
			{
				return i;
			}
		}
		return -1;
	}

	private void LoadOverworld(IDataModel model, List<string> problems)
	{
		ModelTable table = model.GetTableModel("graphics.overworld.sprites");
		if (table == null)
		{
			problems.Add("This ROM has no overworld sprite table.");
			return;
		}
		OverworldIndex = IndexOf(model.GetOptions("graphics.overworld.sprites"), OverworldName);
		if (OverworldIndex < 0 || OverworldIndex >= table.Count)
		{
			problems.Add("The overworld sprite " + OverworldName + " was not found.");
			return;
		}
		ModelArrayElement element = table[OverworldIndex];
		OverworldEntryAddress = element.Start;
		ModelArrayElement data = element.GetSubTable("data")?[0];
		ModelTable spriteList = data?.GetSubTable("sprites");
		if (data == null || spriteList == null || spriteList.Count == 0)
		{
			problems.Add("The overworld sprite " + OverworldName + " has no pictures.");
			return;
		}
		int paletteId = data.GetValue("paletteid");
		OverworldPalette = FindOverworldPalette(model, paletteId);
		if (OverworldPalette == null)
		{
			problems.Add($"The palette of {OverworldName} (number {paletteId:X4}) was not found in the overworld palette table.");
		}
		ModelArrayElement firstFrame = spriteList[0];
		OverworldAddress = firstFrame.GetAddress("sprite");
		List<int[,]> frames = new List<int[,]>();
		foreach (int frame in OverworldFrameNumbers)
		{
			int[,] pixels = ReadOverworldFrame(model, spriteList, frame);
			if (pixels == null)
			{
				problems.Add($"Frame {frame} of {OverworldName} could not be read.");
				break;
			}
			frames.Add(pixels);
		}
		OverworldFrames = frames;
	}

	private static IReadOnlyList<short> FindOverworldPalette(IDataModel model, int paletteId)
	{
		ModelTable palettes = model.GetTableModel("graphics.overworld.palettes");
		if (palettes == null)
		{
			return null;
		}
		for (int i = 0; i < palettes.Count; i++)
		{
			ModelArrayElement entry = palettes[i];
			if (entry.GetValue("id") == paletteId && model.GetNextRun(entry.GetAddress("pal")) is IPaletteRun run)
			{
				return run.GetPalette(model, 0).ToArray();
			}
		}
		return null;
	}

	/// <summary>
	/// The picture of one frame of an overworld sheet. Most sheets list a picture per frame. Sheets that store every frame one after the other
	/// (the player's walking sheet does) list only the first and give the size of one frame; the later frames follow it.
	/// </summary>
	public static int[,] ReadOverworldFrame(IDataModel model, ModelTable spriteList, int frame)
	{
		ITableRun list = spriteList.Run;
		if (list == null || spriteList.Count == 0)
		{
			return null;
		}
		int listStart = list.Start;
		if (model[listStart + 6] == 0 && frame < spriteList.Count)
		{
			return (model.GetNextRun(spriteList[frame].GetAddress("sprite")) as ISpriteRun)?.GetPixels(model, 0, -1);
		}
		int firstAddress = model.ReadPointer(listStart);
		if (firstAddress < 0 || firstAddress >= model.Count)
		{
			return null;
		}
		if (!(model.GetNextRun(firstAddress) is ISpriteRun first))
		{
			return null;
		}
		int frameBytes = model.ReadMultiByteValue(listStart + 4, 2);
		if (first is SpriteRun)
		{
			SpriteFormat format = first.SpriteFormat;
			(int tileWidth, int tileHeight) tuple = FrameTileSize(frameBytes, format.TileWidth, format.TileHeight, format.BitsPerPixel);
			int tileWidth = tuple.tileWidth;
			int tileHeight = tuple.tileHeight;
			int length = tileWidth * tileHeight * 8 * format.BitsPerPixel;
			if (frameBytes <= 0)
			{
				frameBytes = length;
			}
			int start = firstAddress + frameBytes * frame;
			if (length <= 0 || start + length > model.Count)
			{
				return null;
			}
			return SpriteRun.GetPixels(model, start, tileWidth, tileHeight, format.BitsPerPixel);
		}
		int[,] all = first.GetPixels(model, 0, -1);
		if (all == null)
		{
			return null;
		}
		int width = all.GetLength(0);
		int frames = Math.Max(1, spriteList.Count);
		int height = all.GetLength(1);
		int frameHeight = ((frames > 1) ? (height / frames) : (first.SpriteFormat.TileHeight * 8));
		if (frameHeight <= 0 || (frame + 1) * frameHeight > height)
		{
			return null;
		}
		int[,] result = new int[width, frameHeight];
		for (int y = 0; y < frameHeight; y++)
		{
			for (int x = 0; x < width; x++)
			{
				result[x, y] = all[x, frame * frameHeight + y];
			}
		}
		return result;
	}

	/// <summary>The list of pictures of an entry of the overworld sprite table (null if the entry or its list is gone).</summary>
	public static ModelTable FindOverworldSpriteList(IDataModel model, int overworldIndex)
	{
		ModelTable table = model.GetTableModel("graphics.overworld.sprites");
		if (table == null || overworldIndex < 0 || overworldIndex >= table.Count)
		{
			return null;
		}
		ModelTable list = table[overworldIndex].GetSubTable("data")?[0]?.GetSubTable("sprites");
		if (list != null && list.Count != 0 && list.Run != null)
		{
			return list;
		}
		return null;
	}

	/// <summary>The animations (frame order and timing) of an entry of the overworld sprite table, read from its info's anims pointer. Empty if the entry has none.</summary>
	public static IReadOnlyList<OverworldAnimSequence> ReadOverworldAnimations(IDataModel model, int overworldIndex, bool playerSheet)
	{
		ModelTable table = model.GetTableModel("graphics.overworld.sprites");
		if (table == null || overworldIndex < 0 || overworldIndex >= table.Count)
		{
			return new OverworldAnimSequence[0];
		}
		ModelArrayElement info = table[overworldIndex].GetSubTable("data")?[0];
		if (info == null)
		{
			return new OverworldAnimSequence[0];
		}
		int start = info.GetAddress("anims");
		if (start < 0 || start + 4 > model.Count)
		{
			return new OverworldAnimSequence[0];
		}
		int next = model.GetNextAnchor(start + 1).Start;
		return OverworldAnimations.Read(model, start, (next > start && next < model.Count) ? (next - start) : 0, playerSheet);
	}

	/// <summary>True for a sheet that lists only its first picture and stores the others right after it (the player's walking sheet).</summary>
	public static bool IsRelativeSheet(IDataModel model, ModelTable spriteList)
	{
		return model[spriteList.Run.Start + 6] != 0;
	}

	/// <summary>Where a frame of an uncompressed sheet is stored: its first byte, its length, and how many bits one pixel takes. False if the frame is not plain uncompressed pictures.</summary>
	public static bool TryLocateOverworldFrame(IDataModel model, ModelTable spriteList, int frame, out int start, out int length, out int bitsPerPixel)
	{
		start = -1;
		length = 0;
		bitsPerPixel = 4;
		if (spriteList == null || frame < 0)
		{
			return false;
		}
		int listStart = spriteList.Run.Start;
		if (!IsRelativeSheet(model, spriteList))
		{
			if (frame >= spriteList.Count)
			{
				return false;
			}
			if (!(model.GetNextRun(spriteList[frame].GetAddress("sprite")) is SpriteRun run))
			{
				return false;
			}
			return TryLocate(run, run.Start, 0, out start, out length, out bitsPerPixel);
		}
		int firstAddress = model.ReadPointer(listStart);
		if (firstAddress < 0 || firstAddress >= model.Count)
		{
			return false;
		}
		if (!(model.GetNextRun(firstAddress) is SpriteRun first))
		{
			return false;
		}
		int frameBytes = model.ReadMultiByteValue(listStart + 4, 2);
		if (TryLocate(first, firstAddress, frame, out start, out length, out bitsPerPixel, frameBytes))
		{
			return start + length <= model.Count;
		}
		return false;
	}

	private static bool TryLocate(SpriteRun run, int firstAddress, int frame, out int start, out int length, out int bitsPerPixel, int frameBytes = 0)
	{
		SpriteFormat format = run.SpriteFormat;
		bitsPerPixel = format.BitsPerPixel;
		length = format.TileWidth * format.TileHeight * 8 * format.BitsPerPixel;
		if (frameBytes > 0)
		{
			length = frameBytes;
		}
		start = firstAddress + length * frame;
		return length > 0;
	}

	/// <summary>
	/// Stores the picture of one frame of an uncompressed sheet (the shape ReadOverworldFrame returns). The bytes of a sheet can have been taken for a pointer:
	/// a pointer HexManiac saw in the bytes that change is cleared first, so that nothing keeps pointing from the middle of the picture.
	/// Returns false if the frame can't be stored this way.
	/// </summary>
	public static bool WriteOverworldFrame(IDataModel model, ModelDelta token, ModelTable spriteList, int frame, int[,] pixels)
	{
		if (pixels == null || !TryLocateOverworldFrame(model, spriteList, frame, out var start, out var length, out var bitsPerPixel))
		{
			return false;
		}
		byte[] data = new byte[length];
		SpriteRun.SetPixels(data, 0, pixels, bitsPerPixel);
		int clearedUntil = -1;
		for (int i = 0; i < data.Length; i++)
		{
			int address = start + i;
			if (model[address] != data[i] && address >= clearedUntil)
			{
				IFormattedRun run = model.GetNextRun(address);
				if (run is PointerRun && run.Start <= address && address < run.Start + run.Length)
				{
					model.ClearFormat(token, run.Start, run.Length);
					clearedUntil = run.Start + run.Length;
				}
			}
		}
		for (int j = 0; j < data.Length; j++)
		{
			if (model[start + j] != data[j])
			{
				token.ChangeData(model, start + j, data[j]);
			}
		}
		return true;
	}

	private void LoadTrainerPics(IDataModel model, List<string> problems)
	{
		ModelTable table = model.GetTableModel("data.trainers.sprites");
		if (table == null)
		{
			problems.Add("This ROM has no trainer picture table.");
			return;
		}
		TrainerPicIndex = IndexOf(model.GetOptions("data.trainers.sprites"), TrainerPicName);
		if (TrainerPicIndex < 0 || TrainerPicIndex >= table.Count)
		{
			problems.Add("The trainer picture " + TrainerPicName + " was not found.");
			return;
		}
		ModelArrayElement element = table[TrainerPicIndex];
		TrainerEntryAddress = element.Start;
		ModelArrayElement front = element.GetSubTable("front")?[0];
		if (front != null)
		{
			FrontAddress = front.GetAddress("sprite");
			Front = (model.GetNextRun(FrontAddress) as ISpriteRun)?.GetPixels(model, 0, -1);
			FrontPalette = (model.GetNextRun(front.GetAddress("palette")) as IPaletteRun)?.GetPalette(model, 0).ToArray();
		}
		if (!HasFront)
		{
			problems.Add("The front picture of " + TrainerPicName + " could not be read.");
		}
		ModelArrayElement back = element.GetSubTable("back")?[0];
		if (back != null)
		{
			BackAddress = back.GetAddress("image");
			Back = FirstFrame((model.GetNextRun(BackAddress) as ISpriteRun)?.GetPixels(model, 0, -1));
			BackPalette = (model.GetNextRun(back.GetAddress("palette")) as IPaletteRun)?.GetPalette(model, 0).ToArray();
		}
		if (!HasBack)
		{
			problems.Add("The back picture of " + TrainerPicName + " could not be read.");
		}
	}

	/// <summary>The back picture holds several poses stacked on each other (the first is the one shown): keep the top square.</summary>
	public static int[,] FirstFrame(int[,] pixels)
	{
		if (pixels == null)
		{
			return null;
		}
		int width = pixels.GetLength(0);
		int height = pixels.GetLength(1);
		if (width <= 0 || height <= width)
		{
			return pixels;
		}
		int[,] result = new int[width, width];
		for (int y = 0; y < width; y++)
		{
			for (int x = 0; x < width; x++)
			{
				result[x, y] = pixels[x, y];
			}
		}
		return result;
	}

	/// <summary>Draws palette indices with a palette. Colour 0 is the see-through colour: it never matches another colour, so it can stay transparent.</summary>
	public static IPixelViewModel Draw(int[,] pixels, IReadOnlyList<short> palette)
	{
		if (pixels == null || palette == null || palette.Count == 0)
		{
			return null;
		}
		IReadOnlyList<short> colors = SpriteTool.CreatePaletteWithUniqueTransparentColor(palette);
		short[] data = SpriteTool.Render(pixels, colors, 0, 0);
		return new ReadonlyPixelViewModel(pixels.GetLength(0), pixels.GetLength(1), data, colors[0]);
	}

	private static IReadOnlyList<short> Painted(IReadOnlyList<short> palette, CharacterRole role, CharacterColorRow skin, CharacterColorRow clothes, CharacterColorRow secondary)
	{
		if (palette == null || role == null)
		{
			return palette;
		}
		return role.Apply(palette, skin, clothes, secondary);
	}

	/// <summary>One of the shown overworld frames (0 = facing down, 1 = facing up, 2 = facing left; see <see cref="F:HavenSoft.HexManiac.Core.ViewModels.CharacterSprites.OverworldFrameNumbers" />) with the skin tone, clothes colour and secondary colour painted on, as the game does when it loads the palette.</summary>
	public IPixelViewModel DrawOverworld(int frame, CharacterRole role, CharacterColorRow skin, CharacterColorRow clothes, CharacterColorRow secondary = null)
	{
		if (!HasOverworld || frame < 0 || frame >= OverworldFrames.Count)
		{
			return null;
		}
		return Draw(OverworldFrames[frame], Painted(OverworldPalette, role, skin, clothes, secondary));
	}

	public IPixelViewModel DrawFront(CharacterRole role, CharacterColorRow skin, CharacterColorRow clothes, CharacterColorRow secondary = null)
	{
		if (!HasFront)
		{
			return null;
		}
		return Draw(Front, Painted(FrontPalette, role, skin, clothes, secondary));
	}

	public IPixelViewModel DrawBack(CharacterRole role, CharacterColorRow skin, CharacterColorRow clothes, CharacterColorRow secondary = null)
	{
		if (!HasBack)
		{
			return null;
		}
		return Draw(Back, Painted(BackPalette, role, skin, clothes, secondary));
	}
}
