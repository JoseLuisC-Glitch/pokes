using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunEnumSegment : ArrayRunElementSegment, IHasOptions
{
	/// <summary>What <see cref="M:HavenSoft.HexManiac.Core.Models.Runs.ArrayRunEnumSegment.ToText(HavenSoft.HexManiac.Core.Models.IDataModel,System.Int32,System.Int32)" /> shows for each option of one list of options.</summary>
	private sealed class EnumTexts
	{
		private readonly int[] occurrence;

		public readonly string[] Texts;

		public EnumTexts(IReadOnlyList<string> options)
		{
			Texts = new string[options.Count];
			occurrence = new int[options.Count];
			Dictionary<string, int> seen = new Dictionary<string, int>();
			for (int i = 0; i < options.Count; i++)
			{
				string key = OptionKey(options[i], i);
				seen.TryGetValue(key, out var count);
				seen[key] = (occurrence[i] = count + 1);
			}
		}

		public string CreateText(IReadOnlyList<string> options, int index)
		{
			string value = options[index] ?? index.ToString();
			if (value.StartsWith("\"") && value.EndsWith("\""))
			{
				value = value.Substring(1, value.Length - 2);
			}
			if (value.Contains('~'))
			{
				value = value.Split('~')[0];
			}
			if (occurrence[index] > 1)
			{
				value = value + "~" + occurrence[index];
			}
			if (value.Contains(' '))
			{
				value = "\"" + value + "\"";
			}
			return value;
		}
	}

	private string enumTextsKey;

	private static readonly List<string> numericOptions = new List<string>();

	public string EnumName { get; }

	public int ValueOffset { get; }

	public override string SerializeFormat
	{
		get
		{
			string result = base.SerializeFormat + EnumName;
			if (ValueOffset > 0)
			{
				result = result + "+" + ValueOffset;
			}
			if (ValueOffset < 0)
			{
				result += ValueOffset;
			}
			return result;
		}
	}

	public ArrayRunEnumSegment(string name, int length, string enumName)
		: base(name, ElementContentType.Integer, length)
	{
		EnumName = enumName;
		string[] parts = EnumName.Split("+");
		if (parts.Length == 2 && int.TryParse(parts[1], out var valueOffset))
		{
			EnumName = parts[0];
			ValueOffset = valueOffset;
		}
	}

	public override string ToText(IDataModel model, int address, int depth)
	{
		using (ModelCacheScope.CreateScope(model))
		{
			IReadOnlyList<string> options = GetOptions(model);
			if (options == null)
			{
				return base.ToText(model, address, depth);
			}
			int resultAsInteger = ArrayRunElementSegment.ToInteger(model, address, Length) - ValueOffset;
			if (resultAsInteger >= options.Count || resultAsInteger < 0)
			{
				return resultAsInteger.ToString();
			}
			EnumTexts cache = model.CurrentCacheScope.GetOrAdd(enumTextsKey ?? (enumTextsKey = "enum-texts:" + EnumName), () => new EnumTexts(options));
			if (cache.Texts.Length != options.Count)
			{
				cache = new EnumTexts(options);
			}
			ref string reference = ref cache.Texts[resultAsInteger];
			return reference ?? (reference = cache.CreateText(options, resultAsInteger));
		}
	}

	public IEnumerable<ComboOption> GetComboOptions(IDataModel model)
	{
		List<ComboOption> defaultOptions = (from combo in GetOptions(model).Select((string option, int i) => new ComboOption(option, i))
			where combo.Text != null
			select combo).ToList();
		IFormattedRun nextRun = model.GetNextRun(model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, EnumName));
		ITableRun tableRun = nextRun as ITableRun;
		if (tableRun == null)
		{
			return defaultOptions;
		}
		if (!(tableRun.ElementContent[0] is ArrayRunPointerSegment pointerSegment))
		{
			return defaultOptions;
		}
		if (OverworldComboOptions.IsOverworldSpriteTable(pointerSegment.InnerFormat))
		{
			return model.CurrentCacheScope.GetOrAdd("combo-options:" + EnumName, () => OverworldComboOptions.Render(model, tableRun, defaultOptions));
		}
		if (!IsSpriteFormat(pointerSegment.InnerFormat) && !IsStructStartingWithSprite(pointerSegment.InnerFormat))
		{
			return defaultOptions;
		}
		return model.CurrentCacheScope.GetOrAdd("combo-options:" + EnumName, () => RenderComboOptions(model, tableRun, defaultOptions));
	}

	private static bool IsSpriteFormat(string format)
	{
		if (!LzSpriteRun.TryParseSpriteFormat(format, out var spriteFormat))
		{
			return SpriteRun.TryParseSpriteFormat(format, out spriteFormat);
		}
		return true;
	}

	private static bool IsStructStartingWithSprite(string format)
	{
		if (string.IsNullOrEmpty(format) || !format.StartsWith("["))
		{
			return false;
		}
		int open = format.IndexOf('<');
		int close = ((open < 0) ? (-1) : format.IndexOf('>', open));
		if (open < 0 || close < 0)
		{
			return false;
		}
		return IsSpriteFormat(format.Substring(open + 1, close - open - 1));
	}

	private static IReadOnlyList<ComboOption> RenderComboOptions(IDataModel model, ITableRun tableRun, List<ComboOption> defaultOptions)
	{
		List<ComboOption> imageOptions = new List<ComboOption>();
		for (int i = 0; i < tableRun.ElementCount; i++)
		{
			int destination = model.ReadPointer(tableRun.Start + tableRun.ElementLength * i);
			if (model.GetNextRun(destination) is ITableRun inner && inner.Start == destination && inner.ElementContent.Count > 0 && inner.ElementContent[0].Type == ElementContentType.Pointer)
			{
				destination = model.ReadPointer(inner.Start);
			}
			if (!(model.GetNextRun(destination) is ISpriteRun run) || run.Start != destination)
			{
				if (i < defaultOptions.Count)
				{
					imageOptions.Add(defaultOptions[i]);
				}
				continue;
			}
			int[,] sprite = run.GetPixels(model, 0, i);
			int paletteAddress = SpriteTool.FindMatchingPalette(model, run, 0);
			IPaletteRun paletteRun = model.GetNextRun(paletteAddress) as IPaletteRun;
			IReadOnlyList<short> palette = paletteRun?.GetPalette(model, paletteRun.PaletteFormat.InitialBlankPages) ?? TileViewModel.CreateDefaultPalette(16);
			short[] image = SpriteTool.Render(sprite, palette, paletteRun?.PaletteFormat.InitialBlankPages ?? 0, 0);
			VisualComboOption option = VisualComboOption.CreateFromSprite(defaultOptions[i].Text, image, sprite.GetLength(0), i, 1.0, displayIndex: true);
			imageOptions.Add(option);
		}
		return imageOptions;
	}

	public override bool Write(IReadOnlyList<ArrayRunElementSegment> parentSegments, IDataModel model, ModelDelta token, int start, ref string data)
	{
		if (data.StartsWith("(") && data.EndsWith(")"))
		{
			data = data.Substring(1, data.Length - 2);
		}
		List<string> tokens = TableStreamRun.Tokenize(data);
		if (tokens.Count == 0)
		{
			return false;
		}
		string remainder = string.Empty;
		if (parentSegments.Count > 1)
		{
			data = tokens[0];
			remainder = ", ".Join(tokens.Skip(1));
		}
		bool result;
		if (!TryParse(model, data, out var value))
		{
			result = base.Write(parentSegments, model, token, start, ref data);
		}
		else
		{
			data = value.ToString();
			result = base.Write(parentSegments, model, token, start, ref data);
		}
		data = remainder;
		return result;
	}

	public bool TryParse(IDataModel model, string text, out int value)
	{
		bool result = TryParse(EnumName, model, text, out value);
		value += ValueOffset;
		return result;
	}

	public static bool TryParse(string enumName, IDataModel model, string text, out int value)
	{
		IReadOnlyList<string> options = model.GetOptions(enumName);
		return TryMatch(text, options, out value);
	}

	private static string UnquotedOption(string option)
	{
		if (option.StartsWith("\""))
		{
			option = option.Substring(1);
		}
		if (option.EndsWith("\""))
		{
			option = option.Substring(0, option.Length - 1);
		}
		return option;
	}

	/// <summary>The name of an option the way TryMatch compares it: no quotes, no case, and nothing after a ~ (which says "the Nth one with this name").</summary>
	private static string OptionKey(string option, int index)
	{
		return UnquotedOption(option ?? index.ToString()).ToLower().Split("~")[0];
	}

	public static bool TryMatch(string text, IReadOnlyList<string> list, out int value)
	{
		text = text.Trim();
		if (int.TryParse(text, out value))
		{
			return true;
		}
		if (text.StartsWith("\""))
		{
			text = text.Substring(1);
		}
		if (text.EndsWith("\""))
		{
			text = text.Substring(0, text.Length - 1);
		}
		if (text.Length == 0)
		{
			return false;
		}
		List<int> partialMatches = new List<int>();
		List<string> matches = new List<string>();
		int desiredMatch = 1;
		int splitIndex = text.IndexOf('~');
		if (splitIndex != -1 && !int.TryParse(text.Substring(splitIndex + 1), out desiredMatch))
		{
			for (int i = 0; i < list.Count; i++)
			{
				if (list[i] != null && string.Equals(UnquotedOption(list[i]), text, StringComparison.OrdinalIgnoreCase))
				{
					value = i;
					return true;
				}
			}
			return false;
		}
		if (splitIndex != -1)
		{
			text = text.Substring(0, splitIndex);
		}
		text = text.ToLower();
		IReadOnlyList<string> options = list;
		for (int j = 0; j < options.Count; j++)
		{
			string option = OptionKey(options[j], j);
			if (option == text)
			{
				matches.Add(option);
			}
			if (matches.Count == desiredMatch)
			{
				value = j;
				return true;
			}
			if (option.MatchesPartial(text, text.Length > 3))
			{
				partialMatches.Add(j);
				if (partialMatches.Count == desiredMatch && matches.Count == 0)
				{
					value = j;
				}
			}
		}
		if (matches.Count == 0 && partialMatches.Count >= desiredMatch)
		{
			partialMatches.Sort((int a, int b) => options[a].SkipCount(text) - options[b].SkipCount(text));
			partialMatches.Sort((int a, int b) => options[a].IndexOf(text[0], StringComparison.CurrentCultureIgnoreCase) - options[b].IndexOf(text[0], StringComparison.CurrentCultureIgnoreCase));
			value = partialMatches[(desiredMatch - 1).LimitToRange(0, partialMatches.Count - 1)];
			return true;
		}
		return false;
	}

	public IReadOnlyList<string> GetOptions(IDataModel model)
	{
		return GetOptions(model, EnumName);
	}

	public IEnumerable<string> GetBestOptions(IDataModel model, string match)
	{
		return GetBestOptions(GetOptions(model, EnumName), match);
	}

	public static IReadOnlyList<string> GetOptions(IDataModel model, string enumName)
	{
		if (enumName.TryParseInt(out var result))
		{
			return GetNumericOptions(result);
		}
		IReadOnlyList<string> options = model.GetOptions(enumName);
		if (!options.Any() && model.GetNextRun(model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, enumName)) is ITableRun tableRun)
		{
			options = GetNumericOptions(tableRun.ElementCount);
		}
		return options;
	}

	/// <summary>
	/// Returns a sorted list of options based on 'best match'
	/// </summary>
	public static IEnumerable<string> GetBestOptions(IEnumerable<string> options, string text, bool onlyCheckLettersAndDigits = false)
	{
		return ScriptParser.SortOptions(options.Where((string option) => option?.MatchesPartial(text, onlyCheckLettersAndDigits) ?? false), text, (string op) => op);
	}

	public static IReadOnlyList<string> GetNumericOptions(int count)
	{
		while (numericOptions.Count < count)
		{
			numericOptions.Add(numericOptions.Count.ToString());
		}
		string[] options = new string[count];
		numericOptions.CopyTo(0, options, 0, count);
		return options;
	}
}
