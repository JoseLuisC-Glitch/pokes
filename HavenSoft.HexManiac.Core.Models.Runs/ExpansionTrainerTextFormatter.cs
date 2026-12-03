using System;
using System.Collections.Generic;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models.Runs;

/// <summary>
/// The expansion team text has no level-up / move legality checks (the expansion's learnsets live inside the species struct).
/// It marks what in a '*' line can't be used (unknown keys like 'tera type=', unknown types, 'dynamax=maybe'), because those are ignored when the team is written.
/// </summary>
public record ExpansionTrainerTextFormatter(IDataModel Model) : ITextPreProcessor
{
	public TextFormatting[] Format(string content)
	{
		return new TextFormatting[0];
	}

	public IEnumerable<TextSegment> FindErrors(string content)
	{
		List<TextSegment> errors = new List<TextSegment>();
		if (string.IsNullOrEmpty(content))
		{
			return errors;
		}
		IReadOnlyList<string> types = null;
		string[] lines = content.SplitLines();
		for (int i = 0; i < lines.Length; i++)
		{
			int star = lines[i].IndexOf('*');
			if (star < 0 || lines[i].Substring(0, star).Trim().Length > 0)
			{
				continue;
			}
			if (types == null)
			{
				types = ModelCacheScope.GetCache(Model).GetOptions("data.pokemon.type.names");
			}
			foreach (ExpansionTrainerTeamRun.ExtraField error in ExpansionTrainerTeamRun.FindExtraErrors(lines[i].Substring(star + 1), types))
			{
				errors.Add(new TextSegment(i, star + 1 + error.Start, Math.Max(1, error.Length), SegmentType.Error));
			}
		}
		return errors;
	}
}
