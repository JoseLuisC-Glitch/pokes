using System.Collections.Generic;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

public class TrainerPokemonTeamElementViewModel : TextStreamElementViewModel
{
	private StubCommand setDefaultMoves;

	private StubCommand setDefaultItems;

	public ICommand SetDefaultMoves => StubCommand(ref setDefaultMoves, ExecuteSetDefaultMoves);

	public ICommand SetDefaultItems => StubCommand(ref setDefaultItems, ExecuteSetDefaultItems);

	public ITrainerTeamRun Run { get; private set; }

	/// <summary>What the 'Format guide' button shows: how the party text is written and what each extra needs in the game.</summary>
	public string FormatGuide
	{
		get
		{
			if (!(Run is ExpansionTrainerTeamRun))
			{
				return "TRAINER PARTY FORMAT\r\n\r\nOne Pokémon is one block of lines; leave an empty line between Pokémon. Names with spaces go in quotes.\r\n\r\n   LEVEL \"Species\" (IVs=31) @\"Held Item\"      <- level, species, IVs, held item\r\n   - Move 1                                    <- up to four moves\r\n   - Move 2\r\n\r\nEXAMPLE\r\n\r\n   42 \"Charizard\" (IVs=31) @\"Leftovers\"\r\n   - Flamethrower\r\n   - Dragon Claw\r\n   - Earthquake\r\n   - Aerial Ace\r\n\r\n   38 \"Gyarados\" (IVs=25)\r\n   - Surf\r\n   - Ice Beam\r\n\r\nIn the original games a trainer's Pokémon has one IV value for all six stats (0 to 31) and no EVs; its nature, gender\r\nand ability come from a random personality. Whether the Pokémon can hold items or have custom moves depends on the\r\ntrainer's 'structType' field: 0 = neither, 1 = custom moves, 2 = held items, 3 = both (it is changed in the trainer's\r\nfields; the editor adds the moves and items it can).\r\n\r\n'Default Moves' fills every Pokémon's moves with the last four level-up moves; 'Default Items' clears the held items.\r\nUndo (Ctrl+Z) takes any change back.";
			}
			return "TRAINER PARTY FORMAT (CUBE)\r\n\r\nOne Pokémon is one block of lines; leave an empty line between Pokémon. Names with spaces go in quotes.\r\n\r\n   LEVEL \"Species\" (IVs=31) @\"Held Item\"      <- level, species, IVs, held item (the @item is optional)\r\n   - Move 1                                    <- up to four moves; leave them out to use the level-up moves\r\n   - Move 2\r\n   * key=value key=value ...                   <- the extras line: everything below is optional\r\n\r\nEXAMPLE\r\n\r\n   42 \"Charizard\" (IVs=31/0/31/31/31/31) @\"Charizardite X\"\r\n   - Flare Blitz\r\n   - Dragon Claw\r\n   - Earthquake\r\n   - Roost\r\n   * ability=Blaze nature=Jolly gender=male shiny=yes ball=\"Ultra Ball\" friendship=255 evs=0/252/4/252/0/0 tera=Fire\r\n\r\n   38 \"Gyarados\" (IVs=31) @\"Leftovers\"\r\n   - Waterfall\r\n   - Ice Fang\r\n   * nature=Adamant ball=\"Dive Ball\" dynamax=yes dmaxlevel=10\r\n\r\nIVs and EVs are six numbers in the game's order: HP / Attack / Defense / Speed / Sp.Atk / Sp.Def.\r\nA single number (IVs=31) means all six. EVs are 0 to 252 each, 510 in total; no 'evs=' means no EVs.\r\n\r\nTHE EXTRAS (the '*' line)\r\n\r\n   ability=Name         The ability, which must be one of the species' own (an ability it can't have is ignored\r\n                        and the game picks one). Leave it out for the species' first ability.\r\n   nature=Name          Adamant, Jolly, Modest, ... Leave it out and the game chooses a random nature.\r\n   gender=male|female   Leave it out for a random gender (species with one gender ignore it).\r\n   shiny=yes            The Pokémon is shiny.\r\n   ball=\"Name\"          The ball it was caught in (\"Great Ball\", \"Premier Ball\"...), ball=random for a random one.\r\n                        Leave it out for the trainer class's ball (Poké Ball for most).\r\n   friendship=N         0 to 255. Matters for Return / Frustration and some abilities.\r\n   evs=a/b/c/d/e/f      Effort values in the order above.\r\n   nickname=\"Name\"      Shown for information: change a nickname in the table itself (the nickname field).\r\n   tags=HEX             Trainer mon tags, as a hex number (rarely needed).\r\n\r\n   tera=Type            TERASTALLIZATION. The Pokémon Terastallizes into this type (Fire, Water, Stellar...)\r\n                        the first chance it gets. Leave it out and it never Terastallizes, unless the trainer has\r\n                        the 'smartTera' AI flag, which lets the AI decide (the type is then the Pokémon's own).\r\n                        The PLAYER needs the Tera Orb in the bag and flag 0x1154 (FLAG_TERA_ORB_CHARGED) set;\r\n                        flag 0x1153 (FLAG_TERA_ORB_NO_COST) keeps it charged forever.\r\n\r\n   dynamax=yes          DYNAMAX. The Pokémon Dynamaxes the first chance it gets.\r\n   gmax=yes             Gigantamax instead of Dynamax (only for species with a Gigantamax form; implies dynamax=yes).\r\n   dmaxlevel=N          Dynamax level 0 to 10 (10 is the default): how much its HP grows.\r\n                        The PLAYER needs the Dynamax Band in the bag and flag 0x1155 (FLAG_DYNAMAX_BATTLE) set.\r\n                        A Pokémon holding a Mega Stone or a Z-Crystal does not Dynamax.\r\n\r\n   MEGA EVOLUTION       No key: give the Pokémon its Mega Stone as the held item (@\"Charizardite X\", @\"Gardevoirite\"...)\r\n                        and the trainer Mega Evolves it. Rayquaza needs to know Dragon Ascent.\r\n                        The PLAYER needs the Mega Ring in the bag.\r\n\r\n   Z-MOVES              No key: give the Pokémon a Z-Crystal as the held item (@\"Firium Z\"...) and a move of that type.\r\n                        The PLAYER needs the Z-Power Ring in the bag.\r\n\r\n   A trainer uses only one of these per battle (one Mega, or one Tera, or one Dynamax): the first Pokémon that can.\r\n\r\nAI\r\n\r\n   The trainer's AI flags are in the trainer's own fields (checkBadMove, tryToFaint, checkViability, smartSwitching,\r\n   omniscient, smartTera, ...). 'smartTera' lets the AI choose whether to Terastallize instead of always doing it.\r\n\r\nSHOWDOWN / .party SETS\r\n\r\n   You can also paste a Pokémon Showdown set or a pokeemerald-expansion .party set into the editor; it is converted:\r\n\r\n   Charizard @ Charizardite X\r\n   Level: 42\r\n   Ability: Blaze\r\n   EVs: 252 Atk / 4 Def / 252 Spe\r\n   Jolly Nature\r\n   Tera Type: Fire\r\n   - Flare Blitz\r\n   - Dragon Claw\r\n\r\n'Default Moves' fills every Pokémon's moves with the last four level-up moves; 'Default Items' clears the held items.\r\nUndo (Ctrl+Z) takes any change back.";
		}
	}

