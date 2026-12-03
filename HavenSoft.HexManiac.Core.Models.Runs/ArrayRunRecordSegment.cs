using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs.Factory;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRunRecordSegment : ArrayRunElementSegment
{
	public string MatchField { get; }

	public IReadOnlyDictionary<int, string> EnumForValue { get; }

	public override string SerializeFormat
	{
		get
		{
			string records = "|".Join(from pair in EnumForValue
				orderby pair.Key
				select $"{pair.Key}={pair.Value}");
			return $"{base.SerializeFormat}|s={MatchField}({records})";
		}
	}

	public ArrayRunRecordSegment(string name, int length, string recordSwitch)
		: base(name, ElementContentType.Integer, length)
	{
		recordSwitch = recordSwitch.Substring(3);
		MatchField = recordSwitch.Split("(")[0];
		if (string.IsNullOrEmpty(MatchField))
		{
			throw new ArrayRunParseException("Record format is s={name}({number}={enum}|...).");
		}
		recordSwitch = recordSwitch.Substring(MatchField.Length + 1).Replace(")", string.Empty);
		Dictionary<int, string> enumForValue = new Dictionary<int, string>();
		string[] array = recordSwitch.Split("|");
		for (int i = 0; i < array.Length; i++)
		{
			string[] keyAndValue = array[i].Split("=");
			if (keyAndValue.Length == 2 && int.TryParse(keyAndValue[0], out var key))
			{
				enumForValue[key] = keyAndValue[1];
			}
		}
		EnumForValue = enumForValue;
	}

	public ArrayRunElementSegment CreateConcrete(IDataModel model, int offset)
	{
		ITableRun table = (ITableRun)model.GetNextRun(offset);
		return CreateConcrete(model, table, offset);
	}

	public ArrayRunElementSegment CreateConcrete(IDataModel model, ITableRun table, int offset)
	{
		ArrayRunElementSegment defaultConcrete = new ArrayRunElementSegment(Name, ElementContentType.Integer, Length, TextConverter);
		int matchFieldOffset = 0;
		int matchFieldIndex = 0;
		for (int i = 0; i < table.ElementContent.Count && !(table.ElementContent[i].Name == MatchField); i++)
		{
			matchFieldOffset += table.ElementContent[i].Length;
			matchFieldIndex++;
		}
		if (matchFieldOffset == table.ElementLength)
		{
			return defaultConcrete;
		}
		ArrayOffset offsets = table.ConvertByteOffsetToArrayOffset(offset);
		int fieldStart = table.Start + offsets.ElementIndex * table.ElementLength + matchFieldOffset;
		if (!fieldStart.InRange(0, model.Count))
		{
			return defaultConcrete;
		}
		int matchFieldValue = model.ReadMultiByteValue(fieldStart, table.ElementContent[matchFieldIndex].Length);
		return CreateConcrete(model.FormatRunFactory, model.TextConverter, matchFieldValue);
	}

	public ArrayRunElementSegment CreateConcrete(IFormatRunFactory formatRunFactory, ITextConverter textConverter, int matchFieldValue)
	{
		ArrayRunElementSegment defaultConcrete = new ArrayRunElementSegment(Name, ElementContentType.Integer, Length, TextConverter);
		if (!EnumForValue.TryGetValue(matchFieldValue, out string enumName))
		{
			return defaultConcrete;
		}
		if (enumName.StartsWith("<") && enumName.EndsWith(">"))
		{
			enumName = enumName.Substring(1, enumName.Length - 2);
			if (enumName.Length > 0)
			{
				return new ArrayRunPointerSegment(formatRunFactory, Name, enumName);
			}
			return new ArrayRunElementSegment(Name, ElementContentType.Pointer, 4, textConverter);
		}
		return new ArrayRunEnumSegment(Name, Length, enumName);
	}

	public string ToText(IDataModel model, ITableRun table, int offset, int depth = 0)
	{
		return CreateConcrete(model, table, offset).ToText(model, offset, depth);
	}

	public override string ToText(IDataModel rawData, int offset, int depth = 0)
	{
		return CreateConcrete(rawData, offset).ToText(rawData, offset, depth);
	}

	public bool DependsOn(string anchorName)
	{
		return EnumForValue.Values.Contains(anchorName);
	}
}
