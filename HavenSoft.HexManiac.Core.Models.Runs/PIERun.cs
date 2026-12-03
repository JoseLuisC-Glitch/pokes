using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs;

/// <summary>
/// Represents a pokemon item effect.
/// See https://www.pokecommunity.com/showthread.php?p=6745155#post6745155
/// </summary>
public class PIERun : BaseRun, IStreamRun, IFormattedRun, ISearchTreePayload, IAppendToBuilderRun
{
	private class EditScope : IDisposable
	{
		public ModelDelta ChangeToken { get; private set; }

		public PIERun Result { get; set; }

		public EditScope(ModelDelta token, PIERun initialResult)
		{
			ModelDelta modelDelta = (ChangeToken = token);
			PIERun pIERun = (Result = initialResult);
		}

		public void Dispose()
		{
			ChangeToken = null;
			Result.editScope = null;
		}
	}

	public const string SharedFormatString = "`pie`";

	private readonly IDataModel model;

	private bool hasArgByte;

	private bool hasLowHappinessByte;

	private bool hasMidHappinessByte;

	private bool hasHighHappinessByte;

	public const sbyte HealthRestore_Max = -1;

	public const sbyte HealthRestore_Half = -2;

	public const sbyte HealthRestore_FromLevelUp = -3;

	private HashSet<int> changedAddresses;

	private EditScope editScope;

	public bool HealInfatuation
	{
		get
		{
			return GetBit(Start, 7);
		}
		set
		{
			SetBit(Start, 7, value);
		}
	}

	public bool ApplyToFirstPokemonOnly
	{
		get
		{
			return GetBit(Start, 6);
		}
		set
		{
			SetBit(Start, 6, value);
		}
	}

	public sbyte DireHit
	{
		get
		{
			bool bit = GetBit(Start, 5);
			bool low = GetBit(Start, 4);
			return (sbyte)((bit ? 2 : 0) + (low ? 1 : 0));
		}
		set
		{
			bool high = value > 1;
			bool low = value % 2 == 1;
			SetBit(Start, 5, high);
			SetBit(Start, 4, low);
		}
	}

	public int AttackStatIncrease
	{
		get
		{
			return GetLow(Start);
		}
		set
		{
			SetLow(Start, value);
		}
	}

	public int SpeedStatIncrease
	{
		get
		{
			return GetLow(Start + 1);
		}
		set
		{
			SetLow(Start + 1, value);
		}
	}

	public int DefenseStatIncrease
	{
		get
		{
			return GetHigh(Start + 1);
		}
		set
		{
			SetHigh(Start + 1, value);
		}
	}

	public int SpecialAttackStatIncrease
	{
		get
		{
			return GetLow(Start + 2);
		}
		set
		{
			SetLow(Start + 2, value);
		}
	}

	public int AccuracyStatIncrease
	{
		get
		{
			return GetHigh(Start + 2);
		}
		set
		{
			SetHigh(Start + 2, value);
		}
	}

	public bool GuardSpec
	{
		get
		{
			return GetBit(Start + 3, 7);
		}
		set
		{
			SetBit(Start + 3, 7, value);
		}
	}

	public bool LevelUp
	{
		get
		{
			return GetBit(Start + 3, 6);
		}
		set
		{
			SetBit(Start + 3, 6, value);
		}
	}

	public bool ClearSleep
	{
		get
		{
			return GetBit(Start + 3, 5);
		}
		set
		{
			SetBit(Start + 3, 5, value);
		}
	}

	public bool ClearPoison
	{
		get
		{
			return GetBit(Start + 3, 4);
		}
		set
		{
			SetBit(Start + 3, 4, value);
		}
	}

	public bool ClearBurn
	{
		get
		{
			return GetBit(Start + 3, 3);
		}
		set
		{
			SetBit(Start + 3, 3, value);
		}
	}

	public bool ClearIce
	{
		get
		{
			return GetBit(Start + 3, 2);
		}
		set
		{
			SetBit(Start + 3, 2, value);
		}
	}

	public bool ClearParalyze
	{
		get
		{
			return GetBit(Start + 3, 1);
		}
		set
		{
			SetBit(Start + 3, 1, value);
		}
	}

