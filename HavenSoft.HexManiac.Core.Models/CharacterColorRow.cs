using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>One row of the skin tone or clothes colour table: a name and three colours (main, shadow, highlight).</summary>
public class CharacterColorRow
{
	public int Index { get; }

	public string Name { get; }

	/// <summary>Main, shadow and highlight, as the GBA stores them.</summary>
	public IReadOnlyList<ushort> Colors { get; }

	public CharacterColorRow(int index, string name, IReadOnlyList<ushort> colors)
	{
		Index = index;
		Name = name ?? string.Empty;
		ushort[] copy = new ushort[3];
		for (int i = 0; i < copy.Length; i++)
		{
			if (colors == null)
			{
				break;
			}
			if (i >= colors.Count)
			{
				break;
			}
			copy[i] = colors[i];
		}
		Colors = copy;
	}

	public CharacterColorRow With(int index, string name)
	{
		return new CharacterColorRow(index, name, Colors);
	}
}
