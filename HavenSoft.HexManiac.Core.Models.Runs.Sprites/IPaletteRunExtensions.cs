using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Runs.Sprites;

public static class IPaletteRunExtensions
{
	public static IReadOnlyList<short> AllColors(this IPaletteRun run, IDataModel model)
	{
		if (run.PaletteFormat.Bits == 8)
		{
			return run.GetPalette(model, 0);
		}
		List<short> collection = new List<short>();
		for (int i = 0; i < run.Pages; i++)
		{
			collection.AddRange(run.GetPalette(model, i));
		}
		return collection;
	}

	/// <summary>
	/// Uses the hint, as well as this sprite's table location (if any), to find palettes that can be applied to this sprite.
	/// (1) if the sprite's hint is the name of a palette, return that. Example: title screen pokemon sprite/palette pair.
	/// (2) if the sprite's hint is the name of an enum table, use that enum's source as a list of palettes and get the appropriate one from the matching index of the enum table. Example: pokemon icons
	/// (3) if the sprite's hint is a table name followed by a key=value pair, go grab the a palette from the element within that table such that it's key equals that value. Example: Overworld sprites
	/// (4) if the sprite's hint is a table name, return all palettes within the matching index of that table. Example: trainer sprites/palettes.
	/// (5) if the sprite has no hint, return all palettes in arrays with matching length from the same index. Example: pokemon sprites. Leaving it empty allows both normal and shiny palettes to match.
	/// </summary>
	public static IReadOnlyList<IPaletteRun> FindRelatedPalettes(this ISpriteRun spriteRun, IDataModel model, int primarySource = -1, string hint = null, bool includeAllTableIndex = false)
	{
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
		List<IPaletteRun> results = new List<IPaletteRun>();
		if (spriteRun != null && spriteRun.SpriteFormat.BitsPerPixel < 4)
		{
			return results;
		}
		hint = hint ?? spriteRun?.SpriteFormat.PaletteHint;
		if (primarySource == -1)
		{
			int pointerCount = (spriteRun?.PointerSources?.Count).GetValueOrDefault();
			for (int i = 0; i < pointerCount; i++)
			{
				if (model.GetNextRun(spriteRun.PointerSources[i]) is ArrayRun)
				{
					primarySource = spriteRun.PointerSources[i];
					break;
				}
			}
			if (primarySource == -1)
			{
				for (int j = 0; j < pointerCount; j++)
				{
					if (model.GetNextRun(spriteRun.PointerSources[j]) is ITableRun)
					{
						primarySource = spriteRun.PointerSources[j];
						break;
					}
				}
			}
		}
		ITableRun spriteTable = model.GetNextRun(primarySource) as ITableRun;
		ArrayOffset offset = ((spriteTable != null) ? spriteTable.ConvertByteOffsetToArrayOffset(primarySource) : null) ?? new ArrayOffset(-1, -1, -1, -1);
		if (primarySource < 0)
		{
			offset = new ArrayOffset(-1, -1, -1, -1);
		}
		if (hint != null && hint.Contains(":") && hint.Contains("=") && spriteTable != null && spriteTable.ElementCount == 1)
		{
			string hintField = hint.Split(":")[1].Split("=")[0];
			hintField = spriteTable.ElementContent.Select((ArrayRunElementSegment seg) => seg.Name).FirstOrDefault((string seg) => seg.Contains(hintField));
			if (hintField != null)
			{
				int hintValue = new ModelTable(model, spriteTable)[0].GetValue(hintField);
				hint = hint.Split("=")[0] + $"={hintValue:X4}";
			}
		}
		if (!string.IsNullOrEmpty(hint))
		{
			hint = ChoosePaletteTable(model, noChange, hint);
			int address = model.GetAddressFromAnchor(noChange, -1, hint);
			IFormattedRun run = model.GetNextRun(address);
			if (run is IPaletteRun palRun && palRun.Start == address)
			{
				results.Add(palRun);
				return results;
			}
			if (run is ArrayRun enumArray && enumArray.ElementContent.Count == 1 && enumArray.ElementContent[0] is ArrayRunEnumSegment enumSegment)
			{
				ITableRun paletteTable = model.GetNextRun(model.GetAddressFromAnchor(noChange, -1, enumSegment.EnumName)) as ITableRun;
				if (offset.ElementIndex != -1 && paletteTable != null)
				{
					int paletteIndex = model.ReadMultiByteValue(enumArray.Start + enumArray.ElementLength * offset.ElementIndex, enumArray.ElementLength);
					int destination = model.ReadPointer(paletteTable.Start + paletteTable.ElementLength * paletteIndex);
					if (model.GetNextRun(destination) is IPaletteRun pRun && pRun.Start == destination)
					{
						results.Add(pRun);
					}
				}
			}
			else if (hint.Contains(":"))
			{
				string[] tableKeyPair = hint.Split(':');
				string[] identifierValuePair = ((tableKeyPair.Length == 2) ? tableKeyPair[1].Split("=") : new string[0]);
				if (identifierValuePair.Length == 2)
				{
					ITableRun paletteTable2 = model.GetNextRun(model.GetAddressFromAnchor(noChange, -1, tableKeyPair[0])) as ITableRun;
					ArrayRunElementSegment segment = paletteTable2?.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg.Name == identifierValuePair[0]);
					string[] fieldNames = identifierValuePair[0].Split(',');
					List<ArrayRunElementSegment> paletteFields = paletteTable2?.ElementContent.Where((ArrayRunElementSegment seg) => Enumerable.Contains(fieldNames, seg.Name) && seg is ArrayRunPointerSegment arrayRunPointerSegment && (PaletteRun.TryParsePaletteFormat(arrayRunPointerSegment.InnerFormat, out var paletteFormat) || LzPaletteRun.TryParsePaletteFormat(arrayRunPointerSegment.InnerFormat, out paletteFormat))).ToList();
					if (paletteFields != null && paletteFields.Count > 0 && paletteFields.Count == fieldNames.Length)
					{
						int elementIndex = FindOwningElementIndex(model, spriteRun, paletteTable2);
						if (elementIndex == -1 && int.TryParse(identifierValuePair[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hintIndex))
						{
							elementIndex = hintIndex;
						}
						if (elementIndex >= 0 && elementIndex < paletteTable2.ElementCount)
						{
							foreach (ArrayRunElementSegment field in paletteFields)
							{
								int fieldOffset = paletteTable2.ElementContent.Until((ArrayRunElementSegment seg) => seg == field).Sum((ArrayRunElementSegment seg) => seg.Length);
								int paletteStart = model.ReadPointer(paletteTable2.Start + elementIndex * paletteTable2.ElementLength + fieldOffset);
								if (model.GetNextRun(paletteStart) is IPaletteRun fieldPalette && fieldPalette.Start == paletteStart)
								{
									results.Add(fieldPalette);
								}
							}
						}
						return results;
					}
					ArrayRunElementSegment pSegment = paletteTable2?.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg is ArrayRunPointerSegment arrayRunPointerSegment && PaletteRun.TryParsePaletteFormat(arrayRunPointerSegment.InnerFormat, out var _));
					if (pSegment == null)
					{
						pSegment = paletteTable2?.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg is ArrayRunPointerSegment arrayRunPointerSegment && LzPaletteRun.TryParsePaletteFormat(arrayRunPointerSegment.InnerFormat, out var _));
					}
					string rawValue = identifierValuePair[1];
					int keyValue;
					if (segment is ArrayRunEnumSegment eSegment)
					{
						keyValue = eSegment.GetOptions(model).ToList().IndexOf(rawValue);
					}
					else if (segment is ArrayRunHexSegment)
					{
						int.TryParse(rawValue, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out keyValue);
					}
					else
					{
						int.TryParse(rawValue, out keyValue);
					}
					if (segment != null)
					{
						int segmentOffset = paletteTable2.ElementContent.Until((ArrayRunElementSegment seg) => seg == segment).Sum((ArrayRunElementSegment seg) => seg.Length);
						int pSegmentOffset = paletteTable2.ElementContent.Until((ArrayRunElementSegment seg) => seg == pSegment).Sum((ArrayRunElementSegment seg) => seg.Length);
						int tableIndex = paletteTable2.ElementCount.Range().FirstOrDefault((int num) => model.ReadMultiByteValue(paletteTable2.Start + num * paletteTable2.ElementLength + segmentOffset, segment.Length) == keyValue);
						int paletteStart2 = model.ReadPointer(paletteTable2.Start + tableIndex * paletteTable2.ElementLength + pSegmentOffset);
						if (model.GetNextRun(paletteStart2) is IPaletteRun pRun2 && pRun2.Start == paletteStart2)
						{
							results.Add(pRun2);
						}
					}
				}
			}
			if (hint.Contains('/') && !hint.Contains(':') && spriteTable != null && offset.ElementIndex != -1)
			{
				string[] parts = hint.Split('/');
				if (parts.Length == 2)
				{
					ArrayRunElementSegment sibling = spriteTable.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg.Name == parts[0] && seg.Type == ElementContentType.Pointer);
					if (sibling != null)
					{
						int siblingOffset = spriteTable.ElementContent.Until((ArrayRunElementSegment seg) => seg == sibling).Sum((ArrayRunElementSegment seg) => seg.Length);
						int target = model.ReadPointer(spriteTable.Start + offset.ElementIndex * spriteTable.ElementLength + siblingOffset);
						if (target >= 0 && target < model.Count && model.GetNextRun(target) is ITableRun targetTable && targetTable.Start == target)
						{
							ArrayRunElementSegment field2 = targetTable.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg.Name == parts[1] && seg.Type == ElementContentType.Pointer);
							if (field2 != null)
							{
								int fieldOffset2 = targetTable.ElementContent.Until((ArrayRunElementSegment seg) => seg == field2).Sum((ArrayRunElementSegment seg) => seg.Length);
								int paletteStart3 = model.ReadPointer(targetTable.Start + fieldOffset2);
								if (model.GetNextRun(paletteStart3) is IPaletteRun fieldPalette2 && fieldPalette2.Start == paletteStart3)
								{
									results.Add(fieldPalette2);
									return results;
								}
							}
						}
					}
				}
			}
			if (offset.ElementIndex == -1)
			{
				return results;
			}
			if (!(run is ArrayRun array))
			{
				return results;
			}
			results.AddRange(model.GetPointedChildren<IPaletteRun>(array, offset.ElementIndex));
		}
		else if (spriteTable != null)
		{
			if (spriteTable is ArrayRun arrayRun)
			{
				foreach (ArrayRun relatedTable in GetLengthSortedRelatedArrays(model, arrayRun))
				{
					if (relatedTable != spriteTable)
					{
						results.AddRange(model.GetPointedChildren<IPaletteRun>(relatedTable, offset.ElementIndex));
					}
				}
			}
			if (!includeAllTableIndex)
			{
				results.AddRange(model.GetPointedChildren<IPaletteRun>(spriteTable, offset.ElementIndex));
				return KeepPalettesOfTheSameVariant(model, spriteTable, offset, results);
			}
			int segStart = offset.SegmentStart - offset.ElementIndex * spriteTable.ElementLength - spriteTable.Start;
			for (int i2 = 0; i2 < spriteTable.ElementCount; i2++)
			{
				if (model.ReadPointer(spriteTable.Start + spriteTable.ElementLength * i2 + segStart) == spriteRun.Start)
				{
					results.AddRange(model.GetPointedChildren<IPaletteRun>(spriteTable, i2));
				}
			}
		}
		return results;
	}

	/// <summary>
	/// A table element may hold several sprite/palette sets side by side: normal and female, or the regular sprites and the overworld ones.
	/// Example: frontPic, palette, shinyPalette, frontPicFemale, paletteFemale, shinyPaletteFemale.
	/// A sprite should only offer the palettes of its own set (normal + shiny), so the female and overworld palettes are dropped
	/// unless the sprite's own field name says it belongs to that set. If nothing would be left, everything is kept.
	/// </summary>
	private static IReadOnlyList<IPaletteRun> KeepPalettesOfTheSameVariant(IDataModel model, ITableRun table, ArrayOffset offset, List<IPaletteRun> palettes)
	{
		if (palettes.Count < 3 || offset.ElementIndex < 0 || offset.SegmentIndex < 0 || offset.SegmentIndex >= table.ElementContent.Count)
		{
			return palettes;
		}
		(bool, bool) spriteVariant = FieldVariant(table.ElementContent[offset.SegmentIndex].Name);
		List<IPaletteRun> kept = new List<IPaletteRun>();
		foreach (IPaletteRun palette in palettes)
		{
			string field = FindPointerFieldName(model, table, offset.ElementIndex, palette.Start);
			if (field != null)
			{
				(bool, bool) tuple = FieldVariant(field);
				(bool, bool) tuple2 = spriteVariant;
				if (tuple.Item1 != tuple2.Item1 || tuple.Item2 != tuple2.Item2)
				{
					continue;
				}
			}
			kept.Add(palette);
		}
		if (kept.Count != 0)
		{
			return kept;
		}
		return palettes;
	}

	private static string FindPointerFieldName(IDataModel model, ITableRun table, int elementIndex, int destination)
	{
		int segmentOffset = 0;
		foreach (ArrayRunElementSegment segment in table.ElementContent)
		{
			if (segment is ArrayRunPointerSegment)
			{
				int source = table.Start + table.ElementLength * elementIndex + segmentOffset;
				if (source >= 0 && source + 4 <= model.Count && model.ReadPointer(source) == destination)
				{
					return segment.Name;
				}
			}
			segmentOffset += segment.Length;
		}
		return null;
	}

	private static (bool female, bool overworld) FieldVariant(string name)
	{
		name = name ?? string.Empty;
		bool overworld = name.Length > 2 && name.StartsWith("ow") && char.IsUpper(name[2]);
		return (female: name.Contains("Female"), overworld: overworld);
	}

	/// <summary>
	/// A key=value hint may name several palette tables, separated by commas: `tableA,tableB:id=1004`.
	/// The first table with an element that has the key is the one to use (field effects have their own palettes besides the overworld ones).
	/// If none has the key, the first table is used, like it is for a hint that names a single table.
	/// </summary>
	private static string ChoosePaletteTable(IDataModel model, ModelDelta noChange, string hint)
	{
		int colon = hint.IndexOf(':');
		if (colon < 0 || !hint.Substring(0, colon).Contains(','))
		{
			return hint;
		}
		string[] names = hint.Substring(0, colon).Split(',');
		string rest = hint.Substring(colon);
		string[] identifierValuePair = rest.Substring(1).Split("=");
		if (identifierValuePair.Length != 2)
		{
			return names[0] + rest;
		}
		string[] array = names;
		foreach (string name in array)
		{
			if (!(model.GetNextRun(model.GetAddressFromAnchor(noChange, -1, name)) is ITableRun table))
			{
				continue;
			}
			ArrayRunElementSegment segment = table.ElementContent.FirstOrDefault((ArrayRunElementSegment seg) => seg.Name == identifierValuePair[0]);
			if (segment == null)
			{
				continue;
			}
			int keyValue;
			if (segment is ArrayRunEnumSegment eSegment)
			{
				keyValue = eSegment.GetOptions(model).ToList().IndexOf(identifierValuePair[1]);
			}
			else if (segment is ArrayRunHexSegment)
			{
				int.TryParse(identifierValuePair[1], NumberStyles.HexNumber, CultureInfo.CurrentCulture, out keyValue);
			}
			else
			{
				int.TryParse(identifierValuePair[1], out keyValue);
			}
			int segmentOffset = table.ElementContent.Until((ArrayRunElementSegment seg) => seg == segment).Sum((ArrayRunElementSegment seg) => seg.Length);
			for (int i2 = 0; i2 < table.ElementCount; i2++)
			{
				if (model.ReadMultiByteValue(table.Start + i2 * table.ElementLength + segmentOffset, segment.Length) == keyValue)
				{
					return name + rest;
				}
			}
		}
		return names[0] + rest;
	}

	/// <summary>
	/// Walk up the pointer chain (sprite -&gt; frame list -&gt; table element ...) to find which element of 'table' owns this run.
	/// Returns -1 if the run isn't reachable from the table within a few hops.
	/// </summary>
	public static int FindOwningElementIndex(IDataModel model, IFormattedRun run, ITableRun table, int maxDepth = 4)
	{
		HashSet<int> visited = new HashSet<int>();
		List<IFormattedRun> frontier = new List<IFormattedRun> { run };
		for (int depth = 0; depth < maxDepth; depth++)
		{
			if (frontier.Count <= 0)
			{
				break;
			}
			List<IFormattedRun> next = new List<IFormattedRun>();
			foreach (IFormattedRun current in frontier)
			{
				if (current?.PointerSources == null)
				{
					continue;
				}
				foreach (int source in current.PointerSources)
				{
					if (source >= table.Start && source < table.Start + table.Length)
					{
						return table.ConvertByteOffsetToArrayOffset(source).ElementIndex;
					}
					IFormattedRun owner = model.GetNextRun(source);
					if (owner != null && owner.Start <= source && owner is ITableRun && visited.Add(owner.Start))
					{
						next.Add(owner);
					}
				}
			}
			frontier = next;
		}
		return -1;
	}

	/// <summary>
	/// Find all sprites that depend on a palette, either explicitly or implicitly
	/// </summary>
	public static IReadOnlyList<ISpriteRun> FindDependentSprites(this IPaletteRun run, IDataModel model)
	{
		List<ISpriteRun> results = new List<ISpriteRun>();
		List<int> tableSources = new List<int>();
		for (int i = 0; i < run.PointerSources.Count; i++)
		{
			if (model.GetNextRun(run.PointerSources[i]) is ITableRun)
			{
				tableSources.Add(run.PointerSources[i]);
			}
		}
		if (tableSources.Count > 0)
		{
			foreach (int primarySource in tableSources)
			{
				ITableRun tableRun = (ITableRun)model.GetNextRun(primarySource);
				string primaryName = model.GetAnchorFromAddress(-1, tableRun.Start);
				ArrayOffset offset = tableRun.ConvertByteOffsetToArrayOffset(primarySource);
				if (tableRun is ArrayRun arrayRun)
				{
					foreach (ArrayRun table in GetLengthSortedRelatedArrays(model, arrayRun))
					{
						_ = table.ElementLength;
						_ = offset.ElementIndex;
						for (int segmentIndex = 0; segmentIndex < table.ElementContent.Count; segmentIndex++)
						{
							if (table.ElementContent[segmentIndex] is ArrayRunPointerSegment pointerSegment && model.GetNextRun(table.ReadPointer(model, offset.ElementIndex, segmentIndex)) is ISpriteRun spriteRun && !(spriteRun is LzTilemapRun) && spriteRun.SpriteFormat.BitsPerPixel == run.PaletteFormat.Bits)
							{
								string paletteHint = spriteRun.SpriteFormat.PaletteHint;
								if (string.IsNullOrEmpty(paletteHint) || !(paletteHint != primaryName) || pointerSegment.InnerFormat.EndsWith("|" + primaryName + "`"))
								{
									results.Add(spriteRun);
								}
							}
						}
					}
				}
				if (string.IsNullOrEmpty(primaryName))
				{
					continue;
				}
				foreach (ArrayRun indexTable in model.GetEnumArrays(primaryName))
				{
					if (indexTable.ElementContent.Count != 1)
					{
						continue;
					}
					string indexTableName = model.GetAnchorFromAddress(-1, indexTable.Start);
					foreach (ArrayRun payloadTable in model.GetRelatedArrays(indexTable))
					{
						foreach (ArrayRunElementSegment segment in payloadTable.ElementContent)
						{
							if (!(segment is ArrayRunPointerSegment pSegment))
							{
								continue;
							}
							SpriteFormat format = default;
							if (SpriteRun.TryParseSpriteFormat(pSegment.InnerFormat, out var sf1))
							{
								format = sf1;
							}
							if (LzSpriteRun.TryParseSpriteFormat(pSegment.InnerFormat, out var sf2))
							{
								format = sf2;
							}
							if (format.BitsPerPixel == 0 || format.PaletteHint != indexTableName)
							{
								continue;
							}
							int elementPartOffset = payloadTable.ElementContent.Until((ArrayRunElementSegment content) => content == segment).Sum((ArrayRunElementSegment content) => content.Length);
							int checkLength = Math.Min(payloadTable.ElementCount, indexTable.ElementCount);
							for (int i2 = 0; i2 < checkLength; i2++)
							{
								int index = model.ReadMultiByteValue(indexTable.Start + indexTable.ElementLength * i2, indexTable.ElementLength);
								if (offset.ElementIndex == index)
								{
									int elementOffset = payloadTable.ElementLength * i2;
									int destination = model.ReadPointer(payloadTable.Start + elementOffset + elementPartOffset);
									if (model.GetNextRun(destination) is ISpriteRun spriteRun2 && !(spriteRun2 is LzTilemapRun))
									{
										results.Add(spriteRun2);
									}
								}
							}
						}
					}
				}
				if (results.Count != 0)
				{
					continue;
				}
				foreach (SpriteRun sprite in model.All<SpriteRun>())
				{
					string hint = sprite.SpriteFormat.PaletteHint;
					if (string.IsNullOrEmpty(hint))
					{
						continue;
					}
					string[] tableKeyPair = hint.Split(':');
					if (tableKeyPair[0] != primaryName)
					{
						continue;
					}
					string[] identifierValuePair = ((tableKeyPair.Length == 2) ? tableKeyPair[1].Split("=") : new string[0]);
					if (identifierValuePair.Length != 2)
					{
						continue;
					}
					string text = tableKeyPair[0];
					string text2 = identifierValuePair[0];
					string obj = identifierValuePair[1];
					string keyName = text2;
					string keyValue = obj;
					int keyOffset = tableRun.ElementContent.Until((ArrayRunElementSegment seg) => seg.Name == keyName).Sum((ArrayRunElementSegment seg) => seg.Length);
					if (keyOffset != tableRun.ElementLength)
					{
						ArrayRunElementSegment keySegment = tableRun.ElementContent.First((ArrayRunElementSegment seg) => seg.Name == keyName);
						int actualValue = model.ReadMultiByteValue(tableRun.Start + tableRun.ElementLength * offset.ElementIndex + keyOffset, keySegment.Length);
						if (int.TryParse(keyValue, NumberStyles.HexNumber, CultureInfo.CurrentCulture, out var expectedValue) && actualValue == expectedValue)
						{
							results.Add(sprite);
						}
					}
				}
			}
		}
		string name = model.GetAnchorFromAddress(-1, run.Start);
		if (string.IsNullOrEmpty(name))
		{
			return results;
		}
		foreach (string anchor in model.Anchors)
		{
			int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, anchor);
			if (model.GetNextRun(address) is ISpriteRun spriteRun3 && !(spriteRun3 is ITilemapRun) && !(spriteRun3.SpriteFormat.PaletteHint != name))
			{
				results.Add(spriteRun3);
			}
		}
		return results;
	}

	public static IReadOnlyList<ITilemapRun> FindDependentTilemaps(this ISpriteRun tileset, IDataModel model)
	{
		List<ITilemapRun> results = new List<ITilemapRun>();
		if (tileset.PointerSources.Count > 0 && model.GetNextRun(tileset.PointerSources[0]) is ArrayRun table)
		{
			ArrayOffset offset = table.ConvertByteOffsetToArrayOffset(tileset.PointerSources[0]);
			foreach (ArrayRun relatedTable in model.GetRelatedArrays(table))
			{
				foreach (ISpriteRun pointedChild in model.GetPointedChildren<ISpriteRun>(relatedTable, offset.ElementIndex))
				{
					string tableName = model.GetAnchorFromAddress(-1, table.Start);
					if (pointedChild is ITilemapRun { Format: var format } tilemap && !(format.MatchingTileset != tableName) && (string.IsNullOrEmpty(tilemap.Format.TilesetTableMember) || !(tilemap.Format.TilesetTableMember != table.ElementContent[offset.SegmentIndex].Name)))
					{
						results.Add(tilemap);
					}
				}
			}
		}
		string tilesetName = model.GetAnchorFromAddress(-1, tileset.Start);
		if (!string.IsNullOrWhiteSpace(tilesetName))
		{
			foreach (string anchor in model.Anchors)
			{
				int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, anchor);
				if (model.GetNextRun(address) is ITilemapRun { Format: var format2 } tilemap2 && !(format2.MatchingTileset != tilesetName))
				{
					results.Add(tilemap2);
				}
			}
		}
		return results;
	}

	/// <summary>
	/// Returns all related arrays, sorted with the longer anchor names first.
	/// This unusual strategy allows 'front' before 'back' and 'normal' before 'shiny'.
	/// </summary>
	public static List<ArrayRun> GetLengthSortedRelatedArrays(IDataModel model, ArrayRun arrayRun)
	{
		List<ArrayRun> list = model.GetRelatedArrays(arrayRun).ToList();
		list.Sort((ArrayRun a, ArrayRun b) => model.GetAnchorFromAddress(-1, b.Start).Length - model.GetAnchorFromAddress(-1, a.Start).Length);
		return list;
	}
}
