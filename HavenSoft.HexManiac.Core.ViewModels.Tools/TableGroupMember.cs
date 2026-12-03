using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

/// <summary>
/// One entry of a [[TableGroup]]: which table, and which of its fields the group shows (in which order).
///
/// "table"              the whole table (or the first partition of it, if the format contains '|' splitters).
/// "table|2"            partition 2 of the table (partitions are separated by '|' in the table's format).
/// "table|name,class"   only the listed fields, in the listed order, under a single header.
///                      Each item is a field name (case insensitive) or a partition number (all the fields of that partition).
///                      Fields that do not exist are skipped, so a group still works with an older/newer version of the table.
/// </summary>
public record TableGroupMember(string TableName, int Partition, IReadOnlyList<string> Fields)
{
	public bool HasFieldList => Fields.Count > 0;

	public const char FieldSeparator = ',';

	public static TableGroupMember Parse(string text)
	{
		string[] parts = text.Split("|");
		if (parts.Length != 2)
		{
			return new TableGroupMember(text, 0, Array.Empty<string>());
		}
		string tableName = parts[0];
		string selector = parts[1].Trim();
		if (int.TryParse(selector, out var partition))
		{
			return new TableGroupMember(tableName, partition, Array.Empty<string>());
		}
		List<string> fields = (from field in selector.Split(',')
			select field.Trim() into field
			where field.Length > 0
			select field).ToList();
		return new TableGroupMember(tableName, 0, fields);
	}

	public bool ShowsField(string name)
	{
		return Fields.Any((string field) => field.Equals(name, StringComparison.OrdinalIgnoreCase));
	}
}
