using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>One frame of a sprite: the normal picture, its reflection, and (for a palette the game doesn't read) how the game really draws the reflection.</summary>
public class ReflectionFrameItem : ViewModelCore
{
	public string Label { get; }

	public int[,] Pixels { get; }

	public PixelPreview Normal { get; } = new PixelPreview();

	public PixelPreview Reflection { get; } = new PixelPreview();

	public PixelPreview InGame { get; } = new PixelPreview();

	public ReflectionFrameItem(string label, int[,] pixels)
	{
		Label = label;
		Pixels = pixels;
	}

	public void SetScale(double scale)
	{
		PixelPreview[] array = new PixelPreview[3] { Normal, Reflection, InGame };
		for (int i = 0; i < array.Length; i++)
		{
			array[i].SpriteScale = scale;
		}
	}

	public void Redraw(IReadOnlyList<short> normal, IReadOnlyList<short> reflection, IReadOnlyList<short> inGame)
	{
		Normal.Replace(ReflectionPreview.DrawNormal(Pixels, normal));
		Reflection.Replace(ReflectionPreview.DrawReflection(Pixels, reflection));
		InGame.Replace(ReflectionPreview.DrawReflection(Pixels, inGame));
	}
}
