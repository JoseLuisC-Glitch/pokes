using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Factory;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class EventTemplate : ViewModelCore, IDataInvestigator
{
	private readonly Random rnd = new Random();

	private readonly IDataModel model;

	private readonly ScriptParser parser;

	private readonly Task initializationWorkload;

	private ISet<int> usedFlags;

	private ISet<int> usedTrainerFlags;

	private ISet<int> usedVariables;

	private IReadOnlyDictionary<int, TrainerPreference> trainerPreferences;

	private IReadOnlyDictionary<int, int> minLevel;

	private TemplateType selectedTemplate;

	private bool useExistingTrainer;

	private int trainerGraphics;

	private int maxPokedex = 25;

	private int maxLevel = 9;

	private int preferredType = 6;

	private bool useNationalDex;

	private const int Mon_Species = 20;

	private const int Mon_Level = 26;

	private const int Mon_Ball = 27;

	private const int Mon_NatureGenderShiny = 29;

	private const int Mon_DynamaxLevel = 31;

	private const byte Mon_DefaultBall = 28;

	private const byte Mon_AnyGender = 96;

	private const byte Mon_DefaultDynamaxLevel = 10;

	private const int ExpansionTrainerBattleLength = 41;

	private static readonly ConditionalWeakTable<IEventViewModel, int[]> trainerBattleCache = new ConditionalWeakTable<IEventViewModel, int[]>();

	private int itemID = 20;

	/// <summary>The room that the tutor script looks for in the free space: more than the script needs in any game (see the tests).</summary>
	public const int TutorScriptSpace = 140;

	/// <summary>
	/// What the tutor asks. [buffer1] (\\02, written as an escape like the trade messages do, so that it does not depend on the text macros of the ROM)
	/// is the name of the tutor's move: the script puts it there (bufferattack) before it asks.
	/// It stays on one line with the move names of the vanilla games (13 letters at most); the longest names that a tutor can teach in the expansion
	/// (16 letters, like "Stomping Tantrum") fill the box exactly, as seen in the emulator. Z-moves and G-Max moves are longer, but nobody teaches those.
	/// </summary>
	public const string TutorInfoText = "Want to learn the move \\\\02?";

	public const string TradeInfoText = "Want to trade your \\\\02\\nfor my \\\\03?";

	public const string TradeThanksText = "Thank you!";

	public const string TradeSuccessText = "How is my old \\\\03?\\pnYour old \\\\02 is doing great!";

	public const string TradeFailText = "That's too bad.";

	public const string TradeWrongSpeciesText = "\\.This is no \\\\02.\\pnIf you get one, please trade it\\nfor my \\\\03!";

	private static readonly string[] LegendaryBattleSpecialNames = new string[2] { "BattleSetup_StartLegendaryBattle", "StartLegendaryBattle" };

	private const string HideObjectsFlagName = "FLAG_SYS_CTRL_OBJ_DELETE";

	private int hmObjectIndex;

	private ISet<int> UsedFlags
	{
		get
		{
			initializationWorkload.Wait();
			return usedFlags;
		}
	}

	private ISet<int> UsedTrainerFlags
	{
		get
		{
			initializationWorkload.Wait();
			return usedTrainerFlags;
		}
	}

	private ISet<int> UsedVariables
	{
		get
		{
			initializationWorkload.Wait();
			return usedVariables;
		}
	}

	private IReadOnlyDictionary<int, TrainerPreference> TrainerPreferences
	{
		get
		{
			if (trainerPreferences == null)
			{
				trainerPreferences = Flags.GetTrainerPreference(model, parser);
			}
			return trainerPreferences;
		}
	}

	private IReadOnlyDictionary<int, int> MinLevel
	{
		get
		{
			if (minLevel == null)
			{
				minLevel = Flags.GetMinimumLevelForPokemon(model);
			}
			return minLevel;
		}
	}

	public IPixelViewModel ObjectTemplateImage { get; private set; }

	public IReadOnlyList<IPixelViewModel> OverworldGraphics { get; private set; }

	public TemplateType SelectedTemplate
	{
		get
		{
			return selectedTemplate;
		}
		set
		{
			SetEnum(ref selectedTemplate, value, UpdateObjectTemplateImage, "SelectedTemplate");
			if (selectedTemplate == TemplateType.HMObject)
			{
				UpdateSpriteFromHMObject();
			}
		}
	}

	public ObservableCollection<TemplateType> AvailableTemplateTypes { get; } = new ObservableCollection<TemplateType>();

	public ObservableCollection<VisualComboOption> GraphicsOptions { get; } = new ObservableCollection<VisualComboOption>();

	public ObservableCollection<string> TypeOptions { get; } = new ObservableCollection<string>();

	public bool UseExistingTrainer
	{
		get
		{
			return useExistingTrainer;
		}
		set
		{
			Set(ref useExistingTrainer, value, (bool old) =>
			{
				UseSelectedTrainerSprite();
			}, "UseExistingTrainer");
		}
	}

	public FilteringComboOptions TrainerOptions { get; } = new FilteringComboOptions();

	public int TrainerGraphics
	{
		get
		{
			return trainerGraphics;
		}
		set
		{
			Set(ref trainerGraphics, value, (int old) =>
			{
				UpdateTrainerSprite();
				UpdateObjectTemplateImage();
			}, "TrainerGraphics");
		}
	}

	/// <summary>The index in the trainer table of the trainer that is selected in the "existing trainer" list, or -1.</summary>
	private int SelectedExistingTrainer
	{
		get
		{
			int index = TrainerOptions.SelectedIndex;
			ObservableCollection<ComboOption> options = TrainerOptions.FilteredOptions;
			if (index < 0 || index >= options.Count)
			{
				return -1;
			}
			return options[index].Index;
		}
	}

	public int MaxPokedex
	{
		get
		{
			return maxPokedex;
		}
		set
		{
			Set(ref maxPokedex, value, "MaxPokedex");
		}
	}

	public int MaxLevel
	{
		get
		{
			return maxLevel;
		}
		set
		{
			Set(ref maxLevel, value, "MaxLevel");
		}
	}

	public int PreferredType
	{
		get
		{
			return preferredType;
		}
		set
		{
			Set(ref preferredType, value, "PreferredType");
		}
	}

	public bool UseNationalDex
	{
		get
		{
			return useNationalDex;
		}
		set
		{
			Set(ref useNationalDex, value, "UseNationalDex");
		}
	}

	public IPixelViewModel TrainerSprite { get; private set; }

	public ObservableCollection<string> ItemOptions { get; } = new ObservableCollection<string>();

	public int ItemID
	{
		get
		{
			return itemID;
		}
		set
		{
			Set(ref itemID, value, "ItemID");
		}
	}

	private int ItemGraphics
	{
		get
		{
			if (!model.IsFRLG())
			{
				return 59;
			}
			return 92;
		}
	}

	private int ClerkGraphics
	{
		get
		{
			if (!model.IsFRLG())
			{
				return 83;
			}
			return 68;
		}
	}

	/// <summary>All the messages of the trade template, in the order the trade script shows them: offer, thanks, after the trade, cancel, wrong Pokémon.</summary>
	public static IReadOnlyList<string> TradeTexts { get; } = new string[5] { "Want to trade your \\\\02\\nfor my \\\\03?", "Thank you!", "How is my old \\\\03?\\pnYour old \\\\02 is doing great!", "That's too bad.", "\\.This is no \\\\02.\\pnIf you get one, please trade it\\nfor my \\\\03!" };

	public ObservableCollection<string> HMObjectOptions { get; } = new ObservableCollection<string>();

	public int HMObjectIndex
	{
		get
		{
			return hmObjectIndex;
		}
		set
		{
			Set(ref hmObjectIndex, value, "HMObjectIndex");
			UpdateSpriteFromHMObject();
		}
	}

	public void UseTrainerFlag(int flag)
	{
		UsedTrainerFlags.Add(flag);
	}

	public bool IsTrainerFlagInUse(int flag)
	{
		return UsedTrainerFlags.Contains(flag);
	}

	public EventTemplate(IWorkDispatcher dispatcher, IDataModel model, ScriptParser parser, IReadOnlyList<IPixelViewModel> owGraphics)
	{
		EventTemplate eventTemplate = this;
		IDataModel dataModel = model;
		ScriptParser scriptParser = parser;
		this.model = dataModel;
		this.parser = scriptParser;
		RefreshLists(owGraphics);
		if (model.IsFRLG())
		{
			UseNationalDex = true;
		}
		HMObjectOptions.Add("Cut Tree");
		HMObjectOptions.Add("Smash Rock");
		HMObjectOptions.Add("Strength Boulder");
		TrainerOptions.Bind("SelectedIndex", (FilteringComboOptions options, PropertyChangedEventArgs args) =>
		{
			if (eventTemplate.useExistingTrainer)
			{
				eventTemplate.UseSelectedTrainerSprite();
			}
		});
		initializationWorkload = dispatcher.RunBackgroundWork(() =>
		{
			try
			{
				Flags.ScriptUsage scriptUsage = Flags.GetScriptUsage(model, parser);
				eventTemplate.usedFlags = scriptUsage.ItemFlags;
				eventTemplate.usedTrainerFlags = scriptUsage.TrainerFlags;
				eventTemplate.usedVariables = scriptUsage.Variables;
			}
			catch (Exception)
			{
				if (eventTemplate.usedFlags == null)
				{
					eventTemplate.usedFlags = new HashSet<int>();
				}
				if (eventTemplate.usedTrainerFlags == null)
				{
					eventTemplate.usedTrainerFlags = new HashSet<int>();
				}
				if (eventTemplate.usedVariables == null)
				{
					eventTemplate.usedVariables = new HashSet<int>();
				}
			}
		});
	}

	public void RefreshLists(IReadOnlyList<IPixelViewModel> owGraphics)
	{
		OverworldGraphics = owGraphics;
		AvailableTemplateTypes.Clear();
		AvailableTemplateTypes.Add(TemplateType.None);
		AvailableTemplateTypes.Add(TemplateType.Npc);
		AvailableTemplateTypes.Add(TemplateType.Item);
		AvailableTemplateTypes.Add(TemplateType.Trainer);
		AvailableTemplateTypes.Add(TemplateType.Mart);
		AvailableTemplateTypes.Add(TemplateType.Trade);
		if (model.IsFRLG() || model.IsEmerald())
		{
			AvailableTemplateTypes.Add(TemplateType.Tutor);
		}
		AvailableTemplateTypes.Add(TemplateType.Legendary);
		AvailableTemplateTypes.Add(TemplateType.HMObject);
		GraphicsOptions.Clear();
		for (int i = 0; i < owGraphics.Count; i++)
		{
			GraphicsOptions.Add(VisualComboOption.CreateFromSprite(i.ToString(), owGraphics[i].PixelData, owGraphics[i].PixelWidth, i, 2.0, displayIndex: true));
		}
		TypeOptions.Clear();
		ModelTable types = model.GetTableModel("data.pokemon.type.names");
		if (types != null)
		{
			foreach (ModelArrayElement type in types)
			{
				TypeOptions.Add(type.GetStringValue("name"));
			}
		}
		ItemOptions.Clear();
		ModelTable items = model.GetTableModel("data.items.stats");
		if (items != null)
		{
			foreach (ModelArrayElement item in items)
			{
				ItemOptions.Add(item.GetStringValue("name"));
			}
		}
		List<ComboOption> trainerOptions = new List<ComboOption>();
		ModelTable trainers = model.GetTableModel("data.trainers.stats");
		ModelTable trainerClasses = model.GetTableModel("data.trainers.classes.names");
		if (trainers != null && trainerClasses != null)
		{
			IReadOnlyList<string> options = model.GetOptions("data.trainers.classes.names");
			for (int j = 0; j < trainers.Count; j++)
			{
				trainerOptions.Add(ObjectEventViewModel.CreateOption(options, j, trainers[j].TryGetValue("class", out var trainerClass) ? trainerClass : trainers[j].GetValue(1), trainers[j].GetStringValue("name")));
			}
		}
		TrainerOptions.Update(trainerOptions, TrainerOptions.SelectedIndex);
		UpdateObjectTemplateImage();
	}

	/// <summary>Hand out a flag nothing else uses (see Flags.NextFreeFlag).</summary>
	public int FindNextUnusedFlag()
	{
		int flag = Flags.NextFreeFlag(model, UsedFlags);
		UsedFlags.Add(flag);
		return flag;
	}

	public int FindNextUnusedVariable()
	{
		int variable = Flags.NextFreeVariable(model, UsedVariables);
		UsedVariables.Add(variable);
		return variable;
	}

	public void ApplyTemplate(ObjectEventViewModel objectEventModel, ModelDelta token)
	{
		if (selectedTemplate == TemplateType.Trainer)
		{
			CreateTrainer(objectEventModel, token);
		}
		if (selectedTemplate == TemplateType.Npc)
		{
			CreateNPC(objectEventModel, token);
		}
		if (selectedTemplate == TemplateType.Item)
		{
			CreateItem(objectEventModel, token);
		}
		if (selectedTemplate == TemplateType.Mart)
		{
			CreateMart(objectEventModel, token);
		}
		if (selectedTemplate == TemplateType.Tutor)
		{
			CreateTutor(objectEventModel, token);
		}
		if (selectedTemplate == TemplateType.Trade)
		{
			CreateTrade(objectEventModel, token);
		}
		if (selectedTemplate == TemplateType.Legendary)
		{
			CreateLegendary(objectEventModel, token);
		}
		if (selectedTemplate == TemplateType.HMObject)
		{
			CreateHMObject(objectEventModel, token);
		}
	}

	/// <summary>
	/// A new trainer gets the picture that goes with the overworld sprite (see TrainerPreferences).
	/// An existing trainer keeps its own picture, whatever overworld sprite is selected.
	/// </summary>
	private void UpdateTrainerSprite()
	{
		int picture = -1;
		if (useExistingTrainer)
		{
			ModelTable trainers = model.GetTableModel("data.trainers.stats");
			if (trainers != null)
			{
				int trainer = SelectedExistingTrainer;
				if (trainer >= 0 && trainer < trainers.Count)
				{
					picture = trainers[trainer].GetValue("sprite");
				}
			}
		}
		if (picture < 0)
		{
			if (!TrainerPreferences.TryGetValue(trainerGraphics, out TrainerPreference pref))
			{
				pref = new TrainerPreference(0, 0, 0);
			}
			picture = pref.Sprite;
		}
		int spriteAddress = GetTrainerSpriteAddress(model, picture);
		ISpriteRun spriteRun = ((spriteAddress >= 0 && spriteAddress < model.Count) ? (model.GetNextRun(spriteAddress) as ISpriteRun) : null);
		TrainerSprite = ((spriteRun == null) ? null : ReadonlyPixelViewModel.Create(model, spriteRun, useTransparency: true));
		NotifyPropertyChanged("TrainerSprite");
	}

	/// <summary>
	/// When an existing trainer is selected, the event should look like that trainer:
	/// select the overworld sprite that goes with the trainer's picture. If there is none, leave the selection alone.
	/// </summary>
	private void UseSelectedTrainerSprite()
	{
		if (useExistingTrainer)
		{
			ModelTable trainers = model.GetTableModel("data.trainers.stats");
			if (trainers != null)
			{
				int trainer = SelectedExistingTrainer;
				if (trainer >= 0 && trainer < trainers.Count)
				{
					int overworld = FindOverworldSprite(trainers[trainer].GetValue("sprite"));
					if (overworld >= 0 && overworld < GraphicsOptions.Count)
					{
						TrainerGraphics = overworld;
					}
				}
			}
		}
		UpdateTrainerSprite();
	}

	/// <summary>The overworld sprite for a trainer picture, or -1 if there isn't one.</summary>
	public int FindOverworldSprite(int trainerPicture)
	{
		IReadOnlyList<string> pictureNames = model.GetOptions("graphics.trainers.sprites.front");
		if (!TrainerOverworldMatcher.HasNames(pictureNames))
		{
			pictureNames = model.GetOptions("data.trainers.sprites");
		}
		IReadOnlyList<string> overworldNames = model.GetOptions("graphics.overworld.sprites");
		if (TrainerOverworldMatcher.HasNames(pictureNames) && TrainerOverworldMatcher.HasNames(overworldNames))
		{
			if (trainerPicture < 0 || trainerPicture >= pictureNames.Count)
			{
				return -1;
			}
			return TrainerOverworldMatcher.Find(pictureNames[trainerPicture], overworldNames);
		}
		foreach (int key in TrainerPreferences.Keys)
		{
			if (TrainerPreferences[key].Sprite == trainerPicture)
			{
				return key;
			}
		}
		return -1;
	}

	/// <summary>True when the trainer template has everything it needs: the pokedex tables (vanilla) or the species stats (expansion).</summary>
	public bool CanCreateTrainer(out string reason)
	{
		reason = null;
		if (UseExistingTrainer)
		{
			return true;
		}
		if (Flags.IsUnifiedTrainerBattle(model))
		{
			if (model.GetTable("data.pokemon.stats") == null)
			{
				reason = "Cannot create trainer without the species table data.pokemon.stats.";
			}
			return reason == null;
		}
		string dexName = (UseNationalDex ? "data.pokedex.national" : "data.pokedex.regional");
		if (model.GetTable(dexName) == null)
		{
			reason = "Cannot create trainer without pokedex table " + dexName + ".";
		}
		return reason == null;
	}

	public void CreateTrainer(ObjectEventViewModel objectEventModel, ModelDelta token)
	{
		bool expansion = Flags.IsUnifiedTrainerBattle(model);
		ModelTable trainers = model.GetTableModel("data.trainers.stats", () => token);
		int trainerFlag = 1;
		if (UseExistingTrainer)
		{
			trainerFlag = TrainerOptions.SelectedIndex;
			UsedTrainerFlags.Add(trainerFlag);
		}
		else
		{
			int teamSize = rnd.Next(3) + 1;
			List<int> availablePokemon = (expansion ? GetExpansionPokemonPool() : GetVanillaPokemonPool(token));
			for (; UsedTrainerFlags.Contains(trainerFlag); trainerFlag++)
			{
			}
			if (trainerFlag >= trainers.Count)
			{
				throw new InvalidOperationException("Every trainer in the trainer table is already in use.");
			}
			usedTrainerFlags.Add(trainerFlag);
			ModelArrayElement trainer = trainers[trainerFlag];
			if (!TrainerPreferences.TryGetValue(trainerGraphics, out TrainerPreference pref))
			{
				pref = new TrainerPreference(0, 0, 0);
			}
			if (expansion)
			{
				int teamStart = WriteExpansionTeam(token, teamSize, availablePokemon);
				WriteExpansionTrainer(token, trainer, trainerFlag, pref, teamSize, teamStart);
			}
			else
			{
				int teamStart2 = WriteVanillaTeam(token, teamSize, availablePokemon);
				trainer.SetValue("structType", 0);
				trainer.SetStringValue("name", "NAME ME");
				trainer.SetValue("item1", 0);
				trainer.SetValue("item2", 0);
				trainer.SetValue("item3", 0);
				trainer.SetValue("item4", 0);
				trainer.SetValue("doubleBattle", 0);
				trainer.SetValue("ai", 0);
				trainer.SetValue("pokemonCount", teamSize);
				trainer.SetAddress("pokemon", teamStart2);
				trainer.SetValue("class", pref.TrainerClass);
				trainer.SetValue("introMusicAndGender", pref.MusicAndGender);
				trainer.SetValue("sprite", pref.Sprite);
			}
		}
		int before = WriteText(token, "Let's battle!");
		int win = WriteText(token, "You Win!");
		int after = WriteText(token, "Post-battle chat!");
		int scriptStart;
		if (expansion)
		{
			scriptStart = WriteExpansionTrainerScript(token, trainerFlag, before, win, after);
		}
		else
		{
			scriptStart = model.FindFreeSpace(model.FreeSpaceStart, 24);
			token.ChangeData(model, scriptStart, "5C 00 00 00 00 00 00 00 00 00 00 00 00 00 0F 00 00 00 00 00 09 06 02 00".ToByteArray());
			model.WriteMultiByteValue(scriptStart + 2, 2, token, trainerFlag);
			model.WritePointer(token, scriptStart + 6, before);
			model.WritePointer(token, scriptStart + 10, win);
			model.WritePointer(token, scriptStart + 16, after);
			model.ObserveRunWritten(token, new PointerRun(scriptStart + 6));
			model.ObserveRunWritten(token, new PointerRun(scriptStart + 10));
			model.ObserveRunWritten(token, new PointerRun(scriptStart + 16));
			PCSRunContentStrategy pCSRunContentStrategy = new PCSRunContentStrategy();
			pCSRunContentStrategy.TryAddFormatAtDestination(model, token, scriptStart + 6, before, null, null, 0);
			pCSRunContentStrategy.TryAddFormatAtDestination(model, token, scriptStart + 10, win, null, null, 0);
			pCSRunContentStrategy.TryAddFormatAtDestination(model, token, scriptStart + 16, after, null, null, 0);
		}
		objectEventModel.Graphics = trainerGraphics;
		objectEventModel.Elevation = FindPreferredTrainerElevation(model, trainerGraphics);
		objectEventModel.MoveType = (new int[4] { 7, 8, 9, 10 })[rnd.Next(4)];
		int rangeX = (objectEventModel.RangeY = 1);
		objectEventModel.RangeX = rangeX;
		objectEventModel.TrainerType = 1;
		objectEventModel.TrainerRangeOrBerryID = 5;
		objectEventModel.ScriptAddress = scriptStart;
		objectEventModel.Flag = 0;
		objectEventModel.RefreshTrainerOptions();
		model.ObserveRunWritten(token, new XSERun(scriptStart, SortedSpan.One(objectEventModel.Start + 16)));
	}

	private List<int> GetVanillaPokemonPool(ModelDelta token)
	{
		List<int> availablePokemon = new List<int>();
		string dexName = "data.pokedex.regional";
		if (useNationalDex)
		{
			dexName = "data.pokedex.national";
		}
		ModelTable pokedex = model.GetTableModel(dexName, () => token);
		ModelTable pokestats = model.GetTableModel("data.pokemon.stats", () => token);
		for (int i = 1; i < pokedex.Count; i++)
		{
			if (pokedex[i - 1].GetValue(0) > maxPokedex)
			{
				continue;
			}
			IReadOnlyDictionary<int, int> minLevels = MinLevel;
			if (minLevels != null && minLevels.TryGetValue(i, out var level) && level > maxLevel)
			{
				continue;
			}
			availablePokemon.Add(i);
			if (pokestats != null && (pokestats[i].GetValue("type1") == preferredType || pokestats[i].GetValue("type2") == preferredType))
			{
				for (int j = 0; j < 100; j++)
				{
					availablePokemon.Add(i);
				}
			}
		}
		if (availablePokemon.Count == 0)
		{
			availablePokemon.Add(1);
		}
		return availablePokemon;
	}

	private int WriteVanillaTeam(ModelDelta token, int teamSize, IReadOnlyList<int> availablePokemon)
	{
		int teamStart = model.FindFreeSpace(model.FreeSpaceStart, 8 * teamSize);
		for (int i = 0; i < teamSize; i++)
		{
			int pokemon = availablePokemon[rnd.Next(availablePokemon.Count)];
			int level = maxLevel;
			while (level > maxLevel - 5 && rnd.Next(2) == 1)
			{
				level--;
			}
			model.WriteMultiByteValue(teamStart + i * 8, 2, token, 0);
			model.WriteMultiByteValue(teamStart + i * 8 + 2, 2, token, level);
			model.WriteMultiByteValue(teamStart + i * 8 + 4, 2, token, pokemon);
			model.WriteMultiByteValue(teamStart + i * 8 + 6, 2, token, 0);
		}
		return teamStart;
	}

	private List<int> GetExpansionPokemonPool()
	{
		ModelTable stats = model.GetTableModel("data.pokemon.stats");
		List<int> available = new List<int>();
		if (stats == null)
		{
			return new List<int> { 1 };
		}
		int[] hoenn = ExpansionDex.ReadRegional(model);
		Dictionary<int, List<int>> byNational = ExpansionDex.SpeciesByNational(model);
		IEnumerable<int> candidates;
		if (!useNationalDex && hoenn.Length != 0)
		{
			candidates = from national in hoenn.Take(maxPokedex)
				select ExpansionDex.SpeciesForNational(byNational, national);
		}
		else
		{
			candidates = ((byNational.Count <= 0) ? Enumerable.Range(1, Math.Min(maxPokedex, stats.Count - 1)) : (from national in Enumerable.Range(1, Math.Max(0, Math.Min(maxPokedex, byNational.Keys.Max())))
				select ExpansionDex.SpeciesForNational(byNational, national)));
		}
		int maxTotal = Math.Min(780, 300 + 5 * maxLevel);
		foreach (int species in candidates)
		{
			if (species <= 0 || species >= stats.Count)
			{
				continue;
			}
			ModelArrayElement entry = stats[species];
			int total = 0;
			string[] array = new string[6] { "hp", "attack", "def", "speed", "spatk", "spdef" };
			foreach (string stat in array)
			{
				if (entry.TryGetValue(stat, out var value))
				{
					total += value;
				}
			}
			if (total > maxTotal)
			{
				continue;
			}
			available.Add(species);
			if (entry.GetValue("type1") == preferredType || entry.GetValue("type2") == preferredType)
			{
				for (int j = 0; j < 100; j++)
				{
					available.Add(species);
				}
			}
		}
		if (available.Count == 0)
		{
			available.Add(1);
		}
		return available;
	}

	private int WriteExpansionTeam(ModelDelta token, int teamSize, IReadOnlyList<int> availablePokemon)
	{
		int teamStart = model.FindFreeSpace(model.FreeSpaceStart, 36 * teamSize);
		byte[] team = new byte[36 * teamSize];
		for (int i = 0; i < teamSize; i++)
		{
			int pokemon = availablePokemon[rnd.Next(availablePokemon.Count)];
			int level = maxLevel;
			while (level > maxLevel - 5 && level > 1 && rnd.Next(2) == 1)
			{
				level--;
			}
			int offset = i * 36;
			team[offset + 20] = (byte)pokemon;
			team[offset + 20 + 1] = (byte)(pokemon >> 8);
			team[offset + 26] = (byte)level;
			team[offset + 27] = 28;
			team[offset + 29] = 96;
			team[offset + 31] = 10;
		}
		token.ChangeData(model, teamStart, team);
		return teamStart;
	}

	private void WriteExpansionTrainer(ModelDelta token, ModelArrayElement trainer, int trainerIndex, TrainerPreference pref, int teamSize, int teamStart)
	{
		ClearPointerFields(trainer);
		for (int i = 0; i < trainer.Length; i++)
		{
			token.ChangeData(model, trainer.Start + i, 0);
		}
		trainer.SetStringValue("name", "Name Me");
		trainer.SetValue("class", pref.TrainerClass);
		trainer.SetValue("introMusicAndGender", pref.MusicAndGender);
		trainer.SetValue("sprite", pref.Sprite);
		trainer.SetValue("pokemonCount", teamSize);
		trainer.SetAddress("pokemon", teamStart);
		string[] array = new string[2] { "data.trainers.stats.easy", "data.trainers.stats.hard" };
		foreach (string other in array)
		{
			ITableRun table = model.GetTable(other);
			if (table == null || table.ElementLength != trainer.Length || trainerIndex >= table.ElementCount)
			{
				continue;
			}
			int start = table.Start + table.ElementLength * trainerIndex;
			ClearPointerFields(new ModelArrayElement(model, table.Start, trainerIndex, () => token, table));
			for (int i2 = 0; i2 < trainer.Length; i2++)
			{
				token.ChangeData(model, start + i2, model[trainer.Start + i2]);
			}
			if (trainer.Table.ElementContent.Any((ArrayRunElementSegment segment) => segment.Name == "pokemon" && segment.Type == ElementContentType.Pointer))
			{
				new ModelArrayElement(model, table.Start, trainerIndex, () => token, table).SetAddress("pokemon", teamStart);
			}
		}
	}

	/// <summary>
	/// Overwriting a record byte by byte leaves the model thinking the old destinations of its pointers are still pointed to by it.
	/// Pointing the fields at nothing first lets the model forget them.
	/// </summary>
	private void ClearPointerFields(ModelArrayElement element)
	{
		foreach (ArrayRunElementSegment segment in element.Table.ElementContent)
		{
			if (segment.Type == ElementContentType.Pointer)
			{
				element.SetAddress(segment.Name, -134217728, writeDestinationFormat: false);
			}
		}
	}

	/// <summary>
	/// trainerbattle (unified, 41 bytes) followed by the post-battle message:
	/// 5C flags localIdA trainerA: introA loseA scriptA localIdB trainerB: introB loseB scriptB victory cannotBattle rivalFlags
	/// 0F 00 &lt;after&gt; 09 06 02   (msgbox after, MSGBOX_AUTOCLOSE; end)
	/// </summary>
	private int WriteExpansionTrainerScript(ModelDelta token, int trainerIndex, int before, int win, int after)
	{
		byte[] script = new byte[50];
		script[0] = 92;
		script[1] = 36;
		script[3] = (byte)trainerIndex;
		script[4] = (byte)(trainerIndex >> 8);
		script[41] = 15;
		script[47] = 9;
		script[48] = 6;
		script[49] = 2;
		int scriptStart = model.FindFreeSpace(model.FreeSpaceStart, script.Length + 3);
		token.ChangeData(model, scriptStart, script);
		(int, int)[] array = new (int, int)[3]
		{
			(scriptStart + 5, before),
			(scriptStart + 9, win),
			(scriptStart + 41 + 2, after)
		};
		PCSRunContentStrategy factory = new PCSRunContentStrategy();
		(int, int)[] array2 = array;
		for (int i = 0; i < array2.Length; i++)
		{
			var (source, destination) = array2[i];
			model.WritePointer(token, source, destination);
			model.ObserveRunWritten(token, new PointerRun(source));
			factory.TryAddFormatAtDestination(model, token, source, destination, null, null, 0);
		}
		return scriptStart;
	}

	private int FindPreferredTrainerElevation(IDataModel model, int graphics)
	{
		Dictionary<int, int> histogram = new Dictionary<int, int>();
		AllMapsModel banks = AllMapsModel.Create(model);
		if (banks == null)
		{
			return 3;
		}
		foreach (MapBankModel item in banks)
		{
			foreach (MapModel map in item)
			{
				if (map == null)
				{
					continue;
				}
				foreach (ObjectEventModel obj in map.Events.Objects)
				{
					if (obj.Graphics == graphics)
					{
						if (!histogram.ContainsKey(obj.Elevation))
						{
							histogram[obj.Elevation] = 0;
						}
						histogram[obj.Elevation]++;
					}
				}
			}
		}
		return histogram.MostCommonKey();
	}

	public TrainerEventContent GetTrainerContent(IEventViewModel eventModel)
	{
		return GetTrainerContent(model, eventModel);
	}

	public static TrainerEventContent GetTrainerContent(IDataModel model, IEventViewModel eventModel)
	{
		if (!(eventModel is ObjectEventViewModel { ScriptAddress: var address } objectModel))
		{
			return null;
		}
		if (address < 0)
		{
			return null;
		}
		ModelTable trainersTable = model.GetTableModel("data.trainers.stats");
		if (trainersTable == null)
		{
			return null;
		}
		TrainerLayout layout = TrainerLayout.For(trainersTable.Run);
		if (layout != TrainerLayout.Vanilla)
		{
			TrainerEventContent content = GetExpansionTrainerContent(model, address, trainersTable, layout);
			if (content != null)
			{
				return content;
			}
			int battle = FindTrainerBattleInScript(model, objectModel.Parser, objectModel);
			if (battle != -134217728)
			{
				return GetExpansionTrainerContent(model, battle, trainersTable, layout);
			}
			return null;
		}
		Dictionary<int, byte> expectedValues = new Dictionary<int, byte>
		{
			{ 0, 92 },
			{ 1, 0 },
			{ 4, 0 },
			{ 5, 0 },
			{ 14, 15 },
			{ 15, 0 },
			{ 20, 9 },
			{ 21, 6 },
			{ 22, 2 }
		};
		if (address >= model.Count - expectedValues.Count)
		{
			return null;
		}
		foreach (var (k, v) in expectedValues)
		{
			if (model[address + k] != v)
			{
				return null;
			}
		}
		int trainerID = model.ReadMultiByteValue(address + 2, 2);
		if (trainerID < 0)
		{
			return null;
		}
		ModelTable trainers = trainersTable;
		if (trainerID >= trainers.Count)
		{
			return null;
		}
		int beforeTextPointer = address + 6;
		int winPointer = address + 10;
		int afterPointer = address + 16;
		int trainerStart = trainers[trainerID].Start;
		return new TrainerEventContent(beforeTextPointer, winPointer, afterPointer, trainerStart + layout.ClassOffset, trainerID, address + 2, trainerStart + layout.NameOffset, trainerStart + layout.TeamOffset, trainerStart, trainerStart + layout.SpriteOffset, layout.NameLength);
	}

	/// <summary>
	/// The address of the first trainerbattle command (with a real trainer) reachable from this event's script, or Pointer.NULL.
	/// Only meaningful for ROMs with the unified trainerbattle command. The answer is remembered per event as long as it stays valid.
	/// </summary>
	public static int FindTrainerBattleInScript(IDataModel model, ScriptParser parser, IEventViewModel eventModel)
	{
		if (!(eventModel is ObjectEventViewModel objectModel) || parser == null)
		{
			return -134217728;
		}
		int scriptAddress = objectModel.ScriptAddress;
		if (scriptAddress < 0 || scriptAddress + 1 >= model.Count)
		{
			return -134217728;
		}
		ModelTable trainersTable = model.GetTableModel("data.trainers.stats");
		if (trainersTable == null || TrainerLayout.For(trainersTable.Run) == TrainerLayout.Vanilla)
		{
			return -134217728;
		}
		if (trainerBattleCache.TryGetValue(eventModel, out int[] cached) && cached[0] == scriptAddress && (cached[1] == -134217728 || (cached[1] >= 0 && model[cached[1]] == 92)))
		{
			return cached[1];
		}
		int found = -134217728;
		foreach (ScriptSpot spot in Flags.GetAllScriptSpots(model, parser, new int[1] { scriptAddress }, 92))
		{
			if (spot.Address + 41 <= model.Count)
			{
				int trainerID = model.ReadMultiByteValue(spot.Address + 3, 2);
				if (trainerID > 0 && trainerID < trainersTable.Count)
				{
					found = spot.Address;
					break;
				}
			}
		}
		trainerBattleCache.Remove(eventModel);
		trainerBattleCache.Add(eventModel, new int[2] { scriptAddress, found });
		return found;
	}

	/// <summary>
	/// pokeemerald-expansion (1.17+) trainer scripts start with the unified 41-byte trainerbattle command:
	/// 5C flags localIdA trainerA: introA(pointer) loseA(pointer) scriptA(pointer) localIdB trainerB: introB(pointer) loseB(pointer) scriptB(pointer) victory(pointer) cannotBattle(pointer) rivalFlags
	/// The post-battle text is the first msgbox of scriptA (0F 00 text ...), when there is one.
	/// </summary>
	private static TrainerEventContent GetExpansionTrainerContent(IDataModel model, int address, ModelTable trainers, TrainerLayout layout)
	{
		if (address < 0 || address + 41 > model.Count)
		{
			return null;
		}
		if (model[address] != 92)
		{
			return null;
		}
		int trainerID = model.ReadMultiByteValue(address + 3, 2);
		if (trainerID <= 0 || trainerID >= trainers.Count)
		{
			return null;
		}
		int beforeTextPointer = address + 5;
		int losePointer = address + 9;
		int afterPointer = -134217728;
		int scriptA = model.ReadPointer(address + 13);
		int next = address + 41;
		if (next + 6 <= model.Count && model[next] == 15 && model[next + 1] == 0 && GoodPointer(model, next + 2))
		{
			afterPointer = next + 2;
		}
		else if (scriptA >= 0 && scriptA + 6 <= model.Count && model[scriptA] == 15 && model[scriptA + 1] == 0)
		{
			afterPointer = scriptA + 2;
		}
		int trainerStart = trainers[trainerID].Start;
		return new TrainerEventContent(beforeTextPointer, losePointer, afterPointer, trainerStart + layout.ClassOffset, trainerID, address + 3, trainerStart + layout.NameOffset, trainerStart + layout.TeamOffset, trainerStart, trainerStart + layout.SpriteOffset, layout.NameLength);
	}

	/// <summary>
	/// Resolve the address of a trainer's front sprite, for either the vanilla layout (graphics.trainers.sprites.front)
	/// or a decomp layout where the pic table holds {sprite, palette, ...} records (data.trainers.sprites/N/front/0/sprite/).
	/// </summary>
	public static int GetTrainerSpriteAddress(IDataModel model, int spriteIndex)
	{
		ModelTable spriteTable = model.GetTableModel("graphics.trainers.sprites.front");
		if (spriteTable != null)
		{
			if (spriteIndex >= spriteTable.Count)
			{
				return -134217728;
			}
			return spriteTable[spriteIndex].GetAddress("sprite");
		}
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
		ITableRun picTable = model.GetTable("data.trainers.sprites");
		if (picTable == null || spriteIndex >= picTable.ElementCount)
		{
			return -134217728;
		}
		int address = model.GetAddressFromAnchor(noChange, -1, $"data.trainers.sprites/{spriteIndex}/front/0/sprite/");
		if (address < 0)
		{
			address = model.GetAddressFromAnchor(noChange, -1, $"data.trainers.sprites/{spriteIndex}/sprite/");
		}
		return address;
	}

	public static RematchTrainerEventContent GetRematchTrainerContent(IDataModel model, ScriptParser parser, ObjectEventViewModel eventModel)
	{
		if (eventModel.ScriptAddress < 0)
		{
			return null;
		}
		List<ScriptSpot> source = Flags.GetAllScriptSpots(model, parser, new int[1] { eventModel.ScriptAddress }, 92).ToList();
		List<ScriptSpot> rematches = source.Where((ScriptSpot spot) => SystemExtensions.IsAny(model[spot.Address + 1], 5, 7)).ToList();
		List<int> trainers = source.Select((ScriptSpot spot) => model.ReadMultiByteValue(spot.Address + 2, 2)).Distinct().ToList();
		if (rematches.Count != 1 || trainers.Count != 1)
		{
			return null;
		}
		int beforeTextStart = model.ReadPointer(rematches[0].Address + 6);
		int winTextStart = model.ReadPointer(rematches[0].Address + 10);
		ScriptSpot textSpot = Flags.GetAllScriptSpots(model, parser, new int[1] { eventModel.ScriptAddress }, 15).FirstOrDefault();
		int afterTextStart = ((textSpot != null) ? model.ReadPointer(textSpot.Address + 2) : (-134217728));
		return new RematchTrainerEventContent(trainers[0], beforeTextStart, winTextStart, afterTextStart);
	}

	public void CreateNPC(ObjectEventViewModel eventModel, ModelDelta token)
	{
		int scriptStart = model.FindFreeSpace(model.FreeSpaceStart, 24);
		token.ChangeData(model, scriptStart, "0F 00 00 00 00 00 09 02 02 C3 B4 E1 00 D5 E2 00 C8 CA BD AB FF".ToByteArray());
		model.WritePointer(token, scriptStart + 2, scriptStart + 9);
		model.ObserveRunWritten(token, new PointerRun(scriptStart + 2));
		new PCSRunContentStrategy().TryAddFormatAtDestination(model, token, scriptStart + 2, scriptStart + 9, null, null, 0);
		eventModel.Graphics = trainerGraphics;
		eventModel.Elevation = 3;
		eventModel.MoveType = 2;
		eventModel.RangeXY = "(3, 3)";
		eventModel.TrainerType = 0;
		eventModel.TrainerRangeOrBerryID = 0;
		eventModel.ScriptAddress = scriptStart;
		eventModel.Flag = 0;
		model.ObserveRunWritten(token, new XSERun(scriptStart, SortedSpan.One(eventModel.Start + 16)));
	}

	public int GetNPCTextPointer(IEventViewModel eventModel)
	{
		return GetNPCTextPointer(model, eventModel);
	}

	public static int GetNPCTextPointer(IDataModel model, IEventViewModel eventModel)
	{
		if (!(eventModel is ObjectEventViewModel { ScriptAddress: var address }))
		{
			return -134217728;
		}
		if (address < 0)
		{
			return -134217728;
		}
		Dictionary<int, byte> expectedValues = new Dictionary<int, byte>
		{
			{ 0, 15 },
			{ 1, 0 },
			{ 6, 9 },
			{ 7, 2 },
			{ 8, 2 }
		};
		if (address >= model.Count - expectedValues.Count)
		{
			return -134217728;
		}
		foreach (var (k, v) in expectedValues)
		{
			if (model[address + k] != v)
			{
				return -134217728;
			}
		}
		return address + 2;
	}

	public void CreateItem(ObjectEventViewModel objectEventModel, ModelDelta token)
	{
		byte[] script = "1A 00 80 00 00 1A 01 80 01 00 09 01 02".ToByteArray();
		int scriptStart = model.FindFreeSpace(model.FreeSpaceStart, script.Length);
		token.ChangeData(model, scriptStart, script);
		model.WriteMultiByteValue(scriptStart + 3, 2, token, itemID);
		int itemFlag = FindNextUnusedFlag();
		objectEventModel.Graphics = ItemGraphics;
		objectEventModel.Elevation = 3;
		objectEventModel.MoveType = 8;
		int rangeX = (objectEventModel.RangeY = 1);
		objectEventModel.RangeX = rangeX;
		rangeX = (objectEventModel.TrainerRangeOrBerryID = 0);
		objectEventModel.TrainerType = rangeX;
		objectEventModel.ScriptAddress = scriptStart;
		objectEventModel.Flag = itemFlag;
		model.ObserveRunWritten(token, new XSERun(scriptStart, SortedSpan.One(objectEventModel.Start + 16)));
	}

	public int GetItemAddress(IEventViewModel eventModel)
	{
		return GetItemAddress(model, eventModel);
	}

	public static int GetItemAddress(IDataModel model, IEventViewModel eventModel)
	{
		if (!(eventModel is ObjectEventViewModel { ScriptAddress: var address }))
		{
			return -134217728;
		}
		return GetItemAddress(model, address);
	}

	public static int GetItemAddress(IDataModel model, int address)
	{
		if (address < 0)
		{
			return -134217728;
		}
		Dictionary<int, byte> expectedValues = new Dictionary<int, byte>
		{
			{ 0, 26 },
			{ 1, 0 },
			{ 2, 128 },
			{ 5, 26 },
			{ 6, 1 },
			{ 7, 128 },
			{ 8, 1 },
			{ 9, 0 },
			{ 10, 9 },
			{ 11, 1 }
		};
		if (address >= model.Count - expectedValues.Count)
		{
			return -134217728;
		}
		foreach (var (k, v) in expectedValues)
		{
			if (model[address + k] != v)
			{
				return -134217728;
			}
		}
		return address + 3;
	}

	public void ApplyTemplate(SignpostEventViewModel signpost, ModelDelta token)
	{
		if (signpost != null)
		{
			signpost.Elevation = 0;
			signpost.Kind = 0;
			int scriptStart = model.FindFreeSpace(model.FreeSpaceStart, 24);
			token.ChangeData(model, scriptStart, "0F 00 00 00 00 00 09 03 02 CD DD DB E2 E4 E3 E7 E8 00 CE D9 EC E8 FF".ToByteArray());
			model.WritePointer(token, scriptStart + 2, scriptStart + 9);
			model.ObserveRunWritten(token, new PointerRun(scriptStart + 2));
			new PCSRunContentStrategy().TryAddFormatAtDestination(model, token, scriptStart + 2, scriptStart + 9, null, null, 0);
			model.ObserveRunWritten(token, new XSERun(scriptStart, SortedSpan<int>.None));
			signpost.Pointer = scriptStart;
		}
	}

	public int GetSignpostTextPointer(IEventViewModel eventModel)
	{
		return GetSignpostTextPointer(model, eventModel);
	}

	public static int GetSignpostTextPointer(IDataModel model, IEventViewModel eventModel)
	{
		if (!(eventModel is SignpostEventViewModel signpost))
		{
			return -134217728;
		}
		if (!signpost.ShowPointer)
		{
			return -134217728;
		}
		int address = signpost.Pointer;
		foreach (var (k, v) in new Dictionary<int, byte>
		{
			{ 0, 15 },
			{ 1, 0 },
			{ 6, 9 },
			{ 7, 3 },
			{ 8, 2 }
		})
		{
			if (address + k < 0 || address + k >= model.Count)
			{
				return -134217728;
			}
			if (model[address + k] != v)
			{
				return -134217728;
			}
		}
		return address + 2;
	}

	public void CreateMart(ObjectEventViewModel objectEventViewModel, ModelDelta token)
	{
		byte[] script = "6A 5A 67 00 00 00 00 66 86 00 00 00 00 0F 00 00 00 00 00 09 04 6C 02 FF 04 00 0D 00 0E 00 00 00".ToByteArray();
		int hello = WriteText(token, "Hi, there!\\nMay I help you?");
		int goodbye = WriteText(token, "Please come again!");
		int scriptStart = model.FindFreeSpace(model.FreeSpaceStart, script.Length);
		token.ChangeData(model, scriptStart, script);
		model.WritePointer(token, scriptStart + 3, hello);
		model.WritePointer(token, scriptStart + 9, scriptStart + 24);
		model.WritePointer(token, scriptStart + 15, goodbye);
		objectEventViewModel.Graphics = ClerkGraphics;
		objectEventViewModel.Elevation = 3;
		objectEventViewModel.MoveType = 10;
		int rangeX = (objectEventViewModel.RangeY = 0);
		objectEventViewModel.RangeX = rangeX;
		int num2 = (objectEventViewModel.Flag = 0);
		rangeX = (objectEventViewModel.TrainerRangeOrBerryID = num2);
		objectEventViewModel.TrainerType = rangeX;
		objectEventViewModel.ScriptAddress = scriptStart;
		model.ObserveRunWritten(token, new XSERun(scriptStart, SortedSpan.One(objectEventViewModel.Start + 16)));
		parser.WriteMartStream(model, token, scriptStart + 24, scriptStart + 9);
		int[] array = new int[3] { 3, 9, 15 };
		foreach (int offset in array)
		{
			model.ObserveRunWritten(token, new PointerRun(scriptStart + offset));
		}
	}

	public MartEventContent GetMartContent(ObjectEventViewModel eventModel)
	{
		return GetMartContent(model, parser, eventModel);
	}

	public static MartEventContent GetMartContent(IDataModel model, ScriptParser parser, ObjectEventViewModel eventViewModel)
	{
		IEnumerator<ScriptSpot> results = Flags.GetAllScriptSpots(model, parser, new int[1] { eventViewModel.ScriptAddress }, 103, 134, 15).GetEnumerator();
		if (!results.MoveNext())
		{
			return null;
		}
		ScriptSpot messageStart = results.Current;
		if (model[messageStart.Address] != 103)
		{
			return null;
		}
		if (!results.MoveNext())
		{
			return null;
		}
		ScriptSpot martStart = results.Current;
		if (model[martStart.Address] != 134)
		{
			return null;
		}
		if (!results.MoveNext())
		{
			return null;
		}
		ScriptSpot loadStart = results.Current;
		if (model[loadStart.Address] != 15)
		{
			return null;
		}
		int messageAddress = model.ReadPointer(messageStart.Address + 1);
		int martAddress = model.ReadPointer(martStart.Address + 1);
		int loadAddress = model.ReadPointer(loadStart.Address + 2);
		if (messageAddress < 0 || messageAddress >= model.Count)
		{
			return null;
		}
		if (martAddress < 0 || martAddress >= model.Count)
		{
			return null;
		}
		if (loadAddress < 0 || loadAddress >= model.Count)
		{
			return null;
		}
		return new MartEventContent(messageStart.Address + 1, martStart.Address + 1, loadStart.Address + 2);
	}

	public void CreateTutor(ObjectEventViewModel objectEventViewModel, ModelDelta token)
	{
		int tutorFlag = FindNextUnusedFlag();
		int tutor = 0;
		if (Flags.IsExpansion(model))
		{
			ModelTable tutorMoves = model.GetTableModel("data.pokemon.moves.tutors");
			if (tutorMoves != null && tutorMoves.Count > 0)
			{
				tutor = model.ReadMultiByteValue(tutorMoves[0].Start, 2);
				if (tutor < 0 || tutor >= 65535)
				{
					tutor = 0;
				}
			}
		}
		int move = GetTutorMove(model, tutor);
		int infoStart = WriteText(token, "Want to learn the move \\\\02?");
		int warningStart = WriteText(token, "This move can be learned only\\nonce. Is that okay?");
		int whichStart = WriteText(token, "Which POKéMON wants to learn\\nthe move?");
		int doneStart = WriteText(token, "Enjoy the move!");
		int failedStart = WriteText(token, "I guess not.");
		bool fr = model.IsFRLG();
		string script = $"\r\n   lock\r\n   faceplayer\r\n   checkflag {tutorFlag}\r\n   if1 = <success>\r\n   bufferattack 0 {move}\r\n   loadpointer 0 <{infoStart:X6}>\r\n   callstd 5\r\n   compare 0x800D 0\r\n   if1 = <failed>\r\n   {(fr ? "textcolor 3" : string.Empty)}\r\n   {(fr ? "special DisableMsgBoxWalkaway" : string.Empty)}\r\n   {(fr ? "signmsg" : string.Empty)}\r\n   loadpointer 0 <{warningStart:X6}>\r\n   callstd 5\r\n   {(fr ? "normalmsg" : string.Empty)}\r\n   copyvar 0x8012 0x8013\r\n   compare 0x800D 0\r\n   if1 = <failed>\r\n   loadpointer 0 <{whichStart:X6}>\r\n   callstd 4\r\n   setvar 0x8005 {tutor}\r\n   special ChooseMonForMoveTutor\r\n   waitstate\r\n   lock\r\n   faceplayer\r\n   compare 0x800D 0\r\n   if1 = <failed>\r\n   setflag {tutorFlag}\r\nsuccess:\r\n   loadpointer 0 <{doneStart:X6}>\r\n   callstd 4\r\n   release\r\n   end\r\nfailed:\r\n   loadpointer 0 <{failedStart:X6}>\r\n   callstd 4\r\n   release\r\n   end\r\n";
		int scriptStart = model.FindFreeSpace(model.FreeSpaceStart, 140);
		byte[] content = parser.CompileWithoutErrors(token, model, scriptStart, ref script);
		token.ChangeData(model, scriptStart, content);
		objectEventViewModel.Graphics = trainerGraphics;
		objectEventViewModel.Elevation = 3;
		objectEventViewModel.MoveType = 8;
		int rangeX = (objectEventViewModel.RangeY = 0);
		objectEventViewModel.RangeX = rangeX;
		rangeX = (objectEventViewModel.TrainerRangeOrBerryID = 0);
		objectEventViewModel.TrainerType = rangeX;
		objectEventViewModel.ScriptAddress = scriptStart;
		objectEventViewModel.Flag = 0;
		model.ObserveRunWritten(token, new XSERun(scriptStart, SortedSpan.One(objectEventViewModel.Start + 16)));
		parser.FormatScript<XSERun>(token, model, scriptStart);
	}

	/// <summary>The move that a tutor teaches. The expansion's scripts hand the special the move itself, the vanilla scripts the tutor's index in the table of tutor moves.</summary>
	public static int GetTutorMove(IDataModel model, int tutor)
	{
		if (Flags.IsExpansion(model))
		{
			return tutor;
		}
		ModelTable tutorMoves = model.GetTableModel("data.pokemon.moves.tutors");
		if (tutorMoves == null || tutor < 0 || tutor >= tutorMoves.Count)
		{
			return 0;
		}
		return model.ReadMultiByteValue(tutorMoves[tutor].Start, 2);
	}

	/// <summary>
	/// The tutor of the script is a different one now: the question that the tutor asks names the move that is taught, so it has to follow.
	/// Scripts that were not made by the template (no buffered move, or one that comes from a variable) are left alone.
	/// </summary>
	public static void UpdateTutorMoveName(IDataModel model, TutorEventContent content, int tutor, ModelDelta token)
	{
		if (!(content == null) && content.MoveBufferAddress != -134217728 && model.ReadMultiByteValue(content.MoveBufferAddress, 2) < 16384)
		{
			int move = GetTutorMove(model, tutor);
			if (move >= 0 && move < 16384)
			{
				model.WriteMultiByteValue(content.MoveBufferAddress, 2, token, move);
			}
		}
	}

	public TutorEventContent GetTutorContent(ScriptParser parser, ObjectEventViewModel eventModel)
	{
		return GetTutorContent(model, parser, eventModel);
	}

	public static TutorEventContent GetTutorContent(IDataModel model, ScriptParser parser, ObjectEventViewModel eventViewModel)
	{
		if (!model.TryGetList("specials", out ValidationList specials))
		{
			return null;
		}
		int tutorSpecial = specials.IndexOf("ChooseMonForMoveTutor");
		if (tutorSpecial == -1)
		{
			return null;
		}
		if (!Flags.GetAllScriptSpots(model, parser, new int[1] { eventViewModel.ScriptAddress }, 37).Any((ScriptSpot scriptSpot) => model.ReadMultiByteValue(scriptSpot.Address + 1, 2) == tutorSpecial))
		{
			return null;
		}
		TutorEventContent content = new TutorEventContent(-134217728, -134217728, -134217728, -134217728, -134217728);
		foreach (ScriptSpot spot in Flags.GetAllScriptSpots(model, parser, new int[1] { eventViewModel.ScriptAddress }, 22, 15, 130))
		{
			if (model[spot.Address] == 130)
			{
				if (model[spot.Address + 1] == 0 && content.MoveBufferAddress == -134217728)
				{
					content = content with
					{
						MoveBufferAddress = spot.Address + 2
					};
				}
			}
			else if (model[spot.Address] == 22)
			{
				if (content.TutorAddress != -134217728)
				{
					return null;
				}
				if (model.ReadMultiByteValue(spot.Address + 1, 2) != 32773)
				{
					return null;
				}
				content = content with
				{
					TutorAddress = spot.Address + 3
				};
			}
			else if (content.InfoPointer == -134217728)
			{
				content = content with
				{
					InfoPointer = spot.Address + 2
				};
				if (!GoodPointer(model, spot.Address + 2))
				{
					return null;
				}
			}
			else
			{
				if (model[spot.Address + 6] == 9 && model[spot.Address + 7] == 5)
				{
					continue;
				}
				IFormattedRun run = model.GetNextRun(spot.Address);
				if (spot.Address != run.Start)
				{
					if (content.WhichPokemonPointer != -134217728)
					{
						return null;
					}
					content = content with
					{
						WhichPokemonPointer = spot.Address + 2
					};
					if (GoodPointer(model, spot.Address + 2))
					{
						continue;
					}
					return null;
				}
				if (run.PointerSources == null)
				{
					return null;
				}
				if (run.PointerSources.Count == 3)
				{
					if (content.FailedPointer != -134217728)
					{
						return null;
					}
					content = content with
					{
						FailedPointer = spot.Address + 2
					};
					if (GoodPointer(model, spot.Address + 2))
					{
						continue;
					}
					return null;
				}
				if (!run.PointerSources.Count.IsAny(1, 2))
				{
					return null;
				}
				if (content.SuccessPointer != spot.Address + 2)
				{
					if (content.SuccessPointer != -134217728)
					{
						return null;
					}
					content = content with
					{
						SuccessPointer = spot.Address + 2
					};
					if (!GoodPointer(model, spot.Address + 2))
					{
						return null;
					}
				}
			}
		}
		if ((-134217728).IsAny(content.InfoPointer, content.WhichPokemonPointer, content.SuccessPointer, content.FailedPointer, content.TutorAddress))
		{
			return null;
		}
		return content;
	}

	public void CreateTrade(ObjectEventViewModel objectEventViewModel, ModelDelta token)
	{
		int tradeFlag = FindNextUnusedFlag();
		int tradeId = 0;
		int initialText = WriteText(token, "Want to trade your \\\\02\\nfor my \\\\03?");
		int thanksText = WriteText(token, "Thank you!");
		int successText = WriteText(token, "How is my old \\\\03?\\pnYour old \\\\02 is doing great!");
		int failText = WriteText(token, "That's too bad.");
		int wrongSpeciesText = WriteText(token, "\\.This is no \\\\02.\\pnIf you get one, please trade it\\nfor my \\\\03!");
		string script = BuildTradeScript(Flags.IsExpansion(model), tradeId, tradeFlag, initialText, thanksText, successText, failText, wrongSpeciesText);
		int scriptStart = model.FindFreeSpace(model.FreeSpaceStart, 200);
		byte[] content = parser.CompileWithoutErrors(token, model, scriptStart, ref script);
		token.ChangeData(model, scriptStart, content);
		objectEventViewModel.Graphics = trainerGraphics;
		objectEventViewModel.Elevation = 3;
		objectEventViewModel.MoveType = 8;
		int rangeX = (objectEventViewModel.RangeY = 0);
		objectEventViewModel.RangeX = rangeX;
		rangeX = (objectEventViewModel.TrainerRangeOrBerryID = 0);
		objectEventViewModel.TrainerType = rangeX;
		objectEventViewModel.ScriptAddress = scriptStart;
		objectEventViewModel.Flag = 0;
		model.ObserveRunWritten(token, new XSERun(scriptStart, SortedSpan.One(objectEventViewModel.Start + 16)));
		parser.FormatScript<XSERun>(token, model, scriptStart);
	}

	/// <summary>
	/// The in-game trade script. The text pointers are the addresses of the five messages (all of them are written before the script).
	/// Messages talk about the species through the string buffers: [buffer1] is the species the NPC wants and [buffer2] the one it offers,
	/// both filled in by the special GetInGameTradeSpeciesInfo.
	/// </summary>
	/// <param name="expansion">
	/// The expansion's trade specials read the trade number from script variable 0x8005 and the chosen party slot from 0x8004,
	/// the vanilla ones use 0x8004 for the trade and 0x8005 for the slot.
	/// </param>
	public static string BuildTradeScript(bool expansion, int tradeId, int tradeFlag, int initialText, int thanksText, int successText, int failText, int wrongSpeciesText)
	{
		string selectTrade = (expansion ? "copyvar 0x8005 0x8008" : "copyvar 0x8004 0x8008");
		string chosenSlotToSpecialArgs = (expansion ? string.Empty : "copyvar 0x8005 0x800A");
		string tradeAndSlotForCreate = (expansion ? "copyvar 0x8005 0x8008" : "copyvar 0x8004 0x8008\n  copyvar 0x8005 0x800A");
		return $"\r\n  lock\r\n  faceplayer\r\n  setvar 0x8008 {tradeId}\r\n  {selectTrade}\r\n  special2 0x800D GetInGameTradeSpeciesInfo\r\n  copyvar 0x8009 0x800D\r\n  checkflag {tradeFlag}\r\n  if1 = <success>\r\n  loadpointer 0 <{initialText:X6}>\r\n  callstd 5\r\n  compare 0x800D 0\r\n  if1 = <fail>\r\n  special ChoosePartyMon\r\n  waitstate\r\n  lock\r\n  faceplayer\r\n  copyvar 0x800A 0x8004\r\n  compare 0x8004 6\r\n  if1 >= <fail>\r\n  {chosenSlotToSpecialArgs}\r\n  special2 0x800D GetTradeSpecies\r\n  copyvar 0x800B 0x800D\r\n  comparevars 0x800D 0x8009\r\n  if1 != <wrongspecies>\r\n  {tradeAndSlotForCreate}\r\n  special CreateInGameTradePokemon\r\n  special DoInGameTradeScene\r\n  waitstate\r\n  lock\r\n  faceplayer\r\n  loadpointer 0 <{thanksText:X6}>\r\n  callstd 4\r\n  setflag {tradeFlag}\r\n  release\r\n  end\r\nsuccess:\r\n  loadpointer 0 <{successText:X6}>\r\n  callstd 4\r\n  release\r\n  end\r\nfail:\r\n  loadpointer 0 <{failText:X6}>\r\n  callstd 4\r\n  release\r\n  end\r\nwrongspecies:\r\n  {selectTrade}\r\n  special2 0x800D GetInGameTradeSpeciesInfo\r\n  loadpointer 0 <{wrongSpeciesText:X6}>\r\n  callstd 4\r\n  release\r\n  end\r\n";
	}

	public TradeEventContent GetTradeEventContent(ScriptParser parser, ObjectEventViewModel eventModel)
	{
		return GetTradeContent(model, parser, eventModel.ScriptAddress);
	}

	public static TradeEventContent GetTradeContent(IDataModel model, ScriptParser parser, int scriptAddress)
	{
		if (!model.TryGetList("specials", out ValidationList specials))
		{
			return null;
		}
		int tradeSpecial = specials.IndexOf("CreateInGameTradePokemon");
		if (tradeSpecial == -1)
		{
			return null;
		}
		if (!Flags.GetAllScriptSpots(model, parser, new int[1] { scriptAddress }, 37).Any((ScriptSpot scriptSpot) => model.ReadMultiByteValue(scriptSpot.Address + 1, 2) == tradeSpecial))
		{
			return null;
		}
		TradeEventContent content = new TradeEventContent(-134217728, -134217728, -134217728, -134217728, -134217728, -134217728);
		foreach (ScriptSpot spot in Flags.GetAllScriptSpots(model, parser, new int[1] { scriptAddress }, 22, 15))
		{
			if (model[spot.Address] == 22)
			{
				if (model.ReadMultiByteValue(spot.Address + 1, 2) == 32776)
				{
					if (content.TradeAddress != -134217728)
					{
						return null;
					}
					content = content with
					{
						TradeAddress = spot.Address + 3
					};
				}
			}
			else if (model[spot.Address + 7] == 5)
			{
				if (content.InfoPointer != -134217728)
				{
					return null;
				}
				content = content with
				{
					InfoPointer = spot.Address + 2
				};
			}
			else if (content.ThanksPointer == -134217728)
			{
				content = content with
				{
					ThanksPointer = spot.Address + 2
				};
			}
			else if (content.SuccessPointer == -134217728)
			{
				content = content with
				{
					SuccessPointer = spot.Address + 2
				};
			}
			else if (content.FailedPointer == -134217728)
			{
				content = content with
				{
					FailedPointer = spot.Address + 2
				};
			}
			else
			{
				if (content.WrongSpeciesPointer != -134217728)
				{
					return null;
				}
				content = content with
				{
					WrongSpeciesPointer = spot.Address + 2
				};
			}
		}
		if ((-134217728).IsAny(content.InfoPointer, content.ThanksPointer, content.SuccessPointer, content.FailedPointer, content.WrongSpeciesPointer, content.TradeAddress))
		{
			return null;
		}
		return content;
	}

	public void CreateLegendary(ObjectEventViewModel objectEventModel, ModelDelta token)
	{
		int legendFlag = FindNextUnusedFlag();
		int catchFlag = FindNextUnusedFlag();
		int cryText = (model.IsFRLG() ? WriteText(token, "Roar!") : (-134217728));
		string scriptText = BuildLegendaryScript(model, parser, catchFlag, cryText);
		int scriptStart = model.FindFreeSpace(model.FreeSpaceStart, 160);
		byte[] content = parser.CompileWithoutErrors(token, model, scriptStart, ref scriptText);
		token.ChangeData(model, scriptStart, content);
		objectEventModel.Graphics = trainerGraphics;
		objectEventModel.Elevation = FindPreferredTrainerElevation(model, trainerGraphics);
		objectEventModel.MoveType = 8;
		int rangeX = (objectEventModel.RangeY = 0);
		objectEventModel.RangeX = rangeX;
		rangeX = (objectEventModel.TrainerRangeOrBerryID = 0);
		objectEventModel.TrainerType = rangeX;
		objectEventModel.ScriptAddress = scriptStart;
		objectEventModel.Flag = legendFlag;
		model.ObserveRunWritten(token, new XSERun(scriptStart, SortedSpan.One(objectEventModel.Start + 16)));
		parser.FormatScript<XSERun>(token, model, scriptStart);
	}

	/// <summary>
	/// The script for a legendary encounter: cry, wild battle, and what to do about the outcome.
	/// Everything that differs between games is looked up in the ROM instead of assumed:
	/// the number of arguments of setwildbattle (3 in vanilla, 6 in the expansion), the number of the legendary-battle special
	/// (the expansion renamed it and its place in the specials list moved) and of the flag that keeps the object on screen during the battle.
	/// </summary>
	public static string BuildLegendaryScript(IDataModel model, ScriptParser parser, int catchFlag, int cryText)
	{
		StringBuilder script = new StringBuilder("\r\nlock\r\nfaceplayer\r\nwaitsound\r\ncry 1 2\r\n");
		script.AppendLine(parser.BuildCommand("setwildbattle", "1", "50", "0"));
		StringBuilder stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler;
		if (model.IsFRLG())
		{
			stringBuilder = script;
			StringBuilder stringBuilder2 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(13, 1, stringBuilder);
			handler.AppendLiteral("preparemsg <");
			handler.AppendFormatted(cryText, "X6");
			handler.AppendLiteral(">");
			stringBuilder2.AppendLine(ref handler);
			script.AppendLine("waitmsg");
		}
		script.AppendLine("waitcry");
		script.AppendLine("pause 10");
		IDataModel dataModel = model;
		int vanillaNumber;
		if (model.IsFRLG())
		{
			vanillaNumber = 2055;
		}
		else
		{
			vanillaNumber = (model.IsEmerald() ? 2241 : 2145);
		}
		int hideFlag = FindFlagNumber(dataModel, "FLAG_SYS_CTRL_OBJ_DELETE", vanillaNumber);
		IDataModel dataModel2 = model;
		string vanillaNumber2;
		if (model.IsFRLG())
		{
			vanillaNumber2 = "0x138";
		}
		else
		{
			vanillaNumber2 = (model.IsEmerald() ? "0x13B" : "0x137");
		}
		string special = FindSpecialName(dataModel2, vanillaNumber2);
		if (model.IsFRLG())
		{
			script.AppendLine("playsong mus_encounter_gym_leader playOnce\r\nwaitkeypress");
		}
		stringBuilder = script;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(45, 3, stringBuilder);
		handler.AppendLiteral("setflag 0x");
		handler.AppendFormatted(hideFlag, "X4");
		handler.AppendLiteral("\r\nspecial ");
		handler.AppendFormatted(special);
		handler.AppendLiteral("\r\nwaitstate\r\nclearflag 0x");
		handler.AppendFormatted(hideFlag, "X4");
		stringBuilder3.AppendLine(ref handler);
		stringBuilder = script;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(249, 1, stringBuilder);
		handler.AppendLiteral("\r\nfadescreen 1\r\nhidesprite 0x800F\r\nfadescreen 0\r\nspecial2 0x800D GetBattleOutcome\r\nif.compare.goto 0x800D = 7 <caught>\r\nbufferPokemon 0 1\r\nmsgbox.default <auto>\r\n{\r\nThe [buffer1] disappeared!\r\n}\r\nrelease\r\nend\r\n\r\ncaught:\r\nsetflag 0x");
		handler.AppendFormatted(catchFlag, "X4");
		handler.AppendLiteral("\r\nrelease\r\nend\r\n\r\n");
		stringBuilder4.AppendLine(ref handler);
		return script.ToString();
	}

	/// <summary>The number of a flag, looked up by name in the ROM's flag list, or the vanilla number when the ROM doesn't name it.</summary>
	private static int FindFlagNumber(IDataModel model, string name, int vanillaNumber)
	{
		if (model.TryGetList("scriptflagaliases", out ValidationList flags))
		{
			int index = flags.IndexOf(name);
			if (index >= 0)
			{
				return index;
			}
		}
		return vanillaNumber;
	}

	/// <summary>The name of the special that starts a legendary battle in this ROM, or the vanilla number when none of the usual names is in the specials list.</summary>
	private static string FindSpecialName(IDataModel model, string vanillaNumber)
	{
		if (model.TryGetList("specials", out ValidationList specials))
		{
			string[] legendaryBattleSpecialNames = LegendaryBattleSpecialNames;
			foreach (string name in legendaryBattleSpecialNames)
			{
				if (specials.IndexOf(name) >= 0)
				{
					return name;
				}
			}
		}
		return vanillaNumber;
	}

	public LegendaryEventContent GetLegendaryEventContent(ScriptParser parser, ObjectEventViewModel eventModel)
	{
		return GetLegendaryEventContent(model, parser, eventModel);
	}

	public static LegendaryEventContent GetLegendaryEventContent(IDataModel model, ScriptParser parser, ObjectEventViewModel ev)
	{
		LegendaryEventContent content = new LegendaryEventContent(-134217728, -134217728, null, null, -134217728);
		IEnumerable<ScriptSpot> allScriptSpots = Flags.GetAllScriptSpots(model, parser, new int[1] { ev.ScriptAddress }, false, 103, 161, 182, 41, 42, 125);
		Dictionary<int, int> flagsSet = new Dictionary<int, int>();
		Dictionary<int, int> flagsCleared = new Dictionary<int, int>();
		Dictionary<int, int> bufferSpots = new Dictionary<int, int>();
		foreach (ScriptSpot spot in allScriptSpots)
		{
			if (spot.Line.LineCode[0] == 41)
			{
				flagsSet[spot.Address + 1] = model.ReadMultiByteValue(spot.Address + 1, 2);
				continue;
			}
			if (spot.Line.LineCode[0] == 42)
			{
				flagsCleared[spot.Address + 1] = model.ReadMultiByteValue(spot.Address + 1, 2);
				continue;
			}
			if (spot.Line.LineCode[0] == 125)
			{
				bufferSpots[spot.Address + 2] = model.ReadMultiByteValue(spot.Address + 2, 2);
				continue;
			}
			content = spot.Line.LineCode[0] switch
			{
				103 => content with
				{
					CryTextPointer = spot.Address + 1
				}, 
				161 => content with
				{
					Cry = spot.Address
				}, 
				182 => content with
				{
					SetWildBattle = spot.Address
				}, 
				_ => throw new NotImplementedException(), 
			};
		}
		if (content.Cry == -134217728)
		{
			return null;
		}
		if (content.SetWildBattle == -134217728)
		{
			return null;
		}
		HashSet<int> setOnlyFlags = flagsSet.Values.Except(flagsCleared.Values).ToHashSet();
		if (setOnlyFlags.Count != 1)
		{
			return null;
		}
		List<int> bufferPokemon = new List<int>();
		foreach (KeyValuePair<int, int> kvp in bufferSpots)
		{
			if (kvp.Value == model.ReadMultiByteValue(content.SetWildBattle + 1, 2))
			{
				bufferPokemon.Add(kvp.Key - 2);
			}
		}
		int legendFlag = setOnlyFlags.Single();
		IEnumerable<int> legendFlagAddress = flagsSet.Keys.Where((int key) => flagsSet[key] == legendFlag);
		content = content with
		{
			SetFlag = legendFlagAddress.Select((int flag) => flag - 1).ToList()
		};
		return content with
		{
			BufferPokemon = bufferPokemon
		};
	}

	private void UpdateSpriteFromHMObject()
	{
		if (hmObjectIndex >= 0 && hmObjectIndex <= 2)
		{
			if (model.IsFRLG())
			{
				TrainerGraphics = (new int[3] { 95, 96, 97 })[hmObjectIndex];
			}
			else
			{
				TrainerGraphics = (new int[3] { 82, 86, 87 })[hmObjectIndex];
			}
		}
	}

	public void CreateHMObject(ObjectEventViewModel objectEventViewModel, ModelDelta token)
	{
		int scriptStart = (from obj in AllMapsModel.Create(model).SelectMany((MapBankModel bank) => bank).SelectMany((MapModel map) => map?.Events.Objects ?? new List<ObjectEventModel>())
			where obj.Graphics == trainerGraphics
			select obj.ScriptAddress).ToHistogram().MostCommonKey();
		objectEventViewModel.Graphics = trainerGraphics;
		objectEventViewModel.Elevation = 3;
		objectEventViewModel.MoveType = 8;
		int rangeX = (objectEventViewModel.RangeY = 0);
		objectEventViewModel.RangeX = rangeX;
		rangeX = (objectEventViewModel.TrainerRangeOrBerryID = 0);
		objectEventViewModel.TrainerType = rangeX;
		objectEventViewModel.ScriptAddress = scriptStart;
		objectEventViewModel.Flag = objectEventViewModel.ObjectID % 16 + 16;
	}

	private static bool GoodPointer(IDataModel model, int address)
	{
		if (address < 0 || address >= model.Count - 3)
		{
			return false;
		}
		address = model.ReadPointer(address);
		if (0 <= address)
		{
			return address < model.Count;
		}
		return false;
	}

	private int WriteText(ModelDelta token, string text)
	{
		List<byte> bytes = model.TextConverter.Convert(text, out var _);
		int start = model.FindFreeSpace(model.FreeSpaceStart, bytes.Count);
		token.ChangeData(model, start, bytes);
		return start;
	}

	private void UpdateObjectTemplateImage(TemplateType old = TemplateType.None)
	{
		if (selectedTemplate == TemplateType.None)
		{
			ObjectTemplateImage = GraphicsOptions[0];
		}
		else if (selectedTemplate.IsAny(TemplateType.Trainer, TemplateType.Npc, TemplateType.Tutor, TemplateType.Trade, TemplateType.Legendary, TemplateType.HMObject))
		{
			ObjectTemplateImage = GraphicsOptions[TrainerGraphics];
		}
		else if (selectedTemplate == TemplateType.Item)
		{
			ObjectTemplateImage = GraphicsOptions[ItemGraphics];
		}
		else if (selectedTemplate == TemplateType.Mart)
		{
			ObjectTemplateImage = GraphicsOptions[ClerkGraphics];
		}
		if (ObjectTemplateImage.PixelData.Length != 0)
		{
			ObjectTemplateImage = new ReadonlyPixelViewModel(ObjectTemplateImage.PixelWidth, ObjectTemplateImage.PixelHeight, ObjectTemplateImage.PixelData, ObjectTemplateImage.PixelData[0]);
		}
		ObjectTemplateImage = ObjectTemplateImage.AutoCrop();
		NotifyPropertyChanged("ObjectTemplateImage");
	}
}
