using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>Professor Birch of Emerald (and CUBE): a sprite template whose frame points at 0x800 bytes of tiles, and a palette structure.</summary>
public class BirchPicture : IntroPicture
{
	public const int FrameSize = 2048;

	/// <summary>The 4 bytes that point at the tiles (the frame's data pointer).</summary>
	public int TilesPointer { get; }

	/// <summary>The 4 bytes that point at the 16 colours (the palette structure's pointer).</summary>
	public int PalettePointer { get; }

	public override string Title => "Professor Birch";

	public override int Width => 64;

	public override int Height => 64;

	public override IEnumerable<int> Addresses => new int[2] { TilesPointer, PalettePointer };

	public BirchPicture(int tilesPointer, int palettePointer)
	{
		TilesPointer = tilesPointer;
		PalettePointer = palettePointer;
	}

	public override int[] CurrentTargets(byte[] data)
	{
		return new int[2]
		{
			IntroThumb.Word(data, TilesPointer) - 134217728,
			IntroThumb.Word(data, PalettePointer) - 134217728
		};
	}

	public override IntroImage Read(byte[] data)
	{
		int[] targets = CurrentTargets(data);
		if (targets[0] < 0 || targets[0] + 2048 > data.Length || targets[1] < 0 || targets[1] + 32 > data.Length)
		{
			return null;
		}
		byte[] tiles = new byte[2048];
		Array.Copy(data, targets[0], tiles, 0, 2048);
		return new IntroImage(64, 64, IntroTiles.Decode4(tiles, 8, 8), IntroTiles.ReadPalette(data, targets[1], 16));
	}

	public override bool Apply(IDataModel model, ModelDelta token, IntroImage source, out string reason)
	{
		if (!IntroPicture.CanUse(source, out reason))
		{
			return false;
		}
		byte[] block = new byte[2080];
		Array.Copy(IntroTiles.Encode4(source.Indexes, 8, 8), block, 2048);
		Array.Copy(IntroTiles.WritePalette(source.Palette, 16), 0, block, 2048, 32);
		int address = IntroEdit.AllocateData(model, token, block.Length);
		token.ChangeData(model, address, block);
		IntroEdit.Repoint(model, token, TilesPointer, address);
		IntroEdit.Repoint(model, token, PalettePointer, address + 2048);
		return true;
	}

	public override void Restore(IDataModel model, ModelDelta token, int[] targets)
	{
		IntroEdit.Repoint(model, token, TilesPointer, targets[0]);
		IntroEdit.Repoint(model, token, PalettePointer, targets[1]);
	}
}