	public bool ClearConfusion
	{
		get
		{
			return GetBit(Start + 3, 0);
		}
		set
		{
			SetBit(Start + 3, 0, value);
		}
	}

	public bool IncreaseHpEv
	{
		get
		{
			return GetBit(Start + 4, 0);
		}
		set
		{
			SetBit(Start + 4, 0, value);
		}
	}

	public bool IncreaseAttackEv
	{
		get
		{
			return GetBit(Start + 4, 1);
		}
		set
		{
			SetBit(Start + 4, 1, value);
		}
	}

	public bool HealHealth
	{
		get
		{
			return GetBit(Start + 4, 2);
		}
		set
		{
			SetBit(Start + 4, 2, value);
		}
	}

	public bool HealPowerPoints
	{
		get
		{
			return GetBit(Start + 4, 3);
		}
		set
		{
			SetBit(Start + 4, 3, value);
		}
	}

	public bool RequireAttackSelection
	{
		get
		{
			return GetBit(Start + 4, 4);
		}
		set
		{
			SetBit(Start + 4, 4, value);
		}
	}

	public bool IncreaseMaxPowerPoints
	{
		get
		{
			return GetBit(Start + 4, 5);
		}
		set
		{
			SetBit(Start + 4, 5, value);
		}
	}

	public bool ReviveAndHeal
	{
		get
		{
			return GetBit(Start + 4, 6);
		}
		set
		{
			SetBit(Start + 4, 6, value);
		}
	}

	public bool EvolutionStone
	{
		get
		{
			return GetBit(Start + 4, 7);
		}
		set
		{
			SetBit(Start + 4, 7, value);
		}
	}

	public bool ChangeHappinessWhenGreaterThan200
	{
		get
		{
			return GetBit(Start + 5, 7);
		}
		set
		{
			SetBit(Start + 5, 7, value);
		}
	}

	public bool ChangeHappinessWhenBetween100And199
	{
		get
		{
			return GetBit(Start + 5, 6);
		}
		set
		{
			SetBit(Start + 5, 6, value);
		}
	}

	public bool ChangeHappinessWhenLessThan100
	{
		get
		{
			return GetBit(Start + 5, 5);
		}
		set
		{
			SetBit(Start + 5, 5, value);
		}
	}

	public bool IncreasePowerPointsToMax
	{
		get
		{
			return GetBit(Start + 5, 4);
		}
		set
		{
			SetBit(Start + 5, 4, value);
		}
	}

	public bool IncreaseSpecialAttackEv
	{
		get
		{
			return GetBit(Start + 5, 3);
		}
		set
		{
			SetBit(Start + 5, 3, value);
		}
	}

	public bool IncreaseSpecialDefenseEv
	{
		get
		{
			return GetBit(Start + 5, 2);
		}
		set
		{
			SetBit(Start + 5, 2, value);
		}
	}

	public bool IncreaseSpeedEv
	{
		get
		{
			return GetBit(Start + 5, 1);
		}
		set
		{
			SetBit(Start + 5, 1, value);
		}
	}

	public bool IncreaseDefenseEv
	{
		get
		{
			return GetBit(Start + 5, 0);
		}
		set
		{
			SetBit(Start + 5, 0, value);
		}
	}

	public bool HasArg => hasArgByte;

	public short Arg
	{
		get
		{
			short value = (sbyte)model[Start + 6];
			if (value < -3)
			{
				value += 256;
			}
			return value;
		}
		set
		{
			editScope.ChangeToken.ChangeData(model, Start + 6, (byte)value);
		}
	}

	public bool HasLowHappinessByte => hasLowHappinessByte;

	public sbyte LowHappinessChange
	{
		get
		{
			return (sbyte)model[Start + 6 + (HasArg ? 1 : 0)];
		}
		set
		{
			editScope.ChangeToken.ChangeData(model, Start + 6 + (HasArg ? 1 : 0), (byte)value);
		}
	}

	public bool HasMidHappinessByte => hasMidHappinessByte;

	public sbyte MidHappinessChange
	{
		get
		{
			return (sbyte)model[Start + 6 + (HasArg ? 1 : 0) + (HasLowHappinessByte ? 1 : 0)];
		}
		set
		{
			editScope.ChangeToken.ChangeData(model, Start + 6 + (HasArg ? 1 : 0) + (HasLowHappinessByte ? 1 : 0), (byte)value);
		}
	}

