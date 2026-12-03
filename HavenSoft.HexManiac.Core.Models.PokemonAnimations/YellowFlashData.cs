namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>Entry of the array-of-structs tables of the game (struct YellowFlashData).</summary>
public sealed class YellowFlashData
{
	public readonly bool isYellow;

	public readonly byte time;

	public YellowFlashData(bool isYellow, byte time)
	{
		bool flag = isYellow;
		byte b = time;
		this.isYellow = flag;
		this.time = b;
	}
}
