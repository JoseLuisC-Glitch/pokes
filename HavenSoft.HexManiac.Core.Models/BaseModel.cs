using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Runs.Factory;

namespace HavenSoft.HexManiac.Core.Models;

public abstract class BaseModel : IDataModel, IReadOnlyList<byte>, IEnumerable<byte>, IEnumerable, IReadOnlyCollection<byte>, IEquatable<IDataModel>
{
	public const int PointerOffset = 134217728;

	private readonly ISet<int> changes = new LimitSet<int>(5000);

	private ModelCacheScope currentCacheScope;

	private readonly List<GotoShortcutModel> gotoShortcuts = new List<GotoShortcutModel>();

	public Task InitializationWorkload { get; protected set; }

	public byte[] RawData { get; private set; }

	public ModelCacheScope CurrentCacheScope
	{
		get
		{
			ModelCacheScope instance = currentCacheScope;
			if (instance == null)
			{
				instance = (currentCacheScope = new ModelCacheScope(this));
			}
			return instance;
		}
	}

	public int ReferenceCount { get; set; }

	public int FreeSpaceStart { get; set; }

	public int FreeSpaceBuffer { get; set; } = 64;

	public int NextExportID { get; set; }

	public IFormatRunFactory FormatRunFactory { get; protected set; } = new FormatRunFactory(showFullIVByteRange: false);

	public ITextConverter TextConverter { get; private set; }

	public virtual IReadOnlyList<string> ListNames { get; } = new List<string>();

	public virtual IReadOnlyList<ArrayRun> Arrays { get; } = new List<ArrayRun>();

	public virtual IReadOnlyList<IStreamRun> Streams { get; } = new List<IStreamRun>();

	public virtual IReadOnlyList<string> Anchors { get; } = new List<string>();

	public IReadOnlyList<GotoShortcutModel> GotoShortcuts => gotoShortcuts;

	public virtual byte this[int index]
	{
		get
		{
			return RawData[index];
		}
		set
		{
			RawData[index] = value;
			ClearCacheScope();
			changes.Add(index);
			ModelEditStamp.Bump();
		}
	}

	public bool SpartanMode { get; set; }

	public int ChangeCount => changes.Count;

	byte IReadOnlyList<byte>.this[int index] => RawData[index];

	public int Count => RawData.Length;

	public event EventHandler<string>? LogMessage;

	protected void RaiseLogMessage(string message)
	{
		LogMessage?.Invoke(this, message);
	}

	public void ClearCacheScope()
	{
		currentCacheScope = null;
	}

	public BaseModel(byte[] data)
	{
		RawData = data;
		string code = data.GetGameCode();
		if (code.Length > 4)
		{
			code = code.Substring(0, 4);
		}
		TextConverter = new PCSConverter(code, this);
		InitializationWorkload = Task.CompletedTask;
	}

	public virtual IEnumerable<T> All<T>() where T : IFormattedRun
	{
		yield break;
	}

	public bool HasChanged(int index)
	{
		return changes.Contains(index);
	}

	public void ResetChanges()
	{
		changes.Clear();
	}

	public static IEnumerable<StoredMetadata> GetDefaultMetadatas(params string[] codes)
	{
		if (File.Exists("resources/default.toml"))
		{
			yield return new StoredMetadata(File.ReadAllLines("resources/default.toml"));
		}
		string[] files = Directory.GetFiles("resources", "default.*.toml");
		string[] array = files;
		foreach (string fileName in array)
		{
			foreach (string code in codes)
			{
				if (fileName.ToLower().Contains("." + code.ToLower() + "."))
				{
					yield return new StoredMetadata(File.ReadAllLines(fileName));
				}
			}
		}
	}

	public abstract void ClearAnchor(ModelDelta changeToken, int start, int length);

	public abstract void ClearFormat(ModelDelta changeToken, int start, int length);