	public bool HasHighHappinessByte => hasHighHappinessByte;

	public sbyte HighHappinessChange
	{
		get
		{
			return (sbyte)model[Start + 6 + (HasArg ? 1 : 0) + (HasLowHappinessByte ? 1 : 0) + (HasMidHappinessByte ? 1 : 0)];
		}
		set
		{
			editScope.ChangeToken.ChangeData(model, Start + 6 + (HasArg ? 1 : 0) + (HasLowHappinessByte ? 1 : 0) + (HasMidHappinessByte ? 1 : 0), (byte)value);
		}
	}

	public override int Length => 6 + (hasArgByte ? 1 : 0) + (hasLowHappinessByte ? 1 : 0) + (hasMidHappinessByte ? 1 : 0) + (hasHighHappinessByte ? 1 : 0);

	public override string FormatString => "`pie`";

	public IReadOnlyList<IPixelViewModel> Visualizations => new List<IPixelViewModel>();

	public ITextPreProcessor PreFormatter { get; }

	public PIERun(IDataModel model, int start, SortedSpan<int> sources = null)
		: base(start, sources)
	{
		this.model = model;
		RefreshFlags();
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		return new IntegerHex(index, 0, data[index], 1);
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new PIERun(model, Start, newPointerSources);
	}

	private void RefreshFlags()
	{
		hasLowHappinessByte = ChangeHappinessWhenLessThan100;
		hasMidHappinessByte = ChangeHappinessWhenBetween100And199;
		hasHighHappinessByte = ChangeHappinessWhenGreaterThan200;
		hasArgByte = IncreaseSpecialDefenseEv || IncreaseDefenseEv || IncreaseAttackEv || IncreaseSpecialAttackEv || IncreaseSpeedEv || IncreaseHpEv || HealHealth || HealPowerPoints;
	}

