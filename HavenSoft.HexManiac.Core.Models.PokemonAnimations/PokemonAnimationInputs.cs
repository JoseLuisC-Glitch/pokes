namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>What the game reads, besides the pictures, to animate the front sprite of one species.</summary>
public readonly struct PokemonAnimationInputs
{
	/// <summary>Which movement the game runs (the ANIM_* id).</summary>
	public int AnimId { get; }

	/// <summary>Game frames the game waits before it starts the movement.</summary>
	public int Delay { get; }

	/// <summary>The address of the pair of pointers to the command lists, or a negative number if the species has none.</summary>
	public int FramesAddress { get; }

	public PokemonAnimationInputs(int animId, int delay, int framesAddress)
	{
		AnimId = animId;
		Delay = delay;
		FramesAddress = framesAddress;
	}
}
