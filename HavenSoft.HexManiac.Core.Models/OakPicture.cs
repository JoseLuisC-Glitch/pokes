using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>Professor Oak of FireRed: the picture the game shows for trainer picture 3 (the first of the new game speech). 64x96, 8 bits per pixel, LZ compressed, palette of 32 colors.</summary>
public class OakPicture : IntroPicture
{
	public const int TilesWide = 8;

	public const int TilesHigh = 12;

	public const int PaletteSlot = 96;

	/// <summary>The literal that points at the 32 colours.</summary>
	public int PaletteLiteral { get; }

	/// <summary>The literal that points at the compressed pixels.</summary>
	public int TilesLiteral { get; }

	public override string Title => "Professor Oak";

	public override int Width => 64;

	public override int Height => 96;

	public override IEnumerable<int> Addresses => new int[2] { TilesLiteral, PaletteLiteral };

	public OakPicture(int paletteLiteral, int tilesLiteral)
	{
		PaletteLiteral = paletteLiteral;
		TilesLiteral = tilesLiteral;
	}

	public override int[] CurrentTargets(byte[] data)
	{
		return new int[2]
		{
			IntroThumb.Word(data, TilesLiteral) - 134217728,
			IntroThumb.Word(data, PaletteLiteral) - 134217728
		};
	}

	public override IntroImage Read(byte[] data)
	{
		int[] targets = CurrentTargets(data);
		if (targets[0] < 0 || targets[0] >= data.Length || targets[1] < 0 || targets[1] + 64 > data.Length)
		{
			return null;
		}
		byte[] tiles = LZRun.Decompress(data, targets[0]);
		if (tiles == null || tiles.Length != 6144)
		{
			return null;
		}
		byte[] raw = IntroTiles.Decode8(tiles, 8, 12);
		byte[] indexes = new byte[raw.Length];
		for (int i = 0; i < raw.Length; i++)
		{
			indexes[i] = (byte)((raw[i] >= 96) ? ((byte)(raw[i] - 96)) : 0);
		}
		return new IntroImage(64, 96, indexes, IntroTiles.ReadPalette(data, targets[1], 32));
	}

	public override bool Apply(IDataModel model, ModelDelta token, IntroImage source, out string reason)
	{
		if (!IntroPicture.CanUse(source, out reason))
		{
			return false;
		}
		byte[] compressed = LZRun.Compress(IntroTiles.Encode8(Stack(source, 96), 8, 12)).ToArray();
		byte[] palette = IntroTiles.WritePalette(source.Palette.Take(16).ToArray(), 32);
		int length = compressed.Length + 4 - (compressed.Length & 3) + 64;
		int address = IntroEdit.AllocateData(model, token, length);
		token.ChangeData(model, address, compressed);
		int paletteAddress = address + compressed.Length + 4 - (compressed.Length & 3);
		token.ChangeData(model, paletteAddress, palette);
		IntroEdit.Repoint(model, token, TilesLiteral, address);
		IntroEdit.Repoint(model, token, PaletteLiteral, paletteAddress);
		return true;
	}

	/// <summary>The new picture sits at the bottom of Oak's taller picture, so that the feet stay where they were. Non-transparent pixels get 'offset' added (the palette slot).</summary>
	private static byte[] Stack(IntroImage source, int offset)
	{
		byte[] indexes = new byte[6144];
		for (int y = 0; y < 64; y++)
		{
			for (int x = 0; x < 64; x++)
			{
				byte i = source.Indexes[y * 64 + x];
				indexes[(y + 32) * 64 + x] = (byte)((i != 0) ? ((byte)(offset + i)) : 0);
			}
		}
		return indexes;
	}

	public override IntroImage Compose(IntroImage source)
	{
		if (source == null || source.Width != 64 || source.Height != 64)
		{
			return source;
		}
		return new IntroImage(64, 96, Stack(source, 0), source.Palette);
	}

	public override void Restore(IDataModel model, ModelDelta token, int[] targets)
	{
		IntroEdit.Repoint(model, token, TilesLiteral, targets[0]);
		IntroEdit.Repoint(model, token, PaletteLiteral, targets[1]);
	}
}