	public string SerializeRun()
	{
		StringBuilder result = new StringBuilder();
		StringBuilder stringBuilder = result;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(26, 1, stringBuilder);
		handler.AppendLiteral("ApplyToFirstPokemonOnly = ");
		handler.AppendFormatted(ApplyToFirstPokemonOnly);
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = result;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(25, 1, stringBuilder);
		handler.AppendLiteral("RequireAttackSelection = ");
		handler.AppendFormatted(RequireAttackSelection);
		stringBuilder3.AppendLine(ref handler);
		stringBuilder = result;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(10, 1, stringBuilder);
		handler.AppendLiteral("DireHit = ");
		handler.AppendFormatted(DireHit);
		stringBuilder4.AppendLine(ref handler);
		RenderFlagList(result, "General", new Dictionary<string, bool>
		{
			["GuardSpec"] = GuardSpec,
			["LevelUp"] = LevelUp,
			["HealHealth"] = HealHealth,
			["HealPowerPoints"] = HealPowerPoints,
			["ReviveAndHeal"] = ReviveAndHeal,
			["EvolutionStone"] = EvolutionStone
		});
		RenderFlagList(result, "ClearStat", new Dictionary<string, bool>
		{
			["Infatuation"] = HealInfatuation,
			["Sleep"] = ClearSleep,
			["Poison"] = ClearPoison,
			["Burn"] = ClearBurn,
			["Ice"] = ClearIce,
			["Paralyze"] = ClearParalyze,
			["Confusion"] = ClearConfusion
		});
		RenderFlagList(result, "IncreaseStat", new Dictionary<string, bool>
		{
			["HpEv"] = IncreaseHpEv,
			["AttackEv"] = IncreaseAttackEv,
			["DefenseEv"] = IncreaseDefenseEv,
			["SpecialAttackEv"] = IncreaseSpecialAttackEv,
			["SpecialDefenseEv"] = IncreaseSpecialDefenseEv,
			["SpeedEv"] = IncreaseSpeedEv,
			["MaxPowerPoints"] = IncreaseMaxPowerPoints,
			["PowerPointsToMax"] = IncreasePowerPointsToMax
		});
		RenderFlagList(result, "ChangeHappiness", new Dictionary<string, bool>
		{
			["Low"] = ChangeHappinessWhenLessThan100,
			["Mid"] = ChangeHappinessWhenBetween100And199,
			["High"] = ChangeHappinessWhenGreaterThan200
		});
		result.AppendLine();
		stringBuilder = result;
		StringBuilder stringBuilder5 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder);
		handler.AppendLiteral("AttackStatIncrease = ");
		handler.AppendFormatted(AttackStatIncrease);
		stringBuilder5.AppendLine(ref handler);
		stringBuilder = result;
		StringBuilder stringBuilder6 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(28, 1, stringBuilder);
		handler.AppendLiteral("SpecialAttackStatIncrease = ");
		handler.AppendFormatted(SpecialAttackStatIncrease);
		stringBuilder6.AppendLine(ref handler);
		stringBuilder = result;
		StringBuilder stringBuilder7 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder);
		handler.AppendLiteral("DefenseStatIncrease = ");
		handler.AppendFormatted(DefenseStatIncrease);
		stringBuilder7.AppendLine(ref handler);
		stringBuilder = result;
		StringBuilder stringBuilder8 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(20, 1, stringBuilder);
		handler.AppendLiteral("SpeedStatIncrease = ");
		handler.AppendFormatted(SpeedStatIncrease);
		stringBuilder8.AppendLine(ref handler);
		stringBuilder = result;
		StringBuilder stringBuilder9 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(23, 1, stringBuilder);
		handler.AppendLiteral("AccuracyStatIncrease = ");
		handler.AppendFormatted(AccuracyStatIncrease);
		stringBuilder9.AppendLine(ref handler);
		if (HasArg)
		{
			result.AppendLine();
			short arg = Arg;
			string argText = arg.ToString();
			if (arg == -3)
			{
				argText = "LevelUpHealth";
			}
			if (arg == -2)
			{
				argText = "Half";
			}
			if (arg == -1)
			{
				argText = "Max";
			}
			stringBuilder = result;
			StringBuilder stringBuilder10 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(6, 1, stringBuilder);
			handler.AppendLiteral("Arg = ");
			handler.AppendFormatted(argText);
			stringBuilder10.AppendLine(ref handler);
		}
		if (HasLowHappinessByte || HasMidHappinessByte || HasHighHappinessByte)
		{
			result.AppendLine();
		}
		if (HasLowHappinessByte)
		{
			stringBuilder = result;
			StringBuilder stringBuilder11 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder);
			handler.AppendLiteral("LowHappinessChange = ");
			handler.AppendFormatted(LowHappinessChange);
			stringBuilder11.AppendLine(ref handler);
		}
		if (HasMidHappinessByte)
		{
			stringBuilder = result;
			StringBuilder stringBuilder12 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(21, 1, stringBuilder);
			handler.AppendLiteral("MidHappinessChange = ");
			handler.AppendFormatted(MidHappinessChange);
			stringBuilder12.AppendLine(ref handler);
		}
		if (HasHighHappinessByte)
		{
			stringBuilder = result;
			StringBuilder stringBuilder13 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(22, 1, stringBuilder);
			handler.AppendLiteral("HighHappinessChange = ");
			handler.AppendFormatted(HighHappinessChange);
			stringBuilder13.AppendLine(ref handler);
		}
		return result.ToString();
	}

	private void RenderFlagList(StringBuilder builder, string setName, IDictionary<string, bool> flags)
	{
		builder.Append(setName + " = { ");
		string content = ", ".Join(flags.Keys.Where((string key) => flags[key]));
		if (!string.IsNullOrWhiteSpace(content))
		{
			content += " ";
		}
		builder.Append(content);
		builder.AppendLine("}");
	}

	private void ReadFlagList(string list, IDictionary<string, Action<bool>> options)
	{
		string[] tokens = list.Split(new char[4] { '{', '}', ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
		foreach (string key in options.Keys)
		{
			if (Enumerable.Contains(tokens, key.ToLower()))
			{
				options[key](obj: true);
			}
			else
			{
				options[key](obj: false);
			}
		}
	}

	public IStreamRun DeserializeRun(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out IReadOnlyList<int> changedRuns)
	{
		changedRuns = new List<int>();
		changedAddresses = new HashSet<int>();
		IEnumerable<KeyValuePair<string, string>> pairs = from line in content.Split(Environment.NewLine)
			where ((IEnumerable<char>)line).Count('=') == 1
			select line.Split('=') into array
			select new KeyValuePair<string, string>(array[0].Trim().ToLower(), array[1].Trim().ToLower());
		using (CreateEditScope(token))
		{
			sbyte parseInt;
			foreach (KeyValuePair<string, string> pair in pairs)
			{
				if (pair.Key == "applytofirstpokemononly" && bool.TryParse(pair.Value, out var parseBool))
				{
					ApplyToFirstPokemonOnly = parseBool;
				}
				if (pair.Key == "requireattackselection" && bool.TryParse(pair.Value, out parseBool))
				{
					RequireAttackSelection = parseBool;
				}
				if (pair.Key == "direhit" && sbyte.TryParse(pair.Value, out parseInt))
				{
					DireHit = parseInt;
				}
				if (pair.Key == "attackstatincrease" && sbyte.TryParse(pair.Value, out parseInt))
				{
					AttackStatIncrease = parseInt;
				}
				if (pair.Key == "specialattackstatincrease" && sbyte.TryParse(pair.Value, out parseInt))
				{
					SpecialAttackStatIncrease = parseInt;
				}
				if (pair.Key == "defensestatincrease" && sbyte.TryParse(pair.Value, out parseInt))
				{
					DefenseStatIncrease = parseInt;
				}
				if (pair.Key == "speedstatincrease" && sbyte.TryParse(pair.Value, out parseInt))
				{
					SpeedStatIncrease = parseInt;
				}
				if (pair.Key == "accuracystatincrease" && sbyte.TryParse(pair.Value, out parseInt))
				{
					AccuracyStatIncrease = parseInt;
				}
				if (pair.Key == "general")
				{
					ReadFlagList(pair.Value, new Dictionary<string, Action<bool>>
					{
						["GuardSpec"] = (bool v) =>
						{
							GuardSpec = v;
						},
						["LevelUp"] = (bool v) =>
						{
							LevelUp = v;
						},
						["HealHealth"] = (bool v) =>
						{
							HealHealth = v;
						},
						["HealPowerPoints"] = (bool v) =>
						{
							HealPowerPoints = v;
						},
						["ReviveAndHeal"] = (bool v) =>
						{
							ReviveAndHeal = v;
						},
						["EvolutionStone"] = (bool v) =>
						{
							EvolutionStone = v;
						}
					});
				}
				if (pair.Key == "clearstat")
				{
					ReadFlagList(pair.Value, new Dictionary<string, Action<bool>>
					{
						["Infatuation"] = (bool v) =>
						{
							HealInfatuation = v;
						},
						["Sleep"] = (bool v) =>
						{
							ClearSleep = v;
						},
						["Poison"] = (bool v) =>
						{
							ClearPoison = v;
						},
						["Burn"] = (bool v) =>
						{
							ClearBurn = v;
						},
						["Ice"] = (bool v) =>
						{
							ClearIce = v;
						},
						["Paralyze"] = (bool v) =>
						{
							ClearParalyze = v;
						},
						["Confusion"] = (bool v) =>
						{
							ClearConfusion = v;
						}
					});
				}
				if (pair.Key == "increasestat")
				{
					ReadFlagList(pair.Value, new Dictionary<string, Action<bool>>
					{
						["HpEv"] = (bool v) =>
						{
							IncreaseHpEv = v;
						},
						["AttackEv"] = (bool v) =>
						{
							IncreaseAttackEv = v;
						},
						["DefenseEv"] = (bool v) =>
						{
							IncreaseDefenseEv = v;
						},
						["SpecialAttackEv"] = (bool v) =>
						{
							IncreaseSpecialAttackEv = v;
						},
						["SpecialDefenseEv"] = (bool v) =>
						{
							IncreaseSpecialDefenseEv = v;
						},
						["SpeedEv"] = (bool v) =>
						{
							IncreaseSpeedEv = v;
						},
						["MaxPowerPoints"] = (bool v) =>
						{
							IncreaseMaxPowerPoints = v;
						},
						["PowerPointsToMax"] = (bool v) =>
						{
							IncreasePowerPointsToMax = v;
						}
					});
				}
				if (pair.Key == "changehappiness")
				{
					ReadFlagList(pair.Value, new Dictionary<string, Action<bool>>
					{
						["Low"] = (bool v) =>
						{
							ChangeHappinessWhenLessThan100 = v;
						},
						["Mid"] = (bool v) =>
						{
							ChangeHappinessWhenBetween100And199 = v;
						},
						["High"] = (bool v) =>
						{
							ChangeHappinessWhenGreaterThan200 = v;
						}
					});
				}
			}
			Repoint(this);
			foreach (KeyValuePair<string, string> pair2 in pairs)
			{
				if (pair2.Key == "arg" && editScope.Result.HasArg)
				{
					switch (pair2.Value)
					{
					case "leveluphealth":
						editScope.Result.Arg = -3;
						break;
					case "half":
						editScope.Result.Arg = -2;
						break;
					case "max":
						editScope.Result.Arg = -1;
						break;
					default:
					{
						if (short.TryParse(pair2.Value, out var parseShort))
						{
							editScope.Result.Arg = parseShort;
						}
						break;
					}
					}
				}
				if (pair2.Key == "lowhappinesschange" && editScope.Result.HasLowHappinessByte && sbyte.TryParse(pair2.Value, out parseInt))
				{
					editScope.Result.LowHappinessChange = parseInt;
				}
				if (pair2.Key == "midhappinesschange" && editScope.Result.HasMidHappinessByte && sbyte.TryParse(pair2.Value, out parseInt))
				{
					editScope.Result.MidHappinessChange = parseInt;
				}
				if (pair2.Key == "highhappinesschange" && editScope.Result.HasHighHappinessByte && sbyte.TryParse(pair2.Value, out parseInt))
				{
					editScope.Result.HighHappinessChange = parseInt;
				}
			}
			changedOffsets = new List<int>(changedAddresses);
			changedAddresses = null;
			PIERun result = editScope.Result;
			editScope = null;
			return result;
		}
	}

	public IReadOnlyList<AutocompleteItem> GetAutoCompleteOptions(string line, int caretLineIndex, int caretCharacterIndex)
	{
		List<AutocompleteItem> result = new List<AutocompleteItem>();
		string[] parts = line.Split("=");
		if (parts.Length != 2)
		{
			return result;
		}
		string header = parts[0].Trim().ToLower();
		string partial = parts[1].Replace('{', ' ').Replace('}', ' ').Trim();
		caretCharacterIndex -= parts[0].Length + 1;
		string beforeText = string.Empty;
		string afterText = string.Empty;
		if (caretCharacterIndex >= 0)
		{
			beforeText = parts[1].Substring(0, caretCharacterIndex);
			afterText = parts[1].Substring(caretCharacterIndex);
		}
		TryAdd(result, header, "ApplyToFirstPokemonOnly", partial, "false", "true");
		TryAdd(result, header, "Arg", partial, "LevelUpHealth", "Half", "Max");
		TryAddMulti(result, header, "General", beforeText, afterText, "GuardSpec", "LevelUp", "HealHealth", "HealPowerPoints", "ReviveAndHeal", "EvolutionStone");
		TryAddMulti(result, header, "ClearStat", beforeText, afterText, "Infatuation", "Sleep", "Poison", "Burn", "Ice", "Paralyze", "Confusion");
		TryAddMulti(result, header, "IncreaseStat", beforeText, afterText, "HpEv", "AttackEv", "DefenseEv", "SpecialAttackEv", "SpecialDefenseEv", "SpeedEv", "MaxPowerPoints", "PowerPointsToMax");
		TryAddMulti(result, header, "ChangeHappiness", beforeText, afterText, "Low", "Mid", "High");
		return result;
	}

	private bool TryAdd(List<AutocompleteItem> result, string header, string propertyName, string partial, params string[] options)
	{
		if (header != propertyName.ToLower())
		{
			return false;
		}
		result.AddRange(from option in options
			where option.MatchesPartial(partial)
			select new AutocompleteItem(option, propertyName + " = " + option));
		return true;
	}

	private bool TryAddMulti(List<AutocompleteItem> result, string header, string propertyName, string beforeText, string afterText, params string[] options)
	{
		if (beforeText.Length == 0 && afterText.Length == 0)
		{
			return false;
		}
		if (header != propertyName.ToLower())
		{
			return false;
		}
		beforeText = beforeText.Replace('{', ' ').Replace('}', ' ').Replace(", ", " ");
		afterText = afterText.Replace('{', ' ').Replace('}', ' ').Replace(",", " ");
		string[] afterTokens = afterText.Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		afterText = ", ".Join(afterTokens);
		if (afterText.Length > 0)
		{
			afterText = ", " + afterText;
		}
		string editToken = beforeText.Split(' ').Last();
		string[] beforeTokens = beforeText.Split(new char[1] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
		if (editToken.Length > 0)
		{
			beforeTokens = beforeTokens.Take(beforeTokens.Length - 1).ToArray();
		}
		beforeText = ", ".Join(beforeTokens);
		if (beforeText.Length > 0)
		{
			beforeText = " " + beforeText + ",";
		}
		result.AddRange(from option in options
			where option.MatchesPartial(editToken)
			where !Enumerable.Contains(beforeTokens, option)
			where !Enumerable.Contains(afterTokens, option)
			select new AutocompleteItem(option, $"{propertyName} = {{{beforeText} {option}{afterText} }}"));
		return true;
	}

	public bool DependsOn(string anchorName)
	{
		return false;
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		for (int i = 0; i < length; i++)
		{
			int index = i + start;
			if (index >= Start)
			{
				if (index >= Start + Length)
				{
					break;
				}
				builder.Append(model[index].ToString("X2") + " ");
			}
		}
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			int index = i + start;
			if (index >= Start)
			{
				if (index >= Start + Length)
				{
					break;
				}
				changeToken.ChangeData(model, index, byte.MaxValue);
			}
		}
	}

	public IDisposable CreateEditScope(ModelDelta token)
	{
		return editScope = new EditScope(token, this);
	}

	public PIERun Refresh(ModelDelta token)
	{
		using (CreateEditScope(token))
		{
			AcceptChange();
			return editScope.Result;
		}
	}

	private bool GetBit(int address, int bit)
	{
		return (model[address] & (1 << bit)) != 0;
	}

	private void SetBit(int address, int bit, bool value)
	{
		int otherBits = model[address] & ~(1 << bit);
		int thisBit = (value ? (1 << bit) : 0);
		if (editScope.ChangeToken.ChangeData(model, address, (byte)(otherBits | thisBit)))
		{
			changedAddresses?.Add(address);
		}
		AcceptChange();
	}

	private void AcceptChange()
	{
		PIERun newRun = new PIERun(model, Start, PointerSources);
		if (newRun.hasLowHappinessByte != hasLowHappinessByte || newRun.hasMidHappinessByte != hasMidHappinessByte || newRun.hasHighHappinessByte != hasHighHappinessByte || newRun.hasArgByte != hasArgByte)
		{
			Repoint(newRun);
		}
	}

	private int GetHigh(int address)
	{
		return (model[address] & 0xF0) >> 4;
	}

	private void SetHigh(int address, int value)
	{
		int low = model[address] & 0xF;
		int high = value.LimitToRange(0, 15) << 4;
		editScope.ChangeToken.ChangeData(model, address, (byte)(high | low));
	}

	private int GetLow(int address)
	{
		return model[address] & 0xF;
	}

	private void SetLow(int address, int value)
	{
		int high = model[address] & 0xF0;
		int low = value.LimitToRange(0, 15);
		editScope.ChangeToken.ChangeData(model, address, (byte)(high | low));
	}

	private void Repoint(PIERun newFlags)
	{
		for (int i = 0; i < Length - newFlags.Length; i++)
		{
			editScope.ChangeToken.ChangeData(model, Start + newFlags.Length + i, byte.MaxValue);
		}
		PIERun newRun = model.RelocateForExpansion(editScope.ChangeToken, this, newFlags.Length);
		for (int j = 0; j < newFlags.Length - Length; j++)
		{
			editScope.ChangeToken.ChangeData(model, newRun.Start + Length + j, 0);
		}
		editScope.Result = new PIERun(model, newRun.Start, newRun.PointerSources)
		{
			editScope = editScope
		};
	}
}
