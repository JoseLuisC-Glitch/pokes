namespace HavenSoft.HexManiac.Core.ViewModels.Map;

/// <summary>How the map editor draws an object event whose graphics is one of the 16 graphics variables (VAR_OBJ_GFX_ID_0 ... F). View menu choice, saved with the settings.</summary>
public enum GraphicsVariableDisplay
{
	/// <summary>The first frame of a sprite that a script gives the variable (setvar VAR_OBJ_GFX_ID_x sprite). If no script does, the blacked-out sprite with a question mark.</summary>
	ScriptSprite,
	/// <summary>A blacked-out regular NPC with a small question mark on it.</summary>
	BlackedOutQuestionMark,
	/// <summary>The question mark picture the original HexManiacAdvance draws for sprites it does not know (the icon of the first species, "?????").</summary>
	QuestionMark,
	/// <summary>The first frame of the icon of the first Pokemon of the Pokedex.</summary>
	FirstPokemonIcon
}
