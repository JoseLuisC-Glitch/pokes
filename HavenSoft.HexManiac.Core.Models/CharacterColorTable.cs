using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// One of the colour tables of the character customization: the skin tones, the clothes colours or the secondary colours (the red parts of Brendan and May).
/// A row is a 16-byte game-text name and three GBA colours (main, shadow, highlight). Row 0 is "Original": the game does not recolour then.
/// The game takes the number of rows from a counter byte of its own, so every change that adds or removes a row updates the counter too.
/// Everything is found through the metadata's anchor names, never through addresses: the tables move when they grow.
/// </summary>
public class CharacterColorTable
{
	public const int NameBytes = 16;

	public const int MaxNameLength = 15;

	public const int ColorsPerRow = 3;

	public const int ColorOffset = 16;

	public const int MinRowLength = 22;

	public const int MaxRows = 255;

	private readonly IDataModel model;

	private readonly Func<ModelDelta> tokenFactory;

	public CharacterColorKind Kind { get; }

	public string TableName { get; }

	public string CountName { get; }

	public string Noun => Kind switch
	{
		CharacterColorKind.SkinTone => "skin tone", 
		CharacterColorKind.Clothes => "clothes colour", 
		_ => "secondary colour", 
	};

	public string NounPlural => Kind switch
	{
		CharacterColorKind.SkinTone => "skin tones", 
		CharacterColorKind.Clothes => "clothes colours", 
		_ => "secondary colours", 
	};

