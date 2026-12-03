namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>One overworld frame of a preview: the picture and what it shows ("facing down").</summary>
public class CharacterFramePreview
{
	public string Label { get; }

	public PixelPreview Image { get; }

	public CharacterFramePreview(string label, double scale = 2.0)
	{
		PixelPreview pixelPreview = new PixelPreview(null, scale);
		Label = label;
		Image = pixelPreview;
	}
}
