using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.Tools;

/// <summary>
/// Copy-on-write and "create a new palette" for importing a picture into an overworld sprite slot.
/// Everything is done with the change token that is given, so one undo takes it all back.
/// </summary>
public static class OverworldSlotImport
{
	/// <summary>New palette tags start here: 0x1200 and 0x1201 are the weather sprites' palettes, and the vanilla object event tags are all below.</summary>
	public const int FirstNewTag = 4624;

	public const int LastNewTag = 32767;

	public const int ListEntryLength = 8;

	/// <summary>
	/// Describe the slot whose 'sprites' pointer is at the given address. Returns null if the pointer is not part of an overworld graphics-info row.
	/// </summary>
	public static OverworldSlot Find(IDataModel model, int sourceAddress)
	{
		if (model == null || sourceAddress < 0 || sourceAddress + 4 > model.Count)
		{
			return null;
		}
		if (!(model.GetNextRun(sourceAddress) is ITableRun info) || info.Start > sourceAddress)
		{
			return null;
		}
		ArrayOffset offset = info.ConvertByteOffsetToArrayOffset(sourceAddress);
		if (offset.ElementIndex < 0 || offset.ElementIndex >= info.ElementCount || offset.SegmentOffset != 0)
		{
			return null;
		}
		if (!(info.ElementContent[offset.SegmentIndex] is ArrayRunPointerSegment listSegment) || !listSegment.InnerFormat.StartsWith("`osl"))
		{
			return null;
		}
		ArrayRunElementSegment idSegment = info.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg.Name == "paletteid" && seg.Length == 2);
		if (idSegment == null)
		{
			return null;
		}
		int destination = model.ReadPointer(sourceAddress);
		if (destination < 0 || destination >= model.Count)
		{
			return null;
		}
		if (!(model.GetNextRun(destination) is OverworldSpriteListRun list) || list.Start != destination)
		{
			return null;
		}
		int idAddress = info.Start + info.ElementLength * offset.ElementIndex + info.ElementContent.Until((ArrayRunElementSegment seg) => seg == idSegment).Sum((ArrayRunElementSegment seg) => seg.Length);
		OverworldSlot slot = new OverworldSlot
		{
			Model = model,
			SourceAddress = sourceAddress,
			InfoTable = info,
			InfoIndex = offset.ElementIndex,
			ListSegment = listSegment,
			PaletteIdField = idSegment.Name,
			PaletteIdAddress = idAddress,
			PaletteId = model.ReadMultiByteValue(idAddress, 2),
			List = list
		};
		ParseHint(listSegment.InnerFormat, out string[] tableNames, out string keyField);
		if (Enumerable.Contains(tableNames, "graphics.overworld.palettes"))
		{
			ITableRun paletteTable = model.GetTable("graphics.overworld.palettes");
			ArrayRunElementSegment key = paletteTable?.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg.Name == keyField && seg.Length == 2);
			if (paletteTable != null && key != null && paletteTable.ElementContent.Any((ArrayRunElementSegment seg) => seg is ArrayRunPointerSegment))
			{
				int keyOffset = paletteTable.ElementContent.Until((ArrayRunElementSegment seg) => seg == key).Sum((ArrayRunElementSegment seg) => seg.Length);
				for (int i = 0; i < paletteTable.ElementCount; i++)
				{
					if (model.ReadMultiByteValue(paletteTable.Start + i * paletteTable.ElementLength + keyOffset, 2) == slot.PaletteId)
					{
						slot.PaletteTable = paletteTable;
						slot.PaletteKeyField = keyField;
						break;
					}
				}
			}
		}
		string[] array = new string[2] { "reflectionPaletteTag", "secondid" };
		foreach (string field in array)
		{
			if (TryReadRowValue(model, sourceAddress, field, out var reflection))
			{
				slot.ReflectionTag = reflection;
				break;
			}
		}
		Measure(model, slot);
		return slot;
	}

	private static void ParseHint(string innerFormat, out string[] tableNames, out string keyField)
	{
		tableNames = new string[1] { "graphics.overworld.palettes" };
		keyField = "id";
		int bar = innerFormat.IndexOf('|');
		if (bar < 0)
		{
			return;
		}
		string hint = innerFormat.Substring(bar + 1).TrimEnd('`');
		int colon = hint.IndexOf(':');
		tableNames = ((colon < 0) ? hint : hint.Substring(0, colon)).Split(',');
		if (colon >= 0)
		{
			string key = hint.Substring(colon + 1).Split('=')[0];
			if (!string.IsNullOrEmpty(key))
			{
				keyField = key;
			}
		}
	}

	private static void Measure(IDataModel model, OverworldSlot slot)
	{
		OverworldSpriteListRun list = slot.List;
		slot.OtherRowsOnList = Math.Max(0, (list.PointerSources?.Count ?? 0) - 1);
		for (int i = 0; i < list.ElementCount; i++)
		{
			int frame = model.ReadPointer(list.Start + i * 8);
			if (frame >= 0 && frame < model.Count)
			{
				IFormattedRun run = model.GetNextRun(frame);
				if (run.Start == frame && run.PointerSources != null && run.PointerSources.Any((int num) => num < list.Start || num >= list.Start + list.Length))
				{
					slot.FramesUsedElsewhere = true;
					break;
				}
			}
		}
		int count = 0;
		foreach (OverworldSpriteListRun otherList in model.All<OverworldSpriteListRun>())
		{
			if (otherList.PointerSources == null)
			{
				continue;
			}
			foreach (int source in otherList.PointerSources)
			{
				if (source != slot.SourceAddress && TryReadRowValue(model, source, "paletteid", out var id) && id == slot.PaletteId)
				{
					count++;
				}
			}
		}
		slot.OtherRowsOnPalette = count;
	}

	private static bool TryReadRowValue(IDataModel model, int pointerAddress, string fieldName, out int value)
	{
		value = 0;
		if (!(model.GetNextRun(pointerAddress) is ITableRun table) || table.Start > pointerAddress)
		{
			return false;
		}
		ArrayOffset offset = table.ConvertByteOffsetToArrayOffset(pointerAddress);
		if (offset.ElementIndex < 0 || offset.ElementIndex >= table.ElementCount)
		{
			return false;
		}
		ArrayRunElementSegment segment = table.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg.Name == fieldName && seg.Length == 2);
		if (segment == null)
		{
			return false;
		}
		int address = table.Start + table.ElementLength * offset.ElementIndex + table.ElementContent.Until((ArrayRunElementSegment seg) => seg == segment).Sum((ArrayRunElementSegment seg) => seg.Length);
		value = model.ReadMultiByteValue(address, 2);
		return true;
	}

	/// <summary>
	/// The first palette tag from <see cref="F:HavenSoft.HexManiac.Core.ViewModels.Tools.OverworldSlotImport.FirstNewTag" /> up that no palette-table row and no graphics-info row (as palette or reflection palette) uses.
	/// Returns -1 if every tag is taken.
	/// </summary>
	public static int FindFreeTag(OverworldSlot slot)
	{
		IDataModel model = slot.Model;
		HashSet<int> used = new HashSet<int>();
		if (slot.PaletteTable != null)
		{
			ITableRun table = slot.PaletteTable;
			ArrayRunElementSegment key = table.ElementContent.First((ArrayRunElementSegment seg) => seg.Name == slot.PaletteKeyField && seg.Length == 2);
			int keyOffset = table.ElementContent.Until((ArrayRunElementSegment seg) => seg == key).Sum((ArrayRunElementSegment seg) => seg.Length);
			for (int i = 0; i < table.ElementCount; i++)
			{
				used.Add(model.ReadMultiByteValue(table.Start + i * table.ElementLength + keyOffset, 2));
			}
		}
		foreach (OverworldSpriteListRun list in model.All<OverworldSpriteListRun>())
		{
			if (list.PointerSources == null)
			{
				continue;
			}
			foreach (int source in list.PointerSources)
			{
				string[] array = new string[3] { "paletteid", "reflectionPaletteTag", "secondid" };
				foreach (string field in array)
				{
					if (TryReadRowValue(model, source, field, out var tag))
					{
						used.Add(tag);
					}
				}
			}
		}
		used.Add(slot.PaletteId);
		for (int tag2 = 4624; tag2 <= 32767; tag2++)
		{
			if (!used.Contains(tag2))
			{
				return tag2;
			}
		}
		return -1;
	}

	/// <summary>
	/// Make this slot's picture data its own (if it is shared) and optionally give it a brand-new palette.
	/// Nothing that other slots use is written to.
	/// </summary>
	public static OverworldSlotImportResult Prepare(OverworldSlot slot, ModelDelta token, bool createNewPalette)
	{
		IDataModel model = slot.Model;
		OverworldSlotImportResult result = new OverworldSlotImportResult
		{
			PaletteId = slot.PaletteId
		};
		if (createNewPalette && !slot.CanCreatePalette)
		{
			result.Error = "This sprite's palette is not stored in the overworld palette table, so a new palette can't be added.";
			return result;
		}
		int newTag = -1;
		if (createNewPalette)
		{
			newTag = FindFreeTag(slot);
			if (newTag < 0)
			{
				result.Error = "There is no free palette tag left.";
				return result;
			}
		}
		int listAddress = slot.List.Start;
		if (slot.SharesPictures)
		{
			listAddress = CopyList(slot, token);
			if (listAddress < 0)
			{
				result.Error = "There is no free space in the ROM for a copy of the pictures.";
				return result;
			}
			result.CopiedPictures = true;
		}
		result.ListAddress = listAddress;
		if (createNewPalette)
		{
			int paletteAddress = AddPalette(slot, token, newTag, out string error);
			if (paletteAddress < 0)
			{
				result.Error = error;
				return result;
			}
			new ModelArrayElement(model, slot.InfoTable.Start, slot.InfoIndex, () => token, slot.InfoTable).SetValue(slot.PaletteIdField, newTag);
			result.CreatedPalette = true;
			result.PaletteAddress = paletteAddress;
			result.PaletteId = newTag;
		}
		result.Success = true;
		return result;
	}

	private static int Allocate(IDataModel model, ModelDelta token, int length)
	{
		int address = model.FindFreeSpace(model.FreeSpaceStart, length);
		if (address < 0)
		{
			address = (model.Count + 3) / 4 * 4;
			if (address + length + 16 > 33554432)
			{
				return -1;
			}
			model.ExpandData(token, address + length + 16);
		}
		return address;
	}

	/// <summary>
	/// Copies the frame list and every frame to new space (the frames behind the list entries become separate pictures, one per entry) and points the slot at the copy.
	/// </summary>
	private static int CopyList(OverworldSlot slot, ModelDelta token)
	{
		IDataModel model = slot.Model;
		OverworldSpriteListRun list = slot.List;
		int count = list.ElementCount;
		int[] frameLength = new int[count];
		int[] frameAddress = new int[count];
		int total = list.Length + 8;
		for (int i = 0; i < count; i++)
		{
			int entry = list.Start + i * 8;
			int destination = model.ReadPointer(entry);
			if (destination >= 0 && destination < model.Count)
			{
				int length = ((model.GetNextRun(destination) is ISpriteRun sprite && sprite.Start == destination) ? sprite.Length : model.ReadMultiByteValue(entry + 4, 2));
				if (length > 0 && destination + length <= model.Count)
				{
					frameLength[i] = length;
					total += (length + 3) / 4 * 4;
				}
			}
		}
		int start = Allocate(model, token, total);
		if (start < 0)
		{
			return -1;
		}
		for (int j = 0; j < total; j++)
		{
			token.ChangeData(model, start + j, byte.MaxValue);
		}
		int next = start + list.Length + 8;
		for (int k = 0; k < count; k++)
		{
			int entry2 = list.Start + k * 8;
			int newEntry = start + k * 8;
			for (int b = 0; b < 8; b++)
			{
				token.ChangeData(model, newEntry + b, model[entry2 + b]);
			}
			if (frameLength[k] != 0)
			{
				int destination2 = model.ReadPointer(entry2);
				for (int l = 0; l < frameLength[k]; l++)
				{
					token.ChangeData(model, next + l, model[destination2 + l]);
				}
				model.WritePointer(token, newEntry, next);
				frameAddress[k] = next;
				next += (frameLength[k] + 3) / 4 * 4;
			}
		}
		model.UpdateArrayPointer(token, slot.ListSegment, slot.InfoTable.ElementContent, slot.InfoIndex, slot.SourceAddress, start);
		if (!(model.GetNextRun(start) is OverworldSpriteListRun))
		{
			return start;
		}
		for (int m = 0; m < count; m++)
		{
			if (frameAddress[m] != 0 && (!(model.GetNextRun(frameAddress[m]) is ISpriteRun frame) || frame.Start != frameAddress[m]) && model.GetNextRun(slot.SourceAddress) != null && model.GetNextRun(start) is OverworldSpriteListRun newList)
			{
				model.ObserveRunWritten(token, new SpriteRun(model, frameAddress[m], newList.SpriteFormat, SortedSpan.One(start + m * 8)));
			}
		}
		return start;
	}

	private static bool IsEmptyRow(IDataModel model, ITableRun table, int index)
	{
		int row = table.Start + index * table.ElementLength;
		return model.ReadMultiByteValue(row, 4) == 0;
	}

	/// <summary>
	/// Adds a row to the palette table (in front of the end marker), writes a copy of the slot's current palette to new space and points the row at it.
	/// </summary>
	private static int AddPalette(OverworldSlot slot, ModelDelta token, int tag, out string error)
	{
		error = null;
		IDataModel model = slot.Model;
		ITableRun table = slot.PaletteTable;
		int oldCount = table.ElementCount;
		bool endMarkerInside = oldCount > 0 && IsEmptyRow(model, table, oldCount - 1);
		int palettePointer = FindPaletteData(slot);
		byte[] colors = new byte[32];
		if (palettePointer >= 0 && palettePointer + 32 <= model.Count)
		{
			for (int i = 0; i < 32; i++)
			{
				colors[i] = model[palettePointer + i];
			}
		}
		int paletteAddress = Allocate(model, token, 32);
		if (paletteAddress < 0)
		{
			error = "There is no free space in the ROM for a new palette.";
			return -1;
		}
		for (int j = 0; j < 32; j++)
		{
			token.ChangeData(model, paletteAddress + j, colors[j]);
		}
		table = model.RelocateForExpansion(token, table, table.Length + table.ElementLength);
		table = table.Append(token, 1);
		model.ObserveRunWritten(token, table);
		int newIndex = (endMarkerInside ? (table.ElementCount - 2) : (table.ElementCount - 1));
		ModelArrayElement modelArrayElement = new ModelArrayElement(model, table.Start, newIndex, () => token, table);
		ArrayRunElementSegment palField = table.ElementContent.First((ArrayRunElementSegment seg) => seg is ArrayRunPointerSegment);
		modelArrayElement.SetAddress(palField.Name, paletteAddress);
		model.WriteMultiByteValue(table.Start + newIndex * table.ElementLength + table.ElementContent.Until((ArrayRunElementSegment seg) => seg.Name == slot.PaletteKeyField).Sum((ArrayRunElementSegment seg) => seg.Length), 2, token, tag);
		slot.PaletteTable = table;
		return paletteAddress;
	}

	private static int FindPaletteData(OverworldSlot slot)
	{
		IDataModel model = slot.Model;
		ITableRun table = slot.PaletteTable;
		ArrayRunElementSegment key = table.ElementContent.First((ArrayRunElementSegment seg) => seg.Name == slot.PaletteKeyField && seg.Length == 2);
		int keyOffset = table.ElementContent.Until((ArrayRunElementSegment seg) => seg == key).Sum((ArrayRunElementSegment seg) => seg.Length);
		ArrayRunElementSegment palField = table.ElementContent.First((ArrayRunElementSegment seg) => seg is ArrayRunPointerSegment);
		int palOffset = table.ElementContent.Until((ArrayRunElementSegment seg) => seg == palField).Sum((ArrayRunElementSegment seg) => seg.Length);
		for (int i = 0; i < table.ElementCount; i++)
		{
			int row = table.Start + i * table.ElementLength;
			if (model.ReadMultiByteValue(row + keyOffset, 2) == slot.PaletteId)
			{
				return model.ReadPointer(row + palOffset);
			}
		}
		return -1;
	}
}
