using System.Collections.Generic;
using System.Text;

namespace HavenSoft.HexManiac.Core.Models.CubeUpdate;

public class CubeUpdateReport
{
	public string DetectedVersion { get; set; }

	public int VersionMatches { get; set; }

	public int VersionTotal { get; set; }

	public int AnchorsMerged { get; set; }

	public int NodesEdited { get; set; }

	public int Conflicts { get; set; }

	public int TablesGrown { get; set; }

	public int Copies { get; set; }

	public int CopiedBytes { get; set; }

	public List<string> Skipped { get; } = new List<string>();

	public List<string> Notes { get; } = new List<string>();

	public Dictionary<string, int> EditsPerAnchor { get; } = new Dictionary<string, int>();

	public override string ToString()
	{
		StringBuilder text = new StringBuilder();
		StringBuilder stringBuilder = text;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(43, 3, stringBuilder);
		handler.AppendLiteral("Detected version: ");
		handler.AppendFormatted(DetectedVersion);
		handler.AppendLiteral(" (");
		handler.AppendFormatted(VersionMatches);
		handler.AppendLiteral(" of ");
		handler.AppendFormatted(VersionTotal);
		handler.AppendLiteral(" data nodes match).");
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = text;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(121, 5, stringBuilder);
		handler.AppendLiteral("Carried over: ");
		handler.AppendFormatted(NodesEdited);
		handler.AppendLiteral(" edited entries in ");
		handler.AppendFormatted(EditsPerAnchor.Count);
		handler.AppendLiteral(" tables, ");
		handler.AppendFormatted(TablesGrown);
		handler.AppendLiteral(" tables that you made longer, ");
		handler.AppendFormatted(Copies);
		handler.AppendLiteral(" pieces of new data (");
		handler.AppendFormatted(CopiedBytes, "N0");
		handler.AppendLiteral(" bytes) moved to free space.");
		stringBuilder3.AppendLine(ref handler);
		if (Conflicts > 0)
		{
			stringBuilder = text;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(72, 1, stringBuilder);
			handler.AppendFormatted(Conflicts);
			handler.AppendLiteral(" entries were changed by you AND by the new CUBE; your version was kept.");
			stringBuilder4.AppendLine(ref handler);
		}
		foreach (string line in Skipped)
		{
			text.AppendLine("Not carried over: " + line);
		}
		foreach (string line2 in Notes)
		{
			text.AppendLine(line2);
		}
		return text.ToString();
	}
}
