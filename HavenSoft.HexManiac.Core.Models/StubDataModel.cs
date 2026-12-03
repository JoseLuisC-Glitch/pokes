using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using HavenSoft.AutoImplement.Delegation;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Factory;

namespace HavenSoft.HexManiac.Core.Models;

public class StubDataModel : IDataModel, IReadOnlyList<byte>, IEnumerable<byte>, IEnumerable, IReadOnlyCollection<byte>, IEquatable<IDataModel>
{
	public delegate IEnumerable<T> AllDelegate_<T>() where T : IFormattedRun;

	public delegate bool TryGetUsefulHeaderDelegate_int_string(int address, out string header);

	public delegate bool TryGetListDelegate_string_ValidationList(string name, out ValidationList nameArray);

	public delegate bool IsAtEndOfArrayDelegate_int_Runs_ITableRun(int dataIndex, out ITableRun tableRun);

	public delegate T RelocateForExpansionDelegate_ModelDelta_T_int<T>(ModelDelta changeToken, T run, int minimumLength) where T : IFormattedRun;

	public delegate T RelocateForExpansionDelegate_ModelDelta_T_int_int<T>(ModelDelta changeToken, T run, int currentLength, int desiredLength) where T : IFormattedRun;

	public delegate bool TryGetUnmappedConstantDelegate_string_int(string name, out int value);

	private readonly Dictionary<Type[], object> AllDelegates_ = new Dictionary<Type[], object>(new EnumerableEqualityComparer<Type>());

	private readonly Dictionary<Type[], object> RelocateForExpansionDelegates_ModelDelta_T_int = new Dictionary<Type[], object>(new EnumerableEqualityComparer<Type>());

	private readonly Dictionary<Type[], object> RelocateForExpansionDelegates_ModelDelta_T_int_int = new Dictionary<Type[], object>(new EnumerableEqualityComparer<Type>());

	public PropertyImplementation<Task> InitializationWorkload = new PropertyImplementation<Task>();

	public PropertyImplementation<byte[]> RawData = new PropertyImplementation<byte[]>();

	public PropertyImplementation<ModelCacheScope> CurrentCacheScope = new PropertyImplementation<ModelCacheScope>();

	public PropertyImplementation<int> ChangeCount = new PropertyImplementation<int>(0);

	public PropertyImplementation<int> FreeSpaceStart = new PropertyImplementation<int>(0);

	public PropertyImplementation<int> FreeSpaceBuffer = new PropertyImplementation<int>(0);

	public PropertyImplementation<int> NextExportID = new PropertyImplementation<int>(0);

	public PropertyImplementation<IFormatRunFactory> FormatRunFactory = new PropertyImplementation<IFormatRunFactory>();

	public PropertyImplementation<ITextConverter> TextConverter = new PropertyImplementation<ITextConverter>();

	public Func<int, byte> get_Item = (int index) => 0;

	public Action<int, byte> set_Item = (int index, byte value) =>
	{
	};

	public PropertyImplementation<IReadOnlyList<string>> ListNames = new PropertyImplementation<IReadOnlyList<string>>();

	public PropertyImplementation<IReadOnlyList<ArrayRun>> Arrays = new PropertyImplementation<IReadOnlyList<ArrayRun>>();

	public PropertyImplementation<IReadOnlyList<IStreamRun>> Streams = new PropertyImplementation<IReadOnlyList<IStreamRun>>();

	public PropertyImplementation<IReadOnlyList<string>> Anchors = new PropertyImplementation<IReadOnlyList<string>>();

	public PropertyImplementation<IReadOnlyList<GotoShortcutModel>> GotoShortcuts = new PropertyImplementation<IReadOnlyList<GotoShortcutModel>>();

	public PropertyImplementation<int> Count = new PropertyImplementation<int>(0);

	public Func<IScriptStartRun, IDictionary<int, int>, int> GetScriptLength;

