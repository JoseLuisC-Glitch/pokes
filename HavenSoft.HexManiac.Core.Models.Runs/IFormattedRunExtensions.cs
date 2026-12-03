namespace HavenSoft.HexManiac.Core.Models.Runs;

public static class IFormattedRunExtensions
{
	public static bool ContainsOnlyPointerToSelf(this IFormattedRun run)
	{
		if (run.PointerSources == null)
		{
			return false;
		}
		if (run.PointerSources.Count != 1)
		{
			return false;
		}
		int source = run.PointerSources[0];
		if (source >= run.Start)
		{
			return source < run.Start + run.Length;
		}
		return false;
	}
}
