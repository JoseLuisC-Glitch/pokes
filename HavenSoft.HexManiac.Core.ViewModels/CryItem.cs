using System;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Sound;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class CryItem : ViewModelCore
{
	private bool isFilteredOut;

	private bool selected;

	public int Index { get; }

	public string Name { get; }

	public int EntryAddress { get; }

	public int SampleAddress { get; }

	public GbaSample Sample { get; }

	public string Label
	{
		get
		{
			if (!string.IsNullOrEmpty(Name))
			{
				return $"{Index} {Name}";
			}
			return Index.ToString();
		}
	}

	public string Summary
	{
		get
		{
			if (Sample != null)
			{
				return $"{Sample.SampleRate:0} Hz, {Sample.DurationSeconds:0.00} s";
			}
			return "(invalid)";
		}
	}

	public bool IsFilteredOut
	{
		get
		{
			return isFilteredOut;
		}
		set
		{
			TryUpdate(ref isFilteredOut, value, "IsFilteredOut");
		}
	}

	public bool Selected
	{
		get
		{
			return selected;
		}
		set
		{
			TryUpdate(ref selected, value, "Selected");
		}
	}

	public CryItem(int index, string name, int entryAddress, int sampleAddress, GbaSample sample)
	{
		string text = name ?? string.Empty;
		Index = index;
		Name = text;
		EntryAddress = entryAddress;
		SampleAddress = sampleAddress;
		Sample = sample;
	}

	public void MatchToFilter(string filter)
	{
		if (string.IsNullOrWhiteSpace(filter))
		{
			IsFilteredOut = false;
			return;
		}
		string[] terms = filter.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		IsFilteredOut = !Enumerable.All(terms, (string term) => Index.ToString() == term || Name.Contains(term, StringComparison.OrdinalIgnoreCase));
	}
}
