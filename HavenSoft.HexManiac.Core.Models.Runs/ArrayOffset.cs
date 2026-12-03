namespace HavenSoft.HexManiac.Core.Models.Runs;

public class ArrayOffset
{
	/// <summary>
	/// Ranges from 0 to ElementCount
	/// </summary>
	public int ElementIndex { get; }

	/// <summary>
	/// Ranges from 0 to ElementContent.Count
	/// </summary>
	public int SegmentIndex { get; }

	/// <summary>
	/// The data address where the current segment starts. Ranges from n to n+ElementContent[SegmentIndex].Length.
	/// </summary>
	public int SegmentStart { get; }

	/// <summary>
	/// The index into the current segment. 0 means the start of the segment.
	/// </summary>
	public int SegmentOffset { get; }

	public ArrayOffset(int elementIndex, int segmentIndex, int segmentStart, int segmentOffset)
	{
		ElementIndex = elementIndex;
		SegmentIndex = segmentIndex;
		SegmentStart = segmentStart;
		SegmentOffset = segmentOffset;
	}
}
