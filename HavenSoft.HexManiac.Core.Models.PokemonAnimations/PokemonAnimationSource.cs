using System;
using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>Everything the animation of one species needs, read from the ROM.</summary>
public class PokemonAnimationSource
{
	/// <summary>The pictures of the front sprite, 64x64 palette indexes each (4096 values, row by row).</summary>
	public byte[][] Images { get; set; }

	/// <summary>The sprite palette in the GBA's colour order (bit 0-4 red).</summary>
	public ushort[] Palette { get; set; }

	public int AnimId { get; set; }

	public int Delay { get; set; }

	/// <summary>The frontAnimFrames command list, or null if the pointer does not lead to a readable list.</summary>
	public FrameCommand[] Frames { get; set; }

	/// <summary>
	/// Reads the front animation of one species. Returns null if the ROM has no table that describes it or the sprite is not readable.
	/// Where the pieces are depends on the ROM, see <see cref="T:HavenSoft.HexManiac.Core.Models.PokemonAnimations.PokemonAnimationLayout" />.
	/// </summary>
	/// <param name="speciesIndex">The row of the pokemon table (the species number).</param>
	public static PokemonAnimationSource Read(IDataModel model, int speciesIndex, IReadOnlyList<short> hmaPaletteOverride = null)
	{
		return PokemonAnimationLayout.Find(model)?.Read(model, speciesIndex, hmaPaletteOverride);
	}

	/// <summary>HexManiac draws colours with red and blue swapped compared to the GBA.</summary>
	public static ushort[] ToGbaPalette(IReadOnlyList<short> hmaColors)
	{
		ushort[] result = new ushort[16];
		for (int i = 0; i < 16; i++)
		{
			result[i] = (ushort)PaletteRun.FlipColorChannels(hmaColors[i]);
		}
		return result;
	}

	/// <summary>Cuts a front sprite sheet (64 wide, a multiple of 64 tall) into its 64x64 pictures.</summary>
	public static byte[][] SplitFrames(int[,] pixels)
	{
		int length = pixels.GetLength(0);
		int height = pixels.GetLength(1);
		if (length != 64 || height < 64 || height % 64 != 0)
		{
			return null;
		}
		byte[][] images = new byte[Math.Min(height / 64, 2)][];
		for (int f = 0; f < images.Length; f++)
		{
			byte[] image = new byte[4096];
			for (int y = 0; y < 64; y++)
			{
				for (int x = 0; x < 64; x++)
				{
					image[y * 64 + x] = (byte)(pixels[x, f * 64 + y] & 0xF);
				}
			}
			images[f] = image;
		}
		return images;
	}

	/// <summary>
	/// The frontAnimFrames field points at two pointers: the list for the sprite's first picture and the list that animates (both lists of AnimCmd).
	/// Reads the second list up to its end command. Returns null if the pointers are not valid.
	/// </summary>
	public static FrameCommand[] ReadFrameCommands(IDataModel model, int framesAddress)
	{
		if (framesAddress < 0 || framesAddress + 8 > model.Count)
		{
			return null;
		}
		int list = model.ReadPointer(framesAddress + 4);
		if (list < 0 || list + 4 > model.Count)
		{
			return null;
		}
		List<FrameCommand> commands = new List<FrameCommand>();
		for (int i = 0; i < 64 && list + i * 4 + 4 <= model.Count; i++)
		{
			FrameCommand command = FrameCommand.Parse((uint)model.ReadMultiByteValue(list + i * 4, 4));
			commands.Add(command);
			if (command.Kind == 3)
			{
				return commands.ToArray();
			}
		}
		return null;
	}
}
