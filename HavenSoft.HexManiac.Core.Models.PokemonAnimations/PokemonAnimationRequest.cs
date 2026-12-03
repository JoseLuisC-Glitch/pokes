using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>The inputs of one simulated animation.</summary>
public class PokemonAnimationRequest
{
	/// <summary>frontAnimId: which movement the game runs (an ANIM_* id).</summary>
	public int AnimId { get; set; }

	/// <summary>frontAnimDelay: game frames the game waits before it starts the movement.</summary>
	public int Delay { get; set; }

	/// <summary>
	/// The command list of frontAnimFrames. Null or empty means the sprite only has its first picture
	/// (the placeholder list of species that do not use the second picture).
	/// </summary>
	public IReadOnlyList<FrameCommand> FrameCommands { get; set; }

	/// <summary>The sprite palette, 16 colours in the GBA's own order (bit 0-4 red, 5-9 green, 10-14 blue).</summary>
	public ushort[] Palette { get; set; }

	/// <summary>The OAM palette slot of the sprite. Only changes which palette entries the glow code touches.</summary>
	public int PaletteNum { get; set; }

	/// <summary>Safety cap for movements that never finish.</summary>
	public int MaxGameFrames { get; set; } = 1200;

	/// <summary>
	/// The order the game runs its tasks and its sprites in. In the battle the sprites go first (BattleMainCB2), so the movement starts on the later
	/// of the delay and the second game frame. The Pokemon sprite visualizer of the game (CB2_PokemonSpriteVisualizerRunner) runs the tasks first
	/// and is one game frame earlier: true reproduces that. Only used to compare with the game, the editor shows the battle (false).
	/// </summary>
	public bool TasksRunBeforeSprites { get; set; }

	/// <summary>Also keep the sprite's variables of every game frame (<see cref="P:HavenSoft.HexManiac.Core.Models.PokemonAnimations.PokemonAnimationSimulation.SpriteData" />). For tests and debugging.</summary>
	public bool RecordSpriteData { get; set; }
}
