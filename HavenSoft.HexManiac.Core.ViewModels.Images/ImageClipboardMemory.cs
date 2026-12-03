namespace HavenSoft.HexManiac.Core.ViewModels.Images;

public static class ImageClipboardMemory
{
	private static ImageClip last;

	public static ImageClip Last
	{
		get
		{
			return last;
		}
		set
		{
			last = value;
		}
	}

	/// <summary>Returns the remembered clip only if it describes exactly the picture that is on the clipboard now.</summary>
	public static ImageClip Find(short[] colors, int width)
	{
		ImageClip clip = last;
		if (clip == null || !clip.Matches(colors, width))
		{
			return null;
		}
		return clip;
	}
}
