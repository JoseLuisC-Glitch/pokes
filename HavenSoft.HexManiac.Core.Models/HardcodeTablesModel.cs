using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// An alternative to the AutoSearchModel.
/// Instead of using a 'smart' search algorithm to find all the data,
/// follow hard-coded expected pointers to the known data.
/// This should still be somewhat robust: the data may move, but the pointers to the data are more likely to be stable.
///
/// Lengths of some tables are still calculated dynamically based on best-fit, so operations like adding pokemon from a separate tool should still be picked up correctly.
/// </summary>
public class HardcodeTablesModel : PokemonModel
{
	public const string FlySpawns = "data.maps.fly.spawn";

	public const string TradeTable = "data.pokemon.trades";

	public const string MapNameTable = "data.maps.names";

	public const string MapBankTable = "data.maps.banks";

	public const string RematchTable = "data.trainers.vsseeker";

	public const string RematchTableRSE = "data.trainers.rematches";

	public const string WildTableName = "data.pokemon.wild";

	public const string SpecialsTable = "scripts.commands.events.specials";

	public const string MoveDataTable = "data.pokemon.moves.stats.battle";

	public const string ItemsTableName = "data.items.stats";

	public const string MapLayoutTable = "data.maps.layouts";

	public const string BerryTableName = "data.items.berry.stats";

	public const string TypesTableName = "data.pokemon.type.names";

	public const string MoveNamesTable = "data.pokemon.moves.names";

	public const string FlyConnections = "data.maps.fly.connections";

	public const string PokeIconsTable = "graphics.pokemon.icons.sprites";

	public const string FontWidthTable = "graphics.text.font.black.width";

	public const string DexInfoTableName = "data.pokedex.stats";

	public const string PokemonNameTable = "data.pokemon.names";

	public const string TrainerTableName = "data.trainers.stats";

	public const string MoveEffectsTable = "scripts.moves.effects";

	public const string NaturesTableName = "data.pokemon.natures.names";

	public const string OverworldSprites = "graphics.overworld.sprites";

	public const string BallSpritesTable = "graphics.items.ball.sprites";

	public const string BackSpritesTable = "graphics.pokemon.sprites.back";

	public const string PokemonStatsTable = "data.pokemon.stats";

	public const string AbilityNamesTable = "data.abilities.names";

	public const string EggMovesTableName = "data.pokemon.moves.egg";

	public const string OverworldPalettes = "graphics.overworld.palettes";

	public const string BallPalettesTable = "graphics.items.ball.palettes";

	public const string FrontSpritesTable = "graphics.pokemon.sprites.front";

	public const string ContestTypesTable = "data.pokemon.type.contest.names";

	public const string PokePalettesTable = "graphics.pokemon.palettes.normal";

	public const string EvolutionTableName = "data.pokemon.evolutions";

	public const string TypeChartTableName = "data.pokemon.type.chart";

	public const string ShinyPalettesTable = "graphics.pokemon.palettes.shiny";

	public const string TrainerSpritesName = "graphics.trainers.sprites.front";

	public const string ItemImagesTableName = "graphics.items.sprites";

	public const string LevelMovesTableName = "data.pokemon.moves.levelup";

	public const string ItemEffectsTableName = "data.items.effects";

	public const string RegionalDexTableName = "data.pokedex.regional";

	public const string NationalDexTableName = "data.pokedex.national";

	public const string DecorationsTableName = "data.decorations.stats";

	public const string MultichoiceTableName = "scripts.text.multichoice";

	public const string MoveDescriptionsName = "data.pokemon.moves.descriptions";

	public const string BackupFontWidthTable = "graphics.text.font.default.width";

	public const string PokeIconPalettesTable = "graphics.pokemon.icons.palettes";

	public const string DefaultSpriteNamespace = "graphics.new.sprite";

	public const string TrainerClassNamesTable = "data.trainers.classes.names";

	public const string ConversionDexTableName = "data.pokedex.hoennToNational";

	public const string DefaultTilemapNamespace = "graphics.new.tilemap";

	public const string DefaultTilesetNamespace = "graphics.new.tileset";

	public const string DefaultPaletteNamespace = "graphics.new.palette";

