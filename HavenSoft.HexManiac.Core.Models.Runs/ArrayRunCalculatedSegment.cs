using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Runs;

/// <summary>
/// Calculation options:
/// (data.pokemon.stats/hp=field)/atk -&gt; get the attack of the pokemon who's hp matches some field in the current table.
/// 5                                 -&gt; a constant
/// field                             -&gt; another field within the current element of this table
/// data.pokemon.stats/hp             -&gt; get the hp of the pokemon with the same index as the current table (TODO)
/// </summary>
public class ArrayRunCalculatedSegment : ArrayRunElementSegment
{
	public IDataModel Model { get; }

	public IReadOnlyList<string> Operands { get; }

	public string Operator { get; }

	public bool HasOperator => !string.IsNullOrEmpty(Operator);

	public string Enum { get; }

	public override string SerializeFormat => Name + "|=" + Operator.Join(Operands) + EnumPostfix;

	private string EnumPostfix
	{
		get
		{
			if (Enum == null)
			{
				return string.Empty;
			}
			return "|" + Enum;
		}
	}

	public ArrayRunCalculatedSegment(IDataModel model, string name, string contract)
		: base(name, ElementContentType.Integer, 0)
	{
		Model = model;
		if (contract.Contains("|"))
		{
			string[] array = contract.Split("|");
			string text = array[0];
			string text2 = array[1];
			contract = text;
			Enum = text2;
		}
		if (contract.Contains("*"))
		{
			string[] parts = contract.Split('*');
			Operands = parts;
			Operator = "*";
		}
		else if (contract.Contains("+"))
		{
			string[] parts2 = contract.Split('+');
			Operands = parts2;
			Operator = "+";
		}
		else if (contract.Contains("÷"))
		{
			string[] parts3 = contract.Split('÷');
			Operands = parts3;
			Operator = "÷";
		}
		else if (contract.Contains("%"))
		{
			string[] parts4 = contract.Split('%');
			Operands = parts4;
			Operator = "%";
		}
		else
		{
			Operands = new string[1] { contract };
			Operator = string.Empty;
		}
	}

	public double CalculatedValue(int index)
	{
		if (string.IsNullOrEmpty(Operands[0]))
		{
			return 0.0;
		}
		ITableRun table = (ITableRun)Model.GetNextRun(index);
		ArrayOffset offset = table.ConvertByteOffsetToArrayOffset(index);
		List<double> values = Operands.Select((string operand) => ParseValue(Model, table, offset.ElementIndex, operand)).ToList();
		return Operator switch
		{
			"+" => values.Aggregate((double a, double b) => a + b), 
			"*" => values.Aggregate((double a, double b) => a * b), 
			"÷" => values.Aggregate((double a, double b) => (b != 0.0) ? (a / b) : 0.0), 
			"%" => (int)values[0] % (int)values[1], 
			_ => values.First(), 
		};
	}

	public static int CalculateSource(IDataModel model, ITableRun table, int elementIndex, string content)
	{
		if (string.IsNullOrEmpty(content))
		{
			return -134217728;
		}
		if (int.TryParse(content, out var _))
		{
			return -134217728;
		}
		ArrayRunElementSegment tableSegment = table?.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg.Name == content);
		if (tableSegment != null)
		{
			return table.Start + table.ElementLength * elementIndex + table.ElementContent.Until((ArrayRunElementSegment seg) => seg == tableSegment).Sum((ArrayRunElementSegment seg) => seg.Length);
		}
		if (content.MatchesPartial("(/=)/"))
		{
			string[] parts = content.Split("(/=)".ToCharArray());
			if (parts.Length != 6)
			{
				return -134217728;
			}
			if (!string.IsNullOrEmpty(parts[0]) || !string.IsNullOrEmpty(parts[4]))
			{
				return -134217728;
			}
			string matchTableName = parts[1];
			string matchTableField = parts[2];
			string matchLocalField = parts[3];
			double localFieldValue = ParseValue(model, table, elementIndex, matchLocalField);
			string valueField = parts[5];
			ITableRun matchTable = model.GetTable(matchTableName);
			if (matchTable == null)
			{
				return -134217728;
			}
			for (int i = 0; i < matchTable.ElementCount; i++)
			{
				if ((double)matchTable.ReadValue(model, i, matchTableField) == localFieldValue)
				{
					return CalculateSource(model, matchTable, i, valueField);
				}
			}
			return CalculateSource(model, matchTable, matchTable.ElementCount, valueField);
		}
		if (content.MatchesPartial("//"))
		{
			string[] parts2 = content.Split("/");
			if (parts2.Length != 3)
			{
				return -134217728;
			}
			int destination = table.ReadPointer(model, elementIndex, parts2[0]);
			if (!(model.GetNextRun(destination) is ITableRun childTable))
			{
				return -134217728;
			}
			int childTableIndex = (int)ParseValue(model, childTable, elementIndex, parts2[1]);
			return CalculateSource(model, childTable, childTableIndex, parts2[2]);
		}
		return -134217728;
	}

	public static double ParseValue(IDataModel model, ITableRun table, int elementIndex, string content)
	{
		if (string.IsNullOrEmpty(content))
		{
			return 0.0;
		}
		if (double.TryParse(content, NumberStyles.Any, CultureInfo.InvariantCulture, out var simpleValue))
		{
			return simpleValue;
		}
		if (content == "last")
		{
			return table.ElementCount - 1;
		}
		if (table != null && table.ElementContent.Any((ArrayRunElementSegment seg) => seg.Name == content))
		{
			return table.ReadValue(model, elementIndex, content);
		}
		if (content.MatchesPartial("(/=)/"))
		{
			string[] parts = content.Split("(/=)".ToCharArray());
			string message = "Expected " + content + " to fit the form (table/field=local)/field. But it didn't.";
			if (parts.Length != 6)
			{
				throw new NotImplementedException(message);
			}
			if (!string.IsNullOrEmpty(parts[0]) || !string.IsNullOrEmpty(parts[4]))
			{
				throw new NotImplementedException(message);
			}
			string matchTableName = parts[1];
			string matchTableField = parts[2];
			string matchLocalField = parts[3];
			double localFieldValue = ParseValue(model, table, elementIndex, matchLocalField);
			string valueField = parts[5];
			ITableRun matchTable = model.GetTable(matchTableName);
			if (matchTable == null)
			{
				return 0.0;
			}
			for (int i = 0; i < matchTable.ElementCount; i++)
			{
				if ((double)matchTable.ReadValue(model, i, matchTableField) == localFieldValue)
				{
					return ParseValue(model, matchTable, i, valueField);
				}
			}
			return ParseValue(model, matchTable, matchTable.ElementCount - 1, valueField);
		}
		if (content.MatchesPartial("//"))
		{
			string[] parts2 = content.Split("/");
			string message2 = "Expected " + content + " to fit the form field/index/field. But it didn't.";
			if (parts2.Length != 3)
			{
				throw new NotImplementedException(message2);
			}
			int destination = table.ReadPointer(model, elementIndex, parts2[0]);
			if (destination == -134217728)
			{
				return 0.0;
			}
			if (!(model.GetNextRun(destination) is ITableRun childTable))
			{
				throw new NotImplementedException(message2);
			}
			int childTableIndex = (int)ParseValue(model, childTable, elementIndex, parts2[1]);
			return ParseValue(model, childTable, childTableIndex, parts2[2]);
		}
		return 0.0;
	}
}
