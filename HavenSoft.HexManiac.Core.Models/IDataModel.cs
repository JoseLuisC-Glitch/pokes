using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Factory;

namespace HavenSoft.HexManiac.Core.Models;

public interface IDataModel : IReadOnlyList<byte>, IEnumerable<byte>, IEnumerable, IReadOnlyCollection<byte>, IEquatable<IDataModel>
{
	/// <summary>
	/// Represents any background work being done by the model during startup or after calling Load()
	/// </summary>
	Task InitializationWorkload { get; }

	byte[] RawData { get; }

	ModelCacheScope CurrentCacheScope { get; }

	int ReferenceCount { get; set; }

	bool SpartanMode { get; set; }

	int ChangeCount { get; }

	/// <summary>
	/// Used during repointing
	/// </summary>
	int FreeSpaceStart { get; set; }

	int FreeSpaceBuffer { get; set; }

	/// <summary>
	/// Used when exporting to the backup folder
	/// </summary>
	int NextExportID { get; set; }

	IFormatRunFactory FormatRunFactory { get; }

	ITextConverter TextConverter { get; }

	new byte this[int index] { get; set; }

	IReadOnlyList<string> ListNames { get; }

	IReadOnlyList<ArrayRun> Arrays { get; }

	IReadOnlyList<IStreamRun> Streams { get; }

	IReadOnlyList<string> Anchors { get; }

	IReadOnlyList<GotoShortcutModel> GotoShortcuts { get; }

	event EventHandler<string>? LogMessage;

	bool HasChanged(int index);

	void ResetChanges();

	IEnumerable<T> All<T>() where T : IFormattedRun;

	/// <summary>
	/// If dataIndex is in the middle of a run, returns that run.
	/// If dataIndex is between runs, returns the next available run.
	/// If dataIndex is before the first run, return the first run.
	/// If dataIndex is after the last run, return a run that starts at int.MaxValue.
	/// </summary>
	IFormattedRun GetNextRun(int dataIndex);

	/// <summary>
	/// If dataIndex is exactly at the start of an anchor, return that run.
	/// If dataIndex is between two anchors, return the next anchor.
	/// If dataIndex is after the last anchor, return an anchor at int.MaxValue.
	/// </summary>
	IFormattedRun GetNextAnchor(int dataIndex);

	bool TryGetUsefulHeader(int address, out string header);

	bool TryGetList(string name, out ValidationList nameArray);

	IReadOnlyList<IScriptLine> GetScriptLines(IReadOnlyList<IScriptLine> sharedLines);

	bool IsAtEndOfArray(int dataIndex, out ITableRun tableRun);

	void ObserveRunWritten(ModelDelta changeToken, IFormattedRun run);

	void ObserveAnchorWritten(ModelDelta changeToken, string anchorName, IFormattedRun run);

	void MassUpdateFromDelta(IReadOnlyDictionary<int, IFormattedRun> runsToRemove, IReadOnlyDictionary<int, IFormattedRun> runsToAdd, IReadOnlyDictionary<int, string> namesToRemove, IReadOnlyDictionary<int, string> namesToAdd, IReadOnlyDictionary<int, string> unmappedPointersToRemove, IReadOnlyDictionary<int, string> unmappedPointersToAdd, IReadOnlyDictionary<int, string> matchedWordsToRemove, IReadOnlyDictionary<int, string> matchedWordsToAdd, IReadOnlyDictionary<int, int> offsetPointersToRemove, IReadOnlyDictionary<int, int> offsetPointersToAdd, IReadOnlyDictionary<string, int> unmappedConstantsToRemove, IReadOnlyDictionary<string, int> unmappedConstantsToAdd, IReadOnlyDictionary<string, ValidationList> listsToRemove, IReadOnlyDictionary<string, ValidationList> listsToAdd);

	T RelocateForExpansion<T>(ModelDelta changeToken, T run, int minimumLength) where T : IFormattedRun;

	T RelocateForExpansion<T>(ModelDelta token, T run, int currentLength, int desiredLength) where T : IFormattedRun;

	int FindFreeSpace(int start, int length);

	void ClearAnchor(ModelDelta changeToken, int start, int length);

	void ClearFormat(ModelDelta changeToken, int start, int length);

	void ClearData(ModelDelta changeToken, int start, int length);

	void ClearFormatAndData(ModelDelta changeToken, int start, int length);

	void ClearCacheScope();

	void SetList(ModelDelta changeToken, string name, IEnumerable<string> list, IReadOnlyDictionary<int, string> comments, string hash);

	void UpdateGotoShortcut(int index, GotoShortcutModel shortcut);

	void ClearPointer(ModelDelta currentChange, int source, int destination);

	string Copy(Func<ModelDelta> changeToken, int start, int length, bool deep = false);

	void Load(byte[] newData, StoredMetadata metadata);

	void ExpandData(ModelDelta changeToken, int minimumLength);

	void ContractData(ModelDelta changeToken, int maximumLength);

	SortedSpan<int> SearchForPointersToAnchor(ModelDelta changeToken, bool ignoreNoInfoPointers, params int[] addresses);

	bool WritePointer(ModelDelta changeToken, int address, int pointerDestination);

	bool WriteValue(ModelDelta changeToken, int address, int value);

	int ReadPointer(int address);

	int ReadValue(int address);

	int GetScriptLength(IScriptStartRun run, IDictionary<int, int> destinationLengths);

	SortedSpan<int> GetUnmappedSourcesToAnchor(string anchor);

	void SetUnmappedConstant(ModelDelta changeToken, string name, int value);

	bool TryGetUnmappedConstant(string name, out int value);

	int GetAddressFromAnchor(ModelDelta changeToken, int requestSource, string anchor);

	string GetAnchorFromAddress(int requestSource, int destination);

	IEnumerable<string> GetAutoCompleteAnchorNameOptions(string partial, int maxResults = 30);

	StoredMetadata ExportMetadata(GameReferenceTables references, IMetadataInfo metadataInfo);

	void UpdateArrayPointer(ModelDelta changeToken, ArrayRunElementSegment segment, IReadOnlyList<ArrayRunElementSegment> segments, int parentIndex, int address, int destination, bool writeDestinationFormat = true);

	int ConsiderResultsAsTextRuns(Func<ModelDelta> futureChange, IReadOnlyList<int> startLocations);

	IEnumerable<string> GetAutoCompleteByteNameOptions(string text);

	IReadOnlyList<int> GetMatchedWords(string name);

	IReadOnlyList<TableGroup> GetTableGroups(string tableName);

	void AppendTableGroup(ModelDelta token, string groupName, IReadOnlyList<string> tableNames, string hash);
}