	public const string AbilityDescriptionsTable = "data.abilities.descriptions";

	public const string PokeIconPaletteIndexTable = "graphics.pokemon.icons.index";

	public const string BattleParticleSpriteTable = "graphics.moves.particles.sprites";

	public const string BattleParticlePaletteTable = "graphics.moves.particles.palettes";

	public const string MoveInfoListName = "moveinfo";

	public const string MoveEffectListName = "moveeffectoptions";

	public const string MoveTargetListName = "movetarget";

	public const string EvolutionMethodListName = "evolutionmethods";

	public const string DecorationsShapeListName = "decorshape";

	public const string DecorationsCategoryListName = "decorcategory";

	public const string DecorationsPermissionListName = "decorpermissions";

	public const string Ruby = "AXVE0";

	public const string Sapphire = "AXPE0";

	public const string Emerald = "BPEE0";

	public const string FireRed = "BPRE0";

	public const string LeafGreen = "BPGE0";

	public const string Ruby1_1 = "AXVE1";

	public const string Sapphire1_1 = "AXPE1";

	public const string FireRed1_1 = "BPRE1";

	public const string LeafGreen1_1 = "BPGE1";

	public const string FireRedFr = "BPRF0";

	public const string FireRedIt = "BPRI0";

	public const string EmeraldFr = "BPEF0";

	public const string EmeraldIt = "BPEI0";

	public const string TmMoves = "data.pokemon.moves.tms";

	public const string HmMoves = "data.pokemon.moves.hms";

	public const string TmCompatibility = "data.pokemon.moves.tmcompatibility";

	public const string MoveTutors = "data.pokemon.moves.tutors";

	public const string TutorCompatibility = "data.pokemon.moves.tutorcompatibility";

	private readonly string gameCode;

	public const string TypePalettesName = "graphics.pokemon.type.palettes";

	public const string TypeIconsName = "graphics.pokemon.type.icons";

	public static readonly IReadOnlyList<string> CfruIgnoreTables = new List<string> { "graphics.pokemon.sprites.coordinates.front", "data.pokedex.hoennToNational", "graphics.pokemon.sprites.anchor", "data.pokedex.search.alpha" };

	private bool isCFRU;

	private const int CFRU_Check_Address = 1306;

	private const int CFRU_Check_Value = 18112;

	private const int CFRU_ValueRepeateCount = 5;

	/// <summary>
	/// The first 0x100 bytes of the GBA rom is always the header.
	/// The next 0x100 bytes contains some tables and some startup code, but nothing interesting to point to.
	/// Choosing 0x200 might prevent us from seeing an actual anchor, but it will also remove a bunch
	///      of false positives and keep us from getting conflicts with the RomName (see DecodeHeader).
	/// </summary>
	public override int EarliestAllowedAnchor => 512;

	/// <summary>
	/// The table that holds the species names: 'data.pokemon.names' in the vanilla games,
	/// but the pokeemerald-expansion keeps the name as the first field of its stats table.
	/// </summary>
	public static string GetSpeciesNameTable(IDataModel model)
	{
		if (model.GetTable("data.pokemon.names") == null)
		{
			return "data.pokemon.stats";
		}
		return "data.pokemon.names";
	}

	/// <summary>The table that holds the move names: 'data.pokemon.moves.names' in the vanilla games, the move stats table in the pokeemerald-expansion.</summary>
	public static string GetMoveNameTable(IDataModel model)
	{
		if (model.GetTable("data.pokemon.moves.names") == null)
		{
			return "data.pokemon.moves.stats";
		}
		return "data.pokemon.moves.names";
	}

