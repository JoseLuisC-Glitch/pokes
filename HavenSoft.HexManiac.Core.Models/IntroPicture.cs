using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// The picture of the professor in the intro. The picture of Birch is 64x64 with 16 colours and stored as it is; the picture of Oak is 64x96 with 32 colours at 8 bits per pixel and compressed.
/// New pictures are written to free space and the game's pointers are moved to them, so nothing else that shares the old picture changes, and 'back to the original' is just moving the pointers back.
/// </summary>
public abstract class IntroPicture
{
	public abstract string Title { get; }

	public abstract int Width { get; }

	public abstract int Height { get; }

	/// <summary>Where the game's code or tables point at the picture's pixels and at its colours.</summary>
	public abstract IEnumerable<int> Addresses { get; }

	/// <summary>The picture in the ROM now, or null if it can't be read.</summary>
	public abstract IntroImage Read(byte[] data);

	/// <summary>Writes the source picture (64x64, at most 16 colours) as the intro picture. Returns false with a reason if it can't be done.</summary>
	public abstract bool Apply(IDataModel model, ModelDelta token, IntroImage source, out string reason);

	/// <summary>What the picture will look like in the game after <see cref="M:HavenSoft.HexManiac.Core.Models.IntroPicture.Apply(HavenSoft.HexManiac.Core.Models.IDataModel,HavenSoft.HexManiac.Core.Models.ModelDelta,HavenSoft.HexManiac.Core.Models.IntroImage,System.String@)" /> with this source (the preview before the change).</summary>
	public virtual IntroImage Compose(IntroImage source)
	{
		return source;
	}

	/// <summary>The addresses the pointers point to now: use with <see cref="M:HavenSoft.HexManiac.Core.Models.IntroPicture.Restore(HavenSoft.HexManiac.Core.Models.IDataModel,HavenSoft.HexManiac.Core.Models.ModelDelta,System.Int32[])" /> to go back.</summary>
	public abstract int[] CurrentTargets(byte[] data);

	public abstract void Restore(IDataModel model, ModelDelta token, int[] targets);

	public static bool CanUse(IntroImage source, out string reason)
	{
		reason = null;
		if (source == null)
		{
			reason = "That picture could not be read.";
			return false;
		}
		if (source.Width != 64 || source.Height != 64)
		{
			reason = $"The picture must be 64x64 pixels; this one is {source.Width}x{source.Height}.";
			return false;
		}
		if (source.ColorsUsed > 16)
		{
			reason = "The picture can use at most 16 colors.";
			return false;
		}
		return true;
	}
}
