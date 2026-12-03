namespace HavenSoft.HexManiac.Core.ViewModels.Images;

public class ImagePasteResult
{
	/// <summary>Palette index (within the page of the destination pixel) for each pasted pixel, indexed [x, y].</summary>
	public int[,] Indexes { get; }

	public int Width => Indexes.GetLength(0);

	public int Height => Indexes.GetLength(1);

	/// <summary>Pixels that already had a matching color at the same palette index (or were transparent).</summary>
	public int DirectPixels { get; set; }

	/// <summary>Pixels whose color was found in the destination palette, but at a different index than it had in the source.</summary>
	public int MatchedPixels { get; set; }

	/// <summary>Pixels whose color is not in the destination palette: they got the closest color instead.</summary>
	public int RemappedPixels { get; set; }

	/// <summary>How many different source colors were replaced with a close color.</summary>
	public int RemappedColors { get; set; }

	public int TransparentPixels { get; set; }

	public ImagePasteResult(int width, int height)
	{
		Indexes = new int[width, height];
	}

	public string Describe()
	{
		string text = $"Pasted {Width}x{Height} px";
		if (RemappedColors > 0)
		{
			return text + $"; {RemappedColors} color{((RemappedColors == 1) ? " was" : "s were")} remapped to the closest color in the palette.";
		}
		if (MatchedPixels > 0)
		{
			return text + "; colors were matched to the palette.";
		}
		return text + "; the palette matched.";
	}
}