	public HardcodeTablesModel(Singletons singletons, byte[] data, StoredMetadata metadata = null, bool devMode = false)
		: base(data, metadata, singletons, devMode)
	{
		HardcodeTablesModel hardcodeTablesModel = this;
		gameCode = this.GetGameCode();
		if (metadata != null && !metadata.IsEmpty)
		{
			InitializationWorkload = (singletons?.WorkDispatcher ?? InstantDispatch.Instance).RunBackgroundWork(() =>
			{
				hardcodeTablesModel.Initialize(metadata);
				hardcodeTablesModel.RepairSmolTypeIcons();
				hardcodeTablesModel.RepairCubeScriptTables();
				hardcodeTablesModel.RepairCubeMoveLabels();
			});
			return;
		}
		InitializationWorkload = (singletons?.WorkDispatcher ?? InstantDispatch.Instance).RunBackgroundWork(() =>
		{
			NoDataChangeDeltaModel changeToken = new NoDataChangeDeltaModel();
			if (singletons.GameReferenceConstants.TryGetValue(hardcodeTablesModel.gameCode, out GameReferenceConstants value))
			{
				metadata = DecodeConstantsFromReference(hardcodeTablesModel, singletons.MetadataInfo, metadata, value);
			}
			hardcodeTablesModel.Initialize(metadata);
			hardcodeTablesModel.isCFRU = GetIsCFRU(hardcodeTablesModel);
			if (hardcodeTablesModel.gameCode == "BPEE0" && data.Length > hardcodeTablesModel.EarliestAllowedAnchor && data[451] == 8)
			{
				hardcodeTablesModel.ObserveRunWritten(changeToken, new PointerRun(448));
			}
			string[] source = new string[14]
			{
				"AXVE0", "AXPE0", "BPEE0", "BPRE0", "BPGE0", "AXVE1", "AXPE1", "BPRE1", "BPGE1", "BPRF0",
				"BPRI0", "BPEF0", "BPEI0", "ABCD0"
			};
			foreach (StoredMetadata current in BaseModel.GetDefaultMetadatas(hardcodeTablesModel.gameCode.PadRight(4).Substring(0, 4).ToLower(), hardcodeTablesModel.gameCode.ToLower()))
			{
				hardcodeTablesModel.LoadMetadata(current);
			}
			if (Enumerable.Contains(source, hardcodeTablesModel.gameCode) && singletons.GameReferenceTables.TryGetValue(hardcodeTablesModel.gameCode, out GameReferenceTables value2))
			{
				hardcodeTablesModel.DecodeTablesFromReference(value2);
			}
			hardcodeTablesModel.RepairSmolTypeIcons();
			hardcodeTablesModel.RepairCubeScriptTables();
		});
	}

	/// <summary>
	/// A CUBE that was modified and saved with an older metadata file has no anchors for the tables of the CUBE scripts (see CubeScripts.RepairMissingTables).
	/// They are found by their content, so that the HMA scripts and Goto &gt; Scripts work for that ROM too. Nothing is written to the ROM.
	/// </summary>
	private void RepairCubeScriptTables()
	{
		using (ModelCacheScope.CreateScope(this))
		{
			CubeScripts.RepairMissingTables(this);
		}
	}

	/// <summary>A CUBE opened with a .toml from before round 14g gets the right move category, priority and contest lists (see CubeMoveLabels).</summary>
	private void RepairCubeMoveLabels()
	{
		using (ModelCacheScope.CreateScope(this))
		{
			CubeMoveLabels.Repair(this);
		}
	}

	/// <summary>
	/// The pokeemerald-expansion (CUBE) has no 'graphics.pokemon.type.icons' anchor: its icon sheet (gMoveTypes_Gfx) is smol compressed and directly behind the 96 bytes of type palettes.
	/// If that is what this ROM looks like, give the sheet the same name and a sprite format, so that Goto &gt; Graphics &gt; Pokemon &gt; Type &gt; Icons opens an image that can be edited.
	/// Nothing is written to the ROM and no metadata format is added: older metadata files load the same, the anchor is only saved to the metadata once it is there.
	/// </summary>
	private void RepairSmolTypeIcons()
	{
		try
		{
			NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
			if (GetAddressFromAnchor(noChange, -1, "graphics.pokemon.type.icons") != -134217728)
			{
				return;
			}
			int palettes = GetAddressFromAnchor(noChange, -1, "graphics.pokemon.type.palettes");
			if (palettes == -134217728)
			{
				return;
			}
			int sheet = palettes + 96;
			if (sheet < 0 || sheet + 8 > RawData.Length || sheet % 4 != 0 || !SmolDecoder.TryDecompress(RawData, sheet, out byte[] pixels, out int compressedLength) || pixels.Length % 128 != 0)
			{
				return;
			}
			int tileHeight = pixels.Length / 128;
			if (tileHeight < 1 || tileHeight > 1024)
			{
				return;
			}
			IFormattedRun existing = GetNextRun(sheet);
			if ((existing.Start != sheet && existing.Start < sheet + compressedLength) || (existing.Start == sheet && !(existing is NoInfoRun) && !(existing is LzSpriteRun)))
			{
				return;
			}
			LzSpriteRun run = new LzSpriteRun(new SpriteFormat(4, 4, tileHeight, "graphics.pokemon.type.palettes"), this, sheet, (existing.Start == sheet) ? existing.PointerSources : null);
			if (run.Length == compressedLength)
			{
				if (existing.Start == sheet)
				{
					ClearFormat(noChange, sheet, existing.Length);
				}
				ObserveAnchorWritten(noChange, "graphics.pokemon.type.icons", run);
			}
		}
		catch (Exception)
		{
		}
	}

