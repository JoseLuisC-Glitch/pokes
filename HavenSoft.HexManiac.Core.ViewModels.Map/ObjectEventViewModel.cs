using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class ObjectEventViewModel : BaseEventViewModel
{
	private readonly BlockMapViewModel parent;

	private readonly EventTemplate eventTemplate;

	private readonly BerryInfo berries;

	private readonly Action<int> gotoAddress;

	private string graphicsText;

	private bool showGraphicsAsText;

	public const string DynamicGraphicsStartConstant = "map.dynamicgfx.start";

	private IDisposable previousCategoryListener;

	private readonly FilteringComboOptions dynamicCategories = new FilteringComboOptions();

	private readonly ObservableCollection<VisualComboOption> dynamicOptions = new ObservableCollection<VisualComboOption>();

	private bool dynamicGraphicsLoaded;

	private int dynamicGraphicsIndex;

	private string rangeXY;

	private string scriptAddressText;

	private string flagText;

	private readonly IReadOnlyList<IPixelViewModel> overworldSprites;

	private ObservableCollection<VisualComboOption> options;

	private ObservableCollection<string> classOptions;

	private readonly FilteringComboOptions itemOptions = new FilteringComboOptions();

	private bool itemOptionsLoaded;

	public const string FindItemScriptConstant = "map.finditem.script";

	private TextEditorViewModel npcTextEditor;

	private readonly FilteringComboOptions trainerOptions = new FilteringComboOptions();

	private bool trainerOptionsLoaded;

	private TextEditorViewModel trainerContentEditor;

	private bool updatingTrainerContentEditor;

	private IPixelViewModel trainerSprite;

	private string trainerName;

	private TextEditorViewModel trainerBeforeText;

	private TextEditorViewModel trainerWinText;

	private TextEditorViewModel trainerAfterText;

	private string teamText;

	private StubCommand openTrainerData;

	private Lazy<MartEventContent> martContent;

	private string martContentText;

	private TextEditorViewModel martHelloEditor;

	private TextEditorViewModel martGoodbyeEditor;

	private Lazy<TutorEventContent> tutorContent;

	private TextEditorViewModel tutorInfoEditor;

	private TextEditorViewModel tutorWhichPokemonEditor;

	private TextEditorViewModel tutorFailedEditor;

	private TextEditorViewModel tutorSuccessEditor;

	private Lazy<TradeEventContent> tradeContent;

	private TextEditorViewModel tradeInitialText;

	private TextEditorViewModel tradeThanksText;

	private TextEditorViewModel tradeSuccessText;

	private TextEditorViewModel tradeFailedText;

	private TextEditorViewModel tradeWrongSpeciesText;

	private Lazy<LegendaryEventContent> legendaryContent;

	private string legendaryFlagText;

	private TextEditorViewModel cryText;

	private TextEditorViewModel sampleLegendClearScript;

	public static readonly IReadOnlyList<string> BerryStageNames = new string[7] { "Planted", "Sprouted", "Taller", "Flowering", "Has berries", "Trunk", "Budding" };

	/// <summary>
	/// Which frame of the berry's picture table the game shows (first frame of that stage's animation) for each growth stage,
	/// in the order of BerryStageNames: planted, sprouted, taller, flowering, berries, then the two save-compatibility stages
	/// (trunk, budding) that look like 'taller'.
	/// </summary>
	private static readonly int[] BerryFrameForStage = new int[7] { 0, 1, 3, 5, 7, 3, 3 };

	/// <summary>A picture of the tree at every growth stage, for the 'Growth' dropdown.</summary>
	private ObservableCollection<VisualComboOption> berryStageVisuals;

	private static int berryTreeMovementType = -2;

	private bool basicContentLoaded;

	private readonly ObservableCollection<EventTextViewModel> basicText = new ObservableCollection<EventTextViewModel>();

	private readonly ObservableCollection<int> basicItemAddresses = new ObservableCollection<int>();

	private readonly ObservableCollection<int> basicFlagAddresses = new ObservableCollection<int>();

	private readonly FilteringComboOptions basicItem = new FilteringComboOptions();

	private int basicFlag = -1;

	private string basicFlagText = string.Empty;

	private static readonly string[] QuestionMarkGlyph = new string[7] { ".###.", "#...#", "....#", "...#.", "..#..", ".....", "..#.." };

	private static readonly Dictionary<int, Point> facingVectors = new Dictionary<int, Point>
	{
		[7] = new Point(0, -1),
		[8] = new Point(0, 1),
		[9] = new Point(-1, 0),
		[10] = new Point(1, 0)
	};

	private ScriptParser parser => parent.ViewPort.Tools.CodeTool.ScriptParser;

	internal ScriptParser Parser => parser;

	public int Start => element.Start;

	public int ObjectID
	{
		get
		{
			return element.GetValue("id");
		}
		set
		{
			element.SetValue("id", value);
			NotifyPropertyChanged("ObjectID");
		}
	}

	public int Graphics
	{
		get
		{
			return element.GetValue("graphics");
		}
		set
		{
			element.SetValue("graphics", value);
			RaiseEventVisualUpdated();
			NotifyPropertyChanged("Graphics");
			NotifyPropertiesChanged("HasGraphicsInTransitionScript", "CanAddDynamicGraphicsToTransitionScript");
		}
	}

	public string GraphicsText
	{
		get
		{
			if (graphicsText != null)
			{
				return graphicsText;
			}
			graphicsText = Graphics.ToString();
			return graphicsText;
		}
		set
		{
			graphicsText = value;
			if (graphicsText.TryParseInt(out var result))
			{
				Graphics = result;
				NotifyPropertiesChanged("CanAddDynamicGraphicsToTransitionScript", "HasGraphicsInTransitionScript");
				if (HasGraphicsInTransitionScript)
				{
					LoadDynamicOverworldGraphicsCategories();
				}
			}
		}
	}

	public bool ShowGraphicsAsText
	{
		get
		{
			return showGraphicsAsText;
		}
		set
		{
			Set(ref showGraphicsAsText, value, (bool old) =>
			{
				graphicsText = null;
				NotifyPropertiesChanged("GraphicsText", "CanAddDynamicGraphicsToTransitionScript", "HasGraphicsInTransitionScript");
				if (value)
				{
					LoadDynamicOverworldGraphicsCategories();
				}
			}, "ShowGraphicsAsText");
		}
	}

	private int DynamicStart => GetDynamicGraphicsStart(element.Model);

	public bool CanAddDynamicGraphicsToTransitionScript
	{
		get
		{
			if (!HasGraphicsInTransitionScript && ShowGraphicsAsText)
			{
				return Graphics >= DynamicStart;
			}
			return false;
		}
	}

	public bool HasGraphicsInTransitionScript
	{
		get
		{
			if (!ShowGraphicsAsText)
			{
				return false;
			}
			MapScriptCollection mapScriptCollection = new MapScriptCollection(parent.ViewPort, eventTemplate);
			mapScriptCollection.Load(parent.GetMapModel());
			foreach (MapScriptViewModel script in mapScriptCollection.Scripts)
			{
				if (!(script.ScriptOptions[script.ScriptTypeIndex].Option != "Transition") && (from spot in Flags.GetAllScriptSpots(Element.Model, parser, new int[1] { script.ScriptAddress }, 22)
					where Element.Model.ReadMultiByteValue(spot.Address + 1, 2) == 16400 + Graphics - DynamicStart
					select spot).Count() > 0)
				{
					return true;
				}
			}
			return false;
		}
	}

	public FilteringComboOptions DynamicOverworldGraphicsCategories
	{
		get
		{
			EnsureDynamicGraphicsLoaded();
			return dynamicCategories;
		}
	}

	public int DynamicOverworldGraphicsSelectedIndex
	{
		get
		{
			EnsureDynamicGraphicsLoaded();
			return dynamicGraphicsIndex;
		}
		set
		{
			Set(ref dynamicGraphicsIndex, value, (int old) =>
			{
				UpdateDynamicOverworldGraphicsInScript();
			}, "DynamicOverworldGraphicsSelectedIndex");
		}
	}

	public ObservableCollection<VisualComboOption> DynamicOverworldOptions
	{
		get
		{
			EnsureDynamicGraphicsLoaded();
			return dynamicOptions;
		}
	}

	/// <summary>
	/// FireRed Only.
	/// Kind is either 0 or 255.
	/// If it's 255, then this is an 'offscreen' object, which is a copy of an object in a connected map.
	/// The trainerType and trainerRangeOrBerryID have the map and bank information, respectively.
	/// </summary>
	public bool HasKind => element.HasField("kind");

	public bool Kind
	{
		get
		{
			if (!element.TryGetValue("kind", out var value))
			{
				return false;
			}
			return value != 0;
		}
		set
		{
			if (element.HasField("kind"))
			{
				element.SetValue("kind", value ? 255 : 0);
			}
		}
	}

	public int MoveType
	{
		get
		{
			return element.GetValue("moveType");
		}
		set
		{
			element.SetValue("moveType", value);
			FacingOptions.Update(FacingOptions.AllOptions, MoveType);
			RaiseEventVisualUpdated();
			NotifyPropertyChanged("MoveType");
		}
	}

	public int RangeX
	{
		get
		{
			return element.GetValue("range") & 0xF;
		}
		set
		{
			element.SetValue("range", (RangeY << 4) | (value & 0xF));
			rangeXY = null;
			NotifyPropertyChanged("RangeXY");
			RaiseEventVisualUpdated();
		}
	}

	public int RangeY
	{
		get
		{
			return element.GetValue("range") >> 4;
		}
		set
		{
			element.SetValue("range", ((value & 0xF) << 4) | RangeX);
			rangeXY = null;
			NotifyPropertyChanged("RangeXY");
			RaiseEventVisualUpdated();
		}
	}

	public string RangeXY
	{
		get
		{
			if (rangeXY == null)
			{
				rangeXY = $"({RangeX}, {RangeY})";
			}
			return rangeXY;
		}
		set
		{
			rangeXY = value;
			string[] parts = value.Split(new char[4] { ',', ' ', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length == 2)
			{
				if (parts[0].TryParseInt(out var x) && parts[1].TryParseInt(out var y))
				{
					element.SetValue("range", ((y & 0xF) << 4) | (x & 0xF));
				}
				NotifyPropertyChanged("RangeX");
				NotifyPropertyChanged("RangeY");
				NotifyPropertyChanged("RangeXY");
				RaiseEventVisualUpdated();
			}
		}
	}

	public int TrainerType
	{
		get
		{
			return element.GetValue("trainerType");
		}
		set
		{
			element.SetValue("trainerType", value);
			NotifyPropertiesChanged("ShowBerryContent", "ShowTrainerContent", "ShowRematchTrainerContent", "ShowNoContent");
			NotifyPropertyChanged("TrainerType");
		}
	}

	public int TrainerRangeOrBerryID
	{
		get
		{
			return element.GetValue("trainerRangeOrBerryID");
		}
		set
		{
			element.SetValue("trainerRangeOrBerryID", value);
			RaiseEventVisualUpdated();
			berryStageVisuals = null;
			NotifyPropertiesChanged("ShowBerryContent", "BerryText", "HasBerrySpot", "HasNoBerrySpot", "SelectedBerry", "SelectedBerryStage", "BerryStageVisuals");
			NotifyPropertyChanged("TrainerRangeOrBerryID");
		}
	}

	public int ScriptAddress
	{
		get
		{
			return element.GetAddress("script");
		}
		set
		{
			element.SetAddress("script", value, writeDestinationFormat: false);
			UpdateScriptError(element.GetAddress("script"));
			NotifyPropertyChanged("ScriptAddress");
			trainerSprite = null;
			npcTextEditor = (trainerAfterText = (trainerBeforeText = (trainerWinText = (martHelloEditor = (martGoodbyeEditor = (tutorFailedEditor = (tutorInfoEditor = (tutorSuccessEditor = (tutorWhichPokemonEditor = (tradeFailedText = (tradeInitialText = (tradeSuccessText = (tradeThanksText = (cryText = (sampleLegendClearScript = null)))))))))))))));
			scriptAddressText = (martContentText = null);
			NotifyPropertiesChanged("ScriptAddressText", "ShowItemContents", "ItemContents", "ShowItemQuantity", "ItemQuantity", "ShowNpcText", "NpcTextEditor", "ShowTrainerContent", "TrainerClass", "TrainerSprite", "TrainerName", "TrainerBeforeTextEditor", "TrainerAfterTextEditor", "TrainerWinTextEditor", "TrainerTeam", "ShowRematchTrainerContent", "ShowMartContents", "MartHelloEditor", "MartContent", "MartGoodbyeEditor", "ShowTutorContent", "TutorInfoText", "TutorWhichPokemonText", "TutorFailedText", "TutorSucessText", "TutorNumber", "ShowTradeContent", "TradeFailedEditor", "TradeIndex", "TradeInitialEditor", "TradeSuccessEditor", "TradeThanksEditor", "TradeWrongSpeciesEditor", "ShowLegendaryContent", "Level", "LegendaryFlagText", "HasCryText", "CryEditor", "SampleLegendClearScript", "ShowBerryContent", "BerryText", "CanCreateScript");
		}
	}

	public bool CanGotoScript
	{
		get
		{
			if (0 <= ScriptAddress)
			{
				return ScriptAddress < element.Model.Count;
			}
			return false;
		}
	}

	public bool CanCreateScript
	{
		get
		{
			if (!IsValidScriptFreespace(ScriptAddress))
			{
				return ScriptAddress == -134217728;
			}
			return true;
		}
	}

	public string ScriptAddressText
	{
		get
		{
			if (scriptAddressText != null)
			{
				return scriptAddressText;
			}
			int value = element.GetAddress("script");
			return GetAddressText(value, ref scriptAddressText);
		}
		set
		{
			SetAddressText(value, ref scriptAddressText, "script", writeFormat: false);
			NotifyPropertyChanged("ScriptAddressText");
			trainerSprite = null;
			npcTextEditor = (trainerAfterText = (trainerBeforeText = (trainerWinText = (martHelloEditor = (martGoodbyeEditor = (tutorFailedEditor = (tutorInfoEditor = (tutorSuccessEditor = (tutorWhichPokemonEditor = (tradeFailedText = (tradeInitialText = (tradeSuccessText = (tradeThanksText = (cryText = (sampleLegendClearScript = null)))))))))))))));
			martContentText = null;
			NotifyPropertiesChanged("ScriptAddress", "ShowItemContents", "ItemContents", "ShowItemQuantity", "ItemQuantity", "ShowNpcText", "NpcTextEditor", "ShowTrainerContent", "TrainerClass", "TrainerSprite", "TrainerName", "TrainerBeforeTextEditor", "TrainerAfterTextEditor", "TrainerWinTextEditor", "TrainerTeam", "ShowRematchTrainerContent", "ShowMartContents", "MartHelloEditor", "MartContent", "MartGoodbyeEditor", "ShowTutorContent", "TutorInfoText", "TutorWhichPokemonText", "TutorFailedText", "TutorSucessText", "TutorNumber", "ShowTradeContent", "TradeFailedEditor", "TradeIndex", "TradeInitialEditor", "TradeSuccessEditor", "TradeThanksEditor", "TradeWrongSpeciesEditor", "ShowLegendaryContent", "Level", "LegendaryFlagText", "HasCryText", "CryEditor", "SampleLegendClearScript", "ShowBerryContent", "BerryText", "CanCreateScript");
			UpdateScriptError(ScriptAddress);
		}
	}

	public int Flag
	{
		get
		{
			return element.GetValue("flag");
		}
		set
		{
			element.SetValue("flag", value);
			NotifyPropertyChanged("Flag");
			flagText = null;
			NotifyPropertyChanged("FlagText", "SampleLegendClearScript");
		}
	}

	public string FlagText
	{
		get
		{
			if (flagText == null)
			{
				flagText = element.GetValue("flag").ToString("X4");
			}
			return flagText;
		}
		set
		{
			flagText = value;
			element.SetValue("flag", value.TryParseHex(out var result) ? result : 0);
			NotifyPropertyChanged("FlagText");
			NotifyPropertiesChanged("Flag", "SampleLegendClearScript", "CanGenerateNewFlag");
		}
	}

	public bool CanGenerateNewFlag => Flag == 0;

	public int Padding
	{
		get
		{
			if (!element.TryGetValue("padding", out var value))
			{
				return 0;
			}
			return value;
		}
		set
		{
			element.SetValue("padding", value);
			NotifyPropertyChanged("Padding");
		}
	}

	public IPixelViewModel DefaultOW { get; }

	public ObservableCollection<VisualComboOption> Options
	{
		get
		{
			if (options == null)
			{
				ObservableCollection<VisualComboOption> list = new ObservableCollection<VisualComboOption>();
				for (int i = 0; i < overworldSprites.Count; i++)
				{
					list.Add(VisualComboOption.CreateFromSprite(i.ToString(), overworldSprites[i].PixelData, overworldSprites[i].PixelWidth, i, 2.0, displayIndex: true));
				}
				options = list;
			}
			return options;
		}
	}

	public FilteringComboOptions FacingOptions { get; } = new FilteringComboOptions();

	public ObservableCollection<string> ClassOptions => classOptions ?? (classOptions = new ObservableCollection<string>(element.Model.GetOptions("data.trainers.classes.names")));

	public FilteringComboOptions ItemOptions
	{
		get
		{
			if (!itemOptionsLoaded)
			{
				itemOptionsLoaded = true;
				itemOptions.Update(ComboOption.Convert(element.Model.GetOptions("data.items.stats")), ItemContents);
				itemOptions.Bind("SelectedIndex", (FilteringComboOptions sender, PropertyChangedEventArgs e) =>
				{
					ItemContents = itemOptions.ModelValue;
				});
			}
			return itemOptions;
		}
	}

	/// <summary>
	/// pokeemerald-expansion's item balls all run the same script (Common_EventScript_FindItem) and keep the item
	/// in the event's 'berry id' field and the amount in the X range, so the item is changed without touching any script.
	/// </summary>
	public bool IsSharedScriptItemBall
	{
		get
		{
			if (element.Model.TryGetUnmappedConstant("map.finditem.script", out var script) && script >= 0)
			{
				return ScriptAddress == script;
			}
			return false;
		}
	}

	public bool ShowItemContents
	{
		get
		{
			if (!IsSharedScriptItemBall)
			{
				return EventTemplate.GetItemAddress(element.Model, this) != -134217728;
			}
			return true;
		}
	}

	public int ItemContents
	{
		get
		{
			if (IsSharedScriptItemBall)
			{
				return TrainerRangeOrBerryID;
			}
			int itemAddress = EventTemplate.GetItemAddress(element.Model, this);
			if (itemAddress == -134217728)
			{
				return -1;
			}
			return element.Model.ReadMultiByteValue(itemAddress, 2);
		}
		set
		{
			if (IsSharedScriptItemBall)
			{
				TrainerRangeOrBerryID = value;
				ItemOptions.Update(ItemOptions.AllOptions, value);
				NotifyPropertyChanged("ItemContents");
				return;
			}
			int itemAddress = EventTemplate.GetItemAddress(element.Model, this);
			if (itemAddress != -134217728)
			{
				element.Model.WriteMultiByteValue(itemAddress, 2, element.Token, value);
				ItemOptions.Update(ItemOptions.AllOptions, value);
				NotifyPropertyChanged("ItemContents");
			}
		}
	}

	public bool ShowItemQuantity => IsSharedScriptItemBall;

	public int ItemQuantity
	{
		get
		{
			if (RangeX != 0)
			{
				return RangeX;
			}
			return 1;
		}
		set
		{
			RangeX = value.LimitToRange(1, 15);
			NotifyPropertyChanged("ItemQuantity");
		}
	}

	public bool ShowNpcText => EventTemplate.GetNPCTextPointer(element.Model, this) != -134217728;

	public TextEditorViewModel NpcTextEditor => CreateTextEditor(ref npcTextEditor, () => EventTemplate.GetNPCTextPointer(element.Model, this), "NpcTextEditor");

	public FilteringComboOptions TrainerOptions
	{
		get
		{
			if (!trainerOptionsLoaded)
			{
				trainerOptionsLoaded = true;
				RefreshTrainerOptions();
				trainerOptions.Bind("SelectedIndex", (FilteringComboOptions options, PropertyChangedEventArgs args) =>
				{
					eventTemplate.UseTrainerFlag(trainerOptions.SelectedIndex);
					TrainerEventContent trainerContent = EventTemplate.GetTrainerContent(element.Model, this);
					element.Model.WriteMultiByteValue(trainerContent.TrainerIndexAddress, 2, () => element.Token, trainerOptions.SelectedIndex);
					TeamVisualizations.Clear();
					trainerSprite = null;
					trainerName = (teamText = null);
					trainerBeforeText = (trainerWinText = (trainerAfterText = null));
					NotifyPropertiesChanged("TrainerSprite", "TrainerName", "TrainerBeforeTextEditor", "TrainerWinTextEditor", "TrainerAfterTextEditor", "TrainerTeam", "TrainerClass");
				});
			}
			return trainerOptions;
		}
	}

	public bool ShowTrainerContent
	{
		get
		{
			if (EventTemplate.GetTrainerContent(element.Model, this) != null)
			{
				if (TrainerType == 0)
				{
					return IsBattleInsideScript;
				}
				return true;
			}
			return false;
		}
	}

	/// <summary>
	/// Rivals and gym leaders don't use the trainer-type fields: their (longer) script starts a trainerbattle somewhere after
	/// the dialogue. The trainer editor is still useful for them.
	/// </summary>
	public bool IsBattleInsideScript => EventTemplate.FindTrainerBattleInScript(element.Model, parser, this) != -134217728;

	public TextEditorViewModel TrainerContent
	{
		get
		{
			if (trainerContentEditor == null)
			{
				trainerContentEditor = new TextEditorViewModel
				{
					PreFormatter = ExpansionTrainerTeamRun.TeamFormatterFor(element.Model)
				};
				RefreshTrainerContentEditor();
				trainerContentEditor.Bind("Content", (TextEditorViewModel sender, PropertyChangedEventArgs e) =>
				{
					if (!updatingTrainerContentEditor)
					{
						TrainerTeam = sender.Content;
					}
				});
			}
			return trainerContentEditor;
		}
	}

	public int TrainerClass
	{
		get
		{
			TrainerEventContent trainerContent = EventTemplate.GetTrainerContent(element.Model, this);
			if (trainerContent == null)
			{
				return -1;
			}
			return element.Model[trainerContent.TrainerClassAddress];
		}
		set
		{
			TrainerEventContent trainerContent = EventTemplate.GetTrainerContent(element.Model, this);
			if (!(trainerContent == null))
			{
				element.Token.ChangeData(element.Model, trainerContent.TrainerClassAddress, (byte)value);
				List<ComboOption> options = TrainerOptions.AllOptions.ToList();
				options[trainerContent.TrainerIndex] = CreateOption(trainerContent.TrainerIndex, value, TrainerName);
				TrainerOptions.Update(options, trainerContent.TrainerIndex);
			}
		}
	}

	public IPixelViewModel TrainerSprite
	{
		get
		{
			if (trainerSprite != null)
			{
				return trainerSprite;
			}
			TrainerEventContent trainerContent = EventTemplate.GetTrainerContent(element.Model, this);
			if (trainerContent == null)
			{
				return null;
			}
			if (!trainerContent.TrainerSpriteAddress.InRange(0, element.Model.Count))
			{
				return null;
			}
			byte spriteIndex = element.Model[trainerContent.TrainerSpriteAddress];
			int spriteAddress = EventTemplate.GetTrainerSpriteAddress(element.Model, spriteIndex);
			if (!spriteAddress.InRange(0, element.Model.Count))
			{
				return null;
			}
			if (!(element.Model.GetNextRun(spriteAddress) is ISpriteRun spriteRun) || spriteRun.Start != spriteAddress)
			{
				return null;
			}
			return trainerSprite = ReadonlyPixelViewModel.Create(element.Model, spriteRun, useTransparency: true, 0.5);
		}
	}

	public string TrainerName
	{
		get
		{
			if (trainerName != null)
			{
				return trainerName;
			}
			TrainerEventContent trainerContent = EventTemplate.GetTrainerContent(element.Model, this);
			if (trainerContent == null)
			{
				return null;
			}
			string text = element.Model.TextConverter.Convert(element.Model, trainerContent.TrainerNameAddress, trainerContent.TrainerNameLength);
			return trainerName = text.Trim('"');
		}
		set
		{
			trainerName = value;
			TrainerEventContent trainerContent = EventTemplate.GetTrainerContent(element.Model, this);
			if (!(trainerContent == null))
			{
				List<byte> bytes = element.Model.TextConverter.Convert(value, out var _);
				int nameLength = trainerContent.TrainerNameLength;
				while (bytes.Count > nameLength)
				{
					bytes.RemoveAt(bytes.Count - 1);
					bytes[bytes.Count - 1] = byte.MaxValue;
				}
				while (bytes.Count < nameLength)
				{
					bytes.Add(0);
				}
				element.Token.ChangeData(element.Model, trainerContent.TrainerNameAddress, bytes);
				NotifyPropertyChanged("TrainerName");
				List<ComboOption> options = TrainerOptions.AllOptions.ToList();
				options[trainerContent.TrainerIndex] = CreateOption(trainerContent.TrainerIndex, element.Model[trainerContent.TrainerClassAddress], value);
				TrainerOptions.Update(options, trainerContent.TrainerIndex);
			}
		}
	}

	public TextEditorViewModel TrainerBeforeTextEditor => CreateTextEditor(ref trainerBeforeText, () => EventTemplate.GetTrainerContent(element.Model, this)?.BeforeTextPointer, "TrainerBeforeTextEditor");

	public TextEditorViewModel TrainerWinTextEditor => CreateTextEditor(ref trainerWinText, () => EventTemplate.GetTrainerContent(element.Model, this)?.WinTextPointer, "TrainerWinTextEditor");

	public TextEditorViewModel TrainerAfterTextEditor => CreateTextEditor(ref trainerAfterText, () => EventTemplate.GetTrainerContent(element.Model, this)?.AfterTextPointer, "TrainerAfterTextEditor");

	public string TrainerTeam
	{
		get
		{
			if (teamText != null)
			{
				return teamText;
			}
			TrainerEventContent trainerContent = EventTemplate.GetTrainerContent(element.Model, this);
			if (trainerContent == null)
			{
				return null;
			}
			int address = element.Model.ReadPointer(trainerContent.TeamPointer);
			if (address < 0 || address >= element.Model.Count)
			{
				return null;
			}
			if (!(element.Model.GetNextRun(address) is ITrainerTeamRun run))
			{
				return null;
			}
			if (run.Start != address)
			{
				return null;
			}
			if (TeamVisualizations.Count == 0)
			{
				UpdateTeamVisualizations(run);
			}
			return teamText = run.SerializeRun();
		}
		set
		{
			teamText = value;
			TrainerEventContent trainerContent = EventTemplate.GetTrainerContent(element.Model, this);
			if (trainerContent == null)
			{
				return;
			}
			int address = element.Model.ReadPointer(trainerContent.TeamPointer);
			if (address >= 0 && address < element.Model.Count && element.Model.GetNextRun(address) is ITrainerTeamRun run && run.Start == address)
			{
				IStreamRun newRun = run.DeserializeRun(value, element.Token, out IReadOnlyList<int> _, out IReadOnlyList<int> _);
				element.Model.ObserveRunWritten(element.Token, newRun);
				if (newRun.Start != run.Start)
				{
					DataMoved.Raise(this, new DataMovedEventArgs("Trainer Team", newRun.Start));
				}
				UpdateTeamVisualizations(newRun);
				NotifyPropertyChanged("TrainerTeam");
			}
		}
	}

	public ObservableCollection<IPixelViewModel> TeamVisualizations { get; } = new ObservableCollection<IPixelViewModel>();

	public ICommand OpenTrainerData => StubCommand(ref openTrainerData, () =>
	{
		TrainerEventContent trainerContent = EventTemplate.GetTrainerContent(element.Model, this);
		if (!(trainerContent == null))
		{
			gotoAddress(trainerContent.TrainerStart);
		}
	});

	public bool ShowRematchTrainerContent
	{
		get
		{
			if (TrainerType == 0)
			{
				return false;
			}
			ModelTable trainers = element.Model.GetTableModel("data.trainers.stats");
			if (trainers == null)
			{
				return false;
			}
			RematchTrainerEventContent content = EventTemplate.GetRematchTrainerContent(element.Model, parser, this);
			if (content == null)
			{
				return false;
			}
			ModelTable table = element.Model.GetTableModel("data.trainers.vsseeker") ?? element.Model.GetTableModel("data.trainers.rematches");
			if (table == null)
			{
				return false;
			}
			int rematchIndex = table.Count.Range().FirstOrDefault((int value) => table[value].GetValue(0) == content.TrainerID, -1);
			if (rematchIndex == -1)
			{
				return false;
			}
			TrainerTeams.Clear();
			for (int i = 0; i < table[rematchIndex].Table.ElementContent.Count; i++)
			{
				if (!(table[rematchIndex].Table.ElementContent[i] is ArrayRunEnumSegment seg) || seg.EnumName != "data.trainers.stats")
				{
					continue;
				}
				int trainerID = table[rematchIndex].GetValue(i);
				if (trainerID.InRange(1, trainers.Count))
				{
					TrainerTeams.Add(new TrainerTeamViewModel(element.Model, trainerID, () => element.Token));
				}
			}
			return true;
		}
	}

	public ObservableCollection<TrainerTeamViewModel> TrainerTeams { get; } = new ObservableCollection<TrainerTeamViewModel>();

	public bool ShowMartContents => martContent.Value != null;

	public string MartContent
	{
		get
		{
			if (martContentText != null)
			{
				return martContentText;
			}
			if (martContent.Value == null)
			{
				return null;
			}
			int martStart = element.Model.ReadPointer(martContent.Value.MartPointer);
			if (!(element.Model.GetNextRun(martStart) is IStreamRun stream))
			{
				return null;
			}
			IEnumerable<string> lines = from line in stream.SerializeRun().SplitLines()
				select line.Trim('"');
			return martContentText = Environment.NewLine.Join(lines);
		}
		set
		{
			martContentText = value;
			if (martContent.Value == null)
			{
				return;
			}
			int martStart = element.Model.ReadPointer(martContent.Value.MartPointer);
			if (element.Model.GetNextRun(martStart) is IStreamRun stream)
			{
				IStreamRun newStream = stream.DeserializeRun(value, Token, out IReadOnlyList<int> _, out IReadOnlyList<int> _);
				element.Model.ObserveRunWritten(Token, newStream);
				if (newStream.Start != stream.Start)
				{
					DataMoved.Raise(this, new DataMovedEventArgs("Mart", newStream.Start));
				}
			}
		}
	}

	public TextEditorViewModel MartHelloEditor => CreateTextEditor(ref martHelloEditor, () => martContent.Value?.HelloPointer, "MartHelloEditor");

	public TextEditorViewModel MartGoodbyeEditor => CreateTextEditor(ref martGoodbyeEditor, () => martContent.Value?.GoodbyePointer, "MartGoodbyeEditor");

	public bool ShowTutorContent
	{
		get
		{
			if (tutorContent.Value != null && TutorOptions.AllOptions == null)
			{
				string tutorList = (Flags.IsExpansion(element.Model) ? HardcodeTablesModel.GetMoveNameTable(element.Model) : "data.pokemon.moves.tutors");
				TutorOptions.Update(ComboOption.Convert(element.Model.GetOptions(tutorList)), TutorNumber);
				TutorOptions.Bind("SelectedIndex", (FilteringComboOptions sender, PropertyChangedEventArgs e) =>
				{
					TutorNumber = TutorOptions.SelectedIndex;
				});
			}
			return tutorContent.Value != null;
		}
	}

	public TextEditorViewModel TutorInfoText => CreateTextEditor(ref tutorInfoEditor, () => tutorContent.Value?.InfoPointer, "TutorInfoText");

	public TextEditorViewModel TutorWhichPokemonText => CreateTextEditor(ref tutorWhichPokemonEditor, () => tutorContent.Value?.WhichPokemonPointer, "TutorWhichPokemonText");

	public TextEditorViewModel TutorFailedText => CreateTextEditor(ref tutorFailedEditor, () => tutorContent.Value?.FailedPointer, "TutorFailedText");

	public TextEditorViewModel TutorSucessText => CreateTextEditor(ref tutorSuccessEditor, () => tutorContent.Value?.SuccessPointer, "TutorSucessText");

	public int TutorNumber
	{
		get
		{
			if (tutorContent.Value == null)
			{
				return -1;
			}
			return element.Model.ReadMultiByteValue(tutorContent.Value.TutorAddress, 2);
		}
		set
		{
			if (!(tutorContent.Value == null))
			{
				element.Model.WriteMultiByteValue(tutorContent.Value.TutorAddress, 2, Token, value);
				EventTemplate.UpdateTutorMoveName(element.Model, tutorContent.Value, value, Token);
			}
		}
	}

	public FilteringComboOptions TutorOptions { get; } = new FilteringComboOptions();

	public FilteringComboOptions TradeOptions { get; } = new FilteringComboOptions();

	public bool ShowTradeContent
	{
		get
		{
			if (tradeContent.Value != null && TradeOptions.AllOptions == null)
			{
				IReadOnlyList<string> pokenames = element.Model.GetOptions(HardcodeTablesModel.GetSpeciesNameTable(element.Model));
				List<string> options = new List<string>();
				foreach (ModelArrayElement trade in element.Model.GetTableModel("data.pokemon.trades"))
				{
					string giveField = (trade.HasField("give") ? "give" : "requested");
					if (!trade.TryGetValue("receive", out var receive) || !trade.TryGetValue(giveField, out var give) || give >= pokenames.Count || receive >= pokenames.Count)
					{
						options.Add(options.Count.ToString());
					}
					else
					{
						options.Add(pokenames[give] + " -> " + pokenames[receive]);
					}
				}
				TradeOptions.Update(ComboOption.Convert(options), TradeIndex);
				TradeOptions.Bind("SelectedIndex", (FilteringComboOptions sender, PropertyChangedEventArgs e) =>
				{
					TradeIndex = TradeOptions.SelectedIndex;
				});
			}
			return tradeContent.Value != null;
		}
	}

	public TextEditorViewModel TradeInitialEditor => CreateTextEditor(ref tradeInitialText, () => tradeContent.Value?.InfoPointer, "TradeInitialEditor");

	public TextEditorViewModel TradeThanksEditor => CreateTextEditor(ref tradeThanksText, () => tradeContent.Value?.ThanksPointer, "TradeThanksEditor");

	public TextEditorViewModel TradeSuccessEditor => CreateTextEditor(ref tradeSuccessText, () => tradeContent.Value?.SuccessPointer, "TradeSuccessEditor");

	public TextEditorViewModel TradeFailedEditor => CreateTextEditor(ref tradeFailedText, () => tradeContent.Value?.FailedPointer, "TradeFailedEditor");

	public TextEditorViewModel TradeWrongSpeciesEditor => CreateTextEditor(ref tradeWrongSpeciesText, () => tradeContent.Value?.WrongSpeciesPointer, "TradeWrongSpeciesEditor");

	public int TradeIndex
	{
		get
		{
			if (tradeContent.Value == null)
			{
				return -1;
			}
			return element.Model.ReadMultiByteValue(tradeContent.Value.TradeAddress, 2);
		}
		set
		{
			if (!(tradeContent.Value == null))
			{
				element.Model.WriteMultiByteValue(tradeContent.Value.TradeAddress, 2, Token, value);
			}
		}
	}

	public bool ShowLegendaryContent
	{
		get
		{
			LegendaryEventContent content = legendaryContent.Value;
			if (content != null && PokemonOptions.AllOptions == null)
			{
				IEnumerable<ComboOption> options = ComboOption.Convert(element.Model.GetOptions(HardcodeTablesModel.GetSpeciesNameTable(element.Model)));
				PokemonOptions.Update(options, element.Model.ReadMultiByteValue(content.SetWildBattle + 1, 2));
				PokemonOptions.Bind("SelectedIndex", (FilteringComboOptions sender, PropertyChangedEventArgs e) =>
				{
					element.Model.WriteMultiByteValue(content.Cry + 1, 2, element.Token, PokemonOptions.SelectedIndex);
					element.Model.WriteMultiByteValue(content.SetWildBattle + 1, 2, element.Token, PokemonOptions.SelectedIndex);
					foreach (int current in content.BufferPokemon)
					{
						element.Model.WriteMultiByteValue(current + 2, 2, element.Token, PokemonOptions.SelectedIndex);
					}
				});
			}
			if (content != null && HoldItemOptions.AllOptions == null)
			{
				IEnumerable<ComboOption> options2 = ComboOption.Convert(element.Model.GetOptions("data.items.stats"));
				HoldItemOptions.Update(options2, element.Model.ReadMultiByteValue(content.SetWildBattle + 4, 2));
				HoldItemOptions.Bind("SelectedIndex", (FilteringComboOptions sender, PropertyChangedEventArgs e) =>
				{
					element.Model.WriteMultiByteValue(content.SetWildBattle + 4, 2, element.Token, HoldItemOptions.SelectedIndex);
				});
			}
			return content != null;
		}
	}

	public FilteringComboOptions PokemonOptions { get; } = new FilteringComboOptions();

	public int Level
	{
		get
		{
			if (!(legendaryContent.Value == null))
			{
				return element.Model[legendaryContent.Value.SetWildBattle + 3];
			}
			return -1;
		}
		set
		{
			if (!(legendaryContent.Value == null))
			{
				element.Token.ChangeData(element.Model, legendaryContent.Value.SetWildBattle + 3, (byte)value);
			}
		}
	}

	public FilteringComboOptions HoldItemOptions { get; } = new FilteringComboOptions();

	public string LegendaryFlagText
	{
		get
		{
			if (legendaryContent.Value == null)
			{
				return null;
			}
			if (legendaryFlagText == null)
			{
				legendaryFlagText = element.Model.ReadMultiByteValue(legendaryContent.Value.SetFlag[0] + 1, 2).ToString("X4");
			}
			return legendaryFlagText;
		}
		set
		{
			if (legendaryContent.Value == null)
			{
				return;
			}
			legendaryFlagText = value;
			foreach (int flag in legendaryContent.Value.SetFlag)
			{
				element.Model.WriteMultiByteValue(flag + 1, 2, element.Token, value.TryParseHex(out var result) ? result : 0);
			}
			NotifyPropertyChanged("LegendaryFlagText");
			NotifyPropertyChanged("SampleLegendClearScript");
		}
	}

	public bool HasCryText => (legendaryContent.Value?.CryTextPointer ?? (-134217728)) != -134217728;

	public TextEditorViewModel CryEditor => CreateTextEditor(ref cryText, () => legendaryContent.Value?.CryTextPointer, "CryEditor");

	public TextEditorViewModel SampleLegendClearScript
	{
		get
		{
			string script = $"  # somewhere in your script\r\n  if.flag.clear.call 0x{LegendaryFlagText} <show>\r\n\r\n  # add this at the bottom\r\nshow:\r\n  clearflag 0x{FlagText}\r\n  return";
			if (sampleLegendClearScript == null)
			{
				sampleLegendClearScript = new TextEditorViewModel
				{
					LineCommentHeader = "#"
				};
				sampleLegendClearScript.Keywords.Add("if.flag.clear.call");
				sampleLegendClearScript.Keywords.Add("end");
				sampleLegendClearScript.Keywords.Add("clearflag");
				sampleLegendClearScript.Keywords.Add("return");
			}
			sampleLegendClearScript.Content = script;
			return sampleLegendClearScript;
		}
	}

	/// <summary>A berry tree: an object with the berry-tree movement type whose 'trainer range' field holds the tree id.</summary>
	public bool ShowBerryContent
	{
		get
		{
			if (TrainerType == 0 && TrainerRangeOrBerryID != 0)
			{
				return IsBerryTreeMovement(element.Model, MoveType);
			}
			return false;
		}
	}

	/// <summary>True when the new-game script plants something on this tree (so there's a setberrytree command to edit).</summary>
	public bool HasBerrySpot
	{
		get
		{
			if (ShowBerryContent)
			{
				return berries.BerryMap.ContainsKey(TrainerRangeOrBerryID);
			}
			return false;
		}
	}

	public bool HasNoBerrySpot
	{
		get
		{
			if (ShowBerryContent)
			{
				return !HasBerrySpot;
			}
			return false;
		}
	}

	public string BerryText
	{
		get
		{
			if (berries.BerryMap.TryGetValue(TrainerRangeOrBerryID, out BerrySpot spot) && spot.BerryID >= 0 && spot.BerryID < berries.BerryOptions.Count)
			{
				return berries.BerryOptions[spot.BerryID];
			}
			return "Unknown";
		}
	}

	public ObservableCollection<string> BerryOptions => berries.BerryOptions;

	/// <summary>Which berry the new-game script plants here. Changing it rewrites the setberrytree command.</summary>
	public int SelectedBerry
	{
		get
		{
			if (!berries.BerryMap.TryGetValue(TrainerRangeOrBerryID, out BerrySpot spot))
			{
				return -1;
			}
			return spot.BerryID;
		}
		set
		{
			if (value >= 0 && berries.BerryMap.TryGetValue(TrainerRangeOrBerryID, out BerrySpot spot) && spot.BerryID != value)
			{
				IDataModel model = element.Model;
				if (spot.Address + 3 < model.Count)
				{
					element.Token.ChangeData(model, spot.Address + 2, (byte)(value + berries.IdOffset));
					berries.BerryMap[TrainerRangeOrBerryID] = spot with
					{
						BerryID = value
					};
					berryStageVisuals = null;
					NotifyPropertiesChanged("SelectedBerry", "BerryText", "BerryStageVisuals");
					RaiseEventVisualUpdated();
				}
			}
		}
	}

	/// <summary>The growth stages this ROM's trees have: the vanilla games stop at 'Has berries', the expansion also has the trunk and budding stages.</summary>
	private int BerryStageCount => BerryTreeGraphics.StageCount(element.Model).LimitToRange(1, BerryStageNames.Count);

	public IReadOnlyList<string> BerryStageOptions => BerryStageNames.Take(BerryStageCount).ToList();

	/// <summary>How far along the tree is when the game starts (0 = planted ... 4 = has berries).</summary>
	public int SelectedBerryStage
	{
		get
		{
			if (!berries.BerryMap.TryGetValue(TrainerRangeOrBerryID, out BerrySpot spot))
			{
				return -1;
			}
			return (spot.Stage - 1).LimitToRange(0, BerryStageCount - 1);
		}
		set
		{
			if (value >= 0 && berries.BerryMap.TryGetValue(TrainerRangeOrBerryID, out BerrySpot spot) && spot.Stage != value + 1)
			{
				IDataModel model = element.Model;
				if (spot.Address + 3 < model.Count)
				{
					element.Token.ChangeData(model, spot.Address + 3, (byte)(value + 1));
					berries.BerryMap[TrainerRangeOrBerryID] = spot with
					{
						Stage = value + 1
					};
					NotifyPropertyChanged("SelectedBerryStage");
					RaiseEventVisualUpdated();
				}
			}
		}
	}

	public ObservableCollection<VisualComboOption> BerryStageVisuals
	{
		get
		{
			if (berryStageVisuals != null)
			{
				return berryStageVisuals;
			}
			ObservableCollection<VisualComboOption> options = (berryStageVisuals = new ObservableCollection<VisualComboOption>());
			if (!berries.BerryMap.TryGetValue(TrainerRangeOrBerryID, out BerrySpot spot))
			{
				return options;
			}
			for (int stage = 0; stage < BerryStageCount; stage++)
			{
				IPixelViewModel image = RenderBerryStage(element.Model, spot.BerryID, stage);
				if (image == null)
				{
					options.Add(VisualComboOption.CreateFromSprite(BerryStageNames[stage], new short[256], 16, stage));
				}
				else
				{
					options.Add(VisualComboOption.CreateFromSprite(BerryStageNames[stage], image.PixelData, image.PixelWidth, stage, 2.0));
				}
			}
			return options;
		}
	}

	public bool ShowNoContent
	{
		get
		{
			if (ScriptAddress > 0)
			{
				if (!ShowItemContents && !ShowNpcText && !ShowTrainerContent && !ShowRematchTrainerContent && !ShowMartContents && !ShowTutorContent && !ShowTradeContent && !ShowLegendaryContent)
				{
					return !ShowBerryContent;
				}
				return false;
			}
			return false;
		}
	}

	public ObservableCollection<EventTextViewModel> BasicText
	{
		get
		{
			EnsureBasicContent();
			return basicText;
		}
	}

	public ObservableCollection<int> BasicItemAddresses
	{
		get
		{
			EnsureBasicContent();
			return basicItemAddresses;
		}
	}

	public ObservableCollection<int> BasicFlagAddresses
	{
		get
		{
			EnsureBasicContent();
			return basicFlagAddresses;
		}
	}

	public FilteringComboOptions BasicItem
	{
		get
		{
			EnsureBasicContent();
			return basicItem;
		}
	}

	public bool HasBasicItem => (BasicItem.AllOptions?.Count ?? 0) > 0;

	public int BasicFlag
	{
		get
		{
			EnsureBasicContent();
			return basicFlag;
		}
		set
		{
			Set(ref basicFlag, value, (int old) =>
			{
				NotifyPropertyChanged("HasBasicFlag");
			}, "BasicFlag");
		}
	}

	public bool HasBasicFlag => BasicFlag != -1;

	public string BasicFlagText
	{
		get
		{
			EnsureBasicContent();
			return basicFlagText;
		}
		set
		{
			Set(ref basicFlagText, value, (string old) =>
			{
				if (basicFlagText.TryParseHex(out var result))
				{
					foreach (int current in BasicFlagAddresses)
					{
						element.Model.WriteMultiByteValue(current, 2, Token, result);
					}
					basicFlag = result;
					NotifyPropertyChanged("BasicFlag");
				}
			}, "BasicFlagText");
		}
	}

	public override int TopOffset => 16 - (EventRender?.PixelHeight ?? 0);

	public override int LeftOffset => (16 - (EventRender?.PixelWidth ?? 0)) / 2;

	/// <summary>The View menu choice for how graphics-variable events are drawn. Shared by every map (saved with the settings).</summary>
	public static GraphicsVariableDisplay GraphicsVariableDisplay { get; set; } = GraphicsVariableDisplay.ScriptSprite;

	public event EventHandler<DataMovedEventArgs> DataMoved;

	/// <summary>
	/// The first of the 16 'graphics variable' ids (OBJ_EVENT_GFX_VAR_0): their picture is whatever the var holds at runtime.
	/// It is 240 in the vanilla games, but pokeemerald-expansion has far more sprites, so its ROM metadata says where they start.
	/// </summary>
	public static int GetDynamicGraphicsStart(IDataModel model)
	{
		if (!model.TryGetUnmappedConstant("map.dynamicgfx.start", out var start) || start <= 0)
		{
			return 240;
		}
		return start;
	}

	/// <summary>true for the 16 graphics-variable ids (OBJ_EVENT_GFX_VAR_0 .. OBJ_EVENT_GFX_VAR_F).</summary>
	public static bool IsDynamicGraphics(IDataModel model, int graphics)
	{
		int start = GetDynamicGraphicsStart(model);
		if (graphics >= start)
		{
			return graphics < start + 16;
		}
		return false;
	}

	public void AddDynamicGraphicsToTransitionScript()
	{
		if (HasGraphicsInTransitionScript)
		{
			return;
		}
		MapScriptCollection scripts = new MapScriptCollection(parent.ViewPort, eventTemplate);
		scripts.Load(parent.GetMapModel());
		bool transitionScriptFound = false;
		foreach (MapScriptViewModel script in scripts.Scripts)
		{
			if (!(script.ScriptOptions[script.ScriptTypeIndex].Option != "Transition"))
			{
				transitionScriptFound = true;
				CodeTool? codeTool = parent.ViewPort.Tools.CodeTool;
				parent.ViewPort.GotoScript(script.ScriptAddress);
				CodeBody body = codeTool.Contents[0];
				body.Content = $"setvar gfx{Graphics - DynamicStart} 18" + Environment.NewLine + body.Content;
				GraphicsVariableSprites.Invalidate(element.Model);
				break;
			}
		}
		if (!transitionScriptFound)
		{
			scripts.AddScript();
			scripts.Scripts.Last().ScriptTypeIndex = 2;
			AddDynamicGraphicsToTransitionScript();
		}
	}

	/// <summary>The first sprite that a script of this map gives to the graphics variable of this event (-1 if none does).</summary>
	private int FindGraphicsVariableSpriteInMap()
	{
		if (parent == null)
		{
			return -1;
		}
		return GraphicsVariableSprites.InMap(element.Model, parser, parent.GetMapModel()).For(Graphics - DynamicStart).DefaultIfEmpty(-1)
			.First();
	}

	/// <summary>The first sprite that a script of this map gives to any graphics variable (-1 if none does).</summary>
	private int FindAnyGraphicsVariableSpriteInMap()
	{
		if (parent == null)
		{
			return -1;
		}
		return GraphicsVariableSprites.InMap(element.Model, parser, parent.GetMapModel()).Any().DefaultIfEmpty(-1)
			.First();
	}

	public int PullValueFromTransitionScript()
	{
		MapScriptCollection mapScriptCollection = new MapScriptCollection(parent.ViewPort, eventTemplate);
		mapScriptCollection.Load(parent.GetMapModel());
		foreach (MapScriptViewModel script in mapScriptCollection.Scripts)
		{
			if (!(script.ScriptOptions[script.ScriptTypeIndex].Option != "Transition"))
			{
				ScriptSpot spot = (from scriptSpot in Flags.GetAllScriptSpots(Element.Model, parser, new int[1] { script.ScriptAddress }, 22)
					where Element.Model.ReadMultiByteValue(scriptSpot.Address + 1, 2) == 16400 + Graphics - DynamicStart
					select scriptSpot).FirstOrDefault();
				if ((object)spot != null)
				{
					_ = dynamicCategories.SelectedIndex;
					return element.Model.ReadMultiByteValue(spot.Address + 3, 2);
				}
			}
		}
		return -1;
	}

	public void UpdateDynamicOverworldGraphicsInScript()
	{
		if (!dynamicGraphicsLoaded || dynamicGraphicsIndex == -1)
		{
			return;
		}
		MapScriptCollection mapScriptCollection = new MapScriptCollection(parent.ViewPort, eventTemplate);
		mapScriptCollection.Load(parent.GetMapModel());
		foreach (MapScriptViewModel script in mapScriptCollection.Scripts)
		{
			if (script.ScriptOptions[script.ScriptTypeIndex].Option != "Transition")
			{
				continue;
			}
			ScriptSpot spot = (from scriptSpot in Flags.GetAllScriptSpots(Element.Model, parser, new int[1] { script.ScriptAddress }, 22)
				where Element.Model.ReadMultiByteValue(scriptSpot.Address + 1, 2) == 16400 + Graphics - DynamicStart
				select scriptSpot).FirstOrDefault();
			if ((object)spot != null)
			{
				int categoryIndex = dynamicCategories.SelectedIndex;
				int dynamicOffset = 0;
				if (dynamicCategories.FilteredOptions[categoryIndex].Text == "Pokemon Icons")
				{
					dynamicOffset = 10000;
				}
				if (dynamicCategories.FilteredOptions[categoryIndex].Text == "Expanded Overworld Sprites")
				{
					dynamicOffset = 20000;
				}
				if (Element.Model.ReadMultiByteValue(spot.Address + 3, 2) != dynamicGraphicsIndex + dynamicOffset)
				{
					Element.Model.WriteMultiByteValue(spot.Address + 3, 2, Token, dynamicGraphicsIndex + dynamicOffset);
					GraphicsVariableSprites.Invalidate(Element.Model);
					RaiseEventVisualUpdated();
				}
			}
		}
	}

	private void LoadDynamicOverworldGraphicsCategories()
	{
		dynamicGraphicsLoaded = true;
		List<string> options = new List<string>();
		if (Element.Model.GetTable("graphics.overworld.sprites") != null)
		{
			options.Add("Overworld Sprites");
		}
		if (Element.Model.GetTable("graphics.overworld.pokemon") != null)
		{
			options.Add("Pokemon Icons");
		}
		if (Element.Model.GetTable("graphics.overworld.sprites20k") != null)
		{
			options.Add("Expanded Overworld Sprites");
		}
		if (options.Count == 0)
		{
			return;
		}
		MapScriptCollection mapScriptCollection = new MapScriptCollection(parent.ViewPort, eventTemplate);
		mapScriptCollection.Load(parent.GetMapModel());
		int selectedIndex = 0;
		foreach (MapScriptViewModel script in mapScriptCollection.Scripts)
		{
			if (script.ScriptOptions[script.ScriptTypeIndex].Option != "Transition")
			{
				continue;
			}
			ScriptSpot spot = (from scriptSpot in Flags.GetAllScriptSpots(Element.Model, parser, new int[1] { script.ScriptAddress }, 22)
				where Element.Model.ReadMultiByteValue(scriptSpot.Address + 1, 2) == 16400 + Graphics - DynamicStart
				select scriptSpot).FirstOrDefault();
			if ((object)spot != null)
			{
				int num = Element.Model.ReadMultiByteValue(spot.Address + 3, 2) / 10000;
				if (num == 0)
				{
					selectedIndex = options.IndexOf("Overworld Sprites");
				}
				if (num == 1)
				{
					selectedIndex = options.IndexOf("Pokemon Icons");
				}
				if (num == 2)
				{
					selectedIndex = options.IndexOf("Expanded Overworld Sprites");
				}
				if (selectedIndex == -1)
				{
					selectedIndex = 0;
				}
			}
		}
		previousCategoryListener?.Dispose();
		dynamicCategories.Update(options.Select((string option, int i) => new ComboOption(option, i)), selectedIndex);
		LoadDynamicOverworldGraphicsOptions();
		previousCategoryListener = dynamicCategories.Bind("SelectedIndex", (FilteringComboOptions filteringComboOptions, PropertyChangedEventArgs args) =>
		{
			LoadDynamicOverworldGraphicsOptions();
		});
	}

	private void LoadDynamicOverworldGraphicsOptions()
	{
		IDataModel model = element.Model;
		switch (dynamicCategories.FilteredOptions[dynamicCategories.SelectedIndex].Text)
		{
		case "Overworld Sprites":
			dynamicOptions.Clear();
			foreach (VisualComboOption option in Options)
			{
				dynamicOptions.Add(VisualComboOption.CreateFromSprite(option.Text, option.PixelData, option.PixelWidth, option.Index, 2.0, displayIndex: true));
			}
			DynamicOverworldGraphicsSelectedIndex = PullValueFromTransitionScript();
			break;
		case "Pokemon Icons":
		{
			int index2 = -1;
			dynamicOptions.Clear();
			foreach (ModelArrayElement mon in new ModelTable(model, model.GetTable("graphics.overworld.pokemon")))
			{
				index2++;
				if (model.GetNextRun(mon.GetAddress("sprite")) is ISpriteRun run2)
				{
					ReadonlyPixelViewModel sprite2 = ReadonlyPixelViewModel.Create(model, run2);
					sprite2 = ReadonlyPixelViewModel.Crop(sprite2, 0, 0, sprite2.PixelWidth, sprite2.PixelWidth);
					dynamicOptions.Add(VisualComboOption.CreateFromSprite(index2.ToString(), sprite2.PixelData, sprite2.PixelWidth, index2, 2.0, displayIndex: true));
				}
			}
			DynamicOverworldGraphicsSelectedIndex = PullValueFromTransitionScript() - 10000;
			break;
		}
		case "Expanded Overworld Sprites":
		{
			int index = -1;
			dynamicOptions.Clear();
			foreach (ModelArrayElement item in new ModelTable(model, model.GetTable("graphics.overworld.sprites20k")))
			{
				index++;
				ModelTable sprites = item.GetSubTable("sprites");
				if (sprites != null && model.GetNextRun(sprites[0].GetAddress("sprite")) is ISpriteRun run)
				{
					ReadonlyPixelViewModel sprite = ReadonlyPixelViewModel.Create(model, run);
					dynamicOptions.Add(VisualComboOption.CreateFromSprite(index.ToString(), sprite.PixelData, sprite.PixelWidth, index, 2.0, displayIndex: true));
				}
			}
			DynamicOverworldGraphicsSelectedIndex = PullValueFromTransitionScript() - 20000;
			break;
		}
		}
	}

	private void EnsureDynamicGraphicsLoaded()
	{
		if (!dynamicGraphicsLoaded && showGraphicsAsText)
		{
			LoadDynamicOverworldGraphicsCategories();
		}
	}

	public void GotoScript()
	{
		SetDestinationFormat();
		gotoAddress(ScriptAddress);
	}

	public void CreateScript()
	{
		int start = ((ScriptAddress == -134217728 || !IsValidScriptFreespace(ScriptAddress)) ? element.Model.FindFreeSpace(element.Model.FreeSpaceStart, 16) : ScriptAddress);
		Token.ChangeData(element.Model, start, new byte[4] { 106, 90, 108, 2 });
		ScriptAddress = start;
		SetDestinationFormat();
		gotoAddress(start);
	}

	public void GenerateNewFlag()
	{
		Flag = eventTemplate.FindNextUnusedFlag();
		NotifyPropertiesChanged("FlagText", "CanGenerateNewFlag");
	}

	/// <summary>
	/// Keep the team editor in sync with the team (for example, after picking a different trainer).
	/// Without this, the editor keeps showing the previous trainer's team, and editing it would write that team into the new trainer.
	/// </summary>
	private void RefreshTrainerContentEditor()
	{
		if (trainerContentEditor == null)
		{
			return;
		}
		string text = TrainerTeam ?? string.Empty;
		if (trainerContentEditor.Content == text)
		{
			return;
		}
		updatingTrainerContentEditor = true;
		try
		{
			trainerContentEditor.Content = text;
		}
		finally
		{
			updatingTrainerContentEditor = false;
		}
	}

	public void RefreshTrainerOptions()
	{
		ModelTable trainerTable = element.Model.GetTableModel("data.trainers.stats");
		IReadOnlyList<string> trainers = element.Model.GetOptions("data.trainers.stats");
		if (trainerTable != null)
		{
			TrainerEventContent trainerContent = EventTemplate.GetTrainerContent(element.Model, this);
			List<ComboOption> options = new List<ComboOption>();
			TrainerLayout layout = TrainerLayout.For(trainerTable.Run);
			for (int i = 0; i < trainers.Count; i++)
			{
				options.Add(CreateOption(i, element.Model[trainerTable[i].Start + layout.ClassOffset], trainers[i]));
			}
			trainerOptions.Update(options, trainerContent?.TrainerIndex ?? 0);
		}
	}

	private void UpdateTeamVisualizations(IStreamRun team)
	{
		TeamVisualizations.Clear();
		if (team == null)
		{
			return;
		}
		foreach (IPixelViewModel vis in team.Visualizations)
		{
			TeamVisualizations.Add(vis);
		}
	}

	public static ComboOption CreateOption(IReadOnlyList<string> classOptions, int index, int trainerClass, string name)
	{
		return new ComboOption($"{index} - {classOptions[trainerClass.LimitToRange(0, classOptions.Count - 1)]} {name}", index);
	}

	private ComboOption CreateOption(int index, int trainerClass, string name)
	{
		return CreateOption(ClassOptions, index, trainerClass, name);
	}

	public IReadOnlyList<AutocompleteItem> GetTrainerAutocomplete(string line, int lineIndex, int characterIndex)
	{
		TrainerEventContent trainerContent = EventTemplate.GetTrainerContent(element.Model, this);
		if (trainerContent == null)
		{
			return null;
		}
		int address = element.Model.ReadPointer(trainerContent.TeamPointer);
		if (address < 0 || address >= element.Model.Count)
		{
			return null;
		}
		if (!(element.Model.GetNextRun(address) is ITrainerTeamRun run))
		{
			return null;
		}
		if (run.Start != address)
		{
			return null;
		}
		return run.GetAutoCompleteOptions(line, lineIndex, characterIndex);
	}

	public void GotoRematches()
	{
		if (element.Model.GetTableModel("data.trainers.stats") == null)
		{
			return;
		}
		RematchTrainerEventContent content = EventTemplate.GetRematchTrainerContent(element.Model, parser, this);
		if (content == null)
		{
			return;
		}
		ModelTable table = element.Model.GetTableModel("data.trainers.vsseeker") ?? element.Model.GetTableModel("data.trainers.rematches");
		if (table != null)
		{
			int rematchIndex = table.Count.Range().FirstOrDefault((int i) => table[i].GetValue(0) == content.TrainerID, -1);
			if (rematchIndex != -1)
			{
				gotoAddress(table[rematchIndex].Start);
			}
		}
	}

	public void ReplaceRematchScript()
	{
		RematchTrainerEventContent content = EventTemplate.GetRematchTrainerContent(element.Model, parser, this);
		if (!(content == null))
		{
			string before = "<auto>";
			string win = "<auto>";
			string after = "<auto>";
			if (content.BeforeTextPointer != -134217728)
			{
				before = $"<{content.BeforeTextPointer:X6}>";
			}
			if (content.WinTextPointer != -134217728)
			{
				win = $"<{content.WinTextPointer:X6}>";
			}
			if (content.AfterTextPointer != -134217728)
			{
				after = $"<{content.AfterTextPointer:X6}>";
			}
			string nl = Environment.NewLine;
			StringBuilder script = new StringBuilder();
			StringBuilder stringBuilder = script;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(20, 3, stringBuilder);
			handler.AppendLiteral("trainerbattle 0 ");
			handler.AppendFormatted(content.TrainerID);
			handler.AppendLiteral(" 0 ");
			handler.AppendFormatted(before);
			handler.AppendLiteral(" ");
			handler.AppendFormatted(win);
			stringBuilder2.AppendLine(ref handler);
			if (before == "<auto>")
			{
				stringBuilder = script;
				StringBuilder stringBuilder3 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(14, 2, stringBuilder);
				handler.AppendLiteral("{");
				handler.AppendFormatted(nl);
				handler.AppendLiteral("Let's fight!");
				handler.AppendFormatted(nl);
				handler.AppendLiteral("}");
				stringBuilder3.AppendLine(ref handler);
			}
			if (win == "<auto>")
			{
				stringBuilder = script;
				StringBuilder stringBuilder4 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(10, 2, stringBuilder);
				handler.AppendLiteral("{");
				handler.AppendFormatted(nl);
				handler.AppendLiteral("You win!");
				handler.AppendFormatted(nl);
				handler.AppendLiteral("}");
				stringBuilder4.AppendLine(ref handler);
			}
			stringBuilder = script;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(14, 1, stringBuilder);
			handler.AppendLiteral("loadpointer 0 ");
			handler.AppendFormatted(after);
			stringBuilder5.AppendLine(ref handler);
			if (after == "<auto>")
			{
				stringBuilder = script;
				StringBuilder stringBuilder6 = stringBuilder;
				handler = new StringBuilder.AppendInterpolatedStringHandler(8, 2, stringBuilder);
				handler.AppendLiteral("{");
				handler.AppendFormatted(nl);
				handler.AppendLiteral("Later!");
				handler.AppendFormatted(nl);
				handler.AppendLiteral("}");
				stringBuilder6.AppendLine(ref handler);
			}
			script.AppendLine("callstd 6");
			script.AppendLine("end");
			string scriptText = script.ToString();
			byte[] compiled = parser.CompileWithoutErrors(Token, element.Model, ScriptAddress, ref scriptText);
			Token.ChangeData(element.Model, ScriptAddress, compiled);
			parser.FormatScript<XSERun>(Token, element.Model, ScriptAddress);
			NotifyPropertiesChanged("ShowRematchTrainerContent", "ShowTrainerContent", "TrainerClass", "TrainerSprite", "TrainerName", "TrainerBeforeTextEditor", "TrainerAfterTextEditor", "TrainerWinTextEditor", "TrainerTeam");
		}
	}

	public IReadOnlyList<AutocompleteItem> GetMartAutocomplete(string line, int lineIndex, int characterIndex)
	{
		if (martContent.Value == null)
		{
			return null;
		}
		int martStart = element.Model.ReadPointer(martContent.Value.MartPointer);
		if (!(element.Model.GetNextRun(martStart) is IStreamRun stream))
		{
			return null;
		}
		return stream.GetAutoCompleteOptions(line, lineIndex, characterIndex);
	}

	public void GotoTutors()
	{
		string table = (Flags.IsExpansion(element.Model) ? HardcodeTablesModel.GetMoveNameTable(element.Model) : "data.pokemon.moves.tutors");
		ModelTable tutors = element.Model.GetTableModel(table);
		if (tutors != null && TutorNumber >= 0 && TutorNumber < tutors.Count)
		{
			gotoAddress(tutors[TutorNumber].Start);
		}
	}

	public void GotoTrades()
	{
		gotoAddress(element.Model.GetTableModel("data.pokemon.trades")[TradeIndex].Start);
	}

	public void GotoPokemon()
	{
		gotoAddress(element.Model.GetTableModel(HardcodeTablesModel.GetSpeciesNameTable(element.Model))[PokemonOptions.SelectedIndex].Start);
	}

	public void GotoHoldItem()
	{
		gotoAddress(element.Model.GetTableModel("data.items.stats")[HoldItemOptions.SelectedIndex].Start);
	}

	public void GotoBerryCode()
	{
		if (berries.BerryMap.TryGetValue(TrainerRangeOrBerryID, out BerrySpot spot))
		{
			gotoAddress(spot.Address);
			return;
		}
		int script = element.Model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "scripts.newgame.berries");
		if (script < 0)
		{
			script = element.Model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, "scripts.newgame.setflags");
		}
		if (script >= 0)
		{
			gotoAddress(script);
		}
	}

	/// <summary>
	/// Berry trees don't use their own graphics: the game draws gBerries[berry].treePicTable with the tree's growth stage.
	/// Returns null if this object isn't a berry tree the editor knows about.
	/// </summary>
	private IPixelViewModel RenderBerryTree(IDataModel model)
	{
		if (TrainerType != 0 || TrainerRangeOrBerryID == 0)
		{
			return null;
		}
		if (!IsBerryTreeMovement(model, MoveType))
		{
			return null;
		}
		if (!berries.BerryMap.TryGetValue(TrainerRangeOrBerryID, out BerrySpot spot))
		{
			return null;
		}
		return RenderBerryStage(model, spot.BerryID, spot.Stage - 1);
	}

	/// <param name="stage">0 = planted ... 6 = budding</param>
	public static IPixelViewModel RenderBerryStage(IDataModel model, int berryIndex, int stage)
	{
		if (!BerryTreeGraphics.TryGetTables(model, berryIndex, out var picTable, out var slots))
		{
			return null;
		}
		stage = stage.LimitToRange(0, Math.Min(BerryFrameForStage.Length, BerryTreeGraphics.StageCount(model)) - 1);
		int frame = BerryFrameForStage[stage];
		int frameCount;
		for (frameCount = 0; frameCount < 16 && picTable + frameCount * 8 + 8 <= model.Count && model.ReadPointer(picTable + frameCount * 8) >= 0; frameCount++)
		{
			int num = model.ReadMultiByteValue(picTable + frameCount * 8 + 4, 2);
			if (num <= 0 || num > 4096)
			{
				break;
			}
		}
		if (frameCount == 0)
		{
			return null;
		}
		frame = Math.Min(frame, frameCount - 1);
		int data = model.ReadPointer(picTable + frame * 8);
		int size = model.ReadMultiByteValue(picTable + frame * 8 + 4, 2);
		int heightTiles = size / 32 / 2;
		if (heightTiles <= 0 || data < 0 || data + size > model.Count)
		{
			return null;
		}
		ModelTable palettes = model.GetTableModel("graphics.overworld.palettes");
		int slot = ((slots + stage < model.Count) ? (model[slots + stage] - 2) : (-1));
		IReadOnlyList<short> palette = null;
		if (palettes != null && slot >= 0 && slot < palettes.Count && model.GetNextRun(palettes[slot].GetAddress("pal")) is IPaletteRun paletteRun)
		{
			palette = paletteRun.GetPalette(model, 0);
		}
		if (palette == null)
		{
			palette = TileViewModel.CreateDefaultPalette(16);
		}
		palette = SpriteTool.CreatePaletteWithUniqueTransparentColor(palette);
		int width = 16;
		int height = heightTiles * 8;
		short[] pixels = new short[width * height];
		for (int t = 0; t < 2 * heightTiles; t++)
		{
			int tx = t % 2 * 8;
			int ty = t / 2 * 8;
			for (int y = 0; y < 8; y++)
			{
				for (int x = 0; x < 8; x++)
				{
					byte b = model[data + t * 32 + y * 4 + x / 2];
					int index = ((x % 2 == 0) ? (b & 0xF) : (b >> 4));
					pixels[(ty + y) * width + tx + x] = palette[index];
				}
			}
		}
		return new ReadonlyPixelViewModel(width, height, pixels, palette[0]);
	}

	private static bool IsBerryTreeMovement(IDataModel model, int moveType)
	{
		if (berryTreeMovementType == -2)
		{
			berryTreeMovementType = 57;
			string[] array = new string[2] { "objectmovementtypes", "FacingOptions" };
			foreach (string listName in array)
			{
				if (model.TryGetList(listName, out ValidationList types))
				{
					int index = types.FindIndex((string name) => name?.Replace("_", "").Contains("BerryTree", StringComparison.OrdinalIgnoreCase) ?? false);
					if (index >= 0)
					{
						berryTreeMovementType = index;
						break;
					}
				}
			}
		}
		return moveType == berryTreeMovementType;
	}

	private void EnsureBasicContent()
	{
		if (!basicContentLoaded)
		{
			basicContentLoaded = true;
			if (ShowNoContent)
			{
				FillBasicContent();
			}
		}
	}

	private void FillBasicContent()
	{
		BasicText.Clear();
		foreach (ScriptSpot spot in Flags.GetAllScriptSpots(Element.Model, parser, new int[1] { ScriptAddress }, 15))
		{
			EventTextViewModel eventTextViewModel = new EventTextViewModel();
			eventTextViewModel.PointerAddress = spot.Address + 2;
			eventTextViewModel.Text.Content = GetText(spot.Address + 2);
			EventTextViewModel element = eventTextViewModel;
			element.Text.Bind("Content", (TextEditorViewModel editor, PropertyChangedEventArgs e) =>
			{
				int num = SetText(spot.Address + 2, editor.Content, "Unknown", "BasicText");
				if (num != -1)
				{
					element.PointerAddress = num;
				}
			});
			BasicText.Add(element);
		}
		BasicItemAddresses.Clear();
		List<byte> filter = new List<byte>();
		foreach (IScriptLine line in parser.DependsOn("data.items.stats"))
		{
			if (line is MacroScriptLine macro && macro.Args[0] is SilentMatchArg silent)
			{
				filter.Add(silent.ExpectedValue);
			}
			if (line is ScriptLine)
			{
				filter.Add(line.LineCode[0]);
			}
		}
		List<int> spots = new List<int>();
		int item = -1;
		foreach (ScriptSpot spot2 in Flags.GetAllScriptSpots(base.element.Model, parser, new int[1] { ScriptAddress }, includeMacros: true, filter.ToArray()))
		{
			int offset = spot2.Address + spot2.Line.Args.Until((IScriptArg arg) => arg.EnumTableName == "data.items.stats").Sum((IScriptArg arg) => arg.Length(Element.Model, -1)) + spot2.Line.LineCode.Count;
			int chosenItem = Element.Model.ReadMultiByteValue(offset, 2);
			if (item == -1 || item == chosenItem)
			{
				item = chosenItem;
				spots.Add(offset);
				continue;
			}
			spots.Clear();
			break;
		}
		if (spots.Count > 0)
		{
			BasicItem.Update(ComboOption.Convert(base.element.Model.GetOptions("data.items.stats")), item);
			foreach (int address in spots.Distinct())
			{
				BasicItemAddresses.Add(address);
			}
			BasicItem.Bind("SelectedIndex", (FilteringComboOptions sender, PropertyChangedEventArgs e) =>
			{
				foreach (int current in BasicItemAddresses)
				{
					base.element.Model.WriteMultiByteValue(current, 2, Token, sender.SelectedIndex);
				}
			});
		}
		BasicFlagAddresses.Clear();
		spots.Clear();
		int flag = -1;
		foreach (ScriptSpot allScriptSpot in Flags.GetAllScriptSpots(base.element.Model, parser, new int[1] { ScriptAddress }, false, 41, 42, 43))
		{
			int offset2 = allScriptSpot.Address + 1;
			int chosenFlag = base.element.Model.ReadMultiByteValue(offset2, 2);
			if (flag == -1 || flag == chosenFlag)
			{
				flag = chosenFlag;
				spots.Add(offset2);
				continue;
			}
			spots.Clear();
			break;
		}
		if (spots.Count <= 0)
		{
			return;
		}
		BasicFlag = flag;
		foreach (int address2 in spots.Distinct())
		{
			BasicFlagAddresses.Add(address2);
		}
		basicFlagText = flag.ToString("X4");
	}

	private string GetText(ref string cache, int? pointer)
	{
		if (cache != null)
		{
			return cache;
		}
		if (!pointer.HasValue)
		{
			return null;
		}
		return cache = GetText(pointer.Value);
	}

	private void SetText(ref string cache, int? pointer, string value, string type, [CallerMemberName] string propertyName = null)
	{
		cache = value;
		if (pointer.HasValue)
		{
			int newStart = base.SetText(pointer.Value, value, propertyName);
			if (newStart != -1)
			{
				DataMoved.Raise(this, new DataMovedEventArgs(type, newStart));
			}
		}
	}

	private string GetText(int? pointer)
	{
		if (!pointer.HasValue)
		{
			return null;
		}
		return base.GetText(pointer.Value);
	}

	private int SetText(int? pointer, string value, string type, [CallerMemberName] string propertyName = null)
	{
		if (!pointer.HasValue)
		{
			return -1;
		}
		int newStart = base.SetText(pointer.Value, value, propertyName);
		if (newStart != -1)
		{
			DataMoved.Raise(this, new DataMovedEventArgs(type, newStart));
		}
		return newStart;
	}

	public ObjectEventViewModel(BlockMapViewModel parent, Action<int> gotoAddress, ModelArrayElement objectEvent, EventTemplate eventTemplate, IReadOnlyList<IPixelViewModel> sprites, IPixelViewModel defaultSprite, BerryInfo berries)
		: base(objectEvent, "objectCount")
	{
		this.parent = parent;
		this.gotoAddress = gotoAddress;
		this.eventTemplate = eventTemplate;
		this.berries = berries;
		overworldSprites = sprites;
		DefaultOW = defaultSprite;
		showGraphicsAsText = Graphics >= sprites.Count;
		objectEvent.Model.TryGetList("FacingOptions", out ValidationList list);
		FacingOptions.Update(ComboOption.Convert(list), MoveType);
		FacingOptions.Bind("SelectedIndex", (FilteringComboOptions sender, PropertyChangedEventArgs e) =>
		{
			if (FacingOptions.SelectedIndex >= 0)
			{
				MoveType = FacingOptions.ModelValue;
			}
		});
		tutorContent = new Lazy<TutorEventContent>(() => EventTemplate.GetTutorContent(element.Model, parser, this));
		martContent = new Lazy<MartEventContent>(() => EventTemplate.GetMartContent(element.Model, parser, this));
		tradeContent = new Lazy<TradeEventContent>(() => EventTemplate.GetTradeContent(element.Model, parser, ScriptAddress));
		legendaryContent = new Lazy<LegendaryEventContent>(() => EventTemplate.GetLegendaryEventContent(element.Model, parser, this));
		UpdateScriptError(ScriptAddress);
		PropertyChanged += (object? sender, PropertyChangedEventArgs e) =>
		{
			if (e.PropertyName == "TrainerTeam")
			{
				RefreshTrainerContentEditor();
			}
		};
	}

	public override void Render(IDataModel model, LayoutModel layout)
	{
		ITableRun ows = model.GetTable("graphics.overworld.sprites");
		ModelTable owTable = ((ows == null) ? null : new ModelTable(model, ows.Start));
		int facing = MoveType switch
		{
			7 => 1, 
			9 => 2, 
			10 => 3, 
			76 => 76, 
			_ => 0, 
		};
		if (parent != null)
		{
			GraphicsVariableSprites.RegisterParser(model, parser);
		}
		EventRender = RenderBerryTree(model) ?? Render(model, owTable, DefaultOW, Graphics, facing, FindGraphicsVariableSpriteInMap, FindAnyGraphicsVariableSpriteInMap);
		NotifyPropertyChanged("EventRender");
	}

	/// <param name="facing">(0, 1, 2, 3) = (down, up, left, right)</param>
	/// <param name="dynamicSprites">For a graphics variable: the sprite that a script of the map gives to this variable (-1 if none does).</param>
	/// <param name="dynamicFallback">For a graphics variable: a sprite that a script of the map gives to any graphics variable (-1 if none does).</param>
	public static IPixelViewModel Render(IDataModel model, ModelTable owTable, IPixelViewModel defaultOW, int index, int facing, Func<int> dynamicSprites, Func<int> dynamicFallback = null)
	{
		if (IsDynamicGraphics(model, index))
		{
			return RenderDynamicGraphics(model, owTable, defaultOW, index, dynamicSprites, dynamicFallback);
		}
		ModelTable dataTable;
		if (index.InRange(10000, 20000))
		{
			dataTable = model.GetTableModel("graphics.overworld.pokemon");
			index -= 10000;
		}
		else if (index.InRange(20000, 30000))
		{
			dataTable = model.GetTableModel("graphics.overworld.sprites20k");
			index -= 20000;
		}
		else
		{
			if (owTable == null || index >= owTable.Count)
			{
				return defaultOW;
			}
			dataTable = owTable[index].GetSubTable("data");
			index = 0;
		}
		if (dataTable == null)
		{
			return defaultOW;
		}
		if (index >= dataTable.Count)
		{
			return defaultOW;
		}
		ModelArrayElement data = dataTable[index];
		ModelTable sprites = data.GetSubTable("sprites");
		int requestedFacing = -1;
		bool invisible = false;
		bool flip = false;
		int graphicsAddress;
		if (sprites == null)
		{
			graphicsAddress = data.GetAddress("sprite");
			if (graphicsAddress == -134217728)
			{
				return defaultOW;
			}
		}
		else
		{
			invisible = facing == 76;
			flip = facing == 3;
			if (facing == 3)
			{
				facing = 2;
			}
			requestedFacing = facing;
			if (facing >= sprites.Count)
			{
				facing = 0;
			}
			graphicsAddress = sprites.Run.Start;
		}
		int pointerAddress = data.Start;
		ISpriteRun graphicsRun = model.GetNextRun(graphicsAddress) as ISpriteRun;
		IPaletteRun paletteRun = graphicsRun.FindRelatedPalettes(model, pointerAddress).FirstOrDefault();
		if (facing != -1 && sprites != null)
		{
			graphicsAddress = sprites[facing].GetAddress("sprite");
			graphicsRun = model.GetNextRun(graphicsAddress) as ISpriteRun;
		}
		if (graphicsRun == null)
		{
			return defaultOW;
		}
		if (paletteRun == null)
		{
			return defaultOW;
		}
		IPixelViewModel ow = ReadonlyPixelViewModel.Create(model, graphicsRun, paletteRun, useTransparency: true);
		ow = ((sprites != null) ? CropToFrame(ow, data.GetValue("width"), data.GetValue("height"), sprites.Count, requestedFacing) : ReadonlyPixelViewModel.Crop(ow, 0, 0, ow.PixelWidth, ow.PixelHeight / 2));
		if (invisible)
		{
			ow = BaseEventViewModel.BuildInvisibleEventRender(ow);
		}
		if (flip)
		{
			ow = ow.ReflectX();
		}
		return ow;
	}

	/// <summary>
	/// A sprite whose frames are all in one tall image (pokeemerald-expansion 'relative frames': the player characters, the bike, surfing, fishing, ...)
	/// is a single list entry that is several frames high. Only one frame is shown: the facing it is drawn with (down, up, left) or the first frame (down).
	/// The size of one frame is the width and height the sprite declares.
	/// </summary>
	public static IPixelViewModel CropToFrame(IPixelViewModel image, int frameWidth, int frameHeight, int listCount, int facing)
	{
		if (image == null || frameWidth <= 0 || frameHeight <= 0)
		{
			return image;
		}
		frameWidth = (frameWidth + 7) / 8 * 8;
		frameHeight = (frameHeight + 7) / 8 * 8;
		if (image.PixelHeight <= frameHeight)
		{
			return image;
		}
		int frames = image.PixelHeight / frameHeight;
		int frame = ((listCount == 1 && facing > 0 && facing < frames && facing < 3) ? facing : 0);
		return ReadonlyPixelViewModel.Crop(image, 0, frame * frameHeight, Math.Min(frameWidth, image.PixelWidth), frameHeight);
	}

	private static IPixelViewModel RenderDynamicGraphics(IDataModel model, ModelTable owTable, IPixelViewModel defaultOW, int index, Func<int> mapSprite, Func<int> mapAnySprite)
	{
		int variable = index - GetDynamicGraphicsStart(model);
		return ChooseDynamicPicture(GraphicsVariableDisplay, defaultOW, () =>
		{
			IPixelViewModel firstPokemonIcon = GetFirstPokemonIcon(model);
			return (firstPokemonIcon == null || firstPokemonIcon.PixelWidth <= 0) ? null : firstPokemonIcon;
		}, () => GetDynamicPlaceholder(model, owTable, defaultOW), new Func<IEnumerable<int>>[3]
		{
			() => new int[1] { mapSprite?.Invoke() ?? (-1) },
			() => GraphicsVariableSprites.Everywhere(model).For(variable),
			() => new int[1] { mapAnySprite?.Invoke() ?? (-1) }
		}, (int sprite) =>
		{
			if (!CanRenderSprite(model, owTable, sprite))
			{
				return (IPixelViewModel)null;
			}
			IPixelViewModel pixelViewModel = Render(model, owTable, defaultOW, sprite, 0, () => -1);
			return (pixelViewModel != defaultOW) ? pixelViewModel : null;
		});
	}

	/// <summary>
	/// The picture of a graphics-variable event for the chosen display mode. The pieces that cost something are only asked for when the mode needs them.
	/// </summary>
	/// <param name="questionMark">The question mark picture of the original HexManiacAdvance.</param>
	/// <param name="firstPokemon">The first frame of the icon of the first Pokemon of the Pokedex (null if there is none).</param>
	/// <param name="placeholder">The blacked-out sprite with a question mark.</param>
	/// <param name="candidates">Where to look for the sprite a script gives to the variable, best place first: each gives the sprites in the order the scripts name them.</param>
	/// <param name="renderSprite">The first frame of a sprite as a script names it (null if this ROM cannot draw it).</param>
	public static IPixelViewModel ChooseDynamicPicture(GraphicsVariableDisplay mode, IPixelViewModel questionMark, Func<IPixelViewModel> firstPokemon, Func<IPixelViewModel> placeholder, IEnumerable<Func<IEnumerable<int>>> candidates, Func<int, IPixelViewModel> renderSprite)
	{
		switch (mode)
		{
		case GraphicsVariableDisplay.QuestionMark:
			return questionMark ?? placeholder();
		case GraphicsVariableDisplay.FirstPokemonIcon:
			return firstPokemon?.Invoke() ?? questionMark ?? placeholder();
		case GraphicsVariableDisplay.BlackedOutQuestionMark:
			return placeholder();
		default:
			foreach (Func<IEnumerable<int>> candidate in candidates)
			{
				foreach (int sprite in candidate())
				{
					IPixelViewModel picture = renderSprite(sprite);
					if (picture != null)
					{
						return picture;
					}
				}
			}
			return placeholder();
		}
	}

	/// <summary>True if 'sprite' (as a script writes it: a list index, +10000 for a Pokemon icon, +20000 for the expanded sprites) names a sprite this ROM has.</summary>
	private static bool CanRenderSprite(IDataModel model, ModelTable owTable, int sprite)
	{
		if (sprite < 0 || IsDynamicGraphics(model, sprite))
		{
			return false;
		}
		if (sprite.InRange(10000, 20000))
		{
			ModelTable mons = model.GetTableModel("graphics.overworld.pokemon");
			if (mons != null)
			{
				return sprite - 10000 < mons.Count;
			}
			return false;
		}
		if (sprite.InRange(20000, 30000))
		{
			ModelTable big = model.GetTableModel("graphics.overworld.sprites20k");
			if (big != null)
			{
				return sprite - 20000 < big.Count;
			}
			return false;
		}
		if (owTable != null)
		{
			return sprite < owTable.Count;
		}
		return false;
	}

	/// <summary>The first frame of the icon of the first Pokemon of the Pokedex (species 1), drawn like the question mark picture, or null if the ROM has no Pokemon icons.</summary>
	public static IPixelViewModel GetFirstPokemonIcon(IDataModel model)
	{
		return model.CurrentCacheScope.GetOrAdd("first-pokemon-icon", () => BlockMapViewModel.GetPokemonIconAsSprite(model, 1) ?? new ReadonlyPixelViewModel(0, 0, null, -1));
	}

	/// <summary>
	/// What a dynamic-graphics object looks like before the script says which sprite it is: a blacked-out
	/// regular NPC with a small question mark on it.
	/// </summary>
	private static IPixelViewModel GetDynamicPlaceholder(IDataModel model, ModelTable owTable, IPixelViewModel defaultOW)
	{
		return model.CurrentCacheScope.GetOrAdd("dynamic-graphics-placeholder", () => BuildDynamicPlaceholder(model, owTable, defaultOW));
	}

	private static IPixelViewModel BuildDynamicPlaceholder(IDataModel model, ModelTable owTable, IPixelViewModel defaultOW)
	{
		IPixelViewModel person = null;
		if (owTable != null)
		{
			List<int> preferred = new List<int>();
			if (model.TryGetList("objecteventgfx", out ValidationList names))
			{
				string[] array = new string[4] { "BOY_1", "LITTLE_BOY", "MAN_1", "WOMAN_1" };
				foreach (string name in array)
				{
					int i2 = names.FindIndex((string n) => n == name);
					if (i2 >= 0)
					{
						preferred.Add(i2);
					}
				}
			}
			preferred.AddRange(new int[4] { 7, 11, 16, 19 });
			foreach (int i3 in preferred)
			{
				if (i3 >= owTable.Count)
				{
					continue;
				}
				try
				{
					IPixelViewModel candidate = Render(model, owTable, defaultOW, i3, 0, () => -1);
					if (candidate != null && candidate != defaultOW && candidate.PixelWidth == 16 && candidate.PixelHeight >= 24)
					{
						person = candidate;
						break;
					}
				}
				catch (Exception)
				{
				}
			}
		}
		if (person == null)
		{
			short[] generic = new short[512];
			short transparentColor = UncompressedPaletteColor.Pack(31, 0, 31);
			for (int i4 = 0; i4 < generic.Length; i4++)
			{
				generic[i4] = transparentColor;
			}
			for (int y = 4; y < 14; y++)
			{
				for (int x = 4; x < 12; x++)
				{
					generic[y * 16 + x] = 0;
				}
			}
			for (int y2 = 14; y2 < 29; y2++)
			{
				for (int x2 = 3; x2 < 13; x2++)
				{
					generic[y2 * 16 + x2] = 0;
				}
			}
			person = new ReadonlyPixelViewModel(16, 32, generic, transparentColor);
		}
		int width = person.PixelWidth;
		int height = person.PixelHeight;
		short transparent = person.Transparent;
		short[] data = new short[width * height];
		for (int i5 = 0; i5 < data.Length; i5++)
		{
			short pixel = person.PixelData[i5];
			data[i5] = (short)((transparent != -1 && pixel == transparent) ? transparent : 0);
		}
		int left = (width - 5) / 2;
		int top = Math.Max(0, height - 32) + 11;
		for (int y3 = 0; y3 < QuestionMarkGlyph.Length; y3++)
		{
			for (int x3 = 0; x3 < 5; x3++)
			{
				if (QuestionMarkGlyph[y3][x3] == '#')
				{
					int i = left + x3;
					int num = top + y3;
					int px = i;
					int py = num;
					if (px >= 0 && px < width && py >= 0 && py < height)
					{
						data[py * width + px] = short.MaxValue;
					}
				}
			}
		}
		return new ReadonlyPixelViewModel(width, height, data, transparent);
	}

	public void ClearUnused()
	{
		element.SetValue(2, 0);
		element.SetValue(12, 0);
	}

	public bool ShouldHighlight(int x, int y)
	{
		if (TrainerType != 0 && facingVectors.TryGetValue(MoveType, out var vector))
		{
			int x2 = X;
			int y2 = Y;
			int xx = x2;
			int yy = y2;
			int range = TrainerRangeOrBerryID;
			if (Math.Sign(y - yy) == vector.Y && Math.Sign(x - xx) == vector.X && Math.Abs(y - yy) <= range && Math.Abs(x - xx) <= range)
			{
				return true;
			}
		}
		else
		{
			if (!MoveType.IsAny(2, 3, 4, 5, 6))
			{
				return false;
			}
			if (Math.Abs(x - X) <= RangeX && Math.Abs(y - Y) <= RangeY)
			{
				return true;
			}
		}
		return false;
	}

	private void SetDestinationFormat()
	{
		IFormattedRun existingRun = element.Model.GetNextRun(ScriptAddress);
		if (existingRun.Start == ScriptAddress && existingRun is NoInfoRun)
		{
			element.Model.ObserveRunWritten(Token, new XSERun(ScriptAddress));
		}
	}

	private TextEditorViewModel CreateTextEditor(ref TextEditorViewModel field, Func<int?> source, [CallerMemberName] string propertyName = null)
	{
		if (field != null)
		{
			return field;
		}
		string text = GetText(source());
		if (text == null)
		{
			return null;
		}
		TextEditorViewModel newEditor = new TextEditorViewModel(syntaxHighlighting: false)
		{
			Content = text
		};
		newEditor.Bind("Content", (TextEditorViewModel editor, PropertyChangedEventArgs e) =>
		{
			SetText(source(), editor.Content, "Text", propertyName);
			UpdateTextErrorContent(editor);
		});
		return field = UpdateTextErrorContent(newEditor);
	}

	private TextEditorViewModel UpdateTextErrorContent(TextEditorViewModel editor)
	{
		editor.ErrorLocations.Clear();
		editor.ErrorLocations.AddRange(Element.Model.TextConverter.GetOverflow(editor.Content, 214));
		return editor;
	}
}
