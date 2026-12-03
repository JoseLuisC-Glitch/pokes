using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public record TrainerTextFormatter(IDataModel Model) : ITextPreProcessor
{
	public TextFormatting[] Format(string content)
	{
		return new TextFormatting[0];
	}

	public IEnumerable<TextSegment> FindErrors(string content)
	{
		List<TextSegment> errors = new List<TextSegment>();
		int species = 0;
		string[] lines = content.SplitLines();
		for (int i = 0; i < lines.Length; i++)
		{
			if (!string.IsNullOrWhiteSpace(lines[i]))
			{
				if (lines[i].Trim().StartsWith("-"))
				{
					CheckMoveError(species, i, lines[i], errors);
				}
				else
				{
					species = CheckPokemonError(i, lines[i], errors);
				}
			}
		}
		return errors;
	}

	private int CheckPokemonError(int lineNumber, string line, IList<TextSegment> errors)
	{
		List<string> tokens = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
		tokens.CombineTokens("\"", "\"");
		if (tokens.Count < 2)
		{
			return 0;
		}
		if (!int.TryParse(tokens[0], out var level))
		{
			return 0;
		}
		ModelCacheScope cache = ModelCacheScope.GetCache(Model);
		if (!cache.GetOptions("data.pokemon.names").TryMatch(tokens[1], out var pokemon))
		{
			return 0;
		}
		IReadOnlyDictionary<int, int> minimumLevels = cache.GetPokemonMinimumLevels();
		if (minimumLevels != null)
		{
			if (minimumLevels.TryGetValue(pokemon, out var minLevel) && minLevel > level)
			{
				errors.Add(new TextSegment(lineNumber, line.IndexOf(tokens[1]), tokens[1].Length, SegmentType.Warning));
			}
			else
			{
				IReadOnlyDictionary<int, int> pokemonDevolutions = cache.GetPokemonDevolutions();
				if (pokemonDevolutions != null && pokemonDevolutions.TryGetValue(pokemon, out var baby) && minimumLevels.TryGetValue(baby, out var babyLevel) && babyLevel > level)
				{
					errors.Add(new TextSegment(lineNumber, line.IndexOf(tokens[1]), tokens[1].Length, SegmentType.Warning));
				}
			}
		}
		return pokemon;
	}

	private void CheckMoveError(int species, int lineNumber, string line, IList<TextSegment> errors)
	{
		line.Substring(1).Trim();
		ModelCacheScope cache = ModelCacheScope.GetCache(Model);
		if (!cache.GetOptions("data.pokemon.moves.names").TryMatch(line, out var move))
		{
			return;
		}
		HashSet<int> allMoves = new HashSet<int>();
		for (int i = 0; i < 5; i++)
		{
			IReadOnlyDictionary<int, IReadOnlyList<int>> levelupMoves = cache.GetLevelupMoves();
			if (levelupMoves != null && levelupMoves.TryGetValue(species, out IReadOnlyList<int> lvlMoves))
			{
				allMoves.AddRange(lvlMoves);
			}
			IReadOnlyDictionary<int, IReadOnlyList<int>> tutorMoves = cache.GetTutorMoves();
			if (tutorMoves != null && tutorMoves.TryGetValue(species, out IReadOnlyList<int> tutMoves))
			{
				allMoves.AddRange(tutMoves);
			}
			IReadOnlyDictionary<int, IReadOnlyList<int>> pokemonEggMoves = cache.GetPokemonEggMoves();
			if (pokemonEggMoves != null && pokemonEggMoves.TryGetValue(species, out IReadOnlyList<int> eggMoves))
			{
				allMoves.AddRange(eggMoves);
			}
			IReadOnlyDictionary<int, IReadOnlyList<int>> tmMoves = cache.GetTmMoves();
			if (tmMoves != null && tmMoves.TryGetValue(species, out IReadOnlyList<int> tmMoves2))
			{
				allMoves.AddRange(tmMoves2);
			}
			IReadOnlyDictionary<int, int> pokemonDevolutions = cache.GetPokemonDevolutions();
			if (pokemonDevolutions == null || !pokemonDevolutions.TryGetValue(species, out var baby))
			{
				break;
			}
			species = baby;
		}
		if (!allMoves.Contains(move) && line.Length > 2)
		{
			errors.Add(new TextSegment(lineNumber, 2, line.Length - 2, SegmentType.Warning));
		}
	}
}
