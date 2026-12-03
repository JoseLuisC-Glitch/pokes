using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HavenSoft.HexManiac.Core.ViewModels.Map;
using HavenSoft.HexManiac.Core.ViewModels.Tools;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ModelCacheScope : IDisposable
{
	private readonly IDataModel model;

	private readonly Dictionary<string, object> cachedLookups = new Dictionary<string, object>();

	private readonly Dictionary<(int destination, int source, string fieldName, string format), ITableRun> cachedSubTables = new Dictionary<(int, int, string, string), ITableRun>();

	private readonly Dictionary<string, IReadOnlyList<string>> cachedOptions = new Dictionary<string, IReadOnlyList<string>>();

	private readonly Dictionary<string, IReadOnlyList<string>> cachedBitOptions = new Dictionary<string, IReadOnlyList<string>>();

	private IReadOnlyList<MapInfo> cachedMapInfo;

	private readonly Dictionary<int, IPixelViewModel> cachedImages = new Dictionary<int, IPixelViewModel>();

	private readonly Dictionary<string, IReadOnlyList<ArrayRun>> cachedDependentArrays = new Dictionary<string, IReadOnlyList<ArrayRun>>();

	private IReadOnlyDictionary<int, int> devolutions;

	private IReadOnlyDictionary<int, int> minimumLevel;

	private IReadOnlyDictionary<int, IReadOnlyList<int>> eggMoves;

	private IReadOnlyDictionary<int, IReadOnlyList<int>> levelupMoves;

	private IReadOnlyDictionary<int, IReadOnlyList<int>> tutorMoves;

	private IReadOnlyDictionary<int, IReadOnlyList<int>> tmMoves;

	private Dictionary<int, Dictionary<int, int>> scriptDestinations = new Dictionary<int, Dictionary<int, int>>();

	private readonly Dictionary<int, ScriptInfo> cachedScripts = new Dictionary<int, ScriptInfo>();

	public ModelCacheScope(IDataModel model)
	{
		this.model = model;
	}

	public static IDisposable CreateScope(IDataModel model)
	{
		return model.CurrentCacheScope;
	}

	public void Dispose()
	{
	}

	public static ModelCacheScope GetCache(IDataModel model)
	{
		return model.CurrentCacheScope;
	}

	/// <summary>
	/// Cache an arbitrary computed lookup for as long as the model's data doesn't change.
	/// (The cache scope is discarded whenever the model data is written.)
	/// </summary>
	public T GetOrAdd<T>(string key, Func<T> factory) where T : class
	{
		lock (cachedLookups)
		{
			if (cachedLookups.TryGetValue(key, out object existing) && existing is T typed)
			{
				return typed;
			}
		}
		T result = factory();
		lock (cachedLookups)
		{
			cachedLookups[key] = result;
			return result;
		}
	}

	/// <summary>
	/// ModelArrayElement.GetSubTable has to parse the child table's format every time it's called,
	/// and it gets called thousands of times when walking the maps (every map lookup goes bank -&gt; maps -&gt; map -&gt; events -&gt; ...).
	/// Since the parse only depends on the data (and the format), remember the result until the data changes.
	/// A null result is remembered too, so repeated failures are also cheap.
	/// </summary>
	public ITableRun GetOrAddSubTable(int destination, int source, string fieldName, string format, Func<ITableRun> factory)
	{
		(int, int, string, string) key = (destination, source, fieldName, format);
		lock (cachedSubTables)
		{
			if (cachedSubTables.TryGetValue(key, out ITableRun existing))
			{
				return existing;
			}
		}
		ITableRun result = factory();
		lock (cachedSubTables)
		{
			cachedSubTables[key] = result;
			return result;
		}
	}

	public IReadOnlyList<string> GetOptions(string table)
	{
		if (model is PokemonModel pModel)
		{
			IReadOnlyList<string> result = null;
			pModel.ThreadlockRuns(() =>
			{
				lock (cachedOptions)
				{
					if (!cachedOptions.ContainsKey(table))
					{
						cachedOptions[table] = GetOptions(model, table) ?? new List<string>();
					}
					result = cachedOptions[table];
				}
			});
			return result;
		}
		lock (cachedOptions)
		{
			if (!cachedOptions.ContainsKey(table))
			{
				cachedOptions[table] = GetOptions(model, table) ?? new List<string>();
			}
			return cachedOptions[table];
		}
	}

	public IEnumerable<ArrayRun> GetDependantArrays(string anchor)
	{
		lock (cachedDependentArrays)
		{
			if (cachedDependentArrays.TryGetValue(anchor, out IReadOnlyList<ArrayRun> cache))
			{
				return cache;
			}
		}
		List<ArrayRun> results = new List<ArrayRun>();
		foreach (ArrayRun array in model.Arrays)
		{
			if (array.LengthFromAnchor == anchor)
			{
				results.Add(array);
			}
			foreach (ArrayRunElementSegment item in array.ElementContent)
			{
				if (item is ArrayRunBitArraySegment bitSegment && bitSegment.SourceArrayName == anchor)
				{
					results.Add(array);
				}
			}
		}
		lock (cachedDependentArrays)
		{
			cachedDependentArrays[anchor] = results;
			return results;
		}
	}

	public static string QuoteIfNeeded(string text)
	{
		if (!text.Contains(" "))
		{
			return text;
		}
		if (text.Contains("\""))
		{
			return text;
		}
		return "\"" + text + "\"";
	}

	public IReadOnlyList<string> GetBitOptions(string enumName)
	{
		lock (cachedBitOptions)
		{
			if (cachedBitOptions.TryGetValue(enumName, out IReadOnlyList<string> cached))
			{
				return cached;
			}
		}
		if (model.TryGetList(enumName, out ValidationList nameArray))
		{
			return nameArray.Select(QuoteIfNeeded).ToList();
		}
		int sourceAddress = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, enumName);
		if (sourceAddress == -134217728)
		{
			return null;
		}
		if (!(model.GetNextRun(sourceAddress) is ArrayRun sourceRun))
		{
			return null;
		}
		if (!(sourceRun.ElementContent[0] is ArrayRunEnumSegment sourceSegment))
		{
			if (sourceRun.ElementContent[0].Type == ElementContentType.PCS)
			{
				return sourceRun.ElementNames;
			}
			return null;
		}
		List<string> enumOptions = sourceSegment.GetOptions(model).ToList();
		if (enumOptions == null)
		{
			return null;
		}
		List<string> results = new List<string>(sourceRun.ElementCount);
		for (int i = 0; i < sourceRun.ElementCount; i++)
		{
			int value = model.ReadMultiByteValue(sourceRun.Start + sourceRun.ElementLength * i, sourceSegment.Length);
			if (value < enumOptions.Count)
			{
				results.Add(enumOptions[value]);
			}
			else
			{
				results.Add(value.ToString());
			}
		}
		lock (cachedBitOptions)
		{
			cachedBitOptions[enumName] = results;
			return results;
		}
	}

	public IPixelViewModel GetImage(ISpriteRun run)
	{
		lock (cachedImages)
		{
			if (cachedImages.TryGetValue(run.Start, out IPixelViewModel pixels))
			{
				return pixels;
			}
			pixels = SpriteDecorator.BuildSprite(model, run);
			cachedImages[run.Start] = pixels;
			return pixels;
		}
	}

	public IPixelViewModel GetImage(BlockmapRun run)
	{
		lock (cachedImages)
		{
			if (cachedImages.TryGetValue(run.Start, out IPixelViewModel pixels))
			{
				return pixels;
			}
			pixels = SpriteDecorator.BuildSprite(model, run);
			cachedImages[run.Start] = pixels;
			return pixels;
		}
	}

	public IReadOnlyList<MapInfo> GetAllMaps()
	{
		if (cachedMapInfo != null)
		{
			return cachedMapInfo;
		}
		List<MapInfo> results = (List<MapInfo>)(cachedMapInfo = new List<MapInfo>());
		ITableRun bankTable = model.GetTable("data.maps.banks");
		if (bankTable == null)
		{
			return results;
		}
		ModelTable banks = new ModelTable(model, bankTable.Start, null, bankTable);
		MapNameLookup names = new MapNameLookup(model);
		for (int i = 0; i < banks.Count; i++)
		{
			ModelTable maps = banks[i].GetSubTable("maps");
			if (maps != null)
			{
				for (int j = 0; j < maps.Count; j++)
				{
					string name = names.Text(i, j);
					string mapText = $"maps.bank{i}.{name}";
					results.Add(new MapInfo(i, j, mapText));
				}
			}
		}
		return results;
	}

	public IReadOnlyDictionary<int, int> GetPokemonDevolutions()
	{
		return devolutions ?? (devolutions = Flags.GetPokemonDevolutions(model));
	}

	public IReadOnlyDictionary<int, int> GetPokemonMinimumLevels()
	{
		return minimumLevel ?? (minimumLevel = Flags.GetMinimumLevelForPokemon(model));
	}

	public IReadOnlyDictionary<int, IReadOnlyList<int>> GetPokemonEggMoves()
	{
		return eggMoves ?? (eggMoves = Flags.GetPokemonEggMoves(model));
	}

	public IReadOnlyDictionary<int, IReadOnlyList<int>> GetLevelupMoves()
	{
		return levelupMoves ?? (levelupMoves = Flags.GetPokemonLevelupMoves(model));
	}

	public IReadOnlyDictionary<int, IReadOnlyList<int>> GetTutorMoves()
	{
		return tutorMoves ?? (tutorMoves = Flags.GetPokemonTutorMoves(model));
	}

	public IReadOnlyDictionary<int, IReadOnlyList<int>> GetTmMoves()
	{
		return tmMoves ?? (tmMoves = Flags.GetPokemonTmMoves(model));
	}

	public Dictionary<int, int> ScriptDestinations(int start)
	{
		lock (scriptDestinations)
		{
			if (!scriptDestinations.TryGetValue(start, out Dictionary<int, int> destinations))
			{
				destinations = new Dictionary<int, int>();
				scriptDestinations[start] = destinations;
			}
			return destinations;
		}
	}

	public ScriptInfo GetScriptInfo(ScriptParser parser, int scriptStart, CodeBody updateBody, ref int existingSectionCount)
	{
		if (cachedScripts.TryGetValue(scriptStart, out ScriptInfo scriptInfo) && scriptInfo.Parser == parser)
		{
			existingSectionCount = scriptInfo.SectionCount;
			return scriptInfo;
		}
		Dictionary<int, int> destinations = ScriptDestinations(scriptStart);
		int scriptLength = parser.FindLength(model, scriptStart, destinations);
		string content = parser.Parse(model, scriptStart, scriptLength, ref existingSectionCount, updateBody);
		scriptInfo = new ScriptInfo(scriptStart, scriptLength, parser, content, existingSectionCount);
		destinations[scriptStart] = scriptLength;
		cachedScripts[scriptStart] = scriptInfo;
		return scriptInfo;
	}

	private static IReadOnlyList<string> GetOptions(IDataModel model, string enumName)
	{
		if (model.TryGetList(enumName, out ValidationList nameArray))
		{
			return nameArray;
		}
		if (enumName == "data.pokemon.names" && model.GetTable("data.pokemon.names") == null && model.GetTable("data.pokemon.stats") != null)
		{
			enumName = "data.pokemon.stats";
		}
		if (!model.TryGetNameArray(enumName, out ArrayRun enumArray))
		{
			if (model.TryGetIndexNames(enumName, out IReadOnlyList<string> indexArray))
			{
				return indexArray;
			}
			if (model.TryGetDerivedEnumNames(enumName, out IReadOnlyList<string> derivedEnumArray))
			{
				return derivedEnumArray;
			}
			if (model.TryGetListEnumNames(enumName, out IReadOnlyList<string> listContent))
			{
				return listContent;
			}
			return new string[0];
		}
		int optionCount = enumArray.ElementCount;
		List<string> results = new List<string>();
		int textIndex = 0;
		int segmentOffset = 0;
		for (; textIndex < enumArray.ElementContent.Count; textIndex++)
		{
			ArrayRunElementSegment segmnt = enumArray.ElementContent[textIndex];
			if (segmnt.Type == ElementContentType.PCS || (segmnt is ArrayRunPointerSegment pSegment && pSegment.InnerFormat == PCSRun.SharedFormatString))
			{
				break;
			}
			segmentOffset += segmnt.Length;
		}
		if (textIndex == enumArray.ElementContent.Count)
		{
			return new string[0];
		}
		ArrayRunElementSegment segment = enumArray.ElementContent[textIndex];
		bool isPointer = segment.Type == ElementContentType.Pointer;
		Dictionary<string, int> resultCache = new Dictionary<string, int>();
		int invalid = 0;
		for (int i = 0; i < optionCount; i++)
		{
			int elementStart = enumArray.Start + enumArray.ElementLength * i + segmentOffset;
			int elementLength = segment.Length;
			if (isPointer)
			{
				elementStart = model.ReadPointer(elementStart);
				elementLength = ((elementStart >= 0 && elementStart < model.Count) ? PCSString.ReadString(model, elementStart, allowCharacterRepeates: true) : 0);
				if (elementLength < 1)
				{
					invalid++;
					if (i != 0 || invalid > 1)
					{
						return new string[0];
					}
					AddResult(resultCache, results, i.ToString());
					continue;
				}
			}
			string valueWithQuotes = model.TextConverter.Convert(model, elementStart, elementLength)?.Replace(Environment.NewLine, string.Empty).Trim() ?? string.Empty;
			if (valueWithQuotes.Contains(' '))
			{
				AddResult(resultCache, results, valueWithQuotes);
				continue;
			}
			string value = valueWithQuotes;
			if (value.StartsWith("\""))
			{
				value = value.Substring(1);
			}
			if (value.EndsWith("\""))
			{
				value = value.Substring(0, value.Length - 1);
			}
			AddResult(resultCache, results, value);
		}
		return results;
	}

	/// <summary>
	/// Adds a ~n suffix onto results that have already been added to this result list before.
	/// This lets us easily distinguish multiple elements with the same name.
	/// </summary>
	private static void AddResult(IDictionary<string, int> currentResultsCache, IList<string> results, string newResult)
	{
		if (!currentResultsCache.TryGetValue(newResult.ToLower(), out var count))
		{
			count = 1;
		}
		currentResultsCache[newResult.ToLower()] = count + 1;
		int num;
		if (newResult.StartsWith("\""))
		{
			num = (newResult.EndsWith("\"") ? 1 : 0);
			if (num != 0)
			{
				newResult = newResult.Substring(1, newResult.Length - 2);
			}
		}
		else
		{
			num = 0;
		}
		if (count > 1)
		{
			newResult = newResult + "~" + count;
		}
		if (num != 0)
		{
			newResult = "\"" + newResult + "\"";
		}
		results.Add(newResult);
	}
}
