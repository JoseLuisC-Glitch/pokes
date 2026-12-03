using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models;

public static class IDataModelExtensions
{
	public const int GameCodeStart = 172;

	public const int GameVersionStart = 188;

	public static int GetShortGameCode(this IReadOnlyList<byte> model)
	{
		if (model.Count <= 188)
		{
			return -1;
		}
		return model.ReadMultiByteValue(172, 4);
	}

	public static string GetGameCode(this IReadOnlyList<byte> model)
	{
		if (model.Count <= 188)
		{
			return string.Empty;
		}
		return new string((from i in Enumerable.Range(172, 4)
			select (char)model[i]).ToArray()) + model[188];
	}

	public static bool IsFRLG(this IReadOnlyList<byte> model)
	{
		string code = model.GetGameCode();
		if (!code.StartsWith("BPR"))
		{
			return code.StartsWith("BPG");
		}
		return true;
	}

	public static bool IsEmerald(this IReadOnlyList<byte> model)
	{
		return model.GetGameCode() == "BPEE0";
	}

	public static int ReadMultiByteValue(this IReadOnlyList<byte> model, int index, int length)
	{
		int word = 0;
		while (length > 0)
		{
			word <<= 8;
			word += model[index + length - 1];
			length--;
		}
		return word;
	}

	public static bool WriteMultiByteValue(this IDataModel model, int index, int length, Func<ModelDelta> tokenFactory, int value)
	{
		if (model.ReadMultiByteValue(index, length) == value)
		{
			return false;
		}
		return model.WriteMultiByteValue(index, length, tokenFactory(), value);
	}

	public static bool WriteMultiByteValue(this IDataModel model, int index, int length, ModelDelta changeToken, int value)
	{
		bool anyChange = false;
		for (int i = 0; i < length; i++)
		{
			anyChange |= changeToken.ChangeData(model, index + i, (byte)value);
			value >>= 8;
		}
		return anyChange;
	}

