using System;
using System.Collections.Generic;
using System.Dynamic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models;

public class ModelTupleElement : DynamicObject
{
	private readonly IDataModel model;

	private readonly ITableRun table;

	private readonly int arrayIndex;

	private readonly int segmentOffset;

	private readonly ArrayRunTupleSegment tuple;

	private readonly Func<ModelDelta> tokenFactory;

	public object this[string fieldName]
	{
		get
		{
			string matchName = ArrayRunEnumSegment.GetBestOptions(tuple.Elements.Select((TupleSegment element) => element.Name), fieldName).First();
			TupleSegment tup = tuple.Elements.First((TupleSegment seg) => seg.Name == matchName);
			int value = GetValue(tup);
			if (!string.IsNullOrEmpty(tup.SourceName))
			{
				return GetEnumValue(tup, value);
			}
			return value;
		}
		set
		{
			if (value is bool b)
			{
				value = Convert.ToInt32(b);
			}
			if (value is string s)
			{
				string matchName = ArrayRunEnumSegment.GetBestOptions(tuple.Elements.Select((TupleSegment element) => element.Name), fieldName).First();
				TupleSegment tup = tuple.Elements.First((TupleSegment seg) => seg.Name == matchName);
				if (TryConvertEnumTextToValue(tup, s, out var result))
				{
					value = result;
				}
			}
			SetValue(fieldName, (int)value);
		}
	}

	public int FieldCount => tuple.Elements.Count;

	public ModelTupleElement(IDataModel model, ITableRun table, int arrayIndex, int segmentOffset, ArrayRunTupleSegment tuple, Func<ModelDelta> tokenFactory)
	{
		this.model = model;
		this.table = table;
		this.arrayIndex = arrayIndex;
		this.segmentOffset = segmentOffset;
		this.tuple = tuple;
		this.tokenFactory = tokenFactory;
	}

	public ModelTupleElement(IDataModel model, ITableRun table, int arrayIndex, int segmentOffset, ArrayRunBitArraySegment bits, Func<ModelDelta> tokenFactory)
	{
		string contract = "|".Join(from option in bits.GetOptions(model)
			select option + ".");
		this.model = model;
		this.table = table;
		this.arrayIndex = arrayIndex;
		this.segmentOffset = segmentOffset;
		tuple = new ArrayRunTupleSegment(bits.Name, contract, bits.Length);
		this.tokenFactory = tokenFactory;
	}

	public bool HasField(string name)
	{
		return tuple.Elements.Any((TupleSegment field) => field.Name == name);
	}

	public int GetValue(string fieldName)
	{
		string matchName = ArrayRunEnumSegment.GetBestOptions(tuple.Elements.Select((TupleSegment element) => element.Name), fieldName).First();
		TupleSegment tup = tuple.Elements.First((TupleSegment seg) => seg.Name == matchName);
		return GetValue(tup);
	}

	private int GetValue(TupleSegment tup)
	{
		int start = table.Start + table.ElementLength * arrayIndex;
		start += table.ElementContent.Until((ArrayRunElementSegment seg) => seg.Name == tuple.Name).Sum((ArrayRunElementSegment seg) => seg.Length);
		int bitOffset = tuple.Elements.Until((TupleSegment seg) => seg == tup).Sum((TupleSegment seg) => seg.BitWidth);
		return tup.Read(model, start, bitOffset);
	}

	public string GetEnumValue(string fieldName)
	{
		string matchName = ArrayRunEnumSegment.GetBestOptions(tuple.Elements.Select((TupleSegment element) => element.Name), fieldName).First();
		TupleSegment tup = tuple.Elements.First((TupleSegment seg) => seg.Name == matchName);
		int value = GetValue(tup);
		return GetEnumValue(tup, value);
	}

	private string GetEnumValue(TupleSegment tup, int value)
	{
		IReadOnlyList<string> options = ArrayRunEnumSegment.GetOptions(model, tup.SourceName);
		if (options != null && value.InRange(0, options.Count))
		{
			return options[value];
		}
		return null;
	}

	public void SetValue(string fieldName, int value)
	{
		string matchName = ArrayRunEnumSegment.GetBestOptions(tuple.Elements.Select((TupleSegment element) => element.Name), fieldName).First();
		TupleSegment tup = tuple.Elements.First((TupleSegment seg) => seg.Name == matchName);
		int start = table.Start + table.ElementLength * arrayIndex + segmentOffset;
		int bitOffset = tuple.Elements.Until((TupleSegment seg) => seg == tup).Sum((TupleSegment seg) => seg.BitWidth);
		tup.Write(model, tokenFactory(), start, bitOffset, value);
	}

	private bool TryConvertEnumTextToValue(TupleSegment tup, string text, out int result)
	{
		result = 0;
		if (!string.IsNullOrEmpty(tup.SourceName))
		{
			IReadOnlyList<string> options = ArrayRunEnumSegment.GetOptions(model, tup.SourceName);
			string option = ArrayRunEnumSegment.GetBestOptions(options, text).FirstOrDefault();
			if (option != null)
			{
				result = options.IndexOf(option);
				return true;
			}
		}
		return false;
	}

	public override bool TryGetMember(GetMemberBinder binder, out object? result)
	{
		result = null;
		string matchName = ArrayRunEnumSegment.GetBestOptions(tuple.Elements.Select((TupleSegment element) => element.Name), binder.Name).FirstOrDefault();
		TupleSegment seg = tuple.Elements.FirstOrDefault((TupleSegment segment) => segment.Name == matchName);
		if (seg == null)
		{
			throw new ArgumentException("Couldn't find a member named " + binder.Name + ". Available members include: " + ", ".Join(table.ElementContent.Select((ArrayRunElementSegment s) => s.Name)));
		}
		result = this[seg.Name];
		return true;
	}

	public override bool TrySetMember(SetMemberBinder binder, object? value)
	{
		string matchName = ArrayRunEnumSegment.GetBestOptions(tuple.Elements.Select((TupleSegment element) => element.Name), binder.Name).FirstOrDefault();
		if (matchName == null)
		{
			return base.TrySetMember(binder, value);
		}
		TupleSegment seg = tuple.Elements.FirstOrDefault((TupleSegment segment) => segment.Name == matchName);
		this[seg.Name] = value;
		return true;
	}

	public override string ToString()
	{
		StringBuilder result = new StringBuilder("{ ");
		bool first = true;
		foreach (TupleSegment seg in tuple.Elements)
		{
			if (!first)
			{
				result.Append(", ");
			}
			first = false;
			result.Append(seg.Name + ": " + this[seg.Name]);
		}
		result.Append(" }");
		return result.ToString();
	}
}