	public Action<int, GotoShortcutModel> UpdateGotoShortcut;

	public Func<int, bool> HasChanged { get; set; }

	public Action ResetChanges { get; set; }

	public int ReferenceCount { get; set; }

	public bool SpartanMode { get; set; }

	public Func<int, IFormattedRun> GetNextRun { get; set; }

	public Func<int, IFormattedRun> GetNextAnchor { get; set; }

	public TryGetUsefulHeaderDelegate_int_string TryGetUsefulHeader_int_string { get; set; }

	public TryGetListDelegate_string_ValidationList TryGetList_string_ValidationList { get; set; }

	public Func<IReadOnlyList<IScriptLine>, IReadOnlyList<IScriptLine>> GetScriptLines { get; set; }

	public IsAtEndOfArrayDelegate_int_Runs_ITableRun IsAtEndOfArray_int_Runs_ITableRun { get; set; }

	public Action<ModelDelta, IFormattedRun> ObserveRunWritten { get; set; }

	public Action<ModelDelta, string, IFormattedRun> ObserveAnchorWritten { get; set; }

	public Action<IReadOnlyDictionary<int, IFormattedRun>, IReadOnlyDictionary<int, IFormattedRun>, IReadOnlyDictionary<int, string>, IReadOnlyDictionary<int, string>, IReadOnlyDictionary<int, string>, IReadOnlyDictionary<int, string>, IReadOnlyDictionary<int, string>, IReadOnlyDictionary<int, string>, IReadOnlyDictionary<int, int>, IReadOnlyDictionary<int, int>, IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, ValidationList>, IReadOnlyDictionary<string, ValidationList>> MassUpdateFromDelta { get; set; }

	public Func<int, int, int> FindFreeSpace { get; set; }

	public Action<ModelDelta, int, int> ClearAnchor { get; set; }

	public Action<ModelDelta, int, int> ClearFormat { get; set; }

	public Action<ModelDelta, int, int> ClearData { get; set; }

	public Action<ModelDelta, int, int> ClearFormatAndData { get; set; }

	public Action<ModelDelta, string, IEnumerable<string>, IReadOnlyDictionary<int, string>, string> SetList { get; set; }

	public Action<ModelDelta, int, int> ClearPointer { get; set; }

	public Func<Func<ModelDelta>, int, int, bool, string> Copy { get; set; }

	public Action<byte[], StoredMetadata> Load { get; set; }

	public Action<ModelDelta, int> ExpandData { get; set; }

	public Action<ModelDelta, int> ContractData { get; set; }

	public Func<ModelDelta, bool, int[], SortedSpan<int>> SearchForPointersToAnchor { get; set; }

	public Func<ModelDelta, int, int, bool> WritePointer { get; set; }

	public Func<ModelDelta, int, int, bool> WriteValue { get; set; }

	public Func<int, int> ReadPointer { get; set; }

	public Func<int, int> ReadValue { get; set; }

	public Func<string, SortedSpan<int>> GetUnmappedSourcesToAnchor { get; set; }

	public Action<ModelDelta, string, int> SetUnmappedConstant { get; set; }

	public TryGetUnmappedConstantDelegate_string_int TryGetUnmappedConstant_string_int { get; set; }

	public Func<ModelDelta, int, string, int> GetAddressFromAnchor { get; set; }

	public Func<int, int, string> GetAnchorFromAddress { get; set; }

	public Func<string, int, IEnumerable<string>> GetAutoCompleteAnchorNameOptions { get; set; }

	public Func<GameReferenceTables, IMetadataInfo, StoredMetadata> ExportMetadata { get; set; }

	public Action<ModelDelta, ArrayRunElementSegment, IReadOnlyList<ArrayRunElementSegment>, int, int, int, bool> UpdateArrayPointer { get; set; }

	public Func<Func<ModelDelta>, IReadOnlyList<int>, int> ConsiderResultsAsTextRuns { get; set; }

