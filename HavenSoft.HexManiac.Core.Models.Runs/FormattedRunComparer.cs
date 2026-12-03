using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class FormattedRunComparer : IComparer<IFormattedRun>
{
	public static FormattedRunComparer Instance { get; } = new FormattedRunComparer();

	public int Compare(IFormattedRun a, IFormattedRun b)
	{
		return a.Start.CompareTo(b.Start);
	}
}
