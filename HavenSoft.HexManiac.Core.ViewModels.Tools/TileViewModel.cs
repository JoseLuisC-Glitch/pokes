using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class TileViewModel : ViewModelCore
{
	public byte[] DataStore { get; }

	public int Start { get; }

	/// <summary>
	/// Encoded as 5,6,5 bits for r,g,b
	/// </summary>
	public IReadOnlyList<short> Palette { get; private set; }

	public TileViewModel(byte[] data, int start, int byteLength, IReadOnlyList<short> palette)
	{
		DataStore = data;
		Start = start;
		Palette = palette;
		if (palette == null)
		{
			int desiredCount = (int)Math.Pow(2.0, byteLength / 8);
			Palette = CreateDefaultPalette(desiredCount);
		}
	}

	public static short[] CreateDefaultPalette(int desiredCount)
	{
		short[] palette = new short[desiredCount];
		for (int i = 0; i < desiredCount; i++)
		{
			int shade = 31 * i / (desiredCount - 1);
			int color = (shade << 10) | (shade << 5) | shade;
			palette[i] = (short)color;
		}
		return palette;
	}
}
