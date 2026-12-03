namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// One 4-byte animation command of an overworld sprite (pokeemerald's union AnimCmd).
/// A frame is { imageValue:16, duration:6, hFlip:1, vFlip:1 }; loop is { -3, count }, jump is { -2, target }, end is { -1 }.
/// </summary>
public class OverworldAnimCommand
{
	public OverworldAnimCommandKind Kind { get; }

	/// <summary>The picture a frame shows (its number in the sprite's list of pictures, or in the player's sheet).</summary>
	public int Frame { get; }

	/// <summary>How many game ticks a frame is shown (0 to 63).</summary>
	public int Duration { get; }

	public bool HFlip { get; }

	public bool VFlip { get; }

	/// <summary>The count of a loop, or the command number a jump goes to.</summary>
	public int Argument { get; }

	public OverworldAnimCommand(OverworldAnimCommandKind kind, int frame = 0, int duration = 0, bool hFlip = false, bool vFlip = false, int argument = 0)
	{
		bool flag = hFlip;
		bool flag2 = vFlip;
		Kind = kind;
		Frame = frame;
		Duration = duration;
		HFlip = flag;
		VFlip = flag2;
		Argument = argument;
	}

	public static OverworldAnimCommand Decode(int word)
	{
		short type = (short)(word & 0xFFFF);
		return type switch
		{
			-1 => new OverworldAnimCommand(OverworldAnimCommandKind.End), 
			-2 => new OverworldAnimCommand(OverworldAnimCommandKind.Jump, 0, 0, hFlip: false, vFlip: false, (word >> 16) & 0xFF), 
			-3 => new OverworldAnimCommand(OverworldAnimCommandKind.Loop, 0, 0, hFlip: false, vFlip: false, (word >> 16) & 0xFF), 
			_ => new OverworldAnimCommand(OverworldAnimCommandKind.Frame, type, (word >> 16) & 0x3F, (word & 0x400000) != 0, (word & 0x800000) != 0), 
		};
	}

	public int Encode()
	{
		return Kind switch
		{
			OverworldAnimCommandKind.End => 65535, 
			OverworldAnimCommandKind.Jump => 0xFFFE | ((Argument & 0xFF) << 16), 
			OverworldAnimCommandKind.Loop => 0xFFFD | ((Argument & 0xFF) << 16), 
			_ => (Frame & 0xFFFF) | ((Duration & 0x3F) << 16) | (HFlip ? 4194304 : 0) | (VFlip ? 8388608 : 0), 
		};
	}

	public override string ToString()
	{
		return Kind switch
		{
			OverworldAnimCommandKind.End => "end", 
			OverworldAnimCommandKind.Jump => $"jump to {Argument}", 
			OverworldAnimCommandKind.Loop => $"loop {Argument}", 
			_ => $"picture {Frame} for {Duration} ticks{(HFlip ? ", flipped" : string.Empty)}{(VFlip ? ", upside down" : string.Empty)}", 
		};
	}
}