	public TrainerPokemonTeamElementViewModel(ViewPort viewPort, ITrainerTeamRun tptRun, string parentName, int itemAddress)
		: base(viewPort, parentName, itemAddress, tptRun.FormatString)
	{
		Run = tptRun;
	}

	protected override bool TryCopy(StreamElementViewModel other)
	{
		if (!(other is TrainerPokemonTeamElementViewModel that))
		{
			return false;
		}
		setDefaultMoves = that.setDefaultMoves;
		setDefaultItems = that.setDefaultItems;
		Run = that.Run;
		return base.TryCopy(other);
	}

	private void ExecuteSetDefaultMoves()
	{
		ITrainerTeamRun result = Run.DeserializeRun(Content, ViewPort.CurrentChange, setDefaultMoves: true, setDefaultItems: false, out IReadOnlyList<int> changedOffsets);
		HandleNewDataStream(Run, result, changedOffsets, null);
		ViewPort.Tools.TableTool.DataForCurrentRunChanged();
	}

	private void ExecuteSetDefaultItems()
	{
		ITrainerTeamRun result = Run.DeserializeRun(Content, ViewPort.CurrentChange, setDefaultMoves: false, setDefaultItems: true, out IReadOnlyList<int> changedOffsets);
		HandleNewDataStream(Run, result, changedOffsets, null);
		ViewPort.Tools.TableTool.DataForCurrentRunChanged();
	}
}
