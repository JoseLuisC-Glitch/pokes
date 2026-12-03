using System;
using System.Collections.Generic;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// Every picture of the boy's or the girl's overworld sprite sheet (standing, walking, running...) for one image editor tab: the dots on the left of the editor choose the picture.
/// The sheet is found again by its place in the overworld sprite table every time, so the source keeps working while tables move. Only plain (uncompressed) sheets are handled this way.
/// </summary>
public class OverworldSheetFrameSource : IImageFrameSource
{
	/// <summary>A sheet that stores its pictures one after the other lists only the first: the game's player sheets have 18 pictures (the walking set and the running set).</summary>
	public const int PlayerSheetFrames = 18;

	private static readonly string[] PlayerFrameNotes = new string[9] { "standing, facing down", "standing, facing up", "standing, facing left (flipped for right)", "walking down", "walking down", "walking up", "walking up", "walking left (flipped for right)", "walking left (flipped for right)" };

	private readonly IDataModel model;

	private readonly int overworldIndex;

	private readonly int firstAddress;

	private readonly int frameCount;

	public string Title { get; }

	private ModelTable List => CharacterSprites.FindOverworldSpriteList(model, overworldIndex);

	public bool IsValid
	{
		get
		{
			ModelTable list = List;
			if (list != null && model.ReadPointer(list.Run.Start) == firstAddress)
			{
				return CountFrames(list) == frameCount;
			}
			return false;
		}
	}

	public int FrameCount => frameCount;

	public bool CanChooseWidth => false;

	public int DefaultWidthTiles => 2;

	public int MaxWidthTiles => 2;

	public OverworldSheetFrameSource(IDataModel model, int overworldIndex, string title)
	{
		this.model = model;
		this.overworldIndex = overworldIndex;
		Title = title;
		ModelTable list = List;
		firstAddress = ((list == null) ? (-1) : model.ReadPointer(list.Run.Start));
		frameCount = CountFrames(list);
	}

	private int CountFrames(ModelTable list)
	{
		if (list == null)
		{
			return 0;
		}
		if (!CharacterSprites.IsRelativeSheet(model, list))
		{
			return list.Count;
		}
		return 18;
	}

	/// <summary>True if every picture of the sheet is plain uncompressed pictures this source can read and store (compressed sheets are edited one picture at a time instead).</summary>
	public bool Prepare()
	{
		ModelTable list = List;
		if (list == null || frameCount < 1)
		{
			return false;
		}
		for (int frame = 0; frame < frameCount; frame++)
		{
			if (!CharacterSprites.TryLocateOverworldFrame(model, list, frame, out var _, out var _, out var _))
			{
				return false;
			}
		}
		return model.GetNextRun(firstAddress) is ISpriteRun;
	}

	public string FrameNote(int frame)
	{
		ModelTable list = List;
		if (list == null || !CharacterSprites.IsRelativeSheet(model, list))
		{
			return string.Empty;
		}
		string note;
		if (frame >= 0 && frame < PlayerFrameNotes.Length)
		{
			note = PlayerFrameNotes[frame];
		}
		else
		{
			note = ((frame < 18) ? "running" : string.Empty);
		}
		IReadOnlyList<string> use = OverworldAnimations.DescribeFrameUse(CharacterSprites.ReadOverworldAnimations(model, overworldIndex, playerSheet: true), frame);
		if (use.Count != 0)
		{
			return note + " - " + string.Join(", ", use);
		}
		return note;
	}

	/// <summary>The sheet's own list points at its first picture (which knows the palette); a list with a picture for each frame points at each.</summary>
	public int SpritePointer(int frame)
	{
		ModelTable list = List;
		if (list == null)
		{
			return -1;
		}
		if (CharacterSprites.IsRelativeSheet(model, list) || frame < 0)
		{
			return list.Run.Start;
		}
		return list[Math.Min(frame, list.Count - 1)].Start;
	}

	public int[,] ReadFrame(int frame, int widthTiles)
	{
		ModelTable list = List;
		return ((list == null) ? null : CharacterSprites.ReadOverworldFrame(model, list, frame)) ?? new int[16, 32];
	}

	public void WriteFrame(ModelDelta token, int frame, int widthTiles, int[,] pixels)
	{
		ModelTable list = List;
		if (list != null)
		{
			CharacterSprites.WriteOverworldFrame(model, token, list, frame, pixels);
		}
	}
}
