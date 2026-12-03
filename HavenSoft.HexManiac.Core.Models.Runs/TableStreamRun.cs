using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HavenSoft.HexManiac.Core.ViewModels;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class TableStreamRun : BaseRun, IStreamRun, IFormattedRun, ISearchTreePayload, ITableRun, IAppendToBuilderRun, IUpdateFromParentRun
{
	private readonly IDataModel model;

	private readonly IStreamEndStrategy endStream;

	private string cachedCurrentString;

	private int currentCachedStartIndex = -1;

	private int currentCachedIndex = -1;

	public bool CanAppend
	{
		get
		{
			if (!(endStream is FixedLengthStreamStrategy))
			{
				return !(endStream is DynamicStreamStrategy);
			}
			return false;
		}
	}

	/// <summary>The most elements the stream can have, when the count is kept in a bit field of the parent (a count of two bits can't go past 3); int.MaxValue otherwise.</summary>
	public int MaxElementCount
	{
		get
		{
			if (!(endStream is LengthFromParentStreamStrategy parentLength))
			{
				return int.MaxValue;
			}
			return parentLength.MaxCount(this);
		}
	}

	public bool AllowsZeroElements => endStream is EndCodeStreamStrategy;

	string IUpdateFromParentRun.RepointContentShortName => "Table";

	public IReadOnlyList<IPixelViewModel> Visualizations => new List<IPixelViewModel>();

	public ITextPreProcessor PreFormatter { get; }

	public int ElementCount { get; }

	public int ElementLength { get; }

	public IReadOnlyList<string> ElementNames { get; } = new List<string>();

	public IReadOnlyList<ArrayRunElementSegment> ElementContent { get; }

	public override int Length { get; }

	public override string FormatString { get; }

	public static bool TryParseTableStream(IDataModel model, int start, SortedSpan<int> sources, string fieldName, string content, IReadOnlyList<ArrayRunElementSegment> sourceSegments, out TableStreamRun tableStream)
	{
		return TryParseTableStream(model, start, sources, fieldName, content, sourceSegments, validate: true, out tableStream);
	}

	public static bool TryParseTableStream(IDataModel model, int start, SortedSpan<int> sources, string fieldName, string content, IReadOnlyList<ArrayRunElementSegment> sourceSegments, bool validate, out TableStreamRun tableStream)
	{
		tableStream = null;
		if (!TryParseSegmentsAndEndStrategy(model, fieldName, content, sourceSegments, out List<ArrayRunElementSegment> segments, out IStreamEndStrategy endStream))
		{
			return false;
		}
		return TryBuildTableStream(model, start, sources, fieldName, content, segments, endStream, validate, out tableStream);
	}

	public static bool TryParseSegmentsAndEndStrategy(IDataModel model, string fieldName, string content, IReadOnlyList<ArrayRunElementSegment> sourceSegments, out List<ArrayRunElementSegment> segments, out IStreamEndStrategy endStream)
	{
		segments = null;
		endStream = null;
		if (content.Length < 4 || content[0] != '[')
		{
			return false;
		}
		int close = content.LastIndexOf(']');
		if (close == -1)
		{
			return false;
		}
		try
		{
			string segmentContent = content.Substring(1, close - 1);
			segments = ArrayRun.ParseSegments(segmentContent, model);
			endStream = ParseEndStream(model, fieldName, content.Substring(close + 1), segments, sourceSegments);
			if (endStream == null)
			{
				return false;
			}
			if (segments.Count == 0)
			{
				return false;
			}
		}
		catch (ArrayRunParseException)
		{
			return false;
		}
		return true;
	}

	public static bool TryBuildTableStream(IDataModel model, int start, SortedSpan<int> sources, string fieldName, string content, IReadOnlyList<ArrayRunElementSegment> preParsedSegments, IStreamEndStrategy endStream, bool validate, out TableStreamRun tableStream)
	{
		tableStream = new TableStreamRun(model, start, sources, content, preParsedSegments, endStream);
		if (start < 0)
		{
			return false;
		}
		if (model.GetUnmappedSourcesToAnchor(fieldName).Count > 0)
		{
			if (tableStream.ElementCount <= 0)
			{
				return tableStream.endStream is EndCodeStreamStrategy;
			}
			return true;
		}
		if (!validate)
		{
			return true;
		}
		int mostElementsCount = (int)Math.Ceiling((double)tableStream.ElementCount * 0.85);
		return DataMatches(model, tableStream, mostElementsCount);
	}

	public static bool DataMatches(IDataModel model, TableStreamRun tableStream, int elementsCount)
	{
		for (int i = 0; i < elementsCount; i++)
		{
			int subStart = tableStream.Start + tableStream.ElementLength * i;
			for (int j = 0; j < tableStream.ElementContent.Count; j++)
			{
				if (!ArrayRun.DataMatchesSegmentFormat(model, subStart, tableStream.ElementContent[j], (ArrayRun.FormatMatchFlags)0, tableStream.ElementContent, i, deepCheck: false))
				{
					return false;
				}
				subStart += tableStream.ElementContent[j].Length;
			}
		}
		if (tableStream.ElementCount <= 0)
		{
			return tableStream.AllowsZeroElements;
		}
		return true;
	}

	public static bool TryWriteNewEndToken(ModelDelta token, ref TableStreamRun tableStream)
	{
		if (!(tableStream.endStream is EndCodeStreamStrategy strategy))
		{
			return false;
		}
		for (int i = 0; i < strategy.EndCode.Count; i++)
		{
			token.ChangeData(tableStream.model, tableStream.Start + i, strategy.EndCode[i]);
		}
		tableStream = (TableStreamRun)tableStream.Clone(tableStream.PointerSources);
		return true;
	}

	/// <summary>
	/// ]3      -&gt; FixedLength
	/// ]!00    -&gt; EndCode
	/// ]/field -&gt; LengthFromParent
	/// ]?      -&gt; Dynamic
	/// </summary>
	public static IStreamEndStrategy ParseEndStream(IDataModel model, string fieldName, string endToken, IReadOnlyList<ArrayRunElementSegment> childSegments, IReadOnlyList<ArrayRunElementSegment> parentSegments)
	{
		if (int.TryParse(endToken, out var number))
		{
			return new FixedLengthStreamStrategy(number);
		}
		if (endToken.StartsWith("!") && endToken.Length % 2 == 1 && endToken.Substring(1).All("0123456789ABCDEFabcdef".Contains))
		{
			if (endToken.Length == 1)
			{
				return null;
			}
			return new EndCodeStreamStrategy(model, endToken.Substring(1).ToUpper());
		}
		if (endToken == "?")
		{
			return new DynamicStreamStrategy(model, childSegments);
		}
		string[] tokens = endToken.Split("/");
		if (tokens.Length == 2)
		{
			return new LengthFromParentStreamStrategy(model, tokens, fieldName, parentSegments);
		}
		return null;
	}

	public TableStreamRun(IDataModel model, int start, SortedSpan<int> sources, string formatString, IReadOnlyList<ArrayRunElementSegment> parsedSegments, IStreamEndStrategy endStream)
		: this(model, start, sources, formatString, parsedSegments, endStream, -1)
	{
	}

	public TableStreamRun(IDataModel model, int start, SortedSpan<int> sources, string formatString, IReadOnlyList<ArrayRunElementSegment> parsedSegments, IStreamEndStrategy endStream, int elementCountOverride)
		: base(start, sources)
	{
		if (parsedSegments == null)
		{
			parsedSegments = ArrayRun.ParseSegments(formatString.Substring(1, formatString.Length - 2), model);
		}
		this.model = model;
		ElementContent = parsedSegments;
		this.endStream = endStream;
		ElementLength = parsedSegments.Sum((ArrayRunElementSegment segment) => segment.Length);
		ElementCount = ((elementCountOverride >= 0) ? elementCountOverride : endStream.GetCount(this, start, ElementLength, sources));
		Length = ElementLength * ElementCount + endStream.ExtraLength;
		FormatString = formatString;
	}

	public override IDataFormat CreateDataFormat(IDataModel data, int index)
	{
		int naturalLength = ElementCount * ElementLength;
		int naturalStop = Start + naturalLength;
		if (index >= naturalStop)
		{
			return new EndStream(naturalStop, index - naturalStop, Length - naturalLength);
		}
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
			IDataFormat pcsFormat = PCSRun.CreatePCSFormat(data, offsets.SegmentStart, index, cachedCurrentString);
			if (offsets.SegmentIndex == 0)
			{
				return new StreamEndDecorator(pcsFormat);
			}
			return pcsFormat;
		}
		IDataFormat format = this.CreateSegmentDataFormat(data, index);
		if (offsets.SegmentIndex == 0)
		{
			return new StreamEndDecorator(format);
		}
		return format;
	}

	protected override BaseRun Clone(SortedSpan<int> newPointerSources)
	{
		return new TableStreamRun(model, Start, newPointerSources, FormatString, ElementContent, endStream, ElementCount);
	}

	public string SerializeRun()
	{
		if (endStream is FixedLengthStreamStrategy { Count: 1 })
		{
			return SerializeSingleElementStream();
		}
		StringBuilder builder = new StringBuilder();
		AppendTo(model, builder, Start, ElementLength * ElementCount, 0);
		string[] lines = builder.ToString().Split(Environment.NewLine);
		return string.Join(Environment.NewLine, lines.Select((string line) =>
		{
			if (line.Length == 0)
			{
				return line;
			}
			return (line[0] != '+') ? line : line.Substring(1);
		}).ToArray());
	}

	IStreamRun IStreamRun.DeserializeRun(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out IReadOnlyList<int> movedChildren)
	{
		TableStreamRun result = DeserializeRun(content, token, out changedOffsets, out List<int> children);
		movedChildren = children;
		return result;
	}

	public TableStreamRun DeserializeRunFromZero(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out List<int> movedChildren)
	{
		return DeserializeRun(content, token, 0, out changedOffsets, out movedChildren);
	}

	public TableStreamRun DeserializeRun(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out List<int> movedChildren)
	{
		return DeserializeRun(content, token, ElementCount, out changedOffsets, out movedChildren);
	}

	private TableStreamRun DeserializeRun(string content, ModelDelta token, int lengthOverride, out IReadOnlyList<int> changedOffsets, out List<int> movedChildren)
	{
		if (endStream is FixedLengthStreamStrategy { Count: 1 })
		{
			return DeserializeSingleElementStream(content, token, out changedOffsets, out movedChildren);
		}
		TableStreamRun self = this;
		if (lengthOverride != ElementCount)
		{
			self = new TableStreamRun(model, Start, PointerSources, FormatString, ElementContent, endStream, lengthOverride);
		}
		List<int> changedAddresses = new List<int>();
		string[] lines = (from line in content.Split(new char[2] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
			where !line.Trim().StartsWith("#")
			select line).ToArray();
		if (lines.Length == 0 && !AllowsZeroElements)
		{
			lines = content.Split(Environment.NewLine);
		}
		TableStreamRun newRun = self;
		int appendCount = Math.Max(lines.Length, 1) - lengthOverride;
		if (lines.Length != lengthOverride)
		{
			newRun = (TableStreamRun)self.Append(token, appendCount);
		}
		int start = newRun.Start;
		for (int i = 0; i < newRun.ElementCount; i++)
		{
			List<string> tokens = Tokenize((lines.Length > i) ? lines[i] : string.Empty);
			int segmentOffset = 0;
			List<ArrayRunElementSegment> elementContent = ElementContent.Where((ArrayRunElementSegment c) => c.Length != 0).ToList();
			for (int j = 0; j < elementContent.Count; j++)
			{
				string data = ((j < tokens.Count) ? tokens[j] : string.Empty);
				if (j == elementContent.Count - 1 && tokens.Count > elementContent.Count)
				{
					data = data + " " + " ".Join(tokens.Skip(j + 1));
				}
				if (elementContent[j].Write(elementContent, model, token, start + segmentOffset, ref data))
				{
					int storedValue = model.ReadMultiByteValue(start, elementContent[j].Length);
					if (endStream is EndCodeStreamStrategy endCode && j == 0 && elementContent[j].Length == endCode.ExtraLength && storedValue == endCode.EndCode.ReadMultiByteValue(0, endCode.ExtraLength))
					{
						model.WriteMultiByteValue(start + segmentOffset, elementContent[j].Length, token, storedValue + 1);
					}
					changedAddresses.Add(start + segmentOffset);
				}
				if (data.Length > 0)
				{
					tokens.Insert(j + 1, data);
				}
				segmentOffset += elementContent[j].Length;
			}
			start += ElementLength;
		}
		if (endStream is EndCodeStreamStrategy endCode2 && !(token is NoDataChangeDeltaModel))
		{
			token.ChangeData(model, start, endCode2.EndCode);
		}
		changedOffsets = changedAddresses;
		movedChildren = new List<int>();
		return newRun;
	}

	public IReadOnlyList<byte> CreateDefault()
	{
		if (endStream is EndCodeStreamStrategy endcode)
		{
			return endcode.EndCode;
		}
		return new byte[0];
	}

	private string SerializeSingleElementStream()
	{
		StringBuilder result = new StringBuilder();
		int offset = Start;
		int longestLabel = ElementContent.Select((ArrayRunElementSegment seg) => seg.Name.Length).Max();
		for (int i = 0; i < ElementContent.Count; i++)
		{
			ArrayRunElementSegment segment = ElementContent[i];
			int rawValue = model.ReadMultiByteValue(offset, segment.Length);
			string value = rawValue.ToString();
			if (segment is ArrayRunEnumSegment enumSeg)
			{
				List<string> options = enumSeg.GetOptions(model).ToList();
				if (options.Count > rawValue)
				{
					value = options[rawValue];
				}
			}
			else if (segment is ArrayRunTupleSegment tupSeg)
			{
				value = tupSeg.ToText(model, offset);
			}
			else if (segment is ArrayRunHexSegment)
			{
				value = "0x" + rawValue.ToString("X" + segment.Length * 2);
			}
			else if (segment.Type == ElementContentType.Pointer)
			{
				int pointerValue = rawValue - 134217728;
				value = $"<{pointerValue:X6}>";
				if (pointerValue == -134217728)
				{
					value = "<null>";
				}
			}
			else if (segment.Type == ElementContentType.PCS)
			{
				value = model.TextConverter.Convert(model, offset, segment.Length);
			}
			else if (segment.Length == 0)
			{
				continue;
			}
			StringBuilder stringBuilder = result;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(3, 2, stringBuilder);
			handler.AppendFormatted(segment.Name.PadRight(longestLabel));
			handler.AppendLiteral(" : ");
			handler.AppendFormatted(value);
			stringBuilder.Append(ref handler);
			if (i < ElementContent.Count - 1)
			{
				result.AppendLine();
			}
			offset += segment.Length;
		}
		return result.ToString();
	}

	private TableStreamRun DeserializeSingleElementStream(string content, ModelDelta token, out IReadOnlyList<int> changedOffsets, out List<int> movedChildren)
	{
		movedChildren = new List<int>();
		string[] fields = content.SplitLines();
		int segmentOffset = 0;
		int fieldIndex = 0;
		List<int> changeAddresses = new List<int>();
		HashSet<int> changedSegments = new HashSet<int>();
		List<int> unwritten = ElementContent.Count.Range().ToList();
		for (int j = 0; j < ElementContent.Count; j++)
		{
			for (; fieldIndex < fields.Length && string.IsNullOrWhiteSpace(fields[fieldIndex]); fieldIndex++)
			{
			}
			if (fieldIndex >= fields.Length)
			{
				break;
			}
			string data = ((j < fields.Length) ? fields[fieldIndex].Split(new char[1] { ':' }, 2).Last().Trim() : string.Empty);
			if (ElementContent[j].Write(ElementContent, model, token, Start + segmentOffset, ref data))
			{
				changeAddresses.Add(Start + segmentOffset);
				changedSegments.Add(j);
			}
			segmentOffset += ElementContent[j].Length;
			fieldIndex++;
			unwritten.Remove(j);
		}
		segmentOffset = 0;
		for (int i = 0; i < ElementContent.Count; i++)
		{
			ArrayRunElementSegment seg = ElementContent[i];
			if (unwritten.Contains(i))
			{
				if (seg.Type == ElementContentType.Pointer)
				{
					model.UpdateArrayPointer(token, seg, ElementContent, 0, Start + segmentOffset, -134217728);
				}
				if (seg.Type == ElementContentType.Integer)
				{
					model.WriteMultiByteValue(Start + segmentOffset, seg.Length, token, 0);
				}
				changeAddresses.Add(Start + segmentOffset);
				changedSegments.Add(i);
			}
			segmentOffset += seg.Length;
		}
		segmentOffset = 0;
		for (int k = 0; k < ElementContent.Count; k++)
		{
			ArrayRunElementSegment seg2 = ElementContent[k];
			if (seg2 is ArrayRunPointerSegment && !unwritten.Contains(k))
			{
				int subStart = model.ReadPointer(Start + segmentOffset);
				if (model.GetNextRun(subStart) is IUpdateFromParentRun childRun)
				{
					IUpdateFromParentRun newChild = childRun;
					foreach (int i2 in changedSegments)
					{
						newChild = newChild.UpdateFromParent(token, i2, Start + segmentOffset);
					}
					if (newChild != childRun && newChild != null)
					{
						model.ObserveRunWritten(token, newChild);
						movedChildren.Add(newChild.Start);
					}
				}
			}
			segmentOffset += seg2.Length;
		}
		changedOffsets = changeAddresses;
		return this;
	}

	public static List<string> Tokenize(string line)
	{
		List<string> tokens = new List<string>(line.Split(new string[1] { " " }, StringSplitOptions.RemoveEmptyEntries));
		for (int i = 0; i < tokens.Count; i++)
		{
			if (tokens[i].EndsWith(","))
			{
				tokens[i] = tokens[i].Substring(0, tokens[i].Length - 1);
			}
		}
		Recombine(tokens, "\"", "\"");
		Recombine(tokens, "(", ")");
		string comment = '#'.ToString();
		return tokens.Where((string token) => !token.StartsWith(comment)).ToList();
	}

	public static void Recombine(IList<string> tokens, string startToken, string endToken)
	{
		for (int i = 0; i < tokens.Count - 1; i++)
		{
			if (tokens[i].StartsWith(startToken) != tokens[i].EndsWith(endToken))
			{
				int index = i;
				tokens[index] = tokens[index] + " " + tokens[i + 1];
				tokens.RemoveAt(i + 1);
				i--;
			}
		}
	}

	public bool DependsOn(string anchorName)
	{
		return ITableRunExtensions.DependsOn(this, anchorName);
	}

	public IReadOnlyList<AutocompleteItem> GetAutoCompleteOptions(string line, int caretLineIndex, int caretCharacterIndex)
	{
		if (endStream is FixedLengthStreamStrategy { Count: 1 })
		{
			return GetAutoCompleteOptionsForSingleElementStream(line, caretCharacterIndex);
		}
		List<AutocompleteItem> results = new List<AutocompleteItem>();
		if (line.Trim().Length == 0)
		{
			return results;
		}
		string line2 = line.Substring(0, caretCharacterIndex);
		string lineEnd = line.Substring(caretCharacterIndex);
		List<string> tokens = Tokenize(line2);
		List<ArrayRunElementSegment> content = ElementContent.Where((ArrayRunElementSegment seg) => !(seg is ArrayRunCommentSegment)).ToList();
		if (content.Count < tokens.Count)
		{
			return results;
		}
		ArrayRunElementSegment targetSegment = content[Math.Max(0, tokens.Count - 1)];
		string currentToken = ((tokens.Count == 0) ? string.Empty : tokens[tokens.Count - 1]);
		if (targetSegment is ArrayRunEnumSegment enumSegment)
		{
			if (currentToken.StartsWith("\""))
			{
				currentToken = currentToken.Substring(1);
			}
			if (currentToken.EndsWith("\""))
			{
				currentToken = currentToken.Substring(0, currentToken.Length - 1);
			}
			IEnumerable<string> optionText = enumSegment.GetBestOptions(model, currentToken);
			results.AddRange(CreateEnumAutocompleteOptions(tokens, optionText, lineEnd));
		}
		else if (targetSegment is ArrayRunTupleSegment tupleGroup)
		{
			List<string> tupleTokens = currentToken.Split(" ").ToList();
			if (tupleTokens[0].StartsWith("("))
			{
				tupleTokens[0] = tupleTokens[0].Substring(1);
			}
			Recombine(tupleTokens, "\"", "\"");
			List<TupleSegment> visibleTupleElements = tupleGroup.Elements.Where((TupleSegment element) => !string.IsNullOrEmpty(element.Name)).ToList();
			string optionToken = tupleTokens.Last();
			if (visibleTupleElements.Count >= tupleTokens.Count)
			{
				TupleSegment tupleToken = visibleTupleElements[tupleTokens.Count - 1];
				if (optionToken.StartsWith("\""))
				{
					optionToken = optionToken.Substring(1);
				}
				if (optionToken.EndsWith("\""))
				{
					optionToken = optionToken.Substring(0, optionToken.Length - 1);
				}
				if (!string.IsNullOrEmpty(tupleToken.SourceName))
				{
					IEnumerable<string> optionText2 = ArrayRunEnumSegment.GetBestOptions(ArrayRunEnumSegment.GetOptions(model, tupleToken.SourceName), optionToken);
					results.AddRange(CreateTupleEnumAutocompleteOptions(tokens, tupleGroup, tupleTokens, optionText2, lineEnd));
				}
				else if (tupleToken.BitWidth == 1)
				{
					IEnumerable<string> options = new string[2] { "false", "true" }.Where((string option) => option.MatchesPartial(optionToken));
					results.AddRange(CreateTupleEnumAutocompleteOptions(tokens, tupleGroup, tupleTokens, options, lineEnd));
				}
			}
		}
		return results;
	}

	private IReadOnlyList<AutocompleteItem> GetAutoCompleteOptionsForSingleElementStream(string line, int caretIndex)
	{
		List<AutocompleteItem> results = new List<AutocompleteItem>();
		string lineStart = line.Substring(0, caretIndex);
		string lineEnd = line.Substring(caretIndex);
		if (((IEnumerable<char>)lineStart).Count(':') != 1)
		{
			return results;
		}
		string fieldName = lineStart.Split(':')[0].Trim();
		string currentContent = lineStart.Split(':')[1].Trim();
		ArrayRunElementSegment field = ElementContent.Where((ArrayRunElementSegment segment) => segment.Name == fieldName).FirstOrDefault();
		if (field == null)
		{
			return null;
		}
		if (field is ArrayRunEnumSegment enumSegment)
		{
			IEnumerable<string> optionText = from option in enumSegment.GetOptions(model)
				where option.MatchesPartial(currentContent)
				select option;
			results.AddRange(CreateSingleElementEnumAutocompleteOptions(lineEnd, fieldName, optionText));
		}
		else if (field is ArrayRunTupleSegment tupleGroup)
		{
			List<string> tupleTokens = currentContent.Split(" ").ToList();
			Recombine(tupleTokens, "\"", "\"");
			if (tupleTokens[0].StartsWith("("))
			{
				tupleTokens[0] = tupleTokens[0].Substring(1);
			}
			List<TupleSegment> visibleTupleElements = tupleGroup.Elements.Where((TupleSegment element) => !string.IsNullOrEmpty(element.Name)).ToList();
			if (visibleTupleElements.Count >= tupleTokens.Count)
			{
				TupleSegment tupleToken = visibleTupleElements[tupleTokens.Count - 1];
				string optionToken = tupleTokens.Last();
				if (optionToken.StartsWith("\""))
				{
					optionToken = optionToken.Substring(1);
				}
				if (optionToken.EndsWith("\""))
				{
					optionToken = optionToken.Substring(0, optionToken.Length - 1);
				}
				tupleTokens = tupleTokens.Take(tupleTokens.Count - 1).ToList();
				if (!string.IsNullOrEmpty(tupleToken.SourceName))
				{
					IEnumerable<string> optionText2 = from option in ArrayRunEnumSegment.GetOptions(model, tupleToken.SourceName)
						where option.MatchesPartial(optionToken)
						select option;
					results.AddRange(CreateTupleEnumSingleElementAutocompleteOptions(fieldName, tupleGroup, tupleTokens, optionText2, lineEnd));
				}
				else if (tupleToken.BitWidth == 1)
				{
					IEnumerable<string> optionText3 = new string[2] { "false", "true" }.Where((string option) => option.MatchesPartial(optionToken));
					results.AddRange(CreateTupleEnumSingleElementAutocompleteOptions(fieldName, tupleGroup, tupleTokens, optionText3, lineEnd));
				}
			}
		}
		return results;
	}

	private IEnumerable<AutocompleteItem> CreateEnumAutocompleteOptions(IReadOnlyList<string> tokens, IEnumerable<string> optionText, string lineEnd)
	{
		foreach (string option in optionText)
		{
			string newLine = ", ".Join(tokens.Take(tokens.Count - 1));
			if (newLine.Length > 0)
			{
				newLine += ", ";
			}
			newLine += option;
			newLine += lineEnd;
			if (Tokenize(newLine).Count < ElementContent.Where((ArrayRunElementSegment seg) => !(seg is ArrayRunCommentSegment)).Count())
			{
				newLine += ", ";
			}
			yield return new AutocompleteItem(option, newLine);
		}
	}

	private IEnumerable<AutocompleteItem> CreateTupleEnumAutocompleteOptions(IReadOnlyList<string> tokens, ArrayRunTupleSegment tupleGroup, List<string> tupleTokens, IEnumerable<string> optionText, string lineEnd)
	{
		foreach (string option in optionText)
		{
			string newLine = ", ".Join(tokens.Take(tokens.Count - 1));
			List<string> previousTokens = tupleTokens.Take(tupleTokens.Count - 1).ToList();
			newLine += tupleGroup.ConstructAutocompleteLine(previousTokens, option);
			string thisLineEnd = lineEnd.Trim();
			if (thisLineEnd.StartsWith(")"))
			{
				thisLineEnd = thisLineEnd.Substring(1);
			}
			newLine += thisLineEnd;
			if (Tokenize(newLine).Count < ElementContent.Count)
			{
				newLine += ", ";
			}
			yield return new AutocompleteItem(option, newLine);
		}
	}

	private static IEnumerable<AutocompleteItem> CreateSingleElementEnumAutocompleteOptions(string lineEnd, string fieldName, IEnumerable<string> optionText)
	{
		foreach (string option in optionText)
		{
			string newLine = fieldName + ": " + option + lineEnd;
			yield return new AutocompleteItem(option, newLine);
		}
	}

	private static IEnumerable<AutocompleteItem> CreateTupleEnumSingleElementAutocompleteOptions(string fieldName, ArrayRunTupleSegment tupleSegment, List<string> previousTupleElements, IEnumerable<string> optionText, string lineEnd)
	{
		foreach (string option in optionText)
		{
			string newLine = fieldName + ": ";
			newLine += tupleSegment.ConstructAutocompleteLine(previousTupleElements, option);
			newLine += lineEnd;
			yield return new AutocompleteItem(option, newLine);
		}
	}

	public ITableRun Append(ModelDelta token, int length)
	{
		return endStream.Append(this, token, length);
	}

	public void AppendTo(IDataModel model, StringBuilder builder, int start, int length, int depth)
	{
		ITableRunExtensions.AppendTo(this, model, builder, start, length, depth);
		if (start + length >= Start + Length && endStream is EndCodeStreamStrategy)
		{
			builder.Append(Environment.NewLine + "[]");
		}
	}

	public void Clear(IDataModel model, ModelDelta changeToken, int start, int length)
	{
		ITableRunExtensions.Clear(this, model, changeToken, start, length);
	}

	public IEnumerable<(int, int)> Search(string baseName, int index)
	{
		return this.Search(model, baseName, index);
	}

	public ITableRun Duplicate(int start, SortedSpan<int> pointerSources, IReadOnlyList<ArrayRunElementSegment> segments)
	{
		int closeSegments = FormatString.LastIndexOf(']');
		string endToken = FormatString.Substring(closeSegments + 1);
		string format = segments.Select((ArrayRunElementSegment segment) => segment.SerializeFormat).Aggregate((string a, string b) => a + " " + b);
		format = "[" + format + "]" + endToken;
		return new TableStreamRun(model, start, pointerSources, format, segments, endStream);
	}

	IUpdateFromParentRun IUpdateFromParentRun.UpdateFromParent(ModelDelta token, int parentSegmentChange, int pointerSource)
	{
		return UpdateFromParent(token, parentSegmentChange, pointerSource);
	}

	public TableStreamRun UpdateFromParent(ModelDelta token, int parentSegmentChange, int pointerSource)
	{
		if (!(endStream is LengthFromParentStreamStrategy strategy))
		{
			return this;
		}
		return strategy.UpdateFromParentStream(this, token, parentSegmentChange);
	}
}