	public virtual void ClearData(ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			changeToken.ChangeData(this, start + i, byte.MaxValue);
		}
	}

	public abstract void ClearFormatAndData(ModelDelta changeToken, int originalStart, int length);

	public virtual void SetList(ModelDelta changeToken, string name, IEnumerable<string> list, IReadOnlyDictionary<int, string> comments, string hash)
	{
		throw new NotImplementedException();
	}

	public abstract string Copy(Func<ModelDelta> changeToken, int start, int length, bool deep = false);

	public void ExpandData(ModelDelta changeToken, int minimumIndex)
	{
		if (Count <= minimumIndex)
		{
			byte[] newData = new byte[minimumIndex + 1];
			Array.Copy(RawData, newData, RawData.Length);
			for (int i = RawData.Length; i < newData.Length; i++)
			{
				newData[i] = byte.MaxValue;
			}
			changeToken.SetDataLength(this, newData.Length);
			RawData = newData;
		}
	}

	public void ContractData(ModelDelta changeToken, int maximumIndex)
	{
		if (Count > maximumIndex + 1)
		{
			byte[] newData = new byte[maximumIndex + 1];
			Array.Copy(RawData, newData, newData.Length);
			changeToken.SetDataLength(this, newData.Length);
			RawData = newData;
		}
	}

	public virtual IReadOnlyList<int> GetMatchedWords(string name)
	{
		return new int[0];
	}

	public virtual SortedSpan<int> GetUnmappedSourcesToAnchor(string anchor)
	{
		return SortedSpan<int>.None;
	}

	public virtual void SetUnmappedConstant(ModelDelta changeToken, string name, int value)
	{
	}

	public virtual bool TryGetUnmappedConstant(string name, out int value)
	{
		value = 0;
		return false;
	}

	public abstract int GetAddressFromAnchor(ModelDelta changeToken, int requestSource, string anchor);

	public abstract string GetAnchorFromAddress(int requestSource, int destination);

	public IEnumerator<byte> GetEnumerator()
	{
		return ((IEnumerable<byte>)RawData).GetEnumerator();
	}

	public abstract IFormattedRun GetNextRun(int dataIndex);

	public abstract IFormattedRun GetNextAnchor(int dataIndex);

	public virtual bool TryGetUsefulHeader(int address, out string header)
	{
		header = null;
		return false;
	}

	public virtual bool TryGetList(string name, out ValidationList list)
	{
		list = null;
		return false;
	}

	/// <summary>
	/// The event-script command reference to use for this ROM. By default this is the shared reference,
	/// but a ROM's metadata can put extra lines in front of it (see PokemonModel).
	/// </summary>
	public virtual IReadOnlyList<IScriptLine> GetScriptLines(IReadOnlyList<IScriptLine> sharedLines)
	{
		return sharedLines;
	}

	public abstract bool IsAtEndOfArray(int dataIndex, out ITableRun tableRun);

	public virtual void Load(byte[] newData, StoredMetadata metadata)
	{
		InitializationWorkload.Wait();
		RawData = newData;
		ClearCacheScope();
		ModelEditStamp.BumpRuns();
	}

	public abstract void ObserveAnchorWritten(ModelDelta changeToken, string anchorName, IFormattedRun run);

	public abstract void ObserveRunWritten(ModelDelta changeToken, IFormattedRun run);

	public abstract void MassUpdateFromDelta(IReadOnlyDictionary<int, IFormattedRun> runsToRemove, IReadOnlyDictionary<int, IFormattedRun> runsToAdd, IReadOnlyDictionary<int, string> namesToRemove, IReadOnlyDictionary<int, string> namesToAdd, IReadOnlyDictionary<int, string> unmappedPointersToRemove, IReadOnlyDictionary<int, string> unmappedPointersToAdd, IReadOnlyDictionary<int, string> matchedWordsToRemove, IReadOnlyDictionary<int, string> matchedWordsToAdd, IReadOnlyDictionary<int, int> offsetPointersToRemove, IReadOnlyDictionary<int, int> offsetPointersToAdd, IReadOnlyDictionary<string, int> unmappedConstantsToRemove, IReadOnlyDictionary<string, int> unmappedConstantsToAdd, IReadOnlyDictionary<string, ValidationList> listsToRemove, IReadOnlyDictionary<string, ValidationList> listsToAdd);

	public abstract T RelocateForExpansion<T>(ModelDelta changeToken, T run, int minimumLength) where T : IFormattedRun;

	public abstract T RelocateForExpansion<T>(ModelDelta token, T run, int currentLength, int desiredLength) where T : IFormattedRun;

	public abstract int FindFreeSpace(int start, int length);

	public abstract SortedSpan<int> SearchForPointersToAnchor(ModelDelta changeToken, bool ignoreNoInfoPointers, params int[] addresses);

	public abstract void UpdateArrayPointer(ModelDelta currentChange, ArrayRunElementSegment segment, IReadOnlyList<ArrayRunElementSegment> segments, int parentIndex, int index, int fullValue, bool writeDestinationFormat = true);

	public abstract void ClearPointer(ModelDelta currentChange, int source, int destination);

	public virtual int GetScriptLength(IScriptStartRun run, IDictionary<int, int> destinationLengths)
	{
		return 1;
	}

	public int ReadValue(int index)
	{
		return BitConverter.ToInt32(RawData, index);
	}

	public bool WriteValue(ModelDelta changeToken, int index, int word)
	{
		return (byte)(0u | (changeToken.ChangeData(this, index, (byte)word) ? 1u : 0u) | (changeToken.ChangeData(this, index + 1, (byte)(word >> 8)) ? 1u : 0u) | (changeToken.ChangeData(this, index + 2, (byte)(word >> 16)) ? 1u : 0u) | (changeToken.ChangeData(this, index + 3, (byte)(word >> 24)) ? 1u : 0u)) != 0;
	}

	public virtual int ReadPointer(int index)
	{
		return ReadValue(index) - 134217728;
	}

	public virtual bool WritePointer(ModelDelta changeToken, int address, int pointerDestination)
	{
		return WriteValue(changeToken, address, pointerDestination + 134217728);
	}

	/// <summary>
	/// Returns the number of new runs found.
	/// </summary>
	public virtual int ConsiderResultsAsTextRuns(Func<ModelDelta> futureChange, IReadOnlyList<int> startLocations)
	{
		return 0;
	}

	public virtual IEnumerable<string> GetAutoCompleteAnchorNameOptions(string partial, int maxResults = 30)
	{
		return new string[0];
	}

	public virtual IEnumerable<string> GetAutoCompleteByteNameOptions(string text)
	{
		return new string[0];
	}

	public virtual StoredMetadata ExportMetadata(GameReferenceTables references, IMetadataInfo metadataInfo)
	{
		return null;
	}

	public virtual IReadOnlyList<TableGroup> GetTableGroups(string tableName)
	{
		return null;
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return GetEnumerator();
	}

	public bool Equals(IDataModel other)
	{
		return other == this;
	}

	public virtual void AppendTableGroup(ModelDelta token, string groupName, IReadOnlyList<string> tableNames, string hash)
	{
	}

	public void UpdateGotoShortcut(int index, GotoShortcutModel model)
	{
		gotoShortcuts[index] = model;
	}

	public IList<DocLabel> GenerateDocumentationLabels(IReadOnlyList<IScriptLine> scriptLines)
	{
		List<DocLabel> docs = new List<DocLabel>();
		string page = "https://github.com/haven1433/HexManiacAdvance/blob/master/src/HexManiac.Core/Models/Code/scriptReference.md";
		int gameHash = this.GetShortGameCode();
		foreach (IScriptLine line in scriptLines)
		{
			if (line.MatchesGame(gameHash))
			{
				string command = line.LineCommand;
				docs.Add(new DocLabel("documentation.scripting.overworld.reference.commands." + command, page + "#" + command.Replace(".", string.Empty)));
			}
		}
		foreach (string option in new ModelCacheScope(this).GetOptions("specials"))
		{
			if (option != null && option.Length >= 2)
			{
				docs.Add(new DocLabel("documentation.scripting.overworld.reference.specials." + option, page + "#" + option));
			}
		}
		return docs;
	}
}
