using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.Models;

public class BasicModel : BaseModel
{
	public BasicModel(byte[] data)
		: base(data)
	{
	}

	public override int GetAddressFromAnchor(ModelDelta changeToken, int requestSource, string anchor)
	{
		return -134217728;
	}

	public override string GetAnchorFromAddress(int requestSource, int destination)
	{
		return string.Empty;
	}

	public override IFormattedRun GetNextRun(int dataIndex)
	{
		return NoInfoRun.NullRun;
	}

	public override IFormattedRun GetNextAnchor(int dataIndex)
	{
		return NoInfoRun.NullRun;
	}

	public override bool IsAtEndOfArray(int dataIndex, out ITableRun tableRun)
	{
		tableRun = null;
		return false;
	}

	public override void ObserveRunWritten(ModelDelta changeToken, IFormattedRun run)
	{
	}

	public override void ObserveAnchorWritten(ModelDelta changeToken, string anchorName, IFormattedRun run)
	{
	}

	public override void MassUpdateFromDelta(IReadOnlyDictionary<int, IFormattedRun> runsToRemove, IReadOnlyDictionary<int, IFormattedRun> runsToAdd, IReadOnlyDictionary<int, string> namesToRemove, IReadOnlyDictionary<int, string> namesToAdd, IReadOnlyDictionary<int, string> unmappedPointersToRemove, IReadOnlyDictionary<int, string> unmappedPointersToAdd, IReadOnlyDictionary<int, string> matchedWordsToRemove, IReadOnlyDictionary<int, string> matchedWordsToAdd, IReadOnlyDictionary<int, int> offsetPointersToRemove, IReadOnlyDictionary<int, int> offsetPointersToAdd, IReadOnlyDictionary<string, int> unmappedConstantsToRemove, IReadOnlyDictionary<string, int> unmappedConstantsToAdd, IReadOnlyDictionary<string, ValidationList> listsToRemove, IReadOnlyDictionary<string, ValidationList> listsToAdd)
	{
	}

	public override T RelocateForExpansion<T>(ModelDelta changeToken, T run, int minimumLength)
	{
		throw new NotImplementedException();
	}

	public override T RelocateForExpansion<T>(ModelDelta changeToken, T run, int currentLength, int desiredLength)
	{
		throw new NotImplementedException();
	}

	public override int FindFreeSpace(int start, int length)
	{
		throw new NotImplementedException();
	}

	public override void ClearAnchor(ModelDelta changeToken, int start, int length)
	{
	}

	public override void ClearFormat(ModelDelta changeToken, int start, int length)
	{
	}

	public override void ClearFormatAndData(ModelDelta changeToken, int start, int length)
	{
		for (int i = 0; i < length; i++)
		{
			changeToken.ChangeData(this, start + i, byte.MaxValue);
		}
	}

	public override void ClearPointer(ModelDelta currentChange, int source, int destination)
	{
		throw new NotImplementedException();
	}

	public override SortedSpan<int> SearchForPointersToAnchor(ModelDelta changeToken, bool ignoreNoInfoPointers, params int[] addresses)
	{
		throw new NotImplementedException();
	}

	public override void UpdateArrayPointer(ModelDelta changeToken, ArrayRunElementSegment segment, IReadOnlyList<ArrayRunElementSegment> segments, int parentIndex, int address, int destination, bool writeDestinationFormat = true)
	{
		WritePointer(changeToken, address, destination);
	}

	public override string Copy(Func<ModelDelta> changeToken, int start, int length, bool deep = false)
	{
		IEnumerable<byte> bytes = from i in Enumerable.Range(start, length)
			select RawData[i];
		return string.Join(" ", bytes.Select((byte value) => value.ToString("X2")));
	}
}
