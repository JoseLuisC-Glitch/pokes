using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Code;

public record DecompileLabelLibrary(IDataModel Model, int Start, int Length)
{
	private readonly Dictionary<int, string> labels = new Dictionary<int, string>();

	private const string SENTINEL = ".sentinel.";

	private readonly HashSet<int> rawLabels = new HashSet<int>();

	public IEnumerable<int> AutoLabels => rawLabels.Where((int key) => key.InRange(Start, Start + Length));

	/// <param name="isScriptAddress">
	/// If this is false, the address is not the start of a script, but some other kind of data.
	/// Only turn script addresses into section headers.
	/// </param>
	public string AddressToLabel(int address, bool isScriptAddress)
	{
		if (address == -134217728)
		{
			return "null";
		}
		if (address < 0)
		{
			address -= -134217728;
		}
		if (labels.TryGetValue(address, out string label))
		{
			return label;
		}
		if (isScriptAddress)
		{
			string anchor = Model.GetAnchorFromAddress(-1, address);
			if (anchor != null && anchor.Length > 4)
			{
				labels[address] = anchor;
				return anchor;
			}
		}
		if (isScriptAddress && address.InRange(Start, Start + Length))
		{
			label = ".sentinel." + labels.Count;
			labels[address] = label;
			return label;
		}
		rawLabels.Add(address);
		return address.ToAddress();
	}

	public IReadOnlyDictionary<string, string> FinalizeLabels(ref int existingSectionCount)
	{
		new HashSet<int>();
		List<int> matches = labels.Keys.Where((int key) => labels[key].StartsWith(".sentinel.")).ToList();
		matches.Sort();
		Dictionary<string, string> results = new Dictionary<string, string>();
		for (int i = 0; i < matches.Count; i++)
		{
			results[labels[matches[i]]] = "section" + (existingSectionCount + i);
		}
		existingSectionCount += matches.Count;
		return results;
	}

	public string FinalizeLine(IReadOnlyDictionary<string, string> sections, string line)
	{
		int start = line.IndexOf(".sentinel.");
		if (start == -1)
		{
			return line;
		}
		string text = line;
		int num = start + ".sentinel.".Length;
		int index = int.Parse(new string(text.Substring(num, text.Length - num).TakeWhile(char.IsDigit).ToArray()));
		line = line.Replace(".sentinel." + index, sections[".sentinel." + index]);
		return FinalizeLine(sections, line);
	}
}
