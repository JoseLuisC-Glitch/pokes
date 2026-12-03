using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class EggMoveRun : BaseRun, IStreamRun, IFormattedRun, ISearchTreePayload, IAppendToBuilderRun
{
	public const int MagicNumber = 20000;

	public const int EndStream = 65535;

	public const string GroupStart = "[";

	public const string GroupEnd = "]";

	public static readonly string SharedFormatString = "`egg`";

	private readonly IDataModel model;

	public override int Length { get; }

	public override string FormatString => SharedFormatString;

	public IReadOnlyList<IPixelViewModel> Visualizations => new List<IPixelViewModel>();

	public ITextPreProcessor PreFormatter { get; }

	public EggMoveRun(IDataModel dataModel, int dataIndex, SortedSpan<int> pointerSources = null)
		: base(dataIndex, pointerSources)
	{
		model = dataModel;
		Length = 0;
		if (Start < 0)
		{
			return;
		}
		for (int i = Start; i < model.Count; i += 2)
		{
			if (model[i] == byte.MaxValue && model[i + 1] == byte.MaxValue)
			{
				Length = i - Start + 2;
				break;
			}
		}
	}

	public static bool TrySearch(IDataModel data, ModelDelta token, out EggMoveRun eggmoves)
	{
		eggmoves = null;
		ArrayRun pokenames = data.GetNextRun(data.GetAddressFromAnchor(token, -1, "data.pokemon.names")) as ArrayRun;
		ArrayRun movenames = data.GetNextRun(data.GetAddressFromAnchor(token, -1, "data.pokemon.moves.names")) as ArrayRun;
		if (pokenames == null || movenames == null)
		{
			return false;
		}
		IFormattedRun run = data.GetNextRun(0);
		while (run.Start < int.MaxValue)
		{
			if (!(run is ArrayRun) && !(run is PCSRun) && run.PointerSources != null && run.PointerSources.Count >= 2 && run.PointerSources.Count <= 10)
			{
				int length = data.ReadMultiByteValue(run.PointerSources[1] - 4, 4);
				if (length >= 1000 && length <= 7000 && run.Start + length * 2 + 3 >= 0 && run.Start + length * 2 + 3 <= data.Count)
				{
					bool possibleMatch = true;
					int lastValue = -1;
					for (int i = 0; i < length - 2; i++)
					{
						int value = data.ReadMultiByteValue(run.Start + i * 2, 2);
						if (value == lastValue)
						{
							possibleMatch = false;
							break;
						}
						lastValue = value;
						if (value == 65535)
						{
							break;
						}
						if (value >= 20000)
						{
							value -= 20000;
							if (value < pokenames.ElementCount)
							{
								continue;
							}
						}
						if (value >= movenames.ElementCount)
						{
							possibleMatch = false;
							break;
						}
					}
					if (possibleMatch)
					{
						eggmoves = new EggMoveRun(data, run.Start);
						return true;
					}
				}
			}
			run = data.GetNextRun(run.Start + run.Length);
		}
		return false;
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int dataIndex)
	{
		ModelCacheScope cache = ModelCacheScope.GetCache(data);
		IReadOnlyList<string> cachedPokenames = cache.GetOptions("data.pokemon.names");
		IReadOnlyList<string> cachedMovenames = cache.GetOptions("data.pokemon.moves.names");
		int position = dataIndex - Start;
		int groupStart = ((position % 2 == 1) ? (position - 1) : position);
		position -= groupStart;
		int value = data.ReadMultiByteValue(Start + groupStart, 2);
		if (value >= 20000)
		{
			value -= 20000;
			string content = ((cachedPokenames.Count > value) ? cachedPokenames[value] : value.ToString());
			if (value == 45535)
			{
				content = string.Empty;
			}
			if (content.StartsWith("\""))
			{
				content = content.Substring(1);
			}
			if (content.EndsWith("\""))
			{
				content = content.Substring(0, content.Length - 1);
			}
			return new EggSection(groupStart + Start, position, "[" + content + "]");
		}
		string content2 = ((cachedMovenames.Count > value) ? cachedMovenames[value] : value.ToString());
		return new EggItem(groupStart + Start, position, content2);
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new EggMoveRun(model, Start, newPointerSources);
	}

	public int GetPokemonNumber(string input)
	{
		IReadOnlyList<string> options = model.GetOptions("data.pokemon.names");
		if (input.StartsWith("["))
		{
			input = input.Substring(1, input.Length - 2);
		}
		input = input.ToLower();
		return options.Select((string name) => name.Trim('"').ToLower()).ToList().IndexOfPartial(input);
	}

	public int GetMoveNumber(string input)
	{
		IReadOnlyList<string> options = ModelCacheScope.GetCache(model).GetOptions("data.pokemon.moves.names");
		input = input.Trim('"').ToLower();
		return options.Select((string name) => name.Trim('"').ToLower()).ToList().IndexOfPartial(input);
	}

	public string SerializeRun()
	{
		ModelCacheScope cache = ModelCacheScope.GetCache(model);
		IReadOnlyList<string> cachedPokenames = cache.GetOptions("data.pokemon.names");
		IReadOnlyList<string> cachedMovenames = cache.GetOptions("data.pokemon.moves.names");
		StringBuilder builder = new StringBuilder();
		for (int i = 0; i < Length - 2; i += 2)
		{
			int address = Start + i;
			int value = model.ReadMultiByteValue(address, 2);
			if (value >= 20000)
			{
				value -= 20000;
				string pokemonName = ((value < cachedPokenames.Count) ? cachedPokenames[value] : value.ToString());
				StringBuilder stringBuilder = builder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(0, 3, stringBuilder);
				handler.AppendFormatted("[");
				handler.AppendFormatted(pokemonName.Trim('"'));
				handler.AppendFormatted("]");
				stringBuilder.Append(ref handler);
			}
			else
			{
				string moveName = ((value < cachedMovenames.Count) ? cachedMovenames[value] : value.ToString());
				builder.Append(moveName.Trim('"'));
			}
			if (i < Length - 4)
			{
				builder.AppendLine();
			}
		}
		return builder.ToString();
	}

	public IStreamRun DeserializeRun(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out IReadOnlyList<int> changedRuns)
	{
		List<int> changedAddresses = new List<int>();
		changedRuns = new List<int>();
		ModelCacheScope cache = ModelCacheScope.GetCache(model);
		IReadOnlyList<string> cachedPokenames = cache.GetOptions("data.pokemon.names");
		IReadOnlyList<string> options = cache.GetOptions("data.pokemon.moves.names");
		List<int> data = new List<int>();
		List<string> pokemonNames = cachedPokenames.Select((string name) => "[" + name.Trim('"').ToLower() + "]").ToList();
		List<string> moveNames = options.Select((string name) => name.Trim('"').ToLower()).ToList();
		string[] array = content.ToLower().Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
		foreach (string line in array)
		{
			int index = pokemonNames.IndexOf(line);
			if (index != -1)
			{
				data.Add(index + 20000);
				continue;
			}
			index = moveNames.IndexOf(line);
			if (index != -1)
			{
				data.Add(index);
				continue;
			}
			bool matchFound = false;
			for (int i = 0; i < pokemonNames.Count; i++)
			{
				if (pokemonNames[i].Contains(line))
				{
					data.Add(i + 20000);
					matchFound = true;
					break;
				}
			}
			if (matchFound)
			{
				continue;
			}
			for (int i2 = 0; i2 < moveNames.Count; i2++)
			{
				if (moveNames[i2].Contains(line))
				{
					data.Add(i2);
					break;
				}
			}
		}
		EggMoveRun run = model.RelocateForExpansion(token, this, data.Count * 2 + 2);
		for (int i3 = 0; i3 < data.Count; i3++)
		{
			int p = run.Start + i3 * 2;
			if (model.WriteMultiByteValue(p, 2, token, data[i3]))
			{
				changedAddresses.Add(p);
			}
		}
		int end = run.Start + data.Count * 2;
		if (model.ReadMultiByteValue(end, 2) != 65535)
		{
			model.WriteMultiByteValue(end, 2, token, 65535);
		}
		for (int i4 = data.Count + 1; i4 < Length / 2; i4++)
		{
			model.WriteMultiByteValue(run.Start + i4 * 2, 2, token, 65535);
		}
		changedOffsets = changedAddresses;
		return new EggMoveRun(model, run.Start);
	}

	public IReadOnlyList<AutocompleteItem> GetAutoCompleteOptions(string line, int caretLineIndex, int caretCharacterIndex)
	{
		List<AutocompleteItem> list = new List<AutocompleteItem>();
		line = line.Trim();
		string nameTable = "data.pokemon.moves.names";
		Func<string, string> wrap = (string option) => option;
		if (line.StartsWith("["))
		{
			line = line.Substring(1);
			if (line.EndsWith("]"))
			{
				line = line.Substring(0, line.Length - 1);
			}
			nameTable = "data.pokemon.names";
			wrap = (string option) => "[" + option + "]";
		}
		list.AddRange(from option in (from option in model.GetOptions(nameTable)
				where option.MatchesPartial(line)
				select option.Trim('"')).Select(wrap)
			select new AutocompleteItem(option, option));
		return list;
	}

	public bool DependsOn(string anchorName)
	{
		if (!(anchorName == "data.pokemon.names"))
		{
			return anchorName == "data.pokemon.moves.names";
		}
		return true;
	}

	public IEnumerable<(int, int)> Search(string parentArrayName, int index)
	{
		int groupStart = 0;
		if (parentArrayName == "data.pokemon.names")
		{
			groupStart = 20000;
		}
		if (!(parentArrayName == "data.pokemon.names") && !(parentArrayName == "data.pokemon.moves.names"))
		{
			yield break;
		}
		for (int i = 0; i < Length - 2; i += 2)
		{
			if (model.ReadMultiByteValue(Start + i, 2) == index + groupStart)
			{
				yield return (Start + i, Start + i + 1);
			}
		}
	}

	public IEnumerable<string> GetAutoCompleteOptions()
	{
		ModelCacheScope cache = ModelCacheScope.GetCache(model);
		IReadOnlyList<string> cachedPokenames = cache.GetOptions("data.pokemon.names");
		IReadOnlyList<string> cachedMovenames = cache.GetOptions("data.pokemon.moves.names");
		IEnumerable<string> first = cachedPokenames.Select((string name) => "[" + name + "]");
		IEnumerable<string> movenames = cachedMovenames.Select((string name) => name + " ");
		return first.Concat(movenames);
	}

	public void AppendTo(IDataModel model, StringBuilder text, int start, int length, int depth)
	{
		ModelCacheScope cache = ModelCacheScope.GetCache(model);
		IReadOnlyList<string> cachedPokenames = cache.GetOptions("data.pokemon.names");
		IReadOnlyList<string> cachedMovenames = cache.GetOptions("data.pokemon.moves.names");
		while (length > 0 && start < Start + Length)
		{
			int value = model.ReadMultiByteValue(start, 2);
			if (value == 65535)
			{
				text.Append("[]");
			}
			else if (value >= 20000)
			{
				value -= 20000;
				if (value >= cachedPokenames.Count)
				{
					StringBuilder stringBuilder = text;
					StringBuilder stringBuilder2 = stringBuilder;
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(0, 3, stringBuilder);
					handler.AppendFormatted("[");
					handler.AppendFormatted(value);
					handler.AppendFormatted("]");
					stringBuilder2.Append(ref handler);
				}
				else
				{
					StringBuilder stringBuilder = text;
					StringBuilder stringBuilder3 = stringBuilder;
					StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(0, 3, stringBuilder);
					handler.AppendFormatted("[");
					handler.AppendFormatted(cachedPokenames[value].Trim('"'));
					handler.AppendFormatted("]");
					stringBuilder3.Append(ref handler);
				}
			}
			else if (value >= cachedMovenames.Count)
			{
				StringBuilder stringBuilder = text;
				StringBuilder stringBuilder4 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(0, 1, stringBuilder);
				handler.AppendFormatted(value);
				stringBuilder4.Append(ref handler);
			}
			else
			{
				StringBuilder stringBuilder = text;
				StringBuilder stringBuilder5 = stringBuilder;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(0, 1, stringBuilder);
				handler.AppendFormatted(cachedMovenames[value]);
				stringBuilder5.Append(ref handler);
			}
			start += 2;
			length -= 2;
			if (length > 0 && start < Start + Length)
			{
				text.Append(" ");
			}
		}
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			changeToken.ChangeData(model, start + i, 0);
		}
	}

	public bool UpdateLimiter(ModelDelta token)
	{
		int expectedPointerCount = 2;
		int expectedLimitValue = Length / 2 - 2;
		if (HardcodeTablesModel.GetIsCFRU(model))
		{
			expectedPointerCount = 3;
			expectedLimitValue = Length / 2 - 1;
		}
		SortedSpan<int> pointerSources = PointerSources;
		if (pointerSources == null || pointerSources.Count != expectedPointerCount)
		{
			return false;
		}
		int address = PointerSources.Last() - 4;
		model.WriteMultiByteValue(address, 4, token, expectedLimitValue);
		return true;
	}
}
