using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Represents a single conceptual change in the loaded data, including
/// editing data, adding / removing formats / format names,
/// and tracking pointers that lead to a name that isn't in the ROM yet.
/// </summary>
public class ModelDelta : IChangeToken
{
	private readonly Dictionary<int, byte> oldData = new Dictionary<int, byte>();

	private readonly Dictionary<int, IFormattedRun> addedRuns = new Dictionary<int, IFormattedRun>();

	private readonly Dictionary<int, IFormattedRun> removedRuns = new Dictionary<int, IFormattedRun>();

	private readonly Dictionary<int, string> addedNames = new Dictionary<int, string>();

	private readonly Dictionary<int, string> removedNames = new Dictionary<int, string>();

	private readonly Dictionary<int, string> addedUnmappedPointers = new Dictionary<int, string>();

	private readonly Dictionary<int, string> removedUnmappedPointers = new Dictionary<int, string>();

	private readonly Dictionary<int, string> addedMatchedWords = new Dictionary<int, string>();

	private readonly Dictionary<int, string> removedMatchedWords = new Dictionary<int, string>();

	private readonly Dictionary<int, int> addedOffsetPointers = new Dictionary<int, int>();

	private readonly Dictionary<int, int> removedOffsetPointers = new Dictionary<int, int>();

	private readonly Dictionary<string, int> addedUnmappedConstants = new Dictionary<string, int>();

	private readonly Dictionary<string, int> removedUnmappedConstants = new Dictionary<string, int>();

	private readonly Dictionary<string, ValidationList> addedLists = new Dictionary<string, ValidationList>();

	private readonly Dictionary<string, ValidationList> removedLists = new Dictionary<string, ValidationList>();

	private int oldDataLength = -1;

	private int newDataLength = -1;

	public bool DoNotClearConstants { get; init; }

	public bool HasDataChange { get; protected set; }

	public bool HasAnyChange
	{
		get
		{
			if (!HasDataChange && !addedRuns.Any() && !removedRuns.Any() && !addedNames.Any() && !removedNames.Any() && !addedMatchedWords.Any() && !removedMatchedWords.Any() && !addedUnmappedPointers.Any() && !removedUnmappedPointers.Any() && !addedUnmappedConstants.Any() && !removedLists.Any() && !addedLists.Any())
			{
				return removedUnmappedConstants.Any();
			}
			return true;
		}
	}

	public int EarliestChange
	{
		get
		{
			if (oldData.Count > 0)
			{
				return oldData.Keys.Min();
			}
			if (addedNames.Count > 0)
			{
				return addedNames.Keys.Min();
			}
			List<IFormattedRun> filteredRuns = addedRuns.Values.Where((IFormattedRun added) => !(added is NoInfoRun)).ToList();
			if (filteredRuns.Any())
			{
				return filteredRuns.Min((IFormattedRun added) => added.Start);
			}
			if (addedUnmappedPointers.Count > 0)
			{
				return addedUnmappedPointers.Keys.Min();
			}
			if (removedNames.Count > 0)
			{
				return removedNames.Keys.Min();
			}
			filteredRuns = removedRuns.Values.Where((IFormattedRun removed) => !(removed is NoInfoRun)).ToList();
			if (filteredRuns.Any())
			{
				return filteredRuns.Min((IFormattedRun removed) => removed.Start);
			}
			if (removedUnmappedPointers.Count > 0)
			{
				return removedUnmappedPointers.Keys.Min();
			}
			return -1;
		}
	}

	public event EventHandler OnNewChange;

	protected void NotifyOnNewChange()
	{
		OnNewChange?.Invoke(this, EventArgs.Empty);
	}

	public virtual bool ChangeData(IDataModel model, int index, byte data)
	{
		if (model.Count > index && model[index] == data)
		{
			return false;
		}
		if (!oldData.ContainsKey(index))
		{
			if (model.Count <= index)
			{
				model.ExpandData(this, index);
			}
			oldData[index] = model[index];
		}
		bool result = model[index] != data;
		model[index] = data;
		if (!HasDataChange)
		{
			HasDataChange = true;
			EventHandler eventHandler = OnNewChange;
			if (eventHandler == null)
			{
				return result;
			}
			eventHandler(this, EventArgs.Empty);
		}
		return result;
	}