	public int TableAddress
	{
		get
		{
			if (TableName != null)
			{
				return model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, TableName);
			}
			return -1;
		}
	}

	public int CountAddress
	{
		get
		{
			if (CountName != null)
			{
				return model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, CountName);
			}
			return -1;
		}
	}

	/// <summary>The table as the metadata describes it right now (null if the ROM has none). It has to be asked for again after every change: it moves when it grows.</summary>
	public ITableRun Run
	{
		get
		{
			int address = TableAddress;
			if (address < 0 || address >= model.Count)
			{
				return null;
			}
			if (!(model.GetNextRun(address) is ITableRun run) || run.Start != address)
			{
				return null;
			}
			return run;
		}
	}

	public bool Exists
	{
		get
		{
			if (Run != null && CountAddress >= 0)
			{
				return CountAddress < model.Count;
			}
			return false;
		}
	}

	/// <summary>The number the game uses as the number of rows.</summary>
	public int StoredCount
	{
		get
		{
			if (!Exists)
			{
				return 0;
			}
			return model[CountAddress];
		}
	}

	/// <summary>The number of rows the metadata says the table has.</summary>
	public int TableRows => Run?.ElementCount ?? 0;

	/// <summary>
	/// Null if the counter and the table agree and are sane. Otherwise a friendly sentence: what is wrong, and that <see cref="M:HavenSoft.HexManiac.Core.Models.CharacterColorTable.FixCount" /> repairs it.
	/// While there is a problem rows can still be recoloured and renamed, but not added, removed or moved.
	/// </summary>
	public string Problem
	{
		get
		{
			ITableRun run = Run;
			if (run == null || CountAddress < 0 || CountAddress >= model.Count)
			{
				return $"This ROM has no {Noun} table ({TableName}) in its metadata.";
			}
			if (run.ElementLength < 22)
			{
				return $"The {Noun} table's rows are {run.ElementLength} bytes long, but a row needs {22} (a 16 byte name and three colours).";
			}
			byte count = model[CountAddress];
			if (run.ElementCount < 1)
			{
				return "The " + Noun + " table has no rows.";
			}
			if (count == 0)
			{
				return $"The counter in the ROM says there are 0 {NounPlural}. The game needs at least row 0 (Original). Press Fix to make the counter match the table's {Math.Min(run.ElementCount, 255)} rows.";
			}
			if (run.ElementCount > 255)
			{
				return $"The {Noun} table has {run.ElementCount} rows, but the game can only use {255}. Press Fix to cut the table to {255} rows.";
			}
			if (count > run.ElementCount)
			{
				return $"The counter in the ROM says there are {count} {NounPlural}, but the table only has {run.ElementCount} rows. Press Fix to make the counter match the table.";
			}
			if (count < run.ElementCount)
			{
				return $"The table has {run.ElementCount} rows, but the counter in the ROM says {count}, so the game ignores the last {run.ElementCount - count}. Press Fix to make the counter match the table.";
			}
			return null;
		}
	}

	public bool IsHealthy => Problem == null;

	/// <summary>How many rows can be read safely: what the counter says, but never more than the table holds or the game can use.</summary>
	public int VisibleRows
	{
		get
		{
			ITableRun run = Run;
			if (run == null || run.ElementLength < 22)
			{
				return 0;
			}
			int count = ((CountAddress >= 0 && CountAddress < model.Count) ? model[CountAddress] : 0);
			if (count < 1)
			{
				count = run.ElementCount;
			}
			return Math.Min(Math.Min(count, run.ElementCount), 255);
		}
	}

	/// <summary>The name a new row starts with.</summary>
	public string DefaultName
	{
		get
		{
			if (Kind != CharacterColorKind.SkinTone)
			{
				return "New colour";
			}
			return "New skin tone";
		}
	}

	public CharacterColorTable(IDataModel model, Func<ModelDelta> tokenFactory, CharacterColorKind kind)
		: this(model, tokenFactory, kind, CharacterAnchorNames.For(model))
	{
	}

	public CharacterColorTable(IDataModel model, Func<ModelDelta> tokenFactory, CharacterColorKind kind, CharacterAnchorNames names)
	{
		this.model = model;
		this.tokenFactory = tokenFactory;
		Kind = kind;
		TableName = kind switch
		{
			CharacterColorKind.SkinTone => names.SkinTones, 
			CharacterColorKind.Clothes => names.Clothes, 
			_ => names.Secondary, 
		};
		CountName = kind switch
		{
			CharacterColorKind.SkinTone => names.SkinToneCount, 
			CharacterColorKind.Clothes => names.ClothesCount, 
			_ => names.SecondaryCount, 
		};
	}

	public int RowAddress(int index)
	{
		ITableRun run = Run;
		if (run != null)
		{
			return run.Start + run.ElementLength * index;
		}
		return -1;
	}

	public IReadOnlyList<CharacterColorRow> ReadRows()
	{
		List<CharacterColorRow> rows = new List<CharacterColorRow>();
		int count = VisibleRows;
		for (int i = 0; i < count; i++)
		{
			rows.Add(ReadRow(i));
		}
		return rows;
	}

	public CharacterColorRow ReadRow(int index)
	{
		int address = RowAddress(index);
		string name = model.TextConverter.Convert(model, address, 16).Trim('"');
		ushort[] colors = new ushort[3];
		for (int i = 0; i < colors.Length; i++)
		{
			colors[i] = (ushort)model.ReadMultiByteValue(address + 16 + 2 * i, 2);
		}
		return new CharacterColorRow(index, name, colors);
	}

	/// <summary>
	/// Turns text into the 16 bytes of a name: game text, at most 15 characters, ended by 0xFF and padded with 0xFF.
	/// </summary>
	public static bool TryEncodeName(IDataModel model, string text, out byte[] field, out string error)
	{
		field = null;
		text = (text ?? string.Empty).Trim();
		if (text.Length == 0)
		{
			error = "A name can't be empty.";
			return false;
		}
		List<byte> bytes = model.TextConverter.Convert(text, out var containsBadCharacters);
		while (bytes.Count > 0 && bytes[bytes.Count - 1] == byte.MaxValue)
		{
			bytes.RemoveAt(bytes.Count - 1);
		}
		if (containsBadCharacters || bytes.Any((byte b) => b >= 247 && b != byte.MaxValue))
		{
			error = "The game's text can't show some of those characters (no line breaks or special codes in names).";
			return false;
		}
		if (bytes.Count == 0)
		{
			error = "A name can't be empty.";
			return false;
		}
		if (bytes.Count > 15)
		{
			error = $"Names are at most {15} characters long so they fit in the game's menu.";
			return false;
		}
		field = new byte[16];
		for (int i = 0; i < field.Length; i++)
		{
			field[i] = ((i < bytes.Count) ? bytes[i] : byte.MaxValue);
		}
		error = null;
		return true;
	}

	public CharacterEditResult SetName(int index, string text)
	{
		if (index < 0 || index >= VisibleRows)
		{
			return CharacterEditResult.Fail("That row doesn't exist.");
		}
		if (index == 0)
		{
			return CharacterEditResult.Fail("Row 0 is the original look and keeps its name.");
		}
		if (!TryEncodeName(model, text, out byte[] field, out string error))
		{
			return CharacterEditResult.Fail(error);
		}
		tokenFactory().ChangeData(model, RowAddress(index), field);
		return CharacterEditResult.Ok(index);
	}

	public CharacterEditResult SetColor(int index, int slot, ushort color)
	{
		if (index < 0 || index >= VisibleRows)
		{
			return CharacterEditResult.Fail("That row doesn't exist.");
		}
		if (index == 0)
		{
			return CharacterEditResult.Fail("Row 0 is the original look: the game does not recolour it, so its colours can't be edited.");
		}
		if (slot < 0 || slot >= 3)
		{
			return CharacterEditResult.Fail("A row has three colours: main, shadow and highlight.");
		}
		model.WriteMultiByteValue(RowAddress(index) + 16 + 2 * slot, 2, tokenFactory, color & 0x7FFF);
		return CharacterEditResult.Ok(index);
	}

	public CharacterEditResult SetColors(int index, IReadOnlyList<ushort> colors)
	{
		for (int slot = 0; slot < 3 && slot < colors.Count; slot++)
		{
			CharacterEditResult result = SetColor(index, slot, colors[slot]);
			if (!result.Success)
			{
				return result;
			}
		}
		return CharacterEditResult.Ok(index);
	}

	/// <summary>Make the shadow and the highlight from the main colour.</summary>
	public CharacterEditResult DeriveShades(int index)
	{
		if (index < 0 || index >= VisibleRows)
		{
			return CharacterEditResult.Fail("That row doesn't exist.");
		}
		CharacterColorRow row = ReadRow(index);
		ushort shadow;
		ushort highlight;
		if (Kind == CharacterColorKind.Secondary)
		{
			(shadow, highlight) = GbaColor.DeriveSecondaryShades(row.Colors[0]);
		}
		else
		{
			(shadow, highlight) = GbaColor.DeriveShades(row.Colors[0]);
		}
		return SetColors(index, new ushort[3]
		{
			row.Colors[0],
			shadow,
			highlight
		});
	}

	private CharacterEditResult CheckHealthy()
	{
		string problem = Problem;
		if (problem != null)
		{
			return CharacterEditResult.Fail(problem);
		}
		return null;
	}

	/// <summary>
	/// Adds a row at the end of the table. If the table has no room it moves to free space (the references to it are updated),
	/// and the counter the game reads is raised by one: all in the current change, so one undo takes it all back.
	/// </summary>
	public CharacterEditResult Add(string name, IReadOnlyList<ushort> colors)
	{
		CharacterEditResult unhealthy = CheckHealthy();
		if (unhealthy != null)
		{
			return unhealthy;
		}
		if (!TryEncodeName(model, name, out byte[] field, out string error))
		{
			return CharacterEditResult.Fail(error);
		}
		ITableRun run = Run;
		int count = run.ElementCount;
		if (count >= 255)
		{
			return CharacterEditResult.Fail($"The game can handle at most {255} {NounPlural}.");
		}
		if (!run.CanAppend)
		{
			return CharacterEditResult.Fail("The " + Noun + " table can't grow.");
		}
		ModelDelta token = tokenFactory();
		int start = run.Start;
		List<(int, int)> inside = FindReferencesIntoTheTable(run);
		ITableRun grown = model.RelocateForExpansion(token, run, run.Length + run.ElementLength);
		grown = grown.Append(token, 1);
		model.ObserveRunWritten(token, grown);
		int address = grown.Start + grown.ElementLength * count;
		for (int i = 0; i < grown.ElementLength; i++)
		{
			token.ChangeData(model, address + i, 0);
		}
		token.ChangeData(model, address, field);
		for (int j = 0; j < 3; j++)
		{
			model.WriteMultiByteValue(address + 16 + 2 * j, 2, token, ((j < colors.Count) ? colors[j] : 0) & 0x7FFF);
		}
		model.WriteMultiByteValue(CountAddress, 1, token, count + 1);
		bool flag = grown.Start != start;
		int redirected = (flag ? RedirectReferencesIntoTheTable(token, inside, grown.Start) : 0);
		if (!flag)
		{
			return CharacterEditResult.Ok(count);
		}
		string message = "The " + Noun + " table was moved to free space to make room. The game's references to it were updated.";
		if (redirected > 0)
		{
			message += $" {redirected} more place{((redirected == 1) ? " that reads" : "s that read")} the colours directly {((redirected == 1) ? "was" : "were")} updated too.";
		}
		return CharacterEditResult.Ok(count, message);
	}

	/// <summary>
	/// A compiler is free to fold the position of a field into the address it loads: the game's code may contain "the address of the colours of row 0" (table + 16, 18 or 20) as one 4-byte word
	/// instead of "the address of the table" plus 16. The model only knows pointers to the very start of a table, so such a word does not move when the table moves
	/// and the game would go on reading the old, erased copy (every colour 0xFFFF: plain white). These are the words (address, offset inside the table) that point at the colours of row 0.
	/// Only whole-word aligned words that no known run covers are taken, and only exactly those three addresses: nothing else in the ROM is touched.
	/// </summary>
	private List<(int address, int offset)> FindReferencesIntoTheTable(ITableRun run)
	{
		List<(int, int)> found = new List<(int, int)>();
		byte[] raw = model.RawData;
		if (raw == null || run == null)
		{
			return found;
		}
		int low = 134217728 + run.Start + 16;
		int high = 134217728 + run.Start + 16 + 4;
		for (int address = 0; address + 4 <= raw.Length; address += 4)
		{
			if (raw[address + 3] < 8 || raw[address + 3] > 9)
			{
				continue;
			}
			int value = raw[address] | (raw[address + 1] << 8) | (raw[address + 2] << 16) | (raw[address + 3] << 24);
			if (value >= low && value <= high && (value - low) % 2 == 0 && (address < run.Start || address >= run.Start + run.Length))
			{
				IFormattedRun covering = model.GetNextRun(address);
				if (covering.Start > address || address >= covering.Start + covering.Length)
				{
					found.Add((address, value - 134217728 - run.Start));
				}
			}
		}
		return found;
	}

	private int RedirectReferencesIntoTheTable(ModelDelta token, List<(int address, int offset)> references, int newStart)
	{
		foreach (var reference in references)
		{
			int address = reference.address;
			int offset = reference.offset;
			int value = 134217728 + newStart + offset;
			token.ChangeData(model, address, new byte[4]
			{
				(byte)value,
				(byte)(value >> 8),
				(byte)(value >> 16),
				(byte)(value >> 24)
			});
		}
		return references.Count;
	}

	/// <summary>A copy of a row, at the end of the table.</summary>
	public CharacterEditResult Duplicate(int index)
	{
		if (index < 0 || index >= VisibleRows)
		{
			return CharacterEditResult.Fail("That row doesn't exist.");
		}
		CharacterColorRow row = ReadRow(index);
		return Add(UniqueName(row.Name), row.Colors);
	}

	/// <summary>The name with " 2", " 3"... added until no row has it, cut short if needed so it still fits.</summary>
	public string UniqueName(string baseName)
	{
		HashSet<string> existing = new HashSet<string>(from row in ReadRows()
			select row.Name);
		baseName = (baseName ?? string.Empty).Trim();
		if (baseName.Length == 0)
		{
			baseName = DefaultName;
		}
		if (baseName.Length > 15)
		{
			baseName = baseName.Substring(0, 15).TrimEnd();
		}
		if (!existing.Contains(baseName))
		{
			return baseName;
		}
		for (int n = 2; n < 100; n++)
		{
			string suffix = " " + n;
			string stem = ((baseName.Length + suffix.Length > 15) ? baseName.Substring(0, 15 - suffix.Length).TrimEnd() : baseName);
			if (!existing.Contains(stem + suffix))
			{
				return stem + suffix;
			}
		}
		return baseName;
	}

	/// <summary>
	/// Removes a row (never row 0). Rows after it move up by one and the table gets shorter.
	/// A saved game that picked one of the rows after it ends up with the row that took its place.
	/// </summary>
	public CharacterEditResult Remove(int index)
	{
		CharacterEditResult unhealthy = CheckHealthy();
		if (unhealthy != null)
		{
			return unhealthy;
		}
		ITableRun run = Run;
		int count = run.ElementCount;
		if (index <= 0)
		{
			return CharacterEditResult.Fail("Row 0 is the original look and can't be removed.");
		}
		if (index >= count)
		{
			return CharacterEditResult.Fail("That row doesn't exist.");
		}
		ModelDelta token = tokenFactory();
		int length = run.ElementLength;
		for (int row = index; row < count - 1; row++)
		{
			int to = run.Start + length * row;
			int from = to + length;
			for (int i = 0; i < length; i++)
			{
				token.ChangeData(model, to + i, model[from + i]);
			}
		}
		int last = run.Start + length * (count - 1);
		for (int j = 0; j < length; j++)
		{
			token.ChangeData(model, last + j, byte.MaxValue);
		}
		ITableRun shorter = run.Append(token, -1);
		model.ObserveRunWritten(token, shorter);
		model.WriteMultiByteValue(CountAddress, 1, token, count - 1);
		return CharacterEditResult.Ok(Math.Min(index, count - 2), (index < count - 1) ? ("The " + NounPlural + " after it moved up by one. A saved game that had picked one of them now shows its neighbour. The game shows the original look for a number that no longer exists.") : null);
	}

	/// <summary>Swaps a row with the one above (direction -1) or below (direction 1). Row 0 never moves.</summary>
	public CharacterEditResult Move(int index, int direction)
	{
		CharacterEditResult unhealthy = CheckHealthy();
		if (unhealthy != null)
		{
			return unhealthy;
		}
		ITableRun run = Run;
		int other = index + direction;
		if (index <= 0 || other <= 0 || index >= run.ElementCount || other >= run.ElementCount)
		{
			return CharacterEditResult.Fail("That row can't move there (row 0 stays first).");
		}
		ModelDelta token = tokenFactory();
		int length = run.ElementLength;
		int a = run.Start + length * index;
		int b = run.Start + length * other;
		for (int i = 0; i < length; i++)
		{
			byte byteA = model[a + i];
			byte byteB = model[b + i];
			token.ChangeData(model, a + i, byteB);
			token.ChangeData(model, b + i, byteA);
		}
		return CharacterEditResult.Ok(other);
	}

	/// <summary>Makes the counter the game reads match the table (at most 255 rows, what the counter byte can hold: a longer table is cut to that).</summary>
	public CharacterEditResult FixCount()
	{
		ITableRun run = Run;
		if (run == null || CountAddress < 0)
		{
			return CharacterEditResult.Fail(Problem);
		}
		if (run.ElementLength < 22)
		{
			return CharacterEditResult.Fail(Problem);
		}
		if (run.ElementCount < 1)
		{
			return CharacterEditResult.Fail(Problem);
		}
		ModelDelta token = tokenFactory();
		int rows = run.ElementCount;
		if (rows > 255)
		{
			ITableRun shorter = run.Append(token, 255 - rows);
			model.ObserveRunWritten(token, shorter);
			rows = 255;
		}
		model.WriteMultiByteValue(CountAddress, 1, token, rows);
		return CharacterEditResult.Ok(rows - 1);
	}
}
