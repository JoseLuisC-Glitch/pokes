namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>The result of running the game's code for one animation: one state per game frame.</summary>
public class PokemonAnimationSimulation
{
	/// <summary>One entry per game frame, from the frame the animation starts to the frame the game considers it finished.</summary>
	public AnimFrameState[] Frames { get; set; }

	/// <summary>The distinct palettes the sprite showed (16 GBA colours each). Frame states point to them by index.</summary>
	public ushort[][] Palettes { get; set; }

	/// <summary>True if the animation was cut off at <see cref="P:HavenSoft.HexManiac.Core.Models.PokemonAnimations.PokemonAnimationRequest.MaxGameFrames" />.</summary>
	public bool HitFrameLimit { get; set; }

	/// <summary>True if the movement id is not one the game knows. Only the frame list animates then.</summary>
	public bool UnknownAnimId { get; set; }

	/// <summary>
	/// How often the game's sine table was read outside of its 320 entries.
	/// The game reads whatever is stored next to the table then, which an editor cannot know: this counts the guesses made.
	/// </summary>
	public int OutOfRangeSineReads { get; set; }

	/// <summary>True if the movement code failed (division by zero, bad index). The animation is cut off where it failed.</summary>
	public bool Faulted { get; set; }

	/// <summary>
	/// Only if requested: per game frame the sprite's data[0..7], then animNum, animCmdIndex, animDelayCounter, animEnded.
	/// </summary>
	public short[][] SpriteData { get; set; }
}
