using System;
using System.Collections.Generic;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>A sprite in the preview: its name, why it is there, and its frames.</summary>
public class ReflectionSpriteItem : ViewModelCore
{
	public ReflectionSprite Sprite { get; }

	public string Name { get; }

	public string Note { get; }

	public bool HasNote => Note.Length > 0;

	public IReadOnlyList<ReflectionFrameItem> Frames { get; }

	public ICommand OpenPalette { get; }

	/// <summary>The sprite's own palette tag.</summary>
	public int Tag => Sprite.Tag;

	public ReflectionSpriteItem(ReflectionSprite sprite, string note, IReadOnlyList<ReflectionFrameItem> frames, Action<ReflectionSpriteItem> openPalette)
	{
		ReflectionSpriteItem obj = this;
		Sprite = sprite;
		Name = ObjectPaletteTags.Humanize(sprite.Name);
		Note = note ?? string.Empty;
		Frames = frames;
		OpenPalette = new StubCommand
		{
			CanExecute = (object arg) => true,
			Execute = (object arg) =>
			{
				openPalette(obj);
			}
		};
	}

	public void SetScale(double scale)
	{
		foreach (ReflectionFrameItem frame in Frames)
		{
			frame.SetScale(scale);
		}
	}
}
