using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunTupleSegment : ArrayRunHexSegment
{
	public override string SerializeFormat
	{
		get
		{
			string format = base.SerializeFormat;
			format = format.Substring(0, format.Length - "|h".Length);
			return format + "|t" + string.Empty.Join(Elements.Select((TupleSegment e) => e.Format));
		}
	}

	public IReadOnlyList<TupleSegment> Elements { get; }

	public int VisibleElementCount => Elements.Count - Enumerable.Count(Elements, (TupleSegment e) => string.IsNullOrEmpty(e.Name));

	public ArrayRunTupleSegment(string name, string contract, int length)
		: base(name, length)
	{
		List<TupleSegment> content = new List<TupleSegment>();
		string[] array = contract.Split(new char[1] { '|' }, StringSplitOptions.RemoveEmptyEntries);
		foreach (string part in array)
		{
			string elementName = part.Split('.', ':')[0];
			string elementEnumName = ".".Join(part.Split(new char[2] { '.', ':' }, StringSplitOptions.RemoveEmptyEntries).Skip(1));
			int elementSize = part.Substring(elementName.Length, part.Length - elementName.Length - elementEnumName.Length).Sum((char c) => c switch
			{
				':' => 2, 
				'.' => 1, 
				_ => 0, 
			});
			if (elementSize == 0)
			{
				throw new ArrayRunParseException(elementName + ": tuple element needs to have a length.");
			}
			content.Add(new TupleSegment(elementName, elementSize, elementEnumName));
		}
		Elements = content;
		if (content.Sum((TupleSegment seg) => seg.BitWidth) > length * 8)
		{
			throw new ArrayRunParseException(name + ": tuple too long to fit in field!");
		}
	}

	public override string ToText(IDataModel rawData, int offset, int depth = 0)
	{
		string result = "(";
		int bitOffset = 0;
		foreach (TupleSegment segment in Elements)
		{
			if (!string.IsNullOrEmpty(segment.Name))
			{
				if (!string.IsNullOrEmpty(segment.SourceName))
				{
					IReadOnlyList<string> options = rawData.GetOptions(segment.SourceName);
					int value = segment.Read(rawData, offset, bitOffset);
					string text = ((options.Count > value && value >= 0) ? options[value] : null) ?? value.ToString();
					result += ((text.Contains(" ") && !text.Contains("\"")) ? ("\"" + text + "\"") : text);
					result += " ";
				}
				else
				{
					result = ((segment.BitWidth != 1) ? (result + segment.Read(rawData, offset, bitOffset) + " ") : (result + ((segment.Read(rawData, offset, bitOffset) == 1) ? "true " : "false ")));
				}
			}
			bitOffset += segment.BitWidth;
		}
		return result.Trim() + ")";
	}

	public override bool Write(IReadOnlyList<ArrayRunElementSegment> parentSegments, IDataModel model, ModelDelta token, int start, ref string data)
	{
		List<string> parts = data.Split(new string[3] { "(", ")", " " }, StringSplitOptions.RemoveEmptyEntries).ToList();
		TableStreamRun.Recombine(parts, "\"", "\"");
		data = string.Empty;
		if (parts.Count != VisibleElementCount)
		{
			return false;
		}
		int bitOffset = 0;
		int partIndex = 0;
		bool anyChanges = false;
		for (int i = 0; i < Elements.Count; i++)
		{
			int value3;
			if (string.IsNullOrEmpty(Elements[i].Name))
			{
				anyChanges |= Elements[i].Write(model, token, start, bitOffset, 0);
				partIndex--;
			}
			else if (!string.IsNullOrEmpty(Elements[i].SourceName))
			{
				if (ArrayRunEnumSegment.TryParse(Elements[i].SourceName, model, parts[partIndex], out var value))
				{
					anyChanges |= Elements[i].Write(model, token, start, bitOffset, value);
				}
			}
			else if (Elements[i].BitWidth == 1)
			{
				if (bool.TryParse(parts[partIndex], out var value2))
				{
					anyChanges |= Elements[i].Write(model, token, start, bitOffset, value2 ? 1 : 0);
				}
			}
			else if (int.TryParse(parts[partIndex], out value3))
			{
				anyChanges |= Elements[i].Write(model, token, start, bitOffset, value3);
			}
			partIndex++;
			bitOffset += Elements[i].BitWidth;
		}
		int remainingBits = Length * 8 - bitOffset;
		if (remainingBits > 0)
		{
			anyChanges |= new TupleSegment(string.Empty, remainingBits).Write(model, token, start, bitOffset, 0);
		}
		return anyChanges;
	}

	public IReadOnlyList<AutocompleteItem> GetAutocomplete(IDataModel model, string text)
	{
		List<string> tupleTokens = text.Split(" ").ToList();
		TableStreamRun.Recombine(tupleTokens, "\"", "\"");
		if (tupleTokens[0].StartsWith("("))
		{
			tupleTokens[0] = tupleTokens[0].Substring(1);
		}
		List<TupleSegment> visibleTupleElements = Elements.Where((TupleSegment element) => !string.IsNullOrEmpty(element.Name)).ToList();
		string optionToken = tupleTokens.Last();
		tupleTokens = tupleTokens.Take(tupleTokens.Count - 1).ToList();
		if (visibleTupleElements.Count > tupleTokens.Count)
		{
			TupleSegment tupleToken = visibleTupleElements[tupleTokens.Count];
			if (optionToken.StartsWith("\""))
			{
				optionToken = optionToken.Substring(1);
			}
			if (optionToken.EndsWith("\""))
			{
				optionToken = optionToken.Substring(0, optionToken.Length - 1);
			}
			if (!string.IsNullOrEmpty(tupleToken.SourceName))
			{
				IEnumerable<string> optionText = ArrayRunEnumSegment.GetBestOptions(ArrayRunEnumSegment.GetOptions(model, tupleToken.SourceName), optionToken);
				return CreateTupleEnumAutocompleteOptions(tupleTokens, optionText);
			}
			if (tupleToken.BitWidth == 1)
			{
				IEnumerable<string> optionText2 = new string[2] { "false", "true" }.Where((string option) => option.MatchesPartial(optionToken));
				return CreateTupleEnumAutocompleteOptions(tupleTokens, optionText2);
			}
		}
		return null;
	}

	public bool DependsOn(string anchorName)
	{
		return Elements.Any((TupleSegment element) => element.SourceName == anchorName);
	}

	public string ConstructAutocompleteLine(IReadOnlyList<string> previousTokens, string option)
	{
		string newLine = "(";
		newLine += " ".Join(previousTokens);
		if (previousTokens.Count > 0)
		{
			newLine += " ";
		}
		newLine += option;
		if (previousTokens.Count + 1 < VisibleElementCount)
		{
			newLine += " ";
		}
		if (previousTokens.Count + 1 == VisibleElementCount)
		{
			newLine += ")";
		}
		return newLine;
	}

	private IReadOnlyList<AutocompleteItem> CreateTupleEnumAutocompleteOptions(IReadOnlyList<string> previousTokens, IEnumerable<string> newToken)
	{
		List<AutocompleteItem> results = new List<AutocompleteItem>();
		foreach (string option in newToken)
		{
			string newLine = ConstructAutocompleteLine(previousTokens, option);
			results.Add(new AutocompleteItem(option, newLine));
		}
		return results;
	}
}
