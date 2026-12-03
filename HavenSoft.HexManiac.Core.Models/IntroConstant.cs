namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// A number that the game's code uses directly: the Pokémon of the speech, a song number... Thumb code has no room for big numbers in most places,
/// so each kind of place can hold a different range: a literal holds anything, 'movs r, #imm' holds 0 to 255, and 'movs' followed by a second
/// instruction ('lsls' or 'adds') holds more.
/// </summary>
public abstract class IntroConstant
{
	/// <summary>The first instruction of the number, or the place where the number itself is stored.</summary>
	public int Address { get; }

	/// <summary>What the place can store, for messages ("0 to 510").</summary>
	public abstract string Limit { get; }

	/// <summary>The largest number this place can store (what the number boxes and dropdowns are limited by).</summary>
	public abstract int MaxValue { get; }

	protected IntroConstant(int address)
	{
		Address = address;
	}

	public abstract int Read(byte[] data);

	/// <summary>True if the place can store this number (the number is never negative).</summary>
	public abstract bool CanHold(int value);

	public abstract void Write(IDataModel model, ModelDelta token, int value);

	public abstract string Describe(byte[] data);
}