	public Func<string, IEnumerable<string>> GetAutoCompleteByteNameOptions { get; set; }

	public Func<string, IReadOnlyList<int>> GetMatchedWords { get; set; }

	public Func<string, IReadOnlyList<TableGroup>> GetTableGroups { get; set; }

	public Action<ModelDelta, string, IReadOnlyList<string>, string> AppendTableGroup { get; set; }

	Task IDataModel.InitializationWorkload => InitializationWorkload.get();

	byte[] IDataModel.RawData => RawData.get();

	ModelCacheScope IDataModel.CurrentCacheScope => CurrentCacheScope.get();

	int IDataModel.ChangeCount => ChangeCount.get();

	int IDataModel.FreeSpaceStart
	{
		get
		{
			return FreeSpaceStart.get();
		}
		set
		{
			FreeSpaceStart.set(value);
		}
	}

	int IDataModel.FreeSpaceBuffer
	{
		get
		{
			return FreeSpaceBuffer.get();
		}
		set
		{
			FreeSpaceBuffer.set(value);
		}
	}

	int IDataModel.NextExportID
	{
		get
		{
			return NextExportID.get();
		}
		set
		{
			NextExportID.set(value);
		}
	}

	IFormatRunFactory IDataModel.FormatRunFactory => FormatRunFactory.get();

	ITextConverter IDataModel.TextConverter => TextConverter.get();

	byte IDataModel.this[int index]
	{
		get
		{
			return get_Item(index);
		}
		set
		{
			set_Item(index, value);
		}
	}

	IReadOnlyList<string> IDataModel.ListNames => ListNames.get();

	IReadOnlyList<ArrayRun> IDataModel.Arrays => Arrays.get();

	IReadOnlyList<IStreamRun> IDataModel.Streams => Streams.get();

	IReadOnlyList<string> IDataModel.Anchors => Anchors.get();

	IReadOnlyList<GotoShortcutModel> IDataModel.GotoShortcuts => GotoShortcuts.get();

	byte IReadOnlyList<byte>.this[int index] => get_Item(index);

	int IReadOnlyCollection<byte>.Count => Count.get();

	public Func<IEnumerator<byte>> GetEnumerator { get; set; }

	public new Func<IDataModel, bool> Equals { get; set; }

	public event EventHandler<string> LogMessage;

	bool IDataModel.HasChanged(int index)
	{
		if (HasChanged != null)
		{
			return HasChanged(index);
		}
		return false;
	}

	void IDataModel.ResetChanges()
	{
		if (ResetChanges != null)
		{
			ResetChanges();
		}
	}

	public void ImplementAll<T>(AllDelegate_<T> implementation) where T : IFormattedRun
	{
		Type[] key = new Type[1] { typeof(T) };
		AllDelegates_[key] = implementation;
	}

	public IEnumerable<T> All<T>() where T : IFormattedRun
	{
		Type[] key = new Type[1] { typeof(T) };
		if (AllDelegates_.TryGetValue(key, out object implementation))
		{
			return ((AllDelegate_<T>)implementation)();
		}
		return null;
	}

	IFormattedRun IDataModel.GetNextRun(int dataIndex)
	{
		if (GetNextRun != null)
		{
			return GetNextRun(dataIndex);
		}
		return null;
	}

	IFormattedRun IDataModel.GetNextAnchor(int dataIndex)
	{
		if (GetNextAnchor != null)
		{
			return GetNextAnchor(dataIndex);
		}
		return null;
	}

	bool IDataModel.TryGetUsefulHeader(int address, out string header)
	{
		header = null;
		if (TryGetUsefulHeader_int_string != null)
		{
			return TryGetUsefulHeader_int_string(address, out header);
		}
		return false;
	}

	bool IDataModel.TryGetList(string name, out ValidationList nameArray)
	{
		nameArray = null;
		if (TryGetList_string_ValidationList != null)
		{
			return TryGetList_string_ValidationList(name, out nameArray);
		}
		return false;
	}

