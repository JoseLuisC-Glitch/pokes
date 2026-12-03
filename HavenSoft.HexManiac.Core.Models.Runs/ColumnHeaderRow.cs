using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.ViewModels;

namespace HavenSoft.HexManiac.Core.Models.Runs;

/// <summary>
/// Represents a horizontal row of labels.
/// Each entry is meant to label a column.
/// </summary>
public class ColumnHeaderRow : ViewModelCore
{
	public IReadOnlyList<ColumnHeader> ColumnHeaders { get; }

	public ColumnHeaderRow(ArrayRun source, int byteStart, int length)
	{
		List<ColumnHeader> headers = new List<ColumnHeader>();
		int currentByte = 0;
		int startIndex = 0;
		while (currentByte < byteStart)
		{
			currentByte += source.ElementContent[startIndex % source.ElementContent.Count].Length;
			startIndex++;
		}
		int initialPartialSegmentLength = currentByte - byteStart;
		if (initialPartialSegmentLength > 0)
		{
			startIndex--;
		}
		currentByte = 0;
		int i = 0;
		while (currentByte < length)
		{
			ArrayRunElementSegment segment = source.ElementContent[(startIndex + i) % source.ElementContent.Count];
			if (segment.Length != 0)
			{
				if (initialPartialSegmentLength != 0)
				{
					headers.Add(new ColumnHeader(segment.Name, initialPartialSegmentLength));
					currentByte += initialPartialSegmentLength;
				}
				else
				{
					headers.Add(new ColumnHeader(segment.Name, segment.Length));
					currentByte += segment.Length;
				}
				initialPartialSegmentLength = 0;
			}
			i++;
		}
		ColumnHeaders = headers;
	}

	public ColumnHeaderRow(int start, int length)
	{
		while (start < 0)
		{
			start += length;
		}
		string hex = "0123456789ABCDEF";
		ColumnHeader[] headers = new ColumnHeader[length];
		for (int i = 0; i < length; i++)
		{
			headers[i] = new ColumnHeader(hex[(start + i) % 16].ToString());
		}
		ColumnHeaders = headers;
	}

	public ColumnHeaderRow(string token, int length)
	{
		ColumnHeaders = new ColumnHeader[1]
		{
			new ColumnHeader(token, length)
		};
	}

	public static IReadOnlyList<ColumnHeaderRow> GetDefaultColumnHeaders(int columnCount, int startingDataIndex)
	{
		if (columnCount > 16 && columnCount % 16 != 0)
		{
			return new List<ColumnHeaderRow>();
		}
		if (columnCount < 16 && 16 % columnCount != 0)
		{
			return new List<ColumnHeaderRow>();
		}
		if (columnCount >= 16)
		{
			return new ColumnHeaderRow[1]
			{
				new ColumnHeaderRow(startingDataIndex, columnCount)
			};
		}
		return (from i in (16 / columnCount).Range()
			select new ColumnHeaderRow(columnCount * i + startingDataIndex, columnCount)).ToList();
	}
}
