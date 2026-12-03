using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>A line of sprites in a gallery. The galleries are lists of rows so the view can virtualize them.</summary>
public class SpriteGalleryRow
{
	public IReadOnlyList<SpriteGalleryItem> Items { get; }

	public SpriteGalleryRow(IReadOnlyList<SpriteGalleryItem> items)
	{
		Items = items;
	}

	/// <summary>How many sprites fit side by side in <paramref name="width" /> (at least one).</summary>
	public static int ColumnsFor(double width, double itemWidth)
	{
		if (itemWidth <= 0.0)
		{
			return 1;
		}
		return Math.Max(1, (int)Math.Floor((width - 20.0) / itemWidth));
	}

	/// <summary>Lays out the sprites that aren't filtered out in rows of <paramref name="columns" /> sprites.</summary>
	public static List<SpriteGalleryRow> Chunk(IEnumerable<SpriteGalleryItem> items, int columns)
	{
		columns = Math.Max(1, columns);
		List<SpriteGalleryRow> rows = new List<SpriteGalleryRow>();
		List<SpriteGalleryItem> current = new List<SpriteGalleryItem>(columns);
		foreach (SpriteGalleryItem item in items)
		{
			if (!item.IsFilteredOut)
			{
				current.Add(item);
				if (current.Count >= columns)
				{
					rows.Add(new SpriteGalleryRow(current));
					current = new List<SpriteGalleryItem>(columns);
				}
			}
		}
		if (current.Count > 0)
		{
			rows.Add(new SpriteGalleryRow(current));
		}
		return rows;
	}
}