	IReadOnlyList<IScriptLine> IDataModel.GetScriptLines(IReadOnlyList<IScriptLine> sharedLines)
	{
		if (GetScriptLines != null)
		{
			return GetScriptLines(sharedLines);
		}
		return sharedLines;
	}

	bool IDataModel.IsAtEndOfArray(int dataIndex, out ITableRun tableRun)
	{
		tableRun = null;
		if (IsAtEndOfArray_int_Runs_ITableRun != null)
		{
			return IsAtEndOfArray_int_Runs_ITableRun(dataIndex, out tableRun);
		}
		return false;
	}

	void IDataModel.ObserveRunWritten(ModelDelta changeToken, IFormattedRun run)
	{
		if (ObserveRunWritten != null)
		{
			ObserveRunWritten(changeToken, run);
		}
	}

	void IDataModel.ObserveAnchorWritten(ModelDelta changeToken, string anchorName, IFormattedRun run)
	{
		if (ObserveAnchorWritten != null)
		{
			ObserveAnchorWritten(changeToken, anchorName, run);
		}
	}

	void IDataModel.MassUpdateFromDelta(IReadOnlyDictionary<int, IFormattedRun> runsToRemove, IReadOnlyDictionary<int, IFormattedRun> runsToAdd, IReadOnlyDictionary<int, string> namesToRemove, IReadOnlyDictionary<int, string> namesToAdd, IReadOnlyDictionary<int, string> unmappedPointersToRemove, IReadOnlyDictionary<int, string> unmappedPointersToAdd, IReadOnlyDictionary<int, string> matchedWordsToRemove, IReadOnlyDictionary<int, string> matchedWordsToAdd, IReadOnlyDictionary<int, int> offsetPointersToRemove, IReadOnlyDictionary<int, int> offsetPointersToAdd, IReadOnlyDictionary<string, int> unmappedConstantsToRemove, IReadOnlyDictionary<string, int> unmappedConstantsToAdd, IReadOnlyDictionary<string, ValidationList> listsToRemove, IReadOnlyDictionary<string, ValidationList> listsToAdd)
	{
		if (MassUpdateFromDelta != null)
		{
			MassUpdateFromDelta(runsToRemove, runsToAdd, namesToRemove, namesToAdd, unmappedPointersToRemove, unmappedPointersToAdd, matchedWordsToRemove, matchedWordsToAdd, offsetPointersToRemove, offsetPointersToAdd, unmappedConstantsToRemove, unmappedConstantsToAdd, listsToRemove, listsToAdd);
		}
	}

	public void ImplementRelocateForExpansion<T>(RelocateForExpansionDelegate_ModelDelta_T_int<T> implementation) where T : IFormattedRun
	{
		Type[] key = new Type[1] { typeof(T) };
		RelocateForExpansionDelegates_ModelDelta_T_int[key] = implementation;
	}

	public void ImplementRelocateForExpansion<T>(RelocateForExpansionDelegate_ModelDelta_T_int_int<T> implementation) where T : IFormattedRun
	{
		Type[] key = new Type[1] { typeof(T) };
		RelocateForExpansionDelegates_ModelDelta_T_int_int[key] = implementation;
	}

	public T RelocateForExpansion<T>(ModelDelta changeToken, T run, int minimumLength) where T : IFormattedRun
	{
		Type[] key = new Type[1] { typeof(T) };
		if (RelocateForExpansionDelegates_ModelDelta_T_int.TryGetValue(key, out object implementation))
		{
			return ((RelocateForExpansionDelegate_ModelDelta_T_int<T>)implementation)(changeToken, run, minimumLength);
		}
		return default;
	}

	public T RelocateForExpansion<T>(ModelDelta changeToken, T run, int currentLength, int desiredLength) where T : IFormattedRun
	{
		Type[] key = new Type[1] { typeof(T) };
		if (RelocateForExpansionDelegates_ModelDelta_T_int_int.TryGetValue(key, out object implementation))
		{
			return ((RelocateForExpansionDelegate_ModelDelta_T_int_int<T>)implementation)(changeToken, run, currentLength, desiredLength);
		}
		return default;
	}

