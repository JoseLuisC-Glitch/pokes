using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.Models.Code;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Visitors;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayRun : BaseRun, ITableRun, IAppendToBuilderRun, IFormattedRun, ISearchTreePayload, ISupportInnerPointersRun
{
	[Flags]
	public enum FormatMatchFlags
	{
		IsSingleSegment = 1,
		AllowJunkAfterText = 2
	}

	public const char ExtendArray = '+';

	public const char ArrayStart = '[';

	public const char ArrayEnd = ']';

	public const char SingleByteIntegerFormat = '.';

	public const char DoubleByteIntegerFormat = ':';

	public const char ArrayAnchorSeparator = '/';

	public const string SignedFormatString = "|z";

	public const string HexFormatString = "|h";

	public const string RecordFormatString = "|s=";

	public const string TupleFormatString = "|t";

	public const string ColorFormatString = "|c";

	public const string CalculatedFormatString = "|=";

	public const string PythonButtonFormatString = "|python=";

	public const string RenderFormatString = "|render=";

	public const string CommentFormatString = "|comment=";

	public const string SplitterFormatString = "|";

	private const int JunkLimit = 80;

	private readonly IDataModel owner;

	private string cachedCurrentString;

	private int currentCachedStartIndex = -1;

	private int currentCachedIndex = -1;

	public override int Length { get; }

	public override string FormatString { get; }

	public int ElementCount { get; }

	public int ElementLength { get; }

	/// <summary>
	/// For some arrays, their length is determined by another named array.
	/// This way, we can know when we need to expand multiple arrays to keep them the same length.
	/// </summary>
	public string LengthFromAnchor { get; }

	/// <summary>
	/// For some dependendent arrays, the length doesn't exactly match.
	/// For example, move 0 doesn't have a description.
	/// </summary>
	public ParentOffset ParentOffset { get; }

	public bool SupportsInnerPointers { get; }

	/// <summary>
	/// For Arrays that support pointers to individual elements within the array,
	/// This is the set of sources that points to each index of the array.
	/// The first set of sources (PointerSourcesForInnerElements[0]) should always be the same as PointerSources.
	/// </summary>
	public IReadOnlyList<SortedSpan<int>> PointerSourcesForInnerElements { get; }

	public IReadOnlyList<ArrayRunElementSegment> ElementContent { get; }

	public IReadOnlyList<string> ElementNames
	{
		get
		{
			ModelCacheScope cache = ModelCacheScope.GetCache(owner);
			IReadOnlyList<string> options = cache.GetOptions(LengthFromAnchor);
			if (options.Count == 0)
			{
				string name = owner.GetAnchorFromAddress(-1, Start);
				options = cache.GetOptions(name);
			}
			if (ParentOffset.BeginningMargin < 0)
			{
				options = options.Skip(-ParentOffset.BeginningMargin).ToList();
			}
			else if (ParentOffset.BeginningMargin > 0)
			{
				options = (from i in ParentOffset.BeginningMargin.Range()
					select (i - ParentOffset.BeginningMargin).ToString()).Concat(options).ToList();
			}
			if (ParentOffset.EndMargin > 0)
			{
				options = options.Concat(from i in Enumerable.Range(ElementCount - ParentOffset.EndMargin, ParentOffset.EndMargin)
					select i.ToString()).ToList();
			}
			else if (ParentOffset.EndMargin < 0)
			{
				options = options.Take(options.Count + ParentOffset.EndMargin).ToList();
			}
			return options;
		}
	}

	public bool CanAppend => true;

	private ArrayRun(IDataModel data, string formatText, int start, SortedSpan<int> pointerSources)
		: base(start, pointerSources)
	{
		owner = data;
		FormatString = formatText;
		ReadOnlySpan<char> format = formatText;
		SupportsInnerPointers = format.StartsWith('^'.ToString());
		if (SupportsInnerPointers)
		{
			format = format.Slice(1);
		}
		int closeArray = format.LastIndexOf(']'.ToString());
		if (!format.StartsWith('['.ToString()) || closeArray == -1)
		{
			throw new ArrayRunParseException($"Array Content must be wrapped in {'['}{']'}.");
		}
		ReadOnlySpan<char> segments = format.Slice(1, closeArray - 1);
		ReadOnlySpan<char> length = format.Slice(closeArray + 1);
		if (!length.All((char c) => IsValidTableNameCharacter(c) || c.IsAny('-', '+')))
		{
			throw new ArrayRunParseException("Array length must be an anchor name or a number.");
		}
		ElementContent = ParseSegments(segments, data);
		if (ElementContent.Count == 0)
		{
			throw new ArrayRunParseException("Array Content must not be empty.");
		}
		ElementLength = ElementContent.Sum((ArrayRunElementSegment e) => e.Length);
		if (ElementLength == 0)
		{
			throw new ArrayRunParseException("Array Content Length must not be zero.");
		}
		FormatMatchFlags flags = (FormatMatchFlags)0;
		if (ElementContent.Count == 1)
		{
			flags |= FormatMatchFlags.IsSingleSegment;
		}
		int result;
		if (length.Length == 0)
		{
			IFormattedRun nextRun = owner.GetNextAnchor(Start + ElementLength);
			while (nextRun.Start <= owner.Count && (string.IsNullOrEmpty(owner.GetAnchorFromAddress(-1, nextRun.Start)) || (nextRun.Start - Start) % ElementLength == 0))
			{
				nextRun = owner.GetNextAnchor(nextRun.Start + Math.Max(1, nextRun.Length));
			}
			ArrayRun thisRun = owner.GetNextAnchor(Start) as ArrayRun;
			int maxLength = int.MaxValue;
			if (thisRun != null && thisRun.Start == Start)
			{
				maxLength = ElementLength * thisRun.ElementCount;
			}
			int byteLength = 0;
			int elementCount = 0;
			while (Start + byteLength + ElementLength <= nextRun.Start && elementCount < 1500 && DataMatchesElementFormat(owner, Start + byteLength, ElementContent, elementCount, flags, nextRun))
			{
				byteLength += ElementLength;
				elementCount++;
				if (elementCount == 80)
				{
					flags |= FormatMatchFlags.AllowJunkAfterText;
				}
				if (byteLength >= maxLength)
				{
					break;
				}
			}
			LengthFromAnchor = string.Empty;
			ParentOffset = HavenSoft.HexManiac.Core.Models.Runs.ParentOffset.Default;
			ElementCount = Math.Max(1, elementCount);
			FormatString += ElementCount;
		}
		else if (length.TryParseInt(out result))
		{
			LengthFromAnchor = string.Empty;
			ParentOffset = HavenSoft.HexManiac.Core.Models.Runs.ParentOffset.Default;
			ElementCount = Math.Max(1, result);
		}
		else
		{
			(LengthFromAnchor, ParentOffset, ElementCount) = ParseLengthFromAnchor(length);
			if (ElementCount < 1)
			{
				throw new ArrayRunParseException("Tables must have a length of at least 1 element.");
			}
		}
		Length = ElementLength * ElementCount;
		if (SupportsInnerPointers)
		{
			List<SortedSpan<int>> innerPointers = (from i in ElementCount.Range()
				select SortedSpan<int>.None).ToList();
			innerPointers[0] = PointerSources;
			PointerSourcesForInnerElements = innerPointers;
		}
	}

	private ArrayRun(IDataModel data, string format, string lengthFromAnchor, ParentOffset parentOffset, int start, int elementCount, IReadOnlyList<ArrayRunElementSegment> segments, SortedSpan<int> pointerSources, IReadOnlyList<SortedSpan<int>> pointerSourcesForInnerElements)
		: base(start, pointerSources)
	{
		owner = data;
		FormatString = format;
		ElementContent = segments;
		ElementLength = ElementContent.Sum((ArrayRunElementSegment e) => e.Length);
		ElementCount = elementCount;
		LengthFromAnchor = lengthFromAnchor;
		ParentOffset = parentOffset;
		Length = ElementLength * ElementCount;
		SupportsInnerPointers = pointerSourcesForInnerElements != null;
		PointerSourcesForInnerElements = pointerSourcesForInnerElements;
	}

	public static ErrorInfo TryParse(IDataModel data, string format, int start, SortedSpan<int> pointerSources, out ITableRun self)
	{
		return TryParse(data, "UNUSED", format, start, pointerSources, out self);
	}

	public static ErrorInfo TryParse(IDataModel data, string name, string format, int start, SortedSpan<int> pointerSources, out ITableRun self)
	{
		return TryParse(data, name, format, start, pointerSources, null, out self);
	}

	public static ErrorInfo TryParse(IDataModel data, string name, string format, int start, SortedSpan<int> pointerSources, IReadOnlyList<ArrayRunElementSegment> sourceSegments, out ITableRun self)
	{
		return TryParse(data, name, format, start, pointerSources, sourceSegments, validate: true, out self);
	}

	public static ErrorInfo TryParse(IDataModel data, string name, string format, int start, SortedSpan<int> pointerSources, IReadOnlyList<ArrayRunElementSegment> sourceSegments, bool validate, out ITableRun self)
	{
		self = null;
		int startArray = format.IndexOf('[');
		int closeArray = format.LastIndexOf(']');
		if (startArray == -1 || startArray > closeArray)
		{
			return new ErrorInfo($"Array Content must be wrapped in {'['}{']'}.");
		}
		string length = format.Substring(closeArray + 1);
		if (sourceSegments == null)
		{
			sourceSegments = (from source in data.GetUnmappedSourcesToAnchor(name)
				select data.GetNextRun(source) as ITableRun into tRun
				where tRun != null
				select tRun.ElementContent).FirstOrDefault();
		}
		if (sourceSegments == null && pointerSources != null && pointerSources.Count == 1 && data.GetNextRun(pointerSources[0]) is ITableRun parentTable)
		{
			sourceSegments = parentTable.ElementContent;
			if (name == string.Empty)
			{
				name = parentTable.ElementContent[parentTable.ConvertByteOffsetToArrayOffset(pointerSources[0]).SegmentIndex].Name;
			}
		}
		var (singleSegment, margins, tilemapLength) = ParseTilemapTable(data, format, length);
		if (singleSegment != null)
		{
			self = new TilemapTableRun(data, tilemapLength, singleSegment, margins, start, pointerSources);
		}
		else if (Enumerable.All(length, (char c) => IsValidTableNameCharacter(c) || c.IsAny('-', '+')))
		{
			try
			{
				using (ModelCacheScope.CreateScope(data))
				{
					ArrayRun array = (ArrayRun)(self = new ArrayRun(data, format, start, pointerSources));
					if (array.ElementContent.Count == 1 && array.ElementContent[0].Type == ElementContentType.Pointer)
					{
						for (int i = 0; i < array.ElementCount; i++)
						{
							if (!CheckPointerFormat(data, array.Start + array.ElementLength * i))
							{
								return new ErrorInfo($"{name}[{i}] doesn't match the expected format.");
							}
						}
					}
				}
			}
			catch (ArrayRunParseException ex)
			{
				return new ErrorInfo(ex.Message);
			}
		}
		else
		{
			if (!TableStreamRun.TryParseTableStream(data, start, pointerSources, name, format, sourceSegments, validate, out TableStreamRun tableStreamRun))
			{
				return new ErrorInfo("Table format could not be parsed: " + format);
			}
			self = tableStreamRun;
		}
		return ErrorInfo.NoError;
	}

	public static bool TrySearch(IDataModel data, ModelDelta changeToken, string originalFormat, out ArrayRun self, Func<IFormattedRun, bool> runFilter = null)
	{
		self = null;
		string format = originalFormat;
		bool allowPointersToEntries = format.StartsWith('^'.ToString());
		if (allowPointersToEntries)
		{
			format = format.Substring(1);
		}
		int closeArray = format.LastIndexOf(']'.ToString());
		if (!format.StartsWith('['.ToString()) || closeArray == -1)
		{
			throw new ArrayRunParseException($"Array Content must be wrapped in {'['}{']'}");
		}
		string segments = format.Substring(1, closeArray - 1);
		string length = format.Substring(closeArray + 1);
		List<ArrayRunElementSegment> elementContent = ParseSegments(segments, data);
		if (elementContent.Count == 0)
		{
			return false;
		}
		int elementLength = elementContent.Sum((ArrayRunElementSegment e) => e.Length);
		using (ModelCacheScope.CreateScope(data))
		{
			if (string.IsNullOrEmpty(length))
			{
				int bestAddress = StandardSearch(data, elementContent, elementLength, out var bestLength, runFilter);
				if (bestAddress == -134217728)
				{
					return false;
				}
				self = new ArrayRun(data, originalFormat + bestLength, string.Empty, HavenSoft.HexManiac.Core.Models.Runs.ParentOffset.Default, bestAddress, bestLength, elementContent, data.GetNextRun(bestAddress).PointerSources, null);
			}
			else
			{
				int bestAddress2 = KnownLengthSearch(data, elementContent, elementLength, length, out var bestLength2, runFilter);
				if (bestAddress2 == -134217728)
				{
					return false;
				}
				string lengthFromAnchor = (int.TryParse(length, out var _) ? string.Empty : length);
				self = new ArrayRun(data, originalFormat, lengthFromAnchor, HavenSoft.HexManiac.Core.Models.Runs.ParentOffset.Default, bestAddress2, bestLength2, elementContent, data.GetNextRun(bestAddress2).PointerSources, null);
			}
		}
		if (allowPointersToEntries)
		{
			self = self.AddSourcesPointingWithinArray(changeToken);
		}
		return true;
	}

	public static (ArrayRunElementSegment, TilemapMargins, string) ParseTilemapTable(IDataModel model, string format, string length)
	{
		TilemapMargins margins = TilemapMargins.ExtractMargins(ref length);
		int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, length);
		if (!(model.GetNextRun(address) is ITilemapRun tilemap) || tilemap.Start != address)
		{
			return default;
		}
		int closeArray = format.LastIndexOf(']'.ToString());
		if (!format.StartsWith('['.ToString()) || closeArray == -1)
		{
			return default;
		}
		List<ArrayRunElementSegment> content = ParseSegments(format.Substring(1, closeArray - 1), model);
		if (content.Count != 1)
		{
			return default;
		}
		return (content[0], margins, length);
	}

	public ITableRun Duplicate(int start, SortedSpan<int> pointerSources, IReadOnlyList<ArrayRunElementSegment> segments)
	{
		string format = segments.Select((ArrayRunElementSegment segment) => segment.SerializeFormat).Aggregate((string a, string b) => a + " " + b);
		format = "[" + format + "]" + LengthFromAnchor;
		if (string.IsNullOrEmpty(LengthFromAnchor))
		{
			format += ElementCount;
		}
		return new ArrayRun(owner, format, LengthFromAnchor, ParentOffset, start, ElementCount, segments, pointerSources, PointerSourcesForInnerElements);
	}

	public ArrayRun ResizeMetadata(int newCount)
	{
		string format = ElementContent.Select((ArrayRunElementSegment segment) => segment.SerializeFormat).Aggregate((string a, string b) => a + " " + b);
		format = $"[{format}]{newCount}";
		return new ArrayRun(owner, format, LengthFromAnchor, ParentOffset, Start, newCount, ElementContent, PointerSources, PointerSourcesForInnerElements);
	}

	private static int StandardSearch(IDataModel data, List<ArrayRunElementSegment> elementContent, int elementLength, out int bestLength, Func<IFormattedRun, bool> runFilter)
	{
		int bestAddress = -134217728;
		bestLength = 0;
		IFormattedRun run = data.GetNextAnchor(0);
		IFormattedRun nextRun = data.GetNextAnchor(run.Start + run.Length);
		while (run.Start < int.MaxValue)
		{
			if (run is ArrayRun || run.PointerSources == null)
			{
				run = nextRun;
			}
			else
			{
				IFormattedRun nextArray = nextRun;
				if (runFilter != null && !runFilter(run))
				{
					run = nextRun;
				}
				else
				{
					FormatMatchFlags flags = (FormatMatchFlags)0;
					if (elementContent.Count == 1)
					{
						flags |= FormatMatchFlags.IsSingleSegment;
					}
					int currentLength = 0;
					int currentAddress = run.Start;
					while (true)
					{
						if (currentLength > 80)
						{
							flags |= FormatMatchFlags.AllowJunkAfterText;
						}
						if (nextArray.Start < currentAddress)
						{
							nextArray = data.GetNextAnchor(nextArray.Start + 1);
						}
						if (!DataMatchesElementFormat(data, currentAddress, elementContent, currentLength, flags, nextArray))
						{
							break;
						}
						currentLength++;
						currentAddress += elementLength;
					}
					if (elementContent.Count == 1 && elementContent[0].Type == ElementContentType.PCS)
					{
						while (data[currentAddress - elementLength] == 0)
						{
							currentLength--;
							currentAddress -= elementLength;
						}
					}
					bool dataEmpty = true;
					for (int i = 0; (i < currentLength && currentLength > bestLength) & dataEmpty; i++)
					{
						dataEmpty = data[run.Start + i] == byte.MaxValue || data[run.Start + i] == 0;
					}
					if (bestLength < currentLength && !dataEmpty)
					{
						bestLength = currentLength;
						bestAddress = run.Start;
					}
					run = nextRun;
				}
			}
			nextRun = data.GetNextAnchor(nextRun.Start + nextRun.Length);
		}
		return bestAddress;
	}

	private static int KnownLengthSearch(IDataModel data, List<ArrayRunElementSegment> elementContent, int elementLength, string lengthToken, out int bestLength, Func<IFormattedRun, bool> runFilter)
	{
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
		if (!int.TryParse(lengthToken, out bestLength))
		{
			int matchedArrayAddress = data.GetAddressFromAnchor(noChange, -1, lengthToken);
			if (matchedArrayAddress == -134217728)
			{
				return -134217728;
			}
			if (!(data.GetNextRun(matchedArrayAddress) is ArrayRun matchedRun))
			{
				return -134217728;
			}
			bestLength = matchedRun.ElementCount;
		}
		FormatMatchFlags flags = (FormatMatchFlags)0;
		if (elementContent.Count == 1)
		{
			flags |= FormatMatchFlags.IsSingleSegment;
		}
		IFormattedRun run = data.GetNextRun(0);
		while (run.Start < data.Count)
		{
			if (run is PointerRun)
			{
				IFormattedRun targetRun = data.GetNextRun(data.ReadPointer(run.Start));
				if (!(targetRun is ArrayRun) && (runFilter == null || runFilter(targetRun)))
				{
					int errorsToTolerate = bestLength / 80;
					int encounterErrors = 0;
					int lastGoodLength = 0;
					int currentLength = 0;
					int currentAddress = targetRun.Start;
					bool earlyExit = false;
					for (int i = 0; i < bestLength; i++)
					{
						IFormattedRun nextArray = data.GetNextAnchor(currentAddress + 1);
						bool flag = DataMatchesElementFormat(data, currentAddress, elementContent, i, flags, nextArray);
						currentLength++;
						currentAddress += elementLength;
						if (flag)
						{
							lastGoodLength = currentLength;
							continue;
						}
						encounterErrors++;
						if (encounterErrors > errorsToTolerate)
						{
							earlyExit = (double)bestLength * 0.8 > (double)lastGoodLength;
							break;
						}
					}
					currentLength = lastGoodLength;
					if (!earlyExit && !(from index in Enumerable.Range(targetRun.Start, currentLength * elementLength)
						select data[index]).All((byte d) => d == byte.MaxValue || d == 0))
					{
						bestLength = currentLength;
						return targetRun.Start;
					}
				}
			}
			run = data.GetNextRun(run.Start + run.Length + 1);
		}
		return -134217728;
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		ArrayOffset offsets = this.ConvertByteOffsetToArrayOffset(index);
		ArrayRunElementSegment currentSegment = ElementContent[offsets.SegmentIndex];
		if (currentSegment.Type == ElementContentType.PCS)
		{
			if (currentCachedStartIndex != offsets.SegmentStart || currentCachedIndex > offsets.SegmentOffset)
			{
				currentCachedStartIndex = offsets.SegmentStart;
				currentCachedIndex = offsets.SegmentOffset;
				cachedCurrentString = data.TextConverter.Convert(data, offsets.SegmentStart, currentSegment.Length);
			}
			return PCSRun.CreatePCSFormat(data, offsets.SegmentStart, index, cachedCurrentString);
		}
		return this.CreateSegmentDataFormat(data, index);
	}

	ITableRun ITableRun.Append(ModelDelta token, int elementCount)
	{
		return Append(token, elementCount);
	}

	public ArrayRun Append(ModelDelta token, int elementCount)
	{
		if (elementCount == 0)
		{
			return this;
		}
		int lastArrayCharacterIndex = FormatString.LastIndexOf(']');
		string newFormat = FormatString.Substring(0, lastArrayCharacterIndex + 1);
		int endElementCount = Math.Max(ParentOffset.EndMargin, 0);
		ParentOffset newParentOffset = ((ParentOffset.EndMargin < 0) ? new ParentOffset(ParentOffset.BeginningMargin) : ParentOffset);
		if (token is NoDataChangeDeltaModel)
		{
			newParentOffset = ParentOffset;
		}
		if (newFormat != FormatString)
		{
			if (!string.IsNullOrEmpty(LengthFromAnchor))
			{
				newFormat += LengthFromAnchor;
				newFormat += newParentOffset;
			}
			else
			{
				newFormat += ElementCount + elementCount;
			}
		}
		if (!(token is NoDataChangeDeltaModel))
		{
			elementCount -= Math.Min(ParentOffset.EndMargin, 0);
		}
		if (ElementCount + elementCount < 1)
		{
			elementCount = 1 - ElementCount;
		}
		if (!(token is NoDataChangeDeltaModel))
		{
			byte[] endElements = new byte[endElementCount * ElementLength];
			int endElementsPosition = Start + Length - endElements.Length;
			Array.Copy(owner.RawData, endElementsPosition, endElements, 0, endElements.Length);
			for (int i = 0; i < elementCount; i++)
			{
				int j = 0;
				foreach (ArrayRunElementSegment segment in ElementContent)
				{
					int readPosition = endElementsPosition - ElementLength + j;
					int writePosition = endElementsPosition + i * ElementLength + j;
					WriteSegment(token, segment, owner, readPosition, writePosition);
					j += segment.Length;
				}
			}
			for (int k = 0; k < endElementCount; k++)
			{
				int j2 = 0;
				foreach (ArrayRunElementSegment segment2 in ElementContent)
				{
					int readPosition2 = ElementLength * k + j2;
					int writePosition2 = endElementsPosition + (elementCount + k) * ElementLength + j2;
					WriteSegment(token, segment2, endElements, readPosition2, writePosition2);
					j2 += segment2.Length;
				}
			}
			AdjustTableIndexValues(token, elementCount);
		}
		List<SortedSpan<int>> newInnerElementsSources = PointerSourcesForInnerElements?.ToList();
		if (newInnerElementsSources != null)
		{
			newInnerElementsSources = new List<SortedSpan<int>>(PointerSourcesForInnerElements);
			for (int l = 0; l < elementCount; l++)
			{
				newInnerElementsSources.Add(SortedSpan<int>.None);
			}
			bool firstClear = true;
			for (int m = 0; m < -elementCount; m++)
			{
				SortedSpan<int> sources = newInnerElementsSources[newInnerElementsSources.Count - 1];
				newInnerElementsSources.RemoveAt(newInnerElementsSources.Count - 1);
				if (sources.Any())
				{
					int start = Start + Length - ElementLength * (m + 1);
					if (firstClear)
					{
						owner.ClearFormat(token, Start, Length);
						firstClear = false;
					}
					else
					{
						owner.ClearFormat(token, start, 1);
					}
					owner.ObserveRunWritten(token, new NoInfoRun(start, sources));
				}
			}
		}
		elementCount += ElementCount;
		UpdateNamedConstant(token, ref elementCount, alsoUpdateArrays: false);
		UpdateList(token, elementCount);
		return new ArrayRun(owner, newFormat, LengthFromAnchor, newParentOffset, Start, elementCount, ElementContent, PointerSources, newInnerElementsSources);
	}

	/// <summary>
	/// Look for number segments called 'index' or 'id'.
	/// Find whatever run contains the 'end' of the values and bump their values.
	/// Then set the new elements based on the new value gap.
	/// </summary>
	private void AdjustTableIndexValues(ModelDelta token, int newElementCount)
	{
		int i;
		for (i = 0; i < ElementContent.Count; i++)
		{
			if (ElementContent[i].Type != ElementContentType.Integer || ElementContent[i] is ArrayRunRecordSegment || ElementContent[i] is ArrayRunHexSegment || ElementContent[i] is ArrayRunEnumSegment || (ElementContent[i].Name.ToLower() != "id" && ElementContent[i].Name.ToLower() != "index"))
			{
				continue;
			}
			int currentCount = ElementCount;
			if (ParentOffset.EndMargin > 0)
			{
				currentCount += newElementCount;
			}
			int[] values = (from elementIndex in currentCount.Range()
				select this.ReadValue(owner, elementIndex, i)).ToArray();
			int maxIndex = values.IndexOf(values.Max());
			int maxRunStart = maxIndex;
			while (maxRunStart > 0 && values[maxRunStart - 1] == values[maxRunStart] - 1)
			{
				maxRunStart--;
			}
			if (maxIndex != currentCount - 1 && maxRunStart != 0)
			{
				for (int j = maxRunStart; j <= maxIndex; j++)
				{
					this.WriteValue(values[j] + newElementCount, owner, token, j, i);
				}
				for (int j2 = 0; j2 < newElementCount; j2++)
				{
					this.WriteValue(values[maxRunStart] + j2, owner, token, ElementCount + j2, i);
				}
			}
			else
			{
				int endMargin = Math.Max(0, ParentOffset.EndMargin);
				for (int j3 = 0; j3 < newElementCount; j3++)
				{
					this.WriteValue(values[maxIndex] + j3 + 1, owner, token, ElementCount + j3 - endMargin, i);
				}
			}
		}
	}

	private void UpdateNamedConstant(ModelDelta token, ref int desiredValue, bool alsoUpdateArrays)
	{
		if (token is NoDataChangeDeltaModel)
		{
			return;
		}
		IReadOnlyList<int> addresses = owner.GetMatchedWords(LengthFromAnchor);
		if (addresses.Count != 0)
		{
			WordRun lengthSource = (WordRun)owner.GetNextRun(addresses[0]);
			int length = desiredValue;
			if (lengthSource.Length == 1 && length > 255)
			{
				length = 255;
			}
			else if (length < 1)
			{
				length = 1;
			}
			desiredValue = length;
			length += lengthSource.ValueOffset;
			owner.WriteMultiByteValue(lengthSource.Start, lengthSource.Length, token, length);
			CompleteCellEdit.UpdateAllWords(owner, lengthSource, token, length, alsoUpdateArrays);
		}
	}

	private void UpdateList(ModelDelta token, int desiredValue)
	{
		if (owner.TryGetList(LengthFromAnchor, out ValidationList originalList))
		{
			List<string> newList = originalList.ToList();
			while (newList.Count < desiredValue)
			{
				newList.Add($"unnamed{newList.Count}");
			}
			owner.SetList(token, LengthFromAnchor, newList, originalList.Comments, originalList.StoredHash);
		}
	}

	private void WriteSegment(ModelDelta token, ArrayRunElementSegment segment, IReadOnlyList<byte> readData, int readPosition, int writePosition)
	{
		if (segment.Type == ElementContentType.Pointer)
		{
			int destination = readData.ReadMultiByteValue(readPosition, 4) + -134217728;
			ArrayOffset offset = this.ConvertByteOffsetToArrayOffset(writePosition);
			owner.UpdateArrayPointer(token, segment, ElementContent, offset.ElementIndex, writePosition, destination);
			return;
		}
		for (int k = 0; k < segment.Length; k++)
		{
			byte validData = readData[readPosition + k];
			token.ChangeData(owner, writePosition + k, validData);
		}
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		ITableRunExtensions.AppendTo(this, model, builder, start, length, depth);
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		ITableRunExtensions.Clear(this, model, changeToken, start, length);
	}

	public ArrayRun GrowBitArraySegment(int bitSegmentIndex, int additionalBytes)
	{
		List<ArrayRunElementSegment> content = ElementContent.ToList();
		ArrayRunBitArraySegment oldSegment = (ArrayRunBitArraySegment)content[bitSegmentIndex];
		content[bitSegmentIndex] = new ArrayRunBitArraySegment(oldSegment.Name, oldSegment.Length + additionalBytes, oldSegment.SourceArrayName);
		return new ArrayRun(owner, FormatString, LengthFromAnchor, ParentOffset, Start, ElementCount, content, PointerSources, PointerSourcesForInnerElements);
	}

	ISupportInnerPointersRun ISupportInnerPointersRun.AddSourcePointingWithinRun(int source)
	{
		return AddSourcePointingWithinRun(source);
	}

	public ArrayRun AddSourcePointingWithinRun(int source)
	{
		int index = (owner.ReadPointer(source) - Start) / ElementLength;
		if (index < 0 || index >= ElementCount)
		{
			throw new IndexOutOfRangeException();
		}
		List<SortedSpan<int>> newInnerPointerSources = PointerSourcesForInnerElements.ToList();
		newInnerPointerSources[index] = newInnerPointerSources[index].Add1(source);
		if (index == 0)
		{
			return new ArrayRun(owner, FormatString, LengthFromAnchor, ParentOffset, Start, ElementCount, ElementContent, PointerSources.Add1(source), newInnerPointerSources);
		}
		return new ArrayRun(owner, FormatString, LengthFromAnchor, ParentOffset, Start, ElementCount, ElementContent, PointerSources, newInnerPointerSources);
	}

	public ArrayRun AddSourcesPointingWithinArray(ModelDelta changeToken)
	{
		if (ElementCount < 2)
		{
			return this;
		}
		int[] destinations = new int[ElementCount - 1];
		for (int i = 1; i < ElementCount; i++)
		{
			destinations[i - 1] = Start + ElementLength * i;
		}
		SortedSpan<int> sources = owner.SearchForPointersToAnchor(changeToken, ignoreNoInfoPointers: false, destinations);
		List<SortedSpan<int>> results = new List<SortedSpan<int>> { PointerSources ?? SortedSpan<int>.None };
		for (int j = 1; j < ElementCount; j++)
		{
			results.Add(SortedSpan<int>.None);
		}
		foreach (int source in sources)
		{
			if (Start <= source && source < Start + Length)
			{
				bool skip = false;
				ArrayOffset offset = this.ConvertByteOffsetToArrayOffset(source);
				if (offset.SegmentOffset != 0)
				{
					skip = true;
				}
				else if (ElementContent[offset.SegmentIndex].Type != ElementContentType.Pointer)
				{
					skip = true;
				}
				owner.ClearFormat(changeToken, source, 1);
				if (skip)
				{
					continue;
				}
			}
			int destinationIndex = (owner.ReadPointer(source) - Start) / ElementLength;
			if (destinationIndex >= 0 && destinationIndex < results.Count)
			{
				results[destinationIndex] = results[destinationIndex].Add1(source);
			}
		}
		List<SortedSpan<int>> pointerSourcesForInnerElements = results.Cast<SortedSpan<int>>().ToList();
		return new ArrayRun(owner, FormatString, LengthFromAnchor, ParentOffset, Start, ElementCount, ElementContent, PointerSources, pointerSourcesForInnerElements);
	}

	/// <summary>
	/// Arrays might want custom column headers.
	/// If so, this method can get them.
	/// </summary>
	public IReadOnlyList<ColumnHeaderRow> GetColumnHeaders(int columnCount, int startingDataIndex)
	{
		if (columnCount >= ElementLength)
		{
			if (columnCount % ElementLength != 0)
			{
				return null;
			}
			return new ColumnHeaderRow[1]
			{
				new ColumnHeaderRow(this, startingDataIndex - Start, columnCount)
			};
		}
		if (ElementLength % columnCount != 0)
		{
			return null;
		}
		return (from i in (ElementLength / columnCount).Range()
			select new ColumnHeaderRow(this, columnCount * i + startingDataIndex - Start, columnCount)).ToList();
	}

	public ArrayRun Move(int newStart)
	{
		return new ArrayRun(owner, FormatString, LengthFromAnchor, ParentOffset, newStart, ElementCount, ElementContent, PointerSources, PointerSourcesForInnerElements);
	}

	public override IFormattedRun RemoveSource(int source)
	{
		return RemoveInnerSource(source);
	}

	ISupportInnerPointersRun ISupportInnerPointersRun.RemoveInnerSource(int source)
	{
		return RemoveInnerSource(source);
	}

	public ArrayRun RemoveInnerSource(int source)
	{
		if (!SupportsInnerPointers)
		{
			return (ArrayRun)base.RemoveSource(source);
		}
		SortedSpan<int> newPointerSources = PointerSources.Remove1(source);
		List<SortedSpan<int>> newInnerPointerSources = new List<SortedSpan<int>>();
		foreach (SortedSpan<int> list in PointerSourcesForInnerElements)
		{
			newInnerPointerSources.Add(list.Remove1(source));
		}
		return new ArrayRun(owner, FormatString, LengthFromAnchor, ParentOffset, Start, ElementCount, ElementContent, newPointerSources, newInnerPointerSources);
	}

	public bool HasSameSegments(ArrayRun other)
	{
		if (other == null)
		{
			return false;
		}
		if (other.ElementContent.Count != ElementContent.Count)
		{
			return false;
		}
		for (int i = 0; i < ElementContent.Count; i++)
		{
			ArrayRunElementSegment mine = ElementContent[i];
			ArrayRunElementSegment theirs = other.ElementContent[i];
			if (mine.Type != theirs.Type || mine.Length != theirs.Length)
			{
				return false;
			}
			if (mine is ArrayRunEnumSegment enumSegment)
			{
				if (!(theirs is ArrayRunEnumSegment enumSegment2))
				{
					return false;
				}
				if (enumSegment.EnumName != enumSegment2.EnumName)
				{
					return false;
				}
			}
			if (mine is ArrayRunPointerSegment pointerSegment)
			{
				if (!(theirs is ArrayRunPointerSegment pointerSegment2))
				{
					return false;
				}
				if (pointerSegment.InnerFormat != pointerSegment2.InnerFormat)
				{
					return false;
				}
			}
		}
		return true;
	}

	/// <summary>
	/// Finds all places in the current model that try to read the specified field.
	/// The field must be a single byte wide.
	/// Each result will be the address of a thumb instruction in the form `ldrb rD, [rN, #offset]`
	/// </summary>
	public IEnumerable<int> FindAllByteReads(ThumbParser parser, int fieldIndex)
	{
		SortedSet<int> results = new SortedSet<int>();
		if (fieldIndex >= ElementContent.Count)
		{
			return results;
		}
		int offset = ElementContent.Take(fieldIndex).Sum((ArrayRunElementSegment seg) => seg.Length);
		foreach (int source in PointerSources)
		{
			foreach (var load in FindAllLoads(owner, parser, source))
			{
				foreach (var add in FindAllCommands(owner, parser, load.address + 2, load.register, (string line, string reg) => line.StartsWith("add ") && line.Contains(", " + reg)))
				{
					string offsetText = $" #{offset}]";
					foreach (var item in FindAllCommands(owner, parser, add.address + 2, add.register, (string line, string reg) => line.StartsWith("ldrb ") && line.Contains("[" + reg + ", ") && line.Contains(offsetText)))
					{
						results.Add(item.address);
					}
					foreach (var mov in FindAllCommands(owner, parser, add.address + 2, "!" + add.register, (string line, string reg) => line.StartsWith("mov ") && line.EndsWith($", #{offset}"), null, recurse: false))
					{
						if (FindAllCommands(owner, parser, mov.address + 2, add.register, (string line, string reg) => line.StartsWith("ldrsb ") && line.Contains("[" + reg + ", ") && line.Contains(", " + mov.register + "]")).Any())
						{
							results.Add(mov.address);
						}
					}
				}
			}
		}
		return results;
	}

	/// <summary>
	/// Seeks backwards from the pointer to the start of the function.
	/// Then returns all locations that are loading the pointer.
	/// </summary>
	public static IEnumerable<(int address, string register)> FindAllLoads(IDataModel owner, ThumbParser parser, int pointerLocation)
	{
		int funcStart = pointerLocation - 2;
		while (funcStart >= 0 && owner[funcStart + 1] != 181)
		{
			funcStart -= 2;
		}
		if (funcStart < 0)
		{
			yield break;
		}
		string pointerText = $"<{pointerLocation:X6}>";
		for (int i = funcStart + 2; i < pointerLocation; i += 2)
		{
			string loadArrayLine = parser.Parse(owner, i, 2).Trim().SplitLines()
				.Last()
				.Trim();
			if (loadArrayLine.Contains(pointerText) && loadArrayLine.StartsWith("ldr "))
			{
				string register = loadArrayLine.Split(',').First().Split(' ')
					.Last();
				yield return (address: i, register: register);
			}
		}
	}

	/// <summary>
	/// From a starting address, seeks all uses of a register that match a preidcate.
	/// Stops searching when the value of the register gets changed, or when the function returns.
	/// Follows branches / moves for the value.
	/// </summary>
	/// <param name="predicate">
	/// The first argument to the predicate is the line of assembly code that we're checking.
	/// The second argument to the predicate is the register that we're currently watching.
	/// This is usually registerSource, but may've changed because of mov operations.
	/// We're guaranteed that the line in question contains the source register that we're watching.
	/// If registerSource starts with !, we can be given a line that does _not_ contain that register, but we'll still stop searching when the value of the register gets changed.
	/// The predicate allows the line to be checked for other conditions, such as making sure that it's an 'add' instruction.
	/// </param>
	/// <returns>
	/// Returns the address of the command that used the source and the register of the result.
	/// </returns>
	public static IEnumerable<(int address, string register)> FindAllCommands(IDataModel owner, ThumbParser parser, int startAddress, string registerSource, Func<string, string, bool> predicate, IReadOnlyList<int> callTrail = null, bool recurse = true)
	{
		string watchRegister = registerSource;
		if (watchRegister != null && watchRegister.StartsWith("!"))
		{
			watchRegister = watchRegister.Substring(1);
		}
		if (registerSource != null && registerSource.StartsWith("!"))
		{
			registerSource = null;
		}
		callTrail = callTrail ?? new List<int>();
		if (callTrail.Contains(startAddress) || callTrail.Count > 4)
		{
			yield break;
		}
		List<int> newTrail = callTrail.Concat(new int[1] { startAddress }).ToList();
		bool prevCommandIsCmp = false;
		bool prevCommandIsBl = false;
		int i = startAddress;
		while (true)
		{
			string commandLine = parser.Parse(owner, i, 2).Trim().SplitLines()
				.Last()
				.Trim();
			if ((!prevCommandIsBl && commandLine.Length == 4 && commandLine.All("0123456789ABCDEFabcdef".Contains)) || commandLine.StartsWith("bx ") || (commandLine.StartsWith("pop ") && commandLine.Contains("pc")))
			{
				break;
			}
			if (recurse && commandLine.StartsWith("b") && !commandLine.StartsWith("bic "))
			{
				string destination = commandLine.Split('<').Last().Split('>')
					.First();
				if (destination.Length < 8 && destination.All("0123456789ABCDEFabcdef".Contains))
				{
					int nextStart = int.Parse(destination, NumberStyles.HexNumber);
					if ((!commandLine.StartsWith("bl ") || owner[nextStart + 1] != 181) && (prevCommandIsCmp || commandLine.IndexOf(" ") != 3))
					{
						foreach (var item in FindAllCommands(owner, parser, nextStart, registerSource, predicate, newTrail))
						{
							yield return item;
						}
					}
				}
				if (commandLine.StartsWith("b "))
				{
					break;
				}
			}
			string register = commandLine.Split(',').First().Split(' ')
				.Last();
			if (recurse && registerSource != null && commandLine.StartsWith("mov ") && commandLine.EndsWith(registerSource))
			{
				foreach (var item2 in FindAllCommands(owner, parser, i + 2, register, predicate, callTrail))
				{
					yield return item2;
				}
			}
			if ((registerSource == null || commandLine.Contains(registerSource)) && predicate(commandLine, registerSource))
			{
				yield return (address: i, register: register);
			}
			if (!(register == registerSource) && !(register == watchRegister))
			{
				prevCommandIsCmp = commandLine.StartsWith("cmp ");
				prevCommandIsBl = commandLine.StartsWith("bl ");
				i += 2;
				continue;
			}
			break;
		}
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		List<SortedSpan<int>> newInnerPointerSources = null;
		if (PointerSourcesForInnerElements != null)
		{
			newInnerPointerSources = new List<SortedSpan<int>> { newPointerSources };
			for (int i = 1; i < PointerSourcesForInnerElements.Count; i++)
			{
				newInnerPointerSources.Add(PointerSourcesForInnerElements[i]);
			}
		}
		return new ArrayRun(owner, FormatString, LengthFromAnchor, ParentOffset, Start, ElementCount, ElementContent, newPointerSources, newInnerPointerSources);
	}

	private static bool IsValidFieldNameCharacter(char c)
	{
		if (!char.IsLetterOrDigit(c))
		{
			return c == '_';
		}
		return true;
	}

	private static bool IsValidTableNameCharacter(char c)
	{
		if (!char.IsLetterOrDigit(c))
		{
			return c.IsAny('_', '.');
		}
		return true;
	}

	public static List<ArrayRunElementSegment> ParseSegments(string segments, IDataModel model)
	{
		return ParseSegments((ReadOnlySpan<char>)segments, model);
	}

	public static List<ArrayRunElementSegment> ParseSegments(ReadOnlySpan<char> segments, IDataModel model)
	{
		List<ArrayRunElementSegment> list = new List<ArrayRunElementSegment>();
		segments = segments.Trim();
		while (segments.Length > 0)
		{
			if (segments.StartsWith("["))
			{
				int subArrayClose = segments.MatchPairIndex('[', ']');
				if (subArrayClose == -1)
				{
					throw new ArrayRunParseException("Found unmatched open bracket ([).");
				}
				List<ArrayRunElementSegment> innerSegments = ParseSegments(segments.Slice(1, subArrayClose - 1), model);
				segments = segments.Slice(subArrayClose + 1);
				int repeatEnd = segments.IndexOf(' ');
				if (repeatEnd == -1)
				{
					repeatEnd = segments.Length;
				}
				if (!int.TryParse(segments.Slice(0, repeatEnd), out var innerCount))
				{
					throw new ArrayRunParseException($"Could not parse '{segments}' as a number.");
				}
				for (int i = 0; i < innerCount; i++)
				{
					list.AddRange(innerSegments);
				}
				segments = segments.Slice(repeatEnd);
				continue;
			}
			if (segments[0] == ' ')
			{
				segments = segments.Slice(1);
				continue;
			}
			int nameEnd;
			for (nameEnd = 0; nameEnd < segments.Length && IsValidFieldNameCharacter(segments[nameEnd]); nameEnd++)
			{
			}
			string name = segments.Slice(0, nameEnd).ToString();
			segments = segments.Slice(nameEnd);
			var (format, formatLength, segmentLength) = ExtractSingleFormat(segments, model);
			if (name == string.Empty && format != ElementContentType.Splitter)
			{
				throw new ArrayRunParseException($"expected name, but none was found: {segments}");
			}
			if (format == ElementContentType.PCS && segmentLength < 1)
			{
				throw new ArrayRunParseException("Cannot have 0-length text: " + name);
			}
			if (format == ElementContentType.PCS && segmentLength > 1000)
			{
				throw new ArrayRunParseException("Cannot have text longer than 1k bytes in a table: " + name);
			}
			if (format == ElementContentType.Integer && segments.Length > formatLength && segments[formatLength] != ' ')
			{
				segments = segments.Slice(formatLength);
				int elementCount;
				if (segments.StartsWith("|h"))
				{
					int endOfToken = segments.IndexOf(' ');
					if (endOfToken == -1)
					{
						endOfToken = segments.Length;
					}
					segments = segments.Slice(endOfToken).Trim();
					list.Add(new ArrayRunHexSegment(name, segmentLength));
				}
				else if (segments.StartsWith("|z"))
				{
					int endOfToken2 = segments.IndexOf(' ');
					if (endOfToken2 == -1)
					{
						endOfToken2 = segments.Length;
					}
					segments = segments.Slice(endOfToken2).Trim();
					list.Add(new ArrayRunSignedSegment(name, segmentLength));
				}
				else if (segments.StartsWith("|t"))
				{
					int endOfToken3 = segments.IndexOf(' ');
					if (endOfToken3 == -1)
					{
						endOfToken3 = segments.Length;
					}
					ReadOnlySpan<char> tupleContract = segments.Slice("|t".Length, endOfToken3 - "|t".Length);
					segments = segments.Slice(endOfToken3).Trim();
					list.Add(new ArrayRunTupleSegment(name, tupleContract.ToString(), segmentLength));
				}
				else if (segments.StartsWith("|comment="))
				{
					int endOfToken4 = segments.IndexOf(' ');
					if (endOfToken4 == -1)
					{
						endOfToken4 = segments.Length;
					}
					ReadOnlySpan<char> contract = segments.Slice("|comment=".Length, endOfToken4 - "|comment=".Length);
					segments = segments.Slice(endOfToken4).Trim();
					list.Add(new ArrayRunCommentSegment(name, contract.ToString()));
				}
				else if (segments.StartsWith("|c"))
				{
					int endOfToken5 = segments.IndexOf(' ');
					if (endOfToken5 == -1)
					{
						endOfToken5 = segments.Length;
					}
					segments = segments.Slice(endOfToken5).Trim();
					list.Add(new ArrayRunColorSegment(name));
				}
				else if (segments.StartsWith("|="))
				{
					int endOfToken6 = segments.IndexOf(' ');
					if (endOfToken6 == -1)
					{
						endOfToken6 = segments.Length;
					}
					ReadOnlySpan<char> contract2 = segments.Slice("|=".Length, endOfToken6 - "|=".Length);
					segments = segments.Slice(endOfToken6).Trim();
					list.Add(new ArrayRunCalculatedSegment(model, name, contract2.ToString()));
				}
				else if (segments.StartsWith("|python="))
				{
					int endOfToken7 = segments.IndexOf(' ');
					if (endOfToken7 == -1)
					{
						endOfToken7 = segments.Length;
					}
					ReadOnlySpan<char> contract3 = segments.Slice("|python=".Length, endOfToken7 - "|python=".Length);
					segments = segments.Slice(endOfToken7).Trim();
					list.Add(new ArrayRunPythonButtonSegment(model, name, contract3.ToString()));
				}
				else if (segments.StartsWith("|render="))
				{
					int endOfToken8 = segments.IndexOf(' ');
					if (endOfToken8 == -1)
					{
						endOfToken8 = segments.Length;
					}
					ReadOnlySpan<char> contract4 = segments.Slice("|render=".Length, endOfToken8 - "|render=".Length);
					segments = segments.Slice(endOfToken8).Trim();
					list.Add(new ArrayRunOffsetRenderSegment(name, contract4.ToString()));
				}
				else if (segments.StartsWith("|s="))
				{
					int endOfToken9 = segments.IndexOf(' ');
					if (endOfToken9 == -1)
					{
						endOfToken9 = segments.Length;
					}
					ReadOnlySpan<char> contract5 = segments.Slice(0, endOfToken9);
					segments = segments.Slice(endOfToken9).Trim();
					if (contract5.Count('(') != 1 || contract5.Count(')') != 1)
					{
						throw new ArrayRunParseException("Record format is s={name}({number}={enum}|...).");
					}
					list.Add(new ArrayRunRecordSegment(name, segmentLength, contract5.ToString()));
				}
				else if (int.TryParse(segments, out elementCount))
				{
					int endOfToken10 = segments.IndexOf(' ');
					if (endOfToken10 == -1)
					{
						endOfToken10 = segments.Length;
					}
					segments = segments.Slice(endOfToken10).Trim();
					list.Add(new ArrayRunEnumSegment(name, segmentLength, elementCount.ToString()));
				}
				else
				{
					int endOfToken11 = segments.IndexOf(' ');
					if (endOfToken11 == -1)
					{
						endOfToken11 = segments.Length;
					}
					ReadOnlySpan<char> enumName = segments.Slice(0, endOfToken11);
					segments = segments.Slice(endOfToken11).Trim();
					list.Add(new ArrayRunEnumSegment(name, segmentLength, enumName.ToString()));
				}
				continue;
			}
			if (format == ElementContentType.Pointer && formatLength > 2)
			{
				ArrayRunPointerSegment pointerSegment = new ArrayRunPointerSegment(model.FormatRunFactory, name, segments.Slice(1, formatLength - 2).ToString());
				if (!pointerSegment.IsInnerFormatValid)
				{
					throw new ArrayRunParseException("pointer format '" + pointerSegment.InnerFormat + "' was not understood.");
				}
				list.Add(pointerSegment);
				segments = segments.Slice(formatLength).Trim();
				continue;
			}
			switch (format)
			{
			case ElementContentType.BitArray:
			{
				ReadOnlySpan<char> sourceName = segments.Slice(BitArray.SharedFormatString.Length, formatLength - BitArray.SharedFormatString.Length);
				segments = segments.Slice(formatLength).Trim();
				list.Add(new ArrayRunBitArraySegment(name, segmentLength, sourceName.ToString()));
				continue;
			}
			case ElementContentType.Splitter:
				segments = segments.Slice(formatLength).Trim();
				list.Add(new ArrayRunSplitterSegment());
				continue;
			}
			segments = segments.Slice(formatLength).Trim();
			if (format == ElementContentType.Unknown)
			{
				format = ElementContentType.Integer;
				segmentLength = 1;
			}
			list.Add(new ArrayRunElementSegment(name, format, segmentLength, model.TextConverter));
		}
		return list;
	}

	private static (ElementContentType format, int formatLength, int segmentLength) ExtractSingleFormat(ReadOnlySpan<char> segments, IDataModel model)
	{
		if (segments.Length >= 2 && MemoryExtensions.Equals(segments.Slice(0, 2), PCSRun.SharedFormatString, StringComparison.Ordinal))
		{
			ElementContentType format = ElementContentType.PCS;
			int formatLength;
			for (formatLength = 2; formatLength < segments.Length && char.IsDigit(segments[formatLength]); formatLength++)
			{
			}
			if (int.TryParse(segments.Slice(2, formatLength - 2), out var segmentLength))
			{
				return (format: format, formatLength: formatLength, segmentLength: segmentLength);
			}
		}
		else
		{
			if (segments.StartsWith("|="))
			{
				return (format: ElementContentType.Integer, formatLength: 0, segmentLength: 0);
			}
			if (segments.StartsWith("|render="))
			{
				return (format: ElementContentType.Integer, formatLength: 0, segmentLength: 0);
			}
			if (segments.StartsWith("|comment="))
			{
				return (format: ElementContentType.Integer, formatLength: 0, segmentLength: 0);
			}
			if (segments.StartsWith("|python="))
			{
				return (format: ElementContentType.Integer, formatLength: 0, segmentLength: 0);
			}
			if (segments.StartsWith(":" + string.Empty + ":"))
			{
				return (format: ElementContentType.Integer, formatLength: 2, segmentLength: 4);
			}
			if (segments.StartsWith(":" + string.Empty + ".") || segments.StartsWith(".:"))
			{
				return (format: ElementContentType.Integer, formatLength: 2, segmentLength: 3);
			}
			if (segments.StartsWith(':'.ToString()))
			{
				return (format: ElementContentType.Integer, formatLength: 1, segmentLength: 2);
			}
			if (segments.StartsWith('.'.ToString()))
			{
				return (format: ElementContentType.Integer, formatLength: 1, segmentLength: 1);
			}
			if (segments.Length > 0 && segments[0] == '<')
			{
				int openCount = 1;
				int endIndex = 1;
				while (openCount > 0 && endIndex < segments.Length)
				{
					if (segments[endIndex] == '<')
					{
						openCount++;
					}
					else if (segments[endIndex] == '>')
					{
						openCount--;
					}
					endIndex++;
				}
				if (openCount > 0)
				{
					return (format: ElementContentType.Unknown, formatLength: 0, segmentLength: 0);
				}
				return (format: ElementContentType.Pointer, formatLength: endIndex, segmentLength: 4);
			}
			if (segments.StartsWith(BitArray.SharedFormatString))
			{
				int i;
				for (i = BitArray.SharedFormatString.Length; segments.Length > i && IsValidTableNameCharacter(segments[i]); i++)
				{
				}
				ReadOnlySpan<char> format2 = segments.Slice(0, i);
				string name = format2.Slice(BitArray.SharedFormatString.Length).ToString();
				int count = model.GetBitOptions(name)?.Count ?? 8;
				return (format: ElementContentType.BitArray, formatLength: format2.Length, segmentLength: (int)Math.Ceiling((double)count / 8.0));
			}
			if (segments.StartsWith("| "))
			{
				return (format: ElementContentType.Splitter, formatLength: 1, segmentLength: 0);
			}
		}
		return (format: ElementContentType.Unknown, formatLength: 0, segmentLength: 0);
	}

	private (string lengthFromAnchor, ParentOffset parentOffset, int elementCount) ParseLengthFromAnchor(ReadOnlySpan<char> length)
	{
		ParentOffset parentOffset = HavenSoft.HexManiac.Core.Models.Runs.ParentOffset.Parse(ref length);
		string lengthFromAnchor = length.ToString();
		int address = owner.GetAddressFromAnchor(new ModelDelta(), -1, lengthFromAnchor);
		if (address == -134217728)
		{
			if (owner.TryGetList(lengthFromAnchor, out ValidationList nameArray))
			{
				return (lengthFromAnchor: lengthFromAnchor, parentOffset: parentOffset, elementCount: nameArray.Count);
			}
			IReadOnlyList<int> constantLocations = owner.GetMatchedWords(lengthFromAnchor);
			if (constantLocations.Count > 0 && owner.GetNextRun(constantLocations[0]) is WordRun constant)
			{
				int elementCount = owner.ReadMultiByteValue(constant.Start, constant.Length) / constant.MultOffset - constant.ValueOffset;
				return (lengthFromAnchor: lengthFromAnchor, parentOffset: parentOffset, elementCount: elementCount);
			}
			return (lengthFromAnchor: lengthFromAnchor, parentOffset: parentOffset, elementCount: 1);
		}
		if (!(owner.GetNextRun(address) is ArrayRun run) || run.Start != address)
		{
			return (lengthFromAnchor: lengthFromAnchor, parentOffset: parentOffset, elementCount: 1);
		}
		return (lengthFromAnchor: lengthFromAnchor, parentOffset: parentOffset, elementCount: run.ElementCount + parentOffset.BeginningMargin + parentOffset.EndMargin);
	}

	private static bool CheckPointerFormat(IDataModel owner, int start)
	{
		int destination = owner.ReadPointer(start);
		if (destination == -134217728)
		{
			return true;
		}
		if (destination < 0 || destination >= owner.Count)
		{
			return false;
		}
		return true;
	}

	private static bool DataMatchesElementFormat(IDataModel owner, int start, IReadOnlyList<ArrayRunElementSegment> segments, int parentIndex, FormatMatchFlags flags, IFormattedRun nextAnchor)
	{
		foreach (ArrayRunElementSegment segment in segments)
		{
			if (start + segment.Length > owner.Count)
			{
				return false;
			}
			if (nextAnchor != null && start + segment.Length > nextAnchor.Start && nextAnchor is ArrayRun)
			{
				return false;
			}
			if (!DataMatchesSegmentFormat(owner, start, segment, flags, segments, parentIndex))
			{
				return false;
			}
			start += segment.Length;
		}
		return true;
	}

	public static bool DataMatchesSegmentFormat(IDataModel owner, int start, ArrayRunElementSegment segment, FormatMatchFlags flags, IReadOnlyList<ArrayRunElementSegment> sourceSegments, int parentIndex, bool deepCheck = true)
	{
		if (start < 0 || start >= owner.Count - segment.Length)
		{
			return false;
		}
		ArrayRunRecordSegment recSeg = segment as ArrayRunRecordSegment;
		if (recSeg != null)
		{
			int segmentOffset = sourceSegments.Until((ArrayRunElementSegment seg) => seg == segment).Sum((ArrayRunElementSegment seg) => seg.Length);
			int matchOffset = sourceSegments.Until((ArrayRunElementSegment seg) => seg.Name == recSeg.MatchField).Sum((ArrayRunElementSegment seg) => seg.Length);
			int matchLength = sourceSegments.FirstOrDefault((ArrayRunElementSegment seg) => seg.Name == recSeg.MatchField)?.Length ?? 1;
			int matchValue = owner.ReadMultiByteValue(start + matchOffset - segmentOffset, matchLength);
			segment = recSeg.CreateConcrete(owner.FormatRunFactory, owner.TextConverter, matchValue);
		}
		switch (segment.Type)
		{
		case ElementContentType.PCS:
		{
			if (segment.Length > 1)
			{
				int readLength = PCSString.ReadString(owner, start, allowCharacterRepeates: true, segment.Length);
				if (readLength < 1)
				{
					return false;
				}
				if (readLength > segment.Length)
				{
					return false;
				}
				if (Enumerable.Range(start, segment.Length).All((int i) => owner[i] == byte.MaxValue))
				{
					return false;
				}
			}
			if (!Enumerable.Range(start, segment.Length).All((int i) => owner[i] == 0 || owner[i] == byte.MaxValue) && flags.HasFlag(FormatMatchFlags.IsSingleSegment) && start % 4 == 0 && owner[start + segment.Length - 1] == 0 && owner[start + segment.Length] == 0)
			{
				int nextWordStart = (start + segment.Length + 3) / 4 * 4;
				if (Enumerable.Range(start + segment.Length, nextWordStart - start - segment.Length).Any((int i) => owner[i] != 0) || owner[nextWordStart] == 0)
				{
					return false;
				}
			}
			byte lastByteInText = owner[start + segment.Length - 1];
			bool lastByteIsReasonablEnd = lastByteInText == 0 || lastByteInText == byte.MaxValue;
			if (!flags.HasFlag(FormatMatchFlags.AllowJunkAfterText) && !lastByteIsReasonablEnd && flags.HasFlag(FormatMatchFlags.IsSingleSegment))
			{
				return false;
			}
			return true;
		}
		case ElementContentType.Integer:
			if (segment is ArrayRunEnumSegment enumSegment)
			{
				IReadOnlyList<string> options2 = enumSegment.GetOptions(owner);
				if (options2.Count == 0 || parentIndex == 0)
				{
					return true;
				}
				if (owner.TryGetList(enumSegment.EnumName, out ValidationList _))
				{
					return true;
				}
				int modelValue = owner.ReadMultiByteValue(start, segment.Length);
				if (segment.Length == 2 && (short)modelValue == -2)
				{
					return true;
				}
				return modelValue - enumSegment.ValueOffset < options2.Count;
			}
			if (flags.HasFlag(FormatMatchFlags.AllowJunkAfterText))
			{
				return true;
			}
			if (segment is ArrayRunHexSegment)
			{
				return true;
			}
			if (segment.Length >= 4 && owner[start + 3] >= 8)
			{
				return owner[start + 3] > 9;
			}
			return true;
		case ElementContentType.Pointer:
		{
			int destination = owner.ReadPointer(start);
			if (destination == -134217728)
			{
				return true;
			}
			if (0 > destination || destination > owner.Count)
			{
				return false;
			}
			if (segment is ArrayRunPointerSegment pointerSegment && deepCheck && !pointerSegment.DestinationDataMatchesPointerFormat(owner, new NoDataChangeDeltaModel(), start, destination, sourceSegments, parentIndex) && destination != 0)
			{
				return false;
			}
			return true;
		}
		case ElementContentType.BitArray:
		{
			ArrayRunBitArraySegment bitArraySegment = (ArrayRunBitArraySegment)segment;
			IReadOnlyList<string> options = bitArraySegment.GetOptions(owner);
			int bits = ((options != null) ? Enumerable.Count(options) : 0);
			bits %= 8;
			if (bits == 0)
			{
				return true;
			}
			return (byte)(owner[start + bitArraySegment.Length - 1] >> bits) == 0;
		}
		default:
			throw new NotImplementedException();
		}
	}
}