	[Conditional("DEBUG")]
	private void CheckForEmptyAnchors(int destination, string anchor)
	{
		GetNextRun(destination);
	}

	private void DecodeTablesFromReference(GameReferenceTables tables)
	{
		if (isCFRU && TryGetList("evolutionmethods", out ValidationList evolutionmethods))
		{
			List<string> newList = new List<string>(evolutionmethods);
			newList.Add("Rain Or Fog");
			newList.Add("Move Type");
			newList.Add("Type in Party");
			newList.Add("Map");
			newList.Add("Male");
			newList.Add("Female");
			newList.Add("Level Night");
			newList.Add("Level Day");
			newList.Add("Hold Item Night");
			newList.Add("Hold Item Day");
			newList.Add("Move Name");
			newList.Add("Mon in Party");
			newList.Add("Level Time Range");
			newList.Add("Flag Set");
			newList.Add("3 Critical Hits In One Battle");
			newList.Add("Nature High");
			newList.Add("Nature Low");
			newList.Add("Damage Location");
			newList.Add("Item Location");
			while (newList.Count <= 252)
			{
				newList.Add(null);
			}
			newList.Add("Gigantamax");
			newList.Add("Mega");
			SetList(new NoDataChangeDeltaModel(), "evolutionmethods", newList, null, StoredList.GenerateHash(newList));
		}
		if (isCFRU && TryGetList("moveeffectoptions", out ValidationList moveeffectsoptions))
		{
			List<string> newList2 = new List<string>(moveeffectsoptions);
			newList2[12] = "RaiseSpeed1Primary";
			newList2[14] = "RaiseSpDefese1Primary";
			newList2[15] = "RaiseAccuracy1Primary";
			newList2[21] = "LowerSpAtk1Primary";
			newList2[22] = "LowerSpDef1Primary";
			newList2[25] = "RemoveStatChanges";
			newList2[55] = "RaiseAccuracy2Primary";
			newList2[56] = "RaiseEvasion2Primary";
			newList2[61] = "LowerSpAttack2Primary";
			newList2[63] = "LowerAccuracy2Primary";
			newList2[64] = "LowerEvasion2Primary";
			newList2[74] = "LowerEvasion1HitChance";
			newList2[77] = "Unused4D";
			newList2[78] = "Unused4E";
			newList2[96] = "RaiseSpeed1HitChance";
			newList2[110] = "RaiseSpAtk1HitChance";
			newList2[121] = "Unused79";
			newList2[123] = "Unused7B";
			newList2[125] = "BurnUp";
			newList2[135] = "RaiseDefense2HitChance";
			newList2[150] = "Unused96";
			newList2[169] = "UnusedA9";
			newList2[174] = "BoostNextElectricMoveAndRaiseSpDef";
			newList2[185] = "UnusedB9";
			newList2[196] = "UnusedC4";
			newList2[198] = "RaiseAttack1SpAtk1";
			newList2[199] = "RaiseAttack1Accuracy1";
			newList2[200] = "UnusedC8";
			newList2[202] = "UnusedCA";
			newList2[203] = "UnusedCB";
			newList2[207] = "RaiseAllStatsPrimary";
			newList2[213] = "Stat Swap or Split";
			newList2.AddRange(new string[32]
			{
				null, null, null, null, "Me First", "Eat Berry", "Natural Gift", "Smack Down", "Remove Target Stat Changes", "SleepHitChance",
				null, null, "Set Terrain", "Pledge", "Field Effects", "Fling", "Feint", "Attack Blockers", "Type Changes", "Heal Target",
				"Topsy Turvy Electrify", "Fairy Lock Happy Hour", "Instruct After You Quash", "Sucker Punch", "Ignore Redirection", "Team Effects", "Camouflage", "Flame Burst", "Last Resort Sky Drop", "Damage Set Terrain",
				"Teatime", "RaiseTarget'sAttackSpAtk2"
			});
			for (int k = 0; k < 7; k++)
			{
				newList2.Add(null);
			}
			newList2.AddRange(new string[2] { "Max Move", "Synchronoise" });
			SetList(new NoDataChangeDeltaModel(), "moveeffectoptions", newList2, null, StoredList.GenerateHash(newList2));
		}
		if (isCFRU && TryGetList("holdeffects", out ValidationList holdeffects))
		{
			List<string> newList3 = new List<string>(holdeffects);
			newList3.AddRange(new string[71]
			{
				"UnusedA", "RockyHelmet", "UnusedB", "AssaultVest", "Eviolite", "Plate", "MegaStone", "LifeOrb", "ToxicOrb", "FlameOrb",
				"BlackSludge", "SmoothRock", "DampRock", "HeatRock", "IcyRock", "LightClay", "WideLens", "SafetyGoggles", "WeaknessPolicy", "Drive",
				"Memory", "AdamantOrb", "LustrousOrb", "GriseousOrb", "DestinyKnot", "ExpertBelt", "PrimalOrb", "Gem", "WeaknessBerry", "CustapBerry",
				"LaggingTail", "IronBall", "BindingBand", "UnusedC", "ProtectivePads", "AbsorbBulb", "AirBalloon", "Bigroot", "CellBattery", "EjectButton",
				"FloatStone", "GripClaw", "LuminousMoss", "UnusedD", "Metronome", "MuscleBand", "RedCard", "RingTarget", "ShedShell", "Snowball",
				"StickyBarb", "TerrainExtender", "WiseGlasses", "Seeds", "JabocaRowapBerry", "KeeBerry", "MarangaBerry", "ZoomLens", "AdrenalineOrb", "PowerHerb",
				"MicleBerry", "EnigmaBerry", "TypeBoosters", "ZCrystal", "AbilityCapsule", "EjectPack", "RoomService", "BlunderPolicy", "HeavyDutyBoots", "UtilityUmbrella",
				"ThroatSpray"
			});
			SetList(new NoDataChangeDeltaModel(), "holdeffects", newList3, null, StoredList.GenerateHash(newList3));
		}
		if (isCFRU && TryGetList("effectiveness", out ValidationList _))
		{
			string[] newMultipliers = new string[21]
			{
				"1x", "0x", null, null, null, "0.5x", null, null, null, null,
				null, null, null, null, null, null, null, null, null, null,
				"2x"
			};
			SetList(new NoDataChangeDeltaModel(), "effectiveness", newMultipliers, null, StoredList.GenerateHash(newMultipliers));
		}
		foreach (ReferenceTable table in tables)
		{
			if (!isCFRU || !CfruIgnoreTables.Contains(table.Name))
			{
				using (ModelCacheScope.CreateScope(this))
				{
					string format = table.Format;
					AddTable(table.Address, table.Offset, table.Name, format);
				}
			}
		}
		if (isCFRU)
		{
			SetupCFRUSpecificTablesAndConstants();
		}
	}

