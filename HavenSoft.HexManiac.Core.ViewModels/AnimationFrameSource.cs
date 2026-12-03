using System;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>The frames of one tileset animation (the game's own, or one added with HexManiac): each frame is a run of tiles of its own.</summary>
public class AnimationFrameSource : IImageFrameSource
{
	private readonly IDataModel model;

	private readonly TilesetAnimations animations;

	private readonly int tilesetStart;

	private readonly Func<TilesetAnimationEntry> resolve;

	private readonly int firstTile;

	private readonly int tileCount;

	public string Title { get; }

	public TilesetAnimationEntry Entry => resolve();

	public bool IsValid
	{
		get
		{
			TilesetAnimationEntry entry = Entry;
			if (entry != null && entry.FirstTile == firstTile && entry.TileCount == tileCount)
			{
				return entry.FrameCount >= 1;
			}
			return false;
		}
	}

	public int FrameCount => Entry?.FrameCount ?? 0;

	public bool CanChooseWidth => tileCount > 1;

	public int DefaultWidthTiles => TilesetAnimations.DefaultPictureWidth(tileCount);

	public int MaxWidthTiles => Math.Max(1, tileCount);

	/// <param name="resolve">Finds the animation again every time it is needed (null if it is gone): its tables move when animations are added or removed.</param>
	public AnimationFrameSource(IDataModel model, TilesetAnimations animations, int tilesetStart, TilesetAnimationEntry entry, string title, Func<TilesetAnimationEntry> resolve)
	{
		int num = tilesetStart;
		this.model = model;
		this.animations = animations;
		this.tilesetStart = num;
		this.resolve = resolve;
		num = entry.FirstTile;
		int num2 = entry.TileCount;
		firstTile = num;
		tileCount = num2;
		Title = title;
	}

	/// <summary>Register every frame as tiles that know their palette (frames can have been added since the editor opened). Returns false if a frame is unusable.</summary>
	public bool Prepare()
	{
		TilesetAnimationEntry entry = Entry;
		if (entry == null)
		{
			return false;
		}
		for (int frame = 0; frame < entry.FrameCount; frame++)
		{
			int address = animations.EnsureFrameFormat(tilesetStart, entry, frame);
			if (address < 0 || !(model.GetNextRun(address) is ISpriteRun))
			{
				return false;
			}
		}
		return true;
	}

	public string FrameNote(int frame)
	{
		TilesetAnimationEntry entry = Entry;
		if (entry == null)
		{
			return string.Empty;
		}
		int address = animations.FrameAddress(entry, frame);
		for (int earlier = 0; earlier < frame; earlier++)
		{
			if (address < 0)
			{
				break;
			}
			if (animations.FrameAddress(entry, earlier) == address)
			{
				return $"the same picture as frame {earlier + 1}";
			}
		}
		return string.Empty;
	}

	public int SpritePointer(int frame)
	{
		TilesetAnimationEntry entry = Entry;
		if (entry != null)
		{
			return entry.FramesAddress + 4 * frame;
		}
		return -1;
	}

	public int[,] ReadFrame(int frame, int widthTiles)
	{
		TilesetAnimationEntry entry = Entry;
		if (entry == null)
		{
			return new int[8, 8];
		}
		return animations.ReadFramePixels(entry, frame, widthTiles);
	}

	public void WriteFrame(ModelDelta token, int frame, int widthTiles, int[,] pixels)
	{
		TilesetAnimationEntry entry = Entry;
		if (entry != null)
		{
			animations.WriteFramePixels(token, entry, frame, widthTiles, pixels);
		}
	}

	/// <summary>
	/// The first frame is also what the tileset shows (and what the map editor's tile picker offers, and what the game shows before the first tick):
	/// once an edit of it is over, store it in the tileset's own graphics too, as part of the same undo step. The game's own animations keep their tiles.
	/// </summary>
	public void EditCompleted(ModelDelta token, int frame)
	{
		TilesetAnimationEntry entry = Entry;
		if (frame == 0 && entry != null && !entry.IsBuiltIn)
		{
			animations.ShowFirstFrameInTileset(token, tilesetStart, entry);
		}
	}
}
