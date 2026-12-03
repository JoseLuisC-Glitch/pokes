using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

/// <summary>
/// The table tool's editor for a short list made only of numbers and enums, such as the wild encounters of a map:
/// the generic stream editor shows one text line per element ("10, 15, Geodude"),
/// this one shows one row per element, and every value of the row (min level, max level, species) gets its own box.
/// That way Tab walks across a row and then down to the next one, instead of retyping whole lines.
/// Edits are written straight into the data, like every other field of the table tool.
/// </summary>
public class TableRowsStreamElementViewModel : TextStreamElementViewModel
{
	public const double NumberColumnWidth = 56.0;

	public const double LabelColumnWidth = 96.0;

	public const double ChanceColumnWidth = 44.0;

	public const double EnumColumnWidth = double.NaN;

	private static readonly string[] LowLevelNames = new string[2] { "lowLevel", "minLevel" };

	private static readonly string[] HighLevelNames = new string[2] { "highLevel", "maxLevel" };

	private IReadOnlyList<TableColumnViewModel> columns = Array.Empty<TableColumnViewModel>();

	private bool hasRowLabels;

	private bool hasChances;

	private string areaName;

	private bool showCopied;

	public IReadOnlyList<TableColumnViewModel> Columns => columns;

	public ObservableCollection<TableRowViewModel> Rows { get; } = new ObservableCollection<TableRowViewModel>();

	public bool HasRowLabels
	{
		get
		{
			return hasRowLabels;
		}
		private set
		{
			Set(ref hasRowLabels, value, "HasRowLabels");
		}
	}

	/// <summary>
	/// True if the odds of every row are known (the game picks a wild encounter slot by its number alone, see <see cref="T:HavenSoft.HexManiac.Core.ViewModels.Tools.WildEncounterChances" />):
	/// each row then shows its chance in percent in front of its boxes.
	/// </summary>
	public bool HasChances
	{
		get
		{
			return hasChances;
		}
		private set
		{
			Set(ref hasChances, value, "HasChances");
		}
	}

	/// <summary>
	/// While one of the species boxes is open for typing, the table tool must not refresh it underneath the user.
	/// </summary>
	public bool IsDropDownOpen => Rows.Any((TableRowViewModel row) => row.Cells.OfType<EnumTableCellViewModel>().Any((EnumTableCellViewModel cell) => cell.FilteringComboOptions.DropDownIsOpen));

	/// <summary>
	/// Becomes true each time <see cref="M:HavenSoft.HexManiac.Core.ViewModels.Tools.TableRowsStreamElementViewModel.CopyTable(HavenSoft.HexManiac.Core.Models.IFileSystem)" /> puts the list on the clipboard (false, then true again on a second copy),
	/// so the view can flash a short "Copied!" next to the button.
	/// </summary>
	public bool ShowCopied
	{
		get
		{
			return showCopied;
		}
		private set
		{
			Set(ref showCopied, value, "ShowCopied");
		}
	}

	private string ListName
	{
		get
		{
			if (!string.IsNullOrEmpty(areaName))
			{
				return "the " + areaName + " list";
			}
			return "the list";
		}
	}

	/// <summary>
	/// Only encounter lists get the row editor: lists of 2-4 numbers/enums that have a minimum and a maximum level.
	/// Every other embedded table keeps the generic text editor.
	/// </summary>
	public static bool Supports(ITableRun table)
	{
		if (table == null || table.ElementCount < 1 || table.ElementCount > 64)
		{
			return false;
		}
		if (table is TableStreamRun stream && (stream.CanAppend || stream.AllowsZeroElements))
		{
			return false;
		}
		List<ArrayRunElementSegment> fields = table.ElementContent.Where(IsField).ToList();
		if (fields.Count < 2 || fields.Count > 4)
		{
			return false;
		}
		if (!fields.All((ArrayRunElementSegment field) => field is ArrayRunEnumSegment || field.GetType() == typeof(ArrayRunElementSegment)))
		{
			return false;
		}
		if (fields.Any((ArrayRunElementSegment field) => field.Type != ElementContentType.Integer))
		{
			return false;
		}
		if (fields.Any((ArrayRunElementSegment field) => LowLevelNames.Contains(field.Name, StringComparer.OrdinalIgnoreCase)))
		{
			return fields.Any((ArrayRunElementSegment field) => HighLevelNames.Contains(field.Name, StringComparer.OrdinalIgnoreCase));
		}
		return false;
	}