	public void SetupCFRUSpecificTablesAndConstants()
	{
		ShowRawIVByteForTrainer = true;
		List<string> balls = new List<string>
		{
			"Master Ball", "Ultra Ball", "Great Ball", "Poke Ball", "Safari Ball", "Net Ball", "Dive Ball", "Nest Ball", "Repeat Ball", "Timer Ball",
			"Luxury Ball", "Premier Ball", "Dusk Ball", "Heal Ball", "Quick Ball", "Cherish Ball", "Park Ball", "Fast Ball", "Level Ball", "Lure Ball",
			"Heavy Ball", "Love Ball", "Friend Ball", "Moon Ball", "Sport Ball", "Beast Ball", "Dream Ball"
		};
		while (balls.Count < 254)
		{
			balls.Add(null);
		}
		balls.Add("Class Based");
		balls.Add("Random");
		SetList(new NoDataChangeDeltaModel(), "trainerballs", balls, null, StoredList.GenerateHash(balls));
		AddTable(21325712, 0, "data.trainers.classes.balls", "[ball.trainerballs]data.trainers.classes.names");
		AddTable(21313576, 0, "data.randomizer.species.banlist", "[species:data.pokemon.names]!FEFE");
		AddTable(21317424, 0, "data.randomizer.ability.banlist", "[ability.data.abilities.names]!FF");
		string[] pss = new string[3] { "Physical", "Special", "Status" };
		SetList(new NoDataChangeDeltaModel(), "movecategory", pss, null, StoredList.GenerateHash(pss));
		List<string> trainerabilities = new List<string> { "Hidden", "Ability1", "Ability2", "RandomNormal", "RandomAny" };
		SetList(new NoDataChangeDeltaModel(), "trainerabilities", trainerabilities, null, StoredList.GenerateHash(trainerabilities));
		AddTable(21325720, 0, "data.trainers.evs", "[nature.data.pokemon.natures.names ivs. hpEv. atkEv. defEv. spdEv. spAtkEv. spDefEv. ball.data.trainers.classes.names ability.trainerabilities]121");
		AddTable(21283088, 0, "data.trainers.classes.music", "[song:songnames]data.trainers.classes.names");
		AddTable(21298324, 0, "data.trainers.sprites.mugshots", "[sprite<`lzs4x8x8|data.trainers.sprites.mugshots`> pal<`lzp4`> size: x:|z y:|z unused:]graphics.trainers.sprites.front-0-1");
		AddTable(23110956, 0, "data.pokedex.kanto", "[mon:data.pokemon.names]152");
		if (21213420 < Count - 4)
		{
			int spriteStart = ReadPointer(21213420);
			AddTableDirect(spriteStart, "graphics.pokemon.moves.category.icons", "`ucs4x3x18|graphics.pokemon.moves.category.palette`");
			AddTableDirect(spriteStart + 1728, "graphics.pokemon.moves.category.palette", "`ucp4`");
		}
		List<string> newList = new List<string>();
		newList.Add("None");
		newList.Add("Reset Stats");
		newList.Add("All Stats Up 1");
		newList.Add("Boost Crits");
		newList.Add("Follow Me");
		newList.Add("Curse");
		newList.Add("Recover Hp");
		newList.Add("Restore Replacement Hp");
		newList.Add("Atk Up 1");
		newList.Add("Def Up 1");
		newList.Add("Spd Up 1");
		newList.Add("Spatk Up 1");
		newList.Add("Spdef Up 1");
		newList.Add("Acc Up 1");
		newList.Add("Evsn Up 1");
		newList.Add("Atk Up 2");
		newList.Add("Def Up 2");
		newList.Add("Spd Up 2");
		newList.Add("Spatk Up 2");
		newList.Add("Spdef Up 2");
		newList.Add("Acc Up 2");
		newList.Add("Evsn Up 2");
		newList.Add("Atk Up 3");
		newList.Add("Def Up 3");
		newList.Add("Spd Up 3");
		newList.Add("Spatk Up 3");
		newList.Add("Spdef Up 3");
		newList.Add("Acc Up 3");
		newList.Add("Evsn Up 3");
		SetList(new NoDataChangeDeltaModel(), "zeffects", newList, null, StoredList.GenerateHash(newList));
	}

