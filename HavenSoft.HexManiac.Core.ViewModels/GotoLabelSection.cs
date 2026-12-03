using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class GotoLabelSection : ViewModelCore
{
	private const int MaxCategories = 49;

	private int width;

	private int height;

	public int Width
	{
		get
		{
			return width;
		}
		set
		{
			Set(ref width, value, "Width");
		}
	}

	public int Height
	{
		get
		{
			return height;
		}
		set
		{
			Set(ref height, value, "Height");
		}
	}

	public ObservableCollection<GotoToken> Tokens { get; }

	public event EventHandler GenerateLowerRow;

	public event EventHandler ClearLowerRows;

	public GotoLabelSection(IEnumerable<string> allOptions, IEnumerable<string> previousSectionSelections)
	{
		string prefix = string.Join(".", previousSectionSelections);
		if (prefix.Length > 0)
		{
			prefix += ".";
		}
		HashSet<string> thisLevel = new HashSet<string>();
		List<string> noNumbers = new List<string>();
		List<string> hasNumbers = new List<string>();
		foreach (string option in allOptions)
		{
			if (option.Any(char.IsNumber))
			{
				hasNumbers.Add(option);
			}
			else
			{
				noNumbers.Add(option);
			}
		}
		foreach (string option2 in noNumbers.OrderBy((string text) => text).Concat(hasNumbers))
		{
			if (option2.StartsWith(prefix))
			{
				thisLevel.Add(DotSplit(option2.Substring(prefix.Length)));
			}
		}
		Tokens = GotoToken.Generate(thisLevel);
		int count = Tokens.Count;
		if (count > 49)
		{
			Tokens.Clear();
			Tokens.Add(new GotoToken
			{
				Content = $"({count} options)",
				IsSelectable = false
			});
		}
		Initialize();
	}

	private string DotSplit(string content)
	{
		string[] parts = content.Split(".");
		string firstPart = parts[0];
		for (int i = 1; i < parts.Length; i++)
		{
			if (parts[i].Length == 0 || parts[i][0] == ' ' || ((IEnumerable<char>)firstPart).Count('"') % 2 != 0)
			{
				firstPart = firstPart + "." + parts[i];
				continue;
			}
			if (((IEnumerable<char>)firstPart).Count('(') > ((IEnumerable<char>)firstPart).Count(')'))
			{
				firstPart = firstPart + "." + parts[i];
				continue;
			}
			if (firstPart.Length != 1)
			{
				break;
			}
			firstPart = firstPart + "." + parts[i];
		}
		return firstPart;
	}

	public GotoLabelSection(string prefix, IList<GotoToken> tokens)
	{
		tokens = tokens.OrderBy((GotoToken t) => t.Content).ToList();
		Tokens = new ObservableCollection<GotoToken>();
		foreach (GotoToken token in tokens)
		{
			Tokens.Add(new GotoToken
			{
				Content = prefix + "." + token.Content,
				IsSelected = token.IsSelected,
				IsSelectable = token.IsSelectable
			});
		}
		if (tokens.Count == 0)
		{
			Tokens.Add(new GotoToken
			{
				Content = prefix
			});
			if (prefix.EndsWith(" options)"))
			{
				Tokens[0].IsSelectable = false;
			}
		}
		Initialize();
	}

	private void Initialize()
	{
		height = (int)Math.Floor(Math.Sqrt(Tokens.Count));
		width = (int)Math.Ceiling((double)Tokens.Count / (double)height);
		foreach (GotoToken token in Tokens)
		{
			token.Bind("IsSelected", (GotoToken obj, PropertyChangedEventArgs e) =>
			{
				if (!obj.IsSelected)
				{
					ClearLowerRows?.Invoke(this, EventArgs.Empty);
				}
				else
				{
					foreach (GotoToken token2 in Tokens)
					{
						token2.IsSelected = token2 == token;
					}
					GenerateLowerRow?.Invoke(this, EventArgs.Empty);
				}
			});
		}
	}

	public static IEnumerable<string> GetSectionSelections(IEnumerable<GotoLabelSection> sections)
	{
		foreach (GotoLabelSection section in sections)
		{
			GotoToken selectedToken = section.Tokens.FirstOrDefault((GotoToken token) => token.IsSelected);
			if (selectedToken != null)
			{
				yield return selectedToken.Content;
				continue;
			}
			yield break;
		}
	}

	public static GotoLabelSection Build(IDataModel model, string filter, IReadOnlyList<DocLabel> docs, IEnumerable<GotoLabelSection> previousSections, bool includeMatchingMaps)
	{
		using (ModelCacheScope.CreateScope(model))
		{
			List<string> allOptions = model.GetExtendedAutocompleteOptions(filter)?.ToList() ?? new List<string>();
			allOptions.AddRange(from map in model.GetMatchingMaps(filter)
				select map.Name);
			allOptions.AddRange(from doc in docs.GetMatchingDocumentation(filter)
				select doc.Label);
			allOptions.AddRange(GotoAliases.Matching(model, filter).Except(allOptions));
			List<string> selections = GetSectionSelections(previousSections).ToList();
			GotoLabelSection newSection = new GotoLabelSection(allOptions, selections);
			if (newSection.Tokens.Count == 1)
			{
				newSection.Tokens[0].IsSelected = true;
				GotoLabelSection child = Build(model, filter, docs, previousSections.Concat(new GotoLabelSection[1] { newSection }), includeMatchingMaps);
				if (child.Tokens.All((GotoToken token) => token.Content.Length < 20))
				{
					newSection = new GotoLabelSection(newSection.Tokens[0].Content, child.Tokens);
				}
				else
				{
					newSection.Tokens[0].IsSelected = false;
				}
			}
			return newSection;
		}
	}
}