	int IDataModel.FindFreeSpace(int start, int length)
	{
		if (FindFreeSpace != null)
		{
			return FindFreeSpace(start, length);
		}
		return 0;
	}

	void IDataModel.ClearAnchor(ModelDelta changeToken, int start, int length)
	{
		if (ClearAnchor != null)
		{
			ClearAnchor(changeToken, start, length);
		}
	}

	void IDataModel.ClearFormat(ModelDelta changeToken, int start, int length)
	{
		if (ClearFormat != null)
		{
			ClearFormat(changeToken, start, length);
		}
	}

	void IDataModel.ClearData(ModelDelta changeToken, int start, int length)
	{
		if (ClearData != null)
		{
			ClearData(changeToken, start, length);
		}
	}

	void IDataModel.ClearFormatAndData(ModelDelta changeToken, int start, int length)
	{
		if (ClearFormatAndData != null)
		{
			ClearFormatAndData(changeToken, start, length);
		}
	}

	void IDataModel.SetList(ModelDelta changeToken, string name, IEnumerable<string> list, IReadOnlyDictionary<int, string> comments, string hash)
	{
		SetList?.Invoke(changeToken, name, list, comments, hash);
	}

	void IDataModel.ClearPointer(ModelDelta currentChange, int source, int destination)
	{
		if (ClearPointer != null)
		{
			ClearPointer(currentChange, source, destination);
		}
	}

	string IDataModel.Copy(Func<ModelDelta> changeToken, int start, int length, bool deep)
	{
		if (Copy != null)
		{
			return Copy(changeToken, start, length, deep);
		}
		return null;
	}

	void IDataModel.Load(byte[] newData, StoredMetadata metadata)
	{
		if (Load != null)
		{
			Load(newData, metadata);
		}
	}

	void IDataModel.ExpandData(ModelDelta changeToken, int minimumLength)
	{
		if (ExpandData != null)
		{
			ExpandData(changeToken, minimumLength);
		}
	}

	void IDataModel.ContractData(ModelDelta changeToken, int maximumLength)
	{
		if (ContractData != null)
		{
			ContractData(changeToken, maximumLength);
		}
	}

	SortedSpan<int> IDataModel.SearchForPointersToAnchor(ModelDelta changeToken, bool ignoreNoInfoPointers, int[] addresses)
	{
		if (SearchForPointersToAnchor != null)
		{
			return SearchForPointersToAnchor(changeToken, ignoreNoInfoPointers, addresses);
		}
		return null;
	}

	bool IDataModel.WritePointer(ModelDelta changeToken, int address, int pointerDestination)
	{
		if (WritePointer != null)
		{
			return WritePointer(changeToken, address, pointerDestination);
		}
		return false;
	}

	bool IDataModel.WriteValue(ModelDelta changeToken, int address, int value)
	{
		if (WriteValue != null)
		{
			return WriteValue(changeToken, address, value);
		}
		return false;
	}

	int IDataModel.ReadPointer(int address)
	{
		if (ReadPointer != null)
		{
			return ReadPointer(address);
		}
		return 0;
	}

	int IDataModel.ReadValue(int address)
	{
		if (ReadValue != null)
		{
			return ReadValue(address);
		}
		return 0;
	}

	SortedSpan<int> IDataModel.GetUnmappedSourcesToAnchor(string anchor)
	{
		if (GetUnmappedSourcesToAnchor != null)
		{
			return GetUnmappedSourcesToAnchor(anchor);
		}
		return null;
	}

	void IDataModel.SetUnmappedConstant(ModelDelta changeToken, string name, int value)
	{
		if (SetUnmappedConstant != null)
		{
			SetUnmappedConstant(changeToken, name, value);
		}
	}