	public static StoredMetadata DecodeConstantsFromReference(IReadOnlyList<byte> model, IMetadataInfo info, StoredMetadata metadata, GameReferenceConstants constants)
	{
		if (metadata == null)
		{
			return metadata;
		}
		List<StoredMatchedWord> words = metadata.MatchedWords.ToList();
		Dictionary<string, IList<StoredMatchedWord>> constantSet = new Dictionary<string, IList<StoredMatchedWord>>();
		foreach (StoredMatchedWord constant in constants.SelectMany((ReferenceConstant c) => c.ToStoredMatchedWords()))
		{
			if (!constantSet.ContainsKey(constant.Name))
			{
				constantSet[constant.Name] = new List<StoredMatchedWord>();
			}
			constantSet[constant.Name].Add(constant);
		}
		foreach (IList<StoredMatchedWord> constant2 in constantSet.Values)
		{
			if (!constant2.Any((StoredMatchedWord c) => c.Address + c.Length > model.Count))
			{
				List<int> virtualValues = constant2.Select((StoredMatchedWord c) => (model.ReadMultiByteValue(c.Address, c.Length) - c.AddOffset) / c.MultOffset).ToList();
				if (virtualValues.All((int vv) => vv == virtualValues[0]))
				{
					words.AddRange(constant2);
				}
			}
		}
		return new StoredMetadata(metadata.NamedAnchors, metadata.UnmappedPointers, words, metadata.OffsetPointers, metadata.Lists, metadata.UnmappedConstants, metadata.GotoShortcuts, metadata.TableGroups, info, new StoredMetadataFields
		{
			FreeSpaceSearch = metadata.FreeSpaceSearch,
			FreeSpaceBuffer = metadata.FreeSpaceBuffer,
			NextExportID = metadata.NextExportID,
			ShowRawIVByteForTrainer = metadata.ShowRawIVByteForTrainer,
			MetadataLayout = metadata.MetadataLayout
		});
	}

