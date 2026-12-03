using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models.Code;

public class LabelLibrary
{
	private readonly IDataModel model;

	private readonly IDictionary<string, int> labels;

	private readonly IDictionary<string, List<int>> unresolvedLabels;

	public bool RequireCompleteAddresses { get; init; } = true;

	public ITableRun Table(string table)
	{
		return model.GetTable(table);
	}

	public LabelLibrary(IDataModel data, IDictionary<string, int> additionalLabels)
	{
		model = data;
		labels = additionalLabels;
		unresolvedLabels = new Dictionary<string, List<int>>();
	}

	public int ResolveLabel(string label)
	{
		int offset = 0;
		if (label == "null")
		{
			return -134217728;
		}
		string[] parts = label.Split("+");
		if (parts != null && parts.Length == 2)
		{
			label = parts[0];
			int.TryParse(parts[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out offset);
		}
		if (labels != null && labels.TryGetValue(label, out var result))
		{
			return result + offset;
		}
		int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, label);
		if (address == -134217728)
		{
			return address;
		}
		return address + offset;
	}

	public bool TryResolveLabel(string label, out int address)
	{
		address = ResolveLabel(label);
		return address >= 0;
	}

	public bool TryResolveValue(string title, out int value)
	{
		return model.TryGetUnmappedConstant(title, out value);
	}

	public void AddUnresolvedLabel(string label, int source)
	{
		if (!unresolvedLabels.TryGetValue(label, out List<int> list))
		{
			list = new List<int>();
			unresolvedLabels.Add(label, list);
		}
		if (!list.Contains(source))
		{
			list.Add(source);
		}
	}

	public void ResolveUnresolvedLabels(int scriptStart, List<byte> script, byte endCommand)
	{
		foreach (string label in unresolvedLabels.Keys)
		{
			int destination = scriptStart + script.Count - -134217728;
			foreach (int address in unresolvedLabels[label])
			{
				script[address - scriptStart] = (byte)destination;
				script[address - scriptStart + 1] = (byte)(destination >> 8);
				script[address - scriptStart + 2] = (byte)(destination >> 16);
				script[address - scriptStart + 3] = (byte)(destination >> 24);
			}
			labels[label] = scriptStart + script.Count;
			script.Add(endCommand);
		}
		unresolvedLabels.Clear();
		if (labels.Values.Any((int num) => num == scriptStart + script.Count))
		{
			script.Add(endCommand);
		}
	}
}
