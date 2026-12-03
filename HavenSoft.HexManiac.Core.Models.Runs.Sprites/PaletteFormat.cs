using System;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public struct PaletteFormat
{
	public int Bits { get; }

	public int InitialBlankPages { get; }

	public int Pages { get; }

	public bool AllowLengthErrors { get; }

	public int ExpectedByteLengthPerPage => (int)Math.Pow(2.0, Bits + 1);

	public PaletteFormat(int bits, int pages, int initialBlankPages = 0, bool allowLengthErrors = false)
	{
		bool flag = allowLengthErrors;
		Bits = bits;
		Pages = pages;
		InitialBlankPages = initialBlankPages;
		AllowLengthErrors = flag;
	}
}