	/// <summary>
	/// Find a table given a pointer to that table
	/// The pointer at the source may not point directly to the table: it may point to an offset from the start of the table.
	/// </summary>
	private void AddTable(int source, int offset, string name, string format)
	{
		NoDataChangeDeltaModel noChangeDelta = new NoDataChangeDeltaModel();
		format = AdjustFormatForCFRU(name, format, ref source);
		if (source < 0 || source > RawData.Length)
		{
			return;
		}
		int destination = ReadPointer(source) - offset;
		if (destination < 0 || destination > RawData.Length)
		{
			return;
		}
		IFormattedRun interruptingSourceRun = GetNextRun(source);
		if (interruptingSourceRun.Start < source && interruptingSourceRun.Start + interruptingSourceRun.Length > source)
		{
			if (!(interruptingSourceRun is ITableRun tableRun))
			{
				return;
			}
			ArrayOffset tableOffset = tableRun.ConvertByteOffsetToArrayOffset(source);
			if (tableOffset.SegmentOffset != 0)
			{
				LoadingMessages.Add($"Failed to add table {name}: it conflicted with an existing table found at {tableRun.Start.ToAddress()}.");
				return;
			}
			if (tableRun.ElementContent[tableOffset.SegmentIndex].Type != ElementContentType.Pointer)
			{
				LoadingMessages.Add($"Failed to add table {name} at {destination.ToAddress()}: data in the table didn't match pointers in the file.");
				return;
			}
		}
		IFormattedRun interruptingRun = GetNextRun(destination);
		if (interruptingRun.Start < destination)
		{
			ArrayRun array = interruptingRun as ArrayRun;
			if (array != null)
			{
				int desiredChange = (destination - array.Start) / array.ElementLength - array.ElementCount;
				while (!string.IsNullOrEmpty(array.LengthFromAnchor) && GetNextRun(GetAddressFromAnchor(noChangeDelta, -1, array.LengthFromAnchor)) is ArrayRun nextArray)
				{
					array = nextArray;
				}
				if (array.ElementCount + desiredChange <= 0)
				{
					LoadingMessages.Add($"When trying to add table {name}, had to clear existing format from {array.Start.ToAddress()} to {(array.Start + array.Length).ToAddress()} because a formatting conflict was found.");
					ClearFormat(noChangeDelta, array.Start, array.Length);
				}
				else
				{
					string arrayName = GetAnchorFromAddress(-1, array.Start);
					array = array.Append(noChangeDelta, desiredChange);
					ObserveAnchorWritten(noChangeDelta, arrayName, array);
				}
			}
		}
		AddTableDirect(destination, name, format, offset == 0);
		if (offset != 0)
		{
			ObserveRunWritten(noChangeDelta, new OffsetPointerRun(source, offset));
		}
	}