	bool IDataModel.TryGetUnmappedConstant(string name, out int value)
	{
		value = 0;
		if (TryGetUnmappedConstant_string_int != null)
		{
			return TryGetUnmappedConstant_string_int(name, out value);
		}
		return false;
	}

	int IDataModel.GetAddressFromAnchor(ModelDelta changeToken, int requestSource, string anchor)
	{
		if (GetAddressFromAnchor != null)
		{
			return GetAddressFromAnchor(changeToken, requestSource, anchor);
		}
		return 0;
	}

	string IDataModel.GetAnchorFromAddress(int requestSource, int destination)
	{
		if (GetAnchorFromAddress != null)
		{
			return GetAnchorFromAddress(requestSource, destination);
		}
		return null;
	}

	IEnumerable<string> IDataModel.GetAutoCompleteAnchorNameOptions(string partial, int maxResults)
	{
		if (GetAutoCompleteAnchorNameOptions != null)
		{
			return GetAutoCompleteAnchorNameOptions(partial, maxResults);
		}
		return null;
	}

	StoredMetadata IDataModel.ExportMetadata(GameReferenceTables references, IMetadataInfo metadataInfo)
	{
		if (ExportMetadata != null)
		{
			return ExportMetadata(references, metadataInfo);
		}
		return null;
	}

	void IDataModel.UpdateArrayPointer(ModelDelta changeToken, ArrayRunElementSegment segment, IReadOnlyList<ArrayRunElementSegment> segments, int parentIndex, int address, int destination, bool writeDestinationFormat)
	{
		if (UpdateArrayPointer != null)
		{
			UpdateArrayPointer(changeToken, segment, segments, parentIndex, address, destination, writeDestinationFormat);
		}
	}

	int IDataModel.ConsiderResultsAsTextRuns(Func<ModelDelta> futureChange, IReadOnlyList<int> startLocations)
	{
		if (ConsiderResultsAsTextRuns != null)
		{
			return ConsiderResultsAsTextRuns(futureChange, startLocations);
		}
		return 0;
	}

	IEnumerable<string> IDataModel.GetAutoCompleteByteNameOptions(string text)
	{
		if (GetAutoCompleteByteNameOptions != null)
		{
			return GetAutoCompleteByteNameOptions(text);
		}
		return null;
	}

	IReadOnlyList<int> IDataModel.GetMatchedWords(string name)
	{
		if (GetMatchedWords != null)
		{
			return GetMatchedWords(name);
		}
		return null;
	}

	IReadOnlyList<TableGroup> IDataModel.GetTableGroups(string tableName)
	{
		if (GetTableGroups != null)
		{
			return GetTableGroups(tableName);
		}
		return null;
	}

	void IDataModel.AppendTableGroup(ModelDelta token, string groupName, IReadOnlyList<string> tableNames, string hash)
	{
		if (AppendTableGroup != null)
		{
			AppendTableGroup(token, groupName, tableNames, hash);
		}
	}

	public void ClearCacheScope()
	{
		CurrentCacheScope.value = null;
	}

	IEnumerator<byte> IEnumerable<byte>.GetEnumerator()
	{
		if (GetEnumerator != null)
		{
			return GetEnumerator();
		}
		return null;
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		if (GetEnumerator != null)
		{
			return GetEnumerator();
		}
		return null;
	}

	bool IEquatable<IDataModel>.Equals(IDataModel other)
	{
		if (Equals != null)
		{
			return Equals(other);
		}
		return false;
	}

	int IDataModel.GetScriptLength(IScriptStartRun run, IDictionary<int, int> destinationLengths)
	{
		return GetScriptLength?.Invoke(run, destinationLengths) ?? 0;
	}

	void IDataModel.UpdateGotoShortcut(int index, GotoShortcutModel shortcut)
	{
		UpdateGotoShortcut?.Invoke(index, shortcut);
	}
}
