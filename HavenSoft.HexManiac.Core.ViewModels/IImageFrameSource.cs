using HavenSoft.HexManiac.Core.Models;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// A group of pictures (the frames of an animation) that one image editor tab shows one at a time:
/// the dots on the left of the editor select the frame, and the palette has a row of its own.
/// The editor draws on the picture the source returns and hands it back to be stored: where the pixels live is up to the source.
/// Every frame must be backed by a registered sprite (the editor takes the palette from it), see <see cref="M:HavenSoft.HexManiac.Core.ViewModels.IImageFrameSource.SpritePointer(System.Int32)" />.
/// </summary>
public interface IImageFrameSource
{
	/// <summary>The name of the editor's tab.</summary>
	string Title { get; }

	/// <summary>False once the data behind the frames was removed or no longer looks the way it did when the editor opened: the editor then closes.</summary>
	bool IsValid { get; }

	int FrameCount { get; }

	/// <summary>True if the tiles of a frame can be shown in rows of different widths (the editor then shows its 'tiles per row' slider).</summary>
	bool CanChooseWidth { get; }

	int DefaultWidthTiles { get; }

	int MaxWidthTiles { get; }

	/// <summary>Empty, or a short note about the frame for its dot (for example that it shares its picture with an earlier frame).</summary>
	string FrameNote(int frame);

	/// <summary>The address of a pointer to the sprite that holds this frame: the editor finds the palette through that sprite.</summary>
	int SpritePointer(int frame);

	/// <summary>The frame as a picture of palette indices ([x, y]); widthTiles is only used if CanChooseWidth.</summary>
	int[,] ReadFrame(int frame, int widthTiles);

	/// <summary>Store an edited picture of the shape ReadFrame returned.</summary>
	void WriteFrame(ModelDelta token, int frame, int widthTiles, int[,] pixels);

	/// <summary>
	/// Called when an edit of a frame is over (the pen was lifted, something was pasted...) with the change that edit is part of, so that a source which keeps another copy
	/// of the picture can update it once per edit instead of once per pixel. The animation sources use it to show the first frame in the tileset.
	/// </summary>
	void EditCompleted(ModelDelta token, int frame)
	{
	}
}