	public bool ChangeData(IDataModel model, int index, IReadOnlyList<byte> array)
	{
		bool anyChanges = false;
		for (int i = 0; i < array.Count; i++)
		{
			anyChanges |= ChangeData(model, index + i, array[i]);
		}
		return anyChanges;
	}

	public bool SetDataLength(IDataModel model, int length)
	{
		ModelEditStamp.Bump();
		if (oldDataLength == -1)
		{
			oldDataLength = model.RawData.Length;
		}
		newDataLength = length;
		if (!HasAnyChange)
		{
			HasDataChange |= oldDataLength != newDataLength;
			if (HasDataChange)
			{
				OnNewChange?.Invoke(this, EventArgs.Empty);
			}
		}
		return true;
	}

	public void ChangeList(string name, ValidationList oldValues, ValidationList newValues)
	{
		using (CaptureNonDataChange())
		{
			if (!removedLists.ContainsKey(name))
			{
				removedLists.Add(name, oldValues);
			}
			addedLists[name] = newValues;
		}
	}

	public void AddRun(IFormattedRun run)
	{
		ModelEditStamp.BumpRuns();
		using (CaptureNonDataChange())
		{
			addedRuns[run.Start] = run;
		}
	}

	public void RemoveRun(IFormattedRun run)
	{
		ModelEditStamp.BumpRuns();
		using (CaptureNonDataChange())
		{
			if (addedRuns.ContainsKey(run.Start))
			{
				addedRuns.Remove(run.Start);
			}
			else if (!removedRuns.ContainsKey(run.Start))
			{
				removedRuns[run.Start] = run;
			}
		}
	}

	public void AddName(int index, string name)
	{
		using (CaptureNonDataChange())
		{
			addedNames[index] = name;
		}
	}

	public void RemoveName(int index, string name)
	{
		using (CaptureNonDataChange())
		{
			if (addedNames.ContainsKey(index))
			{
				addedNames.Remove(index);
			}
			else if (!removedNames.ContainsKey(index))
			{
				removedNames[index] = name;
			}
		}
	}

	public void AddUnmappedPointer(int index, string name)
	{
		using (CaptureNonDataChange())
		{
			addedUnmappedPointers[index] = name;
		}
	}

	public void RemoveUnmappedPointer(int index, string name)
	{
		using (CaptureNonDataChange())
		{
			if (addedUnmappedPointers.ContainsKey(index))
			{
				addedUnmappedPointers.Remove(index);
			}
			else if (!removedUnmappedPointers.ContainsKey(index))
			{
				removedUnmappedPointers[index] = name;
			}
		}
	}

