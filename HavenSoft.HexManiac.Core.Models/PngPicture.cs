using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// A picture read from a PNG file.
/// A palette picture (<see cref="P:HavenSoft.HexManiac.Core.Models.PngPicture.IsIndexed" />) keeps its colour numbers and the colours the file gives them;
/// every other kind of PNG (grey, full colour, with or without transparency, 8 or 16 bits per channel) is turned into 8-bit red/green/blue/alpha.
/// </summary>
public class PngPicture
{
	public int Width { get; init; }

	public int Height { get; init; }

	public bool IsIndexed { get; init; }

	/// <summary>[x, y] colour numbers. Only for palette pictures.</summary>
	public int[,] Indexes { get; init; }

	/// <summary>The colours of the file's palette (0xRRGGBB each), as many as the file lists. Only for palette pictures.</summary>
	public IReadOnlyList<int> Palette { get; init; }

	/// <summary>Four bytes (red, green, blue, alpha) per pixel, row by row. Only for pictures that are not palette pictures.</summary>
	public byte[] Rgba { get; init; }
}