	/// <summary>
	/// Returns the array by the given name, if it exists
	/// </summary>
	public static bool TryGetNameArray(this IDataModel model, string anchorName, out ArrayRun array)
	{
		array = null;
		int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, anchorName);
		if (address == -134217728)
		{
			return false;
		}
		array = model.GetNextRun(address) as ArrayRun;
		if (array == null)
		{
			return false;
		}
		return array.ElementContent.Any((ArrayRunElementSegment segment) => segment.Type == ElementContentType.PCS || (segment is ArrayRunPointerSegment arrayRunPointerSegment && arrayRunPointerSegment.InnerFormat == PCSRun.SharedFormatString));
	}

	public static bool TryGetIndexNames(this IDataModel model, string anchorName, out IReadOnlyList<string> names)
	{
		names = null;
		int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, anchorName);
		if (!(model.GetNextRun(address) is ArrayRun array))
		{
			return false;
		}
		if (array.ElementContent.Count != 1)
		{
			return false;
		}
		if (array.ElementContent[0].Type != ElementContentType.Integer)
		{
			return false;
		}
		string parentName = array.LengthFromAnchor;
		if (parentName == string.Empty)
		{
			return false;
		}
		address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, parentName);
		if (!(model.GetNextRun(address) is ArrayRun parent))
		{
			return false;
		}
		if (parent.ElementContent.Count != 1)
		{
			return false;
		}
		if (parent.ElementContent[0].Type != ElementContentType.PCS)
		{
			return false;
		}
		int offset = (array.FormatString.EndsWith("-1") ? 1 : 0);
		IReadOnlyList<string> rawOptions = model.GetOptions(parentName);
		string[] result = new string[rawOptions.Count];
		for (int i = 0; i < result.Length - offset; i++)
		{
			int index = model.ReadMultiByteValue(array.Start + array.ElementLength * i, array.ElementLength);
			if (index < offset)
			{
				return false;
			}
			if (index - offset >= result.Length)
			{
				return false;
			}
			if (i + offset >= rawOptions.Count || index >= result.Length)
			{
				return false;
			}
			result[index] = rawOptions[i + offset];
			if (result[i] == null)
			{
				result[i] = "?unused?";
			}
		}
		names = result;
		return true;
	}

	/// <summary>
	/// If anchorName is a table with enums based on another enum, return the appropriate names taken from the original enum list.
	/// </summary>
	public static bool TryGetDerivedEnumNames(this IDataModel model, string anchorName, out IReadOnlyList<string> names)
	{
		names = null;
		int mainEnumAddress = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, anchorName);
		if (!(model.GetNextRun(mainEnumAddress) is ArrayRun enumArray))
		{
			return false;
		}
		if (enumArray.ElementCount < 2)
		{
			return false;
		}
		if (enumArray.ElementContent.Count != 1)
		{
			return false;
		}
		if (!(enumArray.ElementContent[0] is ArrayRunEnumSegment mainEnumSegment))
		{
			return false;
		}
		int enumSourceAddress = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, mainEnumSegment.EnumName);
		if (!(model.GetNextRun(enumSourceAddress) is ArrayRun sourceArray))
		{
			return false;
		}
		using (ModelCacheScope.CreateScope(model))
		{
			IReadOnlyList<string> allNames = sourceArray.ElementNames;
			if (allNames.Count == 0)
			{
				allNames = model.GetOptions(mainEnumSegment.EnumName);
			}
			if (allNames == null || allNames.Count == 0)
			{
				return false;
			}
			List<string> list = new List<string>();
			for (int i = 0; i < enumArray.ElementCount; i++)
			{
				int enumValue = model.ReadMultiByteValue(enumArray.Start + enumArray.ElementLength * i, mainEnumSegment.Length);
				if (enumValue >= allNames.Count || enumValue < 0)
				{
					return false;
				}
				list.Add(allNames[enumValue]);
			}
			names = list;
			return true;
		}
	}

	/// <summary>
	/// If anchorName points to a table that's matched to a list, return the list elements
	/// </summary>
	public static bool TryGetListEnumNames(this IDataModel model, string anchorName, out IReadOnlyList<string> names)
	{
		names = null;
		if (!(model.GetTable(anchorName) is ArrayRun array))
		{
			return false;
		}
		if (!model.TryGetList(array.LengthFromAnchor, out ValidationList list))
		{
			return false;
		}
		names = list;
		return true;
	}

	public static List<int> FindPossibleTextStartingPlaces(this IDataModel model, int left, int length)
	{
		List<int> startPlaces = new List<int>();
		if (left < 0 || left >= model.Count)
		{
			return startPlaces;
		}
		startPlaces.Add(left);
		while (left >= 0 && model[left] != byte.MaxValue && PCSString.PCS[model[left]] != null)
		{
			left--;
			length++;
		}
		left++;
		length--;
		while (true)
		{
			IFormattedRun run = model.GetNextRun(left);
			if (run.Start >= left)
			{
				break;
			}
			length -= left - run.Start;
			left = run.Start + run.Length;
		}
		while (length > 0)
		{
			startPlaces.Add(left);
			IFormattedRun run2 = model.GetNextRun(left);
			if (run2 is NoInfoRun && run2.Start < left + length)
			{
				startPlaces.Add(run2.Start);
			}
			if (!(run2 is NoInfoRun) && run2.Start < left + length)
			{
				break;
			}
			while (model.Count > left && model[left] != byte.MaxValue)
			{
				left++;
				length--;
			}
			left++;
			length--;
		}
		startPlaces.Sort();
		return startPlaces.Distinct().ToList();
	}

	public static IEnumerable<AutoCompleteSelectionItem> GetNewPointerAutocompleteOptions(this IDataModel model, string text, int selectedIndex)
	{
		IEnumerable<string> options = model.GetAutoCompleteAnchorNameOptions(text.Substring(1));
		if (text.StartsWith('<'.ToString()))
		{
			options = options.Select((string option) => $"{'<'}{option}{'>'}");
		}
		if (text.StartsWith('@'.ToString()))
		{
			options = options.Select((string option) => $"{'@'}{option} ");
		}
		return AutoCompleteSelectionItem.Generate(options, selectedIndex);
	}

	public static IEnumerable<AutoCompleteSelectionItem> GetNewWordAutocompleteOptions(this IDataModel model, string text, int selectedIndex)
	{
		if (text.StartsWith("."))
		{
			text = text.Substring(1);
			return AutoCompleteSelectionItem.Generate(from option in model.GetAutoCompleteByteNameOptions(text)
				select "." + option + " ", selectedIndex);
		}
		if (text.Length >= 2)
		{
			text = text.Substring(2);
			return AutoCompleteSelectionItem.Generate(from option in model.GetAutoCompleteAnchorNameOptions(text)
				select "::" + option + " ", selectedIndex);
		}
		return null;
	}

	public static IDataFormat WrapFormat(this IDataModel model, IFormattedRun run, IDataFormat format, int dataIndex)
	{
		if (run.PointerSources != null && run.Start == dataIndex)
		{
			string name = model.GetAnchorFromAddress(-1, run.Start);
			return new Anchor(format, name, run.FormatString, run.PointerSources);
		}
		if (run is ArrayRun { SupportsInnerPointers: not false } array && (dataIndex - run.Start) % array.ElementLength == 0)
		{
			int arrayIndex = (dataIndex - run.Start) / array.ElementLength;
			SortedSpan<int> pointerSources = array.PointerSourcesForInnerElements[arrayIndex];
			if (pointerSources == null || pointerSources.Count == 0)
			{
				return format;
			}
			string name2 = model.GetAnchorFromAddress(-1, dataIndex);
			return new Anchor(format, name2, string.Empty, pointerSources);
		}
		return format;
	}

	public static void LoadMetadata(this IDataModel model, StoredMetadata metadata)
	{
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
		foreach (StoredList list in metadata.Lists)
		{
			if (!model.TryGetList(list.Name, out ValidationList existingList) || existingList.StoredHashMatches)
			{
				model.SetList(noChange, list.Name, list.Contents, list.Comments, list.Hash);
			}
		}
		foreach (StoredAnchor anchor in metadata.NamedAnchors)
		{
			PokemonModel.ApplyAnchor(model, noChange, anchor.Address, "^" + anchor.Name + anchor.Format, allowAnchorOverwrite: true);
		}
		foreach (StoredMatchedWord match in metadata.MatchedWords)
		{
			model.ClearFormat(noChange, match.Address, match.Length);
			model.ObserveRunWritten(noChange, new WordRun(match.Address, match.Name, match.Length, match.AddOffset, match.MultOffset, match.Note));
		}
		foreach (string anchor2 in model.Anchors)
		{
			if (model.GetNextRun(model.GetAddressFromAnchor(noChange, -1, anchor2)) is ArrayRun table && metadata.Lists.Select((StoredList storedList) => storedList.Name).Contains(table.LengthFromAnchor) && !ArrayRun.TryParse(model, table.FormatString, table.Start, table.PointerSources, out ITableRun newTable).HasError)
			{
				model.ObserveAnchorWritten(noChange, anchor2, newTable);
			}
		}
		foreach (StoredOffsetPointer pointer in metadata.OffsetPointers)
		{
			if (pointer.Address >= 0 && pointer.Address < model.Count && (!(model.GetNextRun(pointer.Address) is OffsetPointerRun existingPointerRun) || existingPointerRun.Start != pointer.Address))
			{
				model.ObserveRunWritten(noChange, new OffsetPointerRun(pointer.Address, pointer.Offset));
			}
		}
		IList<GotoShortcutModel> shortcuts = (IList<GotoShortcutModel>)model.GotoShortcuts;
		foreach (StoredGotoShortcut gotoShortcut in metadata.GotoShortcuts)
		{
			if (!shortcuts.Any((GotoShortcutModel shortcut) => shortcut.DisplayText == gotoShortcut.Display))
			{
				string tableName = gotoShortcut.Anchor.Split("/")[0];
				if (!shortcuts.Any((GotoShortcutModel shortcut) => shortcut.GotoAnchor.Split("/")[0] == tableName))
				{
					shortcuts.Add(new GotoShortcutModel(gotoShortcut.Image, gotoShortcut.Anchor, gotoShortcut.Display));
				}
			}
		}
		foreach (TableGroup group in metadata.TableGroups)
		{
			model.AppendTableGroup(null, group.GroupName, group.Tables, group.Hash);
		}
		model.LoadMetadataProperties(metadata);
	}

	public static void LoadMetadataProperties(this IDataModel model, StoredMetadata metadata)
	{
		if (metadata.NextExportID > 0)
		{
			model.NextExportID = metadata.NextExportID;
		}
		if (metadata.FreeSpaceSearch >= 0)
		{
			model.FreeSpaceStart = Math.Min(model.Count - 1, metadata.FreeSpaceSearch);
		}
		if (metadata.FreeSpaceBuffer >= 0)
		{
			model.FreeSpaceBuffer = metadata.FreeSpaceBuffer;
		}
	}

	public static ErrorInfo CompleteArrayExtension(this IDataModel model, ModelDelta changeToken, int count, ref ITableRun table)
	{
		string currentArrayName = model.GetAnchorFromAddress(-1, table.Start);
		if (!table.CanAppend)
		{
			return new ErrorInfo("Cannot extend " + (string.IsNullOrEmpty(currentArrayName) ? table.Start.ToAddress() : currentArrayName) + ".");
		}
		string initialTableName = model.GetAnchorFromAddress(-1, table.Start);
		if (initialTableName == string.Empty)
		{
			initialTableName = model.GetNameFromParent(table);
		}
		List<string> visitedNames = new List<string> { initialTableName };
		List<int> visitedAddress = new List<int> { table.Start };
		ArrayRun arrayRun = table as ArrayRun;
		if (arrayRun != null)
		{
			while (arrayRun.LengthFromAnchor != string.Empty)
			{
				if (visitedNames.Contains(arrayRun.LengthFromAnchor))
				{
					return new ErrorInfo("Could not extend table safely. Table length has a circular dependency involving " + arrayRun.LengthFromAnchor + ".");
				}
				int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, arrayRun.LengthFromAnchor);
				if (address == -134217728)
				{
					break;
				}
				visitedNames.Add(arrayRun.LengthFromAnchor);
				visitedAddress.Add(address);
				arrayRun = (ArrayRun)model.GetNextRun(address);
			}
			table = arrayRun;
		}
		ITableRun newTable = ExtendTableAndChildren(model, changeToken, table, count);
		foreach (ITableRun otherTable in model.TablesWithSameConstantForLength(newTable))
		{
			ExtendTableAndChildren(model, changeToken, otherTable, count);
		}
		if (newTable.Start != table.Start && string.IsNullOrEmpty(currentArrayName))
		{
			table = newTable;
			return new ErrorInfo("Stream was moved. Pointers have been updated.", isWarningLevel: true);
		}
		table = model.GetNextRun(model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, currentArrayName)) as ITableRun;
		if (table == null)
		{
			return ErrorInfo.NoError;
		}
		List<string> changedNames = new List<string>();
		for (int i = 0; i < visitedNames.Count; i++)
		{
			if (model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, visitedNames[i]) != visitedAddress[i])
			{
				changedNames.Add(visitedNames[i]);
			}
		}
		if (changedNames.Count == 0)
		{
			return ErrorInfo.NoError;
		}
		if (changedNames.Count == 1)
		{
			return new ErrorInfo(changedNames[0] + " was moved. Pointers have been updated.", isWarningLevel: true);
		}
		string all = changedNames.Aggregate((string a, string b) => a + ", " + b);
		return new ErrorInfo("Tables " + all + " were moved. Pointers have been updated.", isWarningLevel: true);
	}

	private static string GetNameFromParent(this IDataModel model, ITableRun table)
	{
		foreach (int source in table.PointerSources)
		{
			if (model.GetNextRun(source) is ITableRun parent)
			{
				ArrayOffset offsets = parent.ConvertByteOffsetToArrayOffset(source);
				string segmentName = parent.ElementContent[offsets.SegmentIndex].Name;
				int parentIndex = offsets.ElementIndex;
				string parentName = model.GetAnchorFromAddress(-1, parent.Start);
				if (parentName != null)
				{
					return $"{parentName}/{parentIndex}/{segmentName}/";
				}
				return model.GetNameFromParent(parent) + $"{parentIndex}/{segmentName}/";
			}
		}
		return table.Start.ToAddress();
	}

	private static ITableRun ExtendTableAndChildren(IDataModel model, ModelDelta changeToken, ITableRun array, int count)
	{
		int additionalLength = Math.Max(0, array.ElementLength * count);
		ITableRun newRun = model.RelocateForExpansion(changeToken, array, array.Length + additionalLength);
		newRun = newRun.Append(changeToken, count);
		model.ObserveRunWritten(changeToken, newRun);
		return newRun;
	}

	public static IEnumerable<ITableRun> TablesWithSameConstantForLength(this IDataModel model, ITableRun tableRun)
	{
		if (!(tableRun is ArrayRun arrayRun))
		{
			yield break;
		}
		IReadOnlyList<int> constants = model.GetMatchedWords(arrayRun.LengthFromAnchor);
		if (constants == null || constants.Count == 0)
		{
			yield break;
		}
		foreach (ArrayRun array in model.Arrays)
		{
			if (tableRun != array && tableRun.Start != array.Start && !(array.LengthFromAnchor != arrayRun.LengthFromAnchor))
			{
				yield return array;
			}
		}
	}

	public static IFormattedRun GetNextAnchor(this IDataModel model, string name)
	{
		return model.GetNextRun(model.GetAddressFromAnchor(new ModelDelta(), -1, name));
	}

	/// <summary>
	/// Returns all arrays from the model with a length that depends on the parent array.
	/// Also returns any array with a BitArraySegment that depends on the parent array.
	/// </summary>
	public static IEnumerable<ArrayRun> GetDependantArrays(this IDataModel model, string anchor)
	{
		return model.CurrentCacheScope.GetDependantArrays(anchor);
	}

	/// <summary>
	/// Returns a list of runs of the expected type that are children of given index in the table.
	/// </summary>
	public static IEnumerable<T> GetPointedChildren<T>(this IDataModel model, ITableRun table, int elementIndex) where T : IFormattedRun
	{
		int segmentOffset = 0;
		int elementOffset = table.ElementLength * elementIndex;
		foreach (ArrayRunElementSegment segment in table.ElementContent)
		{
			if (segment is ArrayRunPointerSegment)
			{
				int source = table.Start + elementOffset + segmentOffset;
				if (source < 0 || source + 4 > model.Count)
				{
					yield break;
				}
				int destination = model.ReadPointer(source);
				if (model.GetNextRun(destination) is T result && result.Start == destination)
				{
					yield return result;
				}
			}
			segmentOffset += segment.Length;
		}
	}

	/// <summary>
	/// Returns a list of arrays that use the enumName
	/// </summary>
	public static IEnumerable<ArrayRun> GetEnumArrays(this IDataModel model, string enumName)
	{
		foreach (ArrayRun array in model.Arrays)
		{
			foreach (ArrayRunElementSegment item in array.ElementContent)
			{
				if (item is ArrayRunEnumSegment enumSegment && !(enumSegment.EnumName != enumName))
				{
					yield return array;
					break;
				}
			}
		}
	}

	public static IEnumerable<int> FindPointer(this IDataModel model, int address)
	{
		byte low = (byte)address;
		byte mid = (byte)(address >> 8);
		byte high = (byte)(address >> 16);
		return model.Find(low, mid, high, 8);
	}

	public static IEnumerable<int> Find(this IDataModel model, params byte[] search)
	{
		for (int i = 0; i < model.Count - search.Length; i++)
		{
			for (int j = 0; j < search.Length && model[i + j] == search[j]; j++)
			{
				if (j == search.Length - 1)
				{
					yield return i;
				}
			}
		}
	}

	/// <summary>
	/// We can search faster if we're looking for thumb code, because we know the code will be 2-byte aligned.
	/// </summary>
	public static IEnumerable<int> ThumbFind(this IDataModel model, byte[] search)
	{
		for (int i = 0; i < model.Count - search.Length; i += 2)
		{
			for (int j = 0; j < search.Length && model[i + j] == search[j]; j++)
			{
				if (j == search.Length - 1)
				{
					yield return i;
				}
			}
		}
	}

	public static IEnumerable<int> Search(this IDataModel model, IList<ISearchByte> searchBytes)
	{
		for (int i = 0; i < model.Count - searchBytes.Count; i++)
		{
			for (int j = 0; j < searchBytes.Count && searchBytes[j].Match(model[i + j]); j++)
			{
				if (j == searchBytes.Count - 1)
				{
					yield return i;
				}
			}
		}
		searchBytes.Clear();
	}

	public static IEnumerable<(int start, int end)> FindListUsages(this IDataModel model, string searchstring)
	{
		searchstring = searchstring.ToLower();
		foreach (string listName in model.ListNames)
		{
			if (!model.TryGetList(listName, out ValidationList elementNames))
			{
				continue;
			}
			for (int i = 0; i < elementNames.Count; i++)
			{
				if (elementNames[i] == null || elementNames[i].ToLower() != searchstring)
				{
					continue;
				}
				foreach (ArrayRun table in model.Arrays)
				{
					foreach (ArrayRunElementSegment field in table.ElementContent)
					{
						ArrayRunEnumSegment enumSegment = field as ArrayRunEnumSegment;
						if (enumSegment == null || enumSegment.EnumName.ToLower() != listName)
						{
							continue;
						}
						int fieldOffset = table.ElementContent.Until((ArrayRunElementSegment seg) => seg == enumSegment).Sum((ArrayRunElementSegment seg) => seg.Length);
						for (int j = 0; j < table.ElementCount; j++)
						{
							int start = table.Start + j * table.ElementLength + fieldOffset;
							if (model.ReadMultiByteValue(start, enumSegment.Length) == i)
							{
								yield return (start: start, end: start + enumSegment.Length - 1);
							}
						}
					}
				}
			}
			elementNames = null;
		}
	}

	public static IReadOnlyList<string> GetOptions(this IDataModel model, string tableName)
	{
		return ModelCacheScope.GetCache(model).GetOptions(tableName);
	}

	public static IReadOnlyList<string> GetBitOptions(this IDataModel model, string tableName)
	{
		return ModelCacheScope.GetCache(model).GetBitOptions(tableName);
	}

	public static bool TryMatch(this IReadOnlyList<string> list, string text, out int value)
	{
		return ArrayRunEnumSegment.TryMatch(text, list, out value);
	}

	public static IEnumerable<ArrayRun> GetRelatedArrays(this IDataModel model, ArrayRun table)
	{
		yield return table;
		string basename = model.GetAnchorFromAddress(-1, table.Start);
		HashSet<string> nameOptions = new HashSet<string> { basename };
		if (!string.IsNullOrEmpty(table.LengthFromAnchor))
		{
			basename = table.LengthFromAnchor;
			nameOptions.Add(basename);
		}
		foreach (ArrayRun array in model.Arrays)
		{
			if (array != table)
			{
				string currentArrayName = model.GetAnchorFromAddress(-1, array.Start);
				List<string> options = new List<string> { currentArrayName };
				if (!string.IsNullOrEmpty(array.LengthFromAnchor))
				{
					options.Add(array.LengthFromAnchor);
				}
				if (options.Any(nameOptions.Contains))
				{
					yield return array;
				}
			}
		}
	}

	public static void InsertPointersToRun(this IDataModel model, ModelDelta token, IFormattedRun run)
	{
		foreach (int source in run.PointerSources)
		{
			if (model.GetNextRun(source).Start > source)
			{
				model.ObserveRunWritten(token, new PointerRun(source));
			}
		}
		if (!(run is ArrayRun { SupportsInnerPointers: not false } newArray))
		{
			return;
		}
		for (int i = 0; i < newArray.ElementCount; i++)
		{
			foreach (int source2 in newArray.PointerSourcesForInnerElements[i])
			{
				if (model.GetNextRun(source2).Start > source2)
				{
					model.ObserveRunWritten(token, new PointerRun(source2));
				}
			}
		}
	}

	public static void SetList(this IDataModel model, ModelDelta token, string name, params string[] items)
	{
		model.SetList(token, name, items, new Dictionary<int, string>(), null);
	}

	public static bool IsFreespace(this IDataModel model, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			if (model[start + i] != byte.MaxValue)
			{
				return false;
			}
		}
		return true;
	}

	public static byte[] Cut(this IDataModel model, ModelDelta token, int start, int length)
	{
		byte[] result = new byte[length];
		for (int i = 0; i < length; i++)
		{
			result[i] = model[start + i];
			token.ChangeData(model, start + i, byte.MaxValue);
		}
		return result;
	}

	public static void Paste(this IDataModel model, ModelDelta token, int start, byte[] data, int length)
	{
		token.ChangeData(model, start, data);
		for (int i = data.Length; i < length; i++)
		{
			token.ChangeData(model, start + i, 0);
		}
	}
}