	/// <summary>
	/// Find a table given an address for that table
	/// </summary>
	private void AddTableDirect(int destination, string name, string format, bool validatePointerFound = false)
	{
		NoDataChangeDeltaModel noChangeDelta = new NoDataChangeDeltaModel();
		using (ModelCacheScope.CreateScope(this))
		{
			ErrorInfo errorInfo = PokemonModel.ApplyAnchor(this, noChangeDelta, destination, "^" + name + format, allowAnchorOverwrite: true);
			validatePointerFound &= !errorInfo.HasError;
		}
	}

	public static bool GetIsCFRU(IDataModel model)
	{
		if (model.GetGameCode() != "BPRE0")
		{
			return false;
		}
		if (model.RawData.Length < 1309)
		{
			return false;
		}
		for (int i = 0; i < 5; i++)
		{
			if (model.ReadMultiByteValue(1306 + i * 2, 2) != 18112)
			{
				return false;
			}
		}
		return true;
	}

	private string AdjustFormatForCFRU(string name, string format, ref int source)
	{
		if (!isCFRU)
		{
			return format;
		}
		if (name == "data.pokemon.type.names")
		{
			format = format.Split("]")[0] + "]24";
		}
		if (name == "graphics.pokemon.type.icons")
		{
			format = format.Replace("ucs4x16x16", "ucs4x16x18");
		}
		if (format.EndsWith("data.pokemon.names+28"))
		{
			format = format.Substring(0, format.Length - 3);
		}
		if (format.EndsWith("data.pokemon.names+1"))
		{
			format = format.Substring(0, format.Length - 2);
		}
		if (name == "data.pokemon.stats")
		{
			format = format.Replace("padding:", "hiddenAbility.data.abilities.names padding.");
		}
		if (name == "data.items.stats")
		{
			format = format.Replace("data.items.count", string.Empty);
		}
		if (name == "data.pokemon.moves.names")
		{
			format += "896";
		}
		if (name == "data.pokemon.moves.stats.battle")
		{
			format = format.Replace("unused. unused:", "zMovePower. category.movecategory zMoveEffect.zeffects");
		}
		if (name == "data.pokemon.moves.levelup")
		{
			return "[movesFromLevel<[move:data.pokemon.moves.names level.]!0000FF>]data.pokemon.names";
		}
		if (name == "data.pokemon.moves.tutors")
		{
			format = format.Replace("]15", "]128");
		}
		if (name == "data.pokemon.moves.tms")
		{
			format = format.Replace("]58", "]128");
		}
		if (name == "graphics.pokemon.type.map")
		{
			format = format.Replace("data.pokemon.type.names+1+5", "data.pokemon.type.names+1+2");
		}
		if (name == "graphics.overworld.sprites")
		{
			format = format.Replace("graphics.overworld.tablelength", "240");
		}
		if (name == "data.pokemon.evolutions")
		{
			string vars = "|".Join(new string[9] { "6=data.items.stats", "7=data.items.stats", "17=data.pokemon.type.names", "18=data.pokemon.type.names", "24=data.items.stats", "25=data.items.stats", "26=data.pokemon.moves.names", "27=data.pokemon.names", "254=data.items.stats" });
			string methods = " ".Join("0123456789ABCDEF".Select((char i) => $"method{i}:evolutionmethods arg{i}:|s=method{i}({vars}) species{i}:{"data.pokemon.names"} value{i}:"));
			return "[" + methods + "]data.pokemon.names";
		}
		if (name == "data.maps.roaming.sets")
		{
			source = 21531056;
		}
		if (name == "data.items.effects")
		{
			format = format.Replace("-199", string.Empty);
		}
		if (name == "data.pokemon.type.chart")
		{
			source = 21347188;
			format = "Norm Fight Fly Poison Grd Rock Bug Ghost Steel arg9 Fire Water Grass Elec Psych Ice Drag Dark arg18 arg19 arg20 arg21 arg22 Fairy";
			format = " ".Join(from type in format.Split(' ')
				select type + ".effectiveness");
			format = "[" + format + "]data.pokemon.type.names";
		}
		return format;
	}
}