	public ModelDelta Revert(IDataModel model)
	{
		ModelEditStamp.BumpRuns();
		ModelDelta reverse = new ModelDelta
		{
			HasDataChange = HasDataChange
		};
		foreach (KeyValuePair<int, byte> kvp in oldData)
		{
			int key = kvp.Key;
			byte value = kvp.Value;
			int index = key;
			byte data = value;
			reverse.oldData[index] = ((model.Count > index) ? model[index] : byte.MaxValue);
			if (model.Count > index)
			{
				model[index] = data;
			}
		}
		foreach (KeyValuePair<int, IFormattedRun> kvp2 in addedRuns)
		{
			reverse.removedRuns[kvp2.Key] = kvp2.Value;
		}
		foreach (KeyValuePair<int, IFormattedRun> kvp3 in removedRuns)
		{
			reverse.addedRuns[kvp3.Key] = kvp3.Value;
		}
		foreach (KeyValuePair<int, string> kvp4 in addedNames)
		{
			reverse.removedNames[kvp4.Key] = kvp4.Value;
		}
		foreach (KeyValuePair<int, string> kvp5 in removedNames)
		{
			reverse.addedNames[kvp5.Key] = kvp5.Value;
		}
		foreach (KeyValuePair<string, ValidationList> kvp6 in addedLists)
		{
			reverse.removedLists[kvp6.Key] = kvp6.Value;
		}
		foreach (KeyValuePair<string, ValidationList> kvp7 in removedLists)
		{
			reverse.addedLists[kvp7.Key] = kvp7.Value;
		}
		foreach (KeyValuePair<int, string> kvp8 in addedMatchedWords)
		{
			reverse.removedMatchedWords[kvp8.Key] = kvp8.Value;
		}
		foreach (KeyValuePair<int, string> kvp9 in removedMatchedWords)
		{
			reverse.addedMatchedWords[kvp9.Key] = kvp9.Value;
		}
		foreach (KeyValuePair<int, int> kvp10 in addedOffsetPointers)
		{
			reverse.removedOffsetPointers[kvp10.Key] = kvp10.Value;
		}
		foreach (KeyValuePair<int, int> kvp11 in removedOffsetPointers)
		{
			reverse.addedOffsetPointers[kvp11.Key] = kvp11.Value;
		}
		foreach (KeyValuePair<int, string> kvp12 in addedUnmappedPointers)
		{
			reverse.removedUnmappedPointers[kvp12.Key] = kvp12.Value;
		}
		foreach (KeyValuePair<int, string> kvp13 in removedUnmappedPointers)
		{
			reverse.addedUnmappedPointers[kvp13.Key] = kvp13.Value;
		}
		foreach (KeyValuePair<string, int> kvp14 in addedUnmappedConstants)
		{
			reverse.removedUnmappedConstants[kvp14.Key] = kvp14.Value;
		}
		foreach (KeyValuePair<string, int> kvp15 in removedUnmappedConstants)
		{
			reverse.addedUnmappedConstants[kvp15.Key] = kvp15.Value;
		}
		if (oldDataLength != -1 || newDataLength != -1)
		{
			model.ExpandData(reverse, oldDataLength - 1);
			model.ContractData(reverse, oldDataLength - 1);
		}
		model.MassUpdateFromDelta(addedRuns, removedRuns, addedNames, removedNames, addedUnmappedPointers, removedUnmappedPointers, addedMatchedWords, removedMatchedWords, addedOffsetPointers, removedOffsetPointers, addedUnmappedConstants, removedUnmappedConstants, addedLists, removedLists);
		return reverse;
	}

	public void AddMatchedWord(IDataModel model, int memoryLocation, string parentName, int byteCount)
	{
		int parentAddress = model.GetAddressFromAnchor(this, -1, parentName);
		if (model.GetNextRun(parentAddress) is ArrayRun parent && !(this is NoDataChangeDeltaModel))
		{
			model.WriteMultiByteValue(memoryLocation, byteCount, this, parent.ElementCount);
		}
		using (CaptureNonDataChange())
		{
			addedMatchedWords[memoryLocation] = parentName;
		}
	}

	public void RemoveMatchedWord(int memoryLocation, string parentName)
	{
		using (CaptureNonDataChange())
		{
			if (addedMatchedWords.ContainsKey(memoryLocation))
			{
				addedMatchedWords.Remove(memoryLocation);
			}
			else
			{
				removedMatchedWords[memoryLocation] = parentName;
			}
		}
	}

	public void AddOffsetPointer(int start, int offset)
	{
		using (CaptureNonDataChange())
		{
			addedOffsetPointers[start] = offset;
		}
	}

	public void RemoveOffsetPointer(int start, int offset)
	{
		using (CaptureNonDataChange())
		{
			if (addedOffsetPointers.ContainsKey(start))
			{
				addedMatchedWords.Remove(start);
			}
			else
			{
				removedOffsetPointers[start] = offset;
			}
		}
	}

	public void AddUnmappedConstant(string name, int value)
	{
		using (CaptureNonDataChange())
		{
			addedUnmappedConstants[name] = value;
		}
	}

	public void RemoveUnmappedConstant(string name, int value)
	{
		using (CaptureNonDataChange())
		{
			if (addedUnmappedConstants.ContainsKey(name))
			{
				addedUnmappedConstants.Remove(name);
			}
			else
			{
				removedUnmappedConstants[name] = value;
			}
		}
	}

	private IDisposable CaptureNonDataChange()
	{
		ModelEditStamp.Bump();
		if (HasAnyChange)
		{
			return new StubDisposable();
		}
		return new StubDisposable
		{
			Dispose = () =>
			{
				if (HasAnyChange)
				{
					OnNewChange?.Invoke(this, EventArgs.Empty);
				}
			}
		};
	}
}
