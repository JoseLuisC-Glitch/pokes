namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>The kinds of big button the Goto dialog (the main menu) can show. Each kind has a built-in picture (<see cref="T:HavenSoft.HexManiac.Core.ViewModels.ShortcutFallbackIcons" />).</summary>
public enum ShortcutKind
{
	/// <summary>A button this program doesn't know (a shortcut made up in somebody's metadata).</summary>
	Generic,
	Pokemon,
	Trainers,
	Moves,
	Items,
	Maps,
	/// <summary>The Sound editor (music and cries): its picture is a Poke Flute.</summary>
	Sound,
	OverworldSprites,
	AnimatedTiles,
	CharacterCustomization,
	/// <summary>The Intro Manager (the start of a new game): Professor Birch's bag.</summary>
	IntroManager
}