	private static bool IsField(ArrayRunElementSegment segment)
	{
		if (segment.Length > 0)
		{
			return !segment.IsUnused();
		}
		return false;
	}

	/// <summary>
	/// The title of a column: the field names of an encounter list are camelCase, and the user thinks in "min level, max level, pokemon".
	/// </summary>
	public static string GetColumnTitle(string fieldName)
	{
		if (LowLevelNames.Contains(fieldName, StringComparer.OrdinalIgnoreCase))
		{
			return "Min level";
		}
		if (HighLevelNames.Contains(fieldName, StringComparer.OrdinalIgnoreCase))
		{
			return "Max level";
		}
		if (fieldName.Equals("species", StringComparison.OrdinalIgnoreCase))
		{
			return "Pokémon";
		}
		StringBuilder builder = new StringBuilder();
		for (int i = 0; i < fieldName.Length; i++)
		{
			if (i > 0 && char.IsUpper(fieldName[i]) && !char.IsUpper(fieldName[i - 1]))
			{
				builder.Append(' ');
			}
			builder.Append((i == 0) ? char.ToUpper(fieldName[i]) : char.ToLower(fieldName[i]));
		}
		return builder.ToString();
	}

	/// <param name="areaName">The name of the field of the parent table that points to this list (optional): "grass", "morningFish", ... It tells land encounters from fishing ones. Without it, the size of the list decides.</param>
	public TableRowsStreamElementViewModel(ViewPort viewPort, string parentName, int start, string format, string areaName = null)
		: base(viewPort, parentName, start, format)
	{
		this.areaName = areaName ?? string.Empty;
		BuildRows();
	}

	private void RaiseCellChanged()
	{
		RefreshContentFromData();
		using (PreventSelfCopy())
		{
			RaiseDataChanged();
		}
	}

	private void BuildRows()
	{
		List<TableColumnViewModel> newColumns = new List<TableColumnViewModel>();
		List<TableRowViewModel> newRows = new List<TableRowViewModel>();
		bool anyLabels = false;
		bool anyChances = false;
		int destination = Model.ReadPointer(Start);
		if (Model.GetNextRun(destination) is ITableRun table && table.Start == destination && Supports(table))
		{
			anyChances = WildEncounterChances.TryGetChances(areaName, table.ElementCount, out IReadOnlyList<int> chances, out IReadOnlyList<(int, string)> chanceGroups);
			List<ArrayRunCommentSegment> comments = (from comment in table.ElementContent.OfType<ArrayRunCommentSegment>()
				where !anyChances || !WildEncounterChances.IsPercentComment(comment.Comment)
				select comment).ToList();
			anyLabels = comments.Count > 0 || (anyChances && chanceGroups.Count > 0);
			Dictionary<ArrayRunEnumSegment, IReadOnlyList<ComboOption>> sharedOptions = new Dictionary<ArrayRunEnumSegment, IReadOnlyList<ComboOption>>();
			int i;
			for (i = 0; i < table.ElementCount; i++)
			{
				List<TableCellViewModel> cells = new List<TableCellViewModel>();
				int cellStart = table.Start + table.ElementLength * i;
				foreach (ArrayRunElementSegment segment in table.ElementContent)
				{
					if (IsField(segment))
					{
						TableCellViewModel cell;
						if (segment is ArrayRunEnumSegment enumSegment)
						{
							if (!sharedOptions.TryGetValue(enumSegment, out var options))
							{
								options = (sharedOptions[enumSegment] = enumSegment.GetComboOptions(Model).ToList());
							}
							cell = new EnumTableCellViewModel(ViewPort, segment.Name, cellStart, segment.Length, enumSegment, options, RaiseCellChanged);
						}
						else
						{
							cell = new NumericTableCellViewModel(ViewPort, segment.Name, cellStart, segment.Length, RaiseCellChanged);
						}
						cells.Add(cell);
						if (i == 0)
						{
							newColumns.Add(new TableColumnViewModel(GetColumnTitle(segment.Name), (segment is ArrayRunEnumSegment) ? double.NaN : 56.0));
						}
					}
					cellStart += segment.Length;
				}
				string label = string.Join(" ", from comment in comments
					where comment.Index == i
					select comment.Comment.Replace('_', ' '));
				if ((label.Length == 0) & anyChances)
				{
					label = chanceGroups.Where(((int Start, string Name) group) => group.Start == i).Select(((int Start, string Name) group) => group.Name).FirstOrDefault() ?? string.Empty;
				}
				string chance = (anyChances ? WildEncounterChances.Format(chances[i]) : string.Empty);
				newRows.Add(new TableRowViewModel(i, label, anyLabels, cells, chance, anyChances));
			}
		}
		columns = newColumns;
		Rows.Clear();
		foreach (TableRowViewModel row in newRows)
		{
			Rows.Add(row);
		}
		HasRowLabels = anyLabels;
		HasChances = anyChances;
		NotifyPropertyChanged("Columns");
	}

