namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>
/// One entry of a species' frontAnimFrames command list (the union AnimCmd of the game).
/// A frame command shows an image for a number of game frames, jump and loop move the command index, end stops the list.
/// </summary>
public readonly struct FrameCommand
{
	public const int KindFrame = 0;

	public const int KindLoop = 1;

	public const int KindJump = 2;

	public const int KindEnd = 3;

	public int Kind { get; }

	/// <summary>Frame: the image index (0 or 1). Loop: the repeat count. Jump: the target command index.</summary>
	public int Value { get; }

	/// <summary>Frame only: the raw duration in game frames (0 and 1 both show the image for one frame).</summary>
	public int Duration { get; }

	public bool HFlip { get; }

	public bool VFlip { get; }

	public static FrameCommand End => new FrameCommand(3, 0);

	public FrameCommand(int kind, int value, int duration = 0, bool hFlip = false, bool vFlip = false)
	{
		bool flag = hFlip;
		bool flag2 = vFlip;
		Kind = kind;
		Value = value;
		Duration = duration;
		HFlip = flag;
		VFlip = flag2;
	}

	public static FrameCommand Frame(int image, int duration, bool hFlip = false, bool vFlip = false)
	{
		return new FrameCommand(0, image, duration, hFlip, vFlip);
	}

	/// <summary>Decodes the 4 bytes the game stores for one AnimCmd.</summary>
	public static FrameCommand Parse(uint word)
	{
		short type = (short)(word & 0xFFFF);
		return type switch
		{
			-1 => End, 
			-2 => new FrameCommand(2, (int)((word >> 16) & 0x3F)), 
			-3 => new FrameCommand(1, (int)((word >> 16) & 0x3F)), 
			_ => new FrameCommand(0, type, (int)((word >> 16) & 0x3F), ((word >> 22) & 1) != 0, ((word >> 23) & 1) != 0), 
		};
	}
}
