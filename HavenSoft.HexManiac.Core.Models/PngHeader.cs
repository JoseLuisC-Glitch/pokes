namespace HavenSoft.HexManiac.Core.Models;

/// <summary>The first thing a PNG file says about its picture. It can be read without unpacking the picture itself.</summary>
public class PngHeader
{
	public int Width { get; init; }

	public int Height { get; init; }

	public int BitDepth { get; init; }

	public PngColorType ColorType { get; init; }

	public bool Interlaced { get; init; }
}
