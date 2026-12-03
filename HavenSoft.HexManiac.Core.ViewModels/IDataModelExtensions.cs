using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels;

public static class IDataModelExtensions
{
	private static readonly Lazy<bool> mapEditorRelease;

	public static bool EditorReleased => mapEditorRelease.Value;

	/// <summary>
	/// Returns a list of autocomplete options, based on the current Text.
	/// If there are very few options and there are no / characters, this also looks for elements with those names.
	/// This allows the user to get results when searching for "charizard" or "brock"
	/// </summary>
	public static IReadOnlyList<string> GetExtendedAutocompleteOptions(this IDataModel model, string text)
	{
		text = text.Replace("é", "e");
		string sanitizedText = text.Replace(" ", string.Empty);
		string textWithExtension = sanitizedText;
		if (sanitizedText.EndsWith("~1"))
		{
			sanitizedText = sanitizedText.Substring(0, text.Length - 2);
		}
		List<string> options = new List<string>(model?.GetAutoCompleteAnchorNameOptions(sanitizedText, int.MaxValue) ?? new string[0]);
		options.AddRange(model?.GetAutoCompleteByteNameOptions(sanitizedText) ?? new string[0]);
		text = text.ToLower();
		for (int i = 1; i < text.Length; i++)
		{
			bool isEndOfSection = i == text.Length - 1 || !char.IsLetter(text[i + 1]);
			if ("yY".Contains(text[i]) & isEndOfSection)
			{
				string startOfText = text.Substring(0, i - 1);
				string endOfText = text.Substring(i + 1);
				IEnumerable<string> pluralResults = (from result in model.GetExtendedAutocompleteOptions(startOfText + "ies" + endOfText)
					where !options.Contains(result)
					select result).Distinct();
				options.AddRange(pluralResults);
			}
		}
		if (!sanitizedText.Contains("/") && sanitizedText.Length >= 3)
		{
			options.AddRange((model?.GetAutoCompleteAnchorNameOptions("/" + sanitizedText) ?? new string[0]).Where((string option) => option.ToLower().Replace(" ", string.Empty).MatchesPartial(sanitizedText.ToLower())));
		}
		IEnumerable<string> bestMatches = options.Where((string option) => option.ToLower().Contains(text));
		options = bestMatches.Concat(options).Distinct().ToList();
		if (textWithExtension.EndsWith("~1"))
		{
			options = options.Where((string option) => !option.Contains("~") || option.Contains("~1")).ToList();
		}
		return options;
	}

	static IDataModelExtensions()
	{
		TimeZoneInfo centralZone = TimeZoneInfo.FindSystemTimeZoneById("Central Standard Time");
		mapEditorRelease = new Lazy<bool>(() => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, centralZone) >= new DateTime(2022, 12, 25, 12, 0, 0));
	}

	public static List<MapInfo> GetMatchingMaps(this IDataModel model, string text)
	{
		if (!mapEditorRelease.Value)
		{
			return new List<MapInfo>();
		}
		IReadOnlyList<MapInfo> readOnlyList = model.CurrentCacheScope?.GetAllMaps();
		List<MapInfo> results = ((readOnlyList != null) ? readOnlyList.Where((MapInfo map) => map.Name.MatchesPartial(text) && map.Name.SkipCount(text) <= text.Length).ToList() : null) ?? new List<MapInfo>();
		string lower = text.ToLower();
		foreach (MapInfo result in results)
		{
			if (result.Name.ToLower() == lower)
			{
				return new List<MapInfo> { result };
			}
		}
		return results;
	}

	public static IList<DocLabel> GetMatchingDocumentation(this IReadOnlyList<DocLabel> availableDocs, string text)
	{
		return availableDocs.Where((DocLabel doc) => doc.Label.MatchesPartial(text)).ToList();
	}
}