	/// <summary>
	/// Puts the whole list on the clipboard as plain text, in the format of HMA's original text editor for these lists:
	/// one line per row ("2, 3, Zigzagoon"), with the "# comment" lines of the tables that have them.
	/// The same text pastes back here, into the text editor of upstream HMA, or anywhere else.
	/// </summary>
	public void CopyTable(IFileSystem fileSystem)
	{
		RefreshContentFromData();
		fileSystem.CopyText = Content ?? string.Empty;
		ShowCopied = false;
		ShowCopied = true;
		ViewPort.RaiseMessage($"Copied the {Rows.Count} rows of {ListName} as text.");
	}

	/// <summary>
	/// Reads the clipboard text (as written by <see cref="M:HavenSoft.HexManiac.Core.ViewModels.Tools.TableRowsStreamElementViewModel.CopyTable(HavenSoft.HexManiac.Core.Models.IFileSystem)" /> or by the text editor of upstream HMA) into the list.
	/// Nothing is written unless every line can be read; the whole paste is a single step for Undo.
	/// </summary>
	public void PasteTable(IFileSystem fileSystem)
	{
		ShowCopied = false;
		if (!TryPasteTable(fileSystem.CopyText, out string error))
		{
			ViewPort.RaiseError(error);
		}
	}

	/// <summary>
	/// Checks every line of the text first, then writes all of it at once.
	/// Accepts lines like "2, 3, Zigzagoon" (also without commas, with quotes around names that have spaces, or with the '+' that a deep copy puts in front of a line).
	/// Empty lines and "# comment" lines are skipped.
	/// </summary>
	/// <returns>false (and writes nothing) if the text does not have exactly one line per row, or any value cannot be read.</returns>
	public bool TryPasteTable(string text, out string error)
	{
		error = null;
		int destination = Model.ReadPointer(Start);
		if (!(Model.GetNextRun(destination) is ITableRun table) || table.Start != destination || !Supports(table))
		{
			error = "This list cannot be pasted into.";
			return false;
		}
		if (string.IsNullOrWhiteSpace(text))
		{
			error = "The clipboard has no text to paste.";
			return false;
		}
		List<string> lines = (from line in text.Split(new char[2] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
			select line.Trim() into line
			where line.Length > 0 && !line.StartsWith("#")
			select (line[0] != '+') ? line : line.Substring(1).Trim()).ToList();
		if (lines.Count != table.ElementCount)
		{
			error = $"Expected {table.ElementCount} lines of text (one per row: min level, max level, Pokémon), but the clipboard has {lines.Count}.";
			return false;
		}
		List<ArrayRunElementSegment> segments = table.ElementContent.Where((ArrayRunElementSegment arrayRunElementSegment) => arrayRunElementSegment.Length > 0).ToList();
		int[,] values = new int[table.ElementCount, segments.Count];
		for (int i = 0; i < lines.Count; i++)
		{
			List<string> tokens = TableStreamRun.Tokenize(lines[i]);
			if (tokens.Count > segments.Count && segments[segments.Count - 1] is ArrayRunEnumSegment)
			{
				tokens[segments.Count - 1] = string.Join(" ", tokens.Skip(segments.Count - 1));
				tokens.RemoveRange(segments.Count, tokens.Count - segments.Count);
			}
			if (tokens.Count != segments.Count)
			{
				error = $"Line {i + 1} \"{lines[i]}\": expected {segments.Count} values ({string.Join(", ", segments.Select((ArrayRunElementSegment arrayRunElementSegment) => GetColumnTitle(arrayRunElementSegment.Name).ToLower()))}), found {tokens.Count}.";
				return false;
			}
			for (int j = 0; j < segments.Count; j++)
			{
				ArrayRunElementSegment segment = segments[j];
				int max = ((segment.Length >= 4) ? int.MaxValue : ((1 << 8 * segment.Length) - 1));
				string token = tokens[j].Trim();
				int value;
				if (segment is ArrayRunEnumSegment enumSegment)
				{
					if (!enumSegment.TryParse(Model, token, out value))
					{
						error = $"Line {i + 1} \"{lines[i]}\": \"{token}\" is not a known {GetColumnTitle(segment.Name)}.";
						return false;
					}
				}
				else if (!token.TryParseInt(out value))
				{
					error = $"Line {i + 1} \"{lines[i]}\": \"{token}\" is not a number ({GetColumnTitle(segment.Name).ToLower()}).";
					return false;
				}
				if (value < 0 || value > max)
				{
					error = $"Line {i + 1} \"{lines[i]}\": {GetColumnTitle(segment.Name).ToLower()} {value} is out of range (0 to {max}).";
					return false;
				}
				values[i, j] = value;
			}
		}
		ViewPort.ChangeHistory.ChangeCompleted();
		ModelDelta changeToken = ViewPort.CurrentChange;
		List<int> changed = new List<int>();
		for (int i2 = 0; i2 < table.ElementCount; i2++)
		{
			int offset = table.Start + table.ElementLength * i2;
			int j2 = 0;
			foreach (ArrayRunElementSegment segment2 in table.ElementContent)
			{
				if (segment2.Length != 0)
				{
					if (Model.ReadMultiByteValue(offset, segment2.Length) != values[i2, j2])
					{
						Model.WriteMultiByteValue(offset, segment2.Length, changeToken, values[i2, j2]);
						changed.Add(offset);
					}
					offset += segment2.Length;
					j2++;
				}
			}
		}
		foreach (int address in changed)
		{
			ArrayOffset offsets = table.ConvertByteOffsetToArrayOffset(address);
			ViewPort.HandleErrorInfo(table.NotifyChildren(Model, changeToken, offsets.ElementIndex, offsets.SegmentIndex));
		}
		ViewPort.ChangeHistory.ChangeCompleted();
		RefreshCells();
		RaiseCellChanged();
		ViewPort.RaiseMessage((changed.Count == 0) ? ("The pasted rows are the same as the rows of " + ListName + ".") : $"Pasted {table.ElementCount} rows into {ListName}.");
		return true;
	}

	/// <summary>Reads the data again into the existing boxes (or builds new ones if the shape of the list changed).</summary>
	private void RefreshCells()
	{
		TableRowsStreamElementViewModel fresh = new TableRowsStreamElementViewModel(ViewPort, ParentName, Start, RunFormat, areaName);
		bool sameShape = Rows.Count == fresh.Rows.Count && columns.Count == fresh.columns.Count;
		int i = 0;
		while (sameShape && i < Rows.Count)
		{
			sameShape = Rows[i].TryCopy(fresh.Rows[i]);
			i++;
		}
		if (!sameShape)
		{
			BuildRows();
		}
	}

	protected override bool TryCopy(StreamElementViewModel other)
	{
		if (!(other is TableRowsStreamElementViewModel that))
		{
			return false;
		}
		if (!base.TryCopy(other))
		{
			return false;
		}
		areaName = that.areaName;
		bool sameShape = Rows.Count == that.Rows.Count && columns.Count == that.columns.Count;
		int i = 0;
		while (sameShape && i < Rows.Count)
		{
			sameShape = Rows[i].TryCopy(that.Rows[i]);
			i++;
		}
		if (!sameShape)
		{
			BuildRows();
		}
		NotifyPropertyChanged("IsDropDownOpen");
		return true;
	}
}
