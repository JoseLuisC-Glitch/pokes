using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// Which palette slots (0 to 15) of one kind of picture receive the colours of the chosen skin tone, clothes colour and secondary colour.
/// A slot of -1 is not used by that colour. The skin has four slots: main, shadow, highlight and the outline the game makes from the shadow.
/// The clothes and the secondary colour (the red parts of Brendan and May) have three: main, shadow and highlight.
/// </summary>
public class CharacterRole
{
	public const int Male = 0;

	public const int Female = 1;

	public const int OverworldContext = 0;

	public const int TrainerPicContext = 1;

	public const int ReflectionContext = 2;

	public const int SkinSlots = 4;

	public const int ClothesSlots = 3;

	public const int SecondarySlots = 3;

	public int Gender { get; }

	public int Context { get; }

	/// <summary>Main, shadow, highlight, outline.</summary>
	public IReadOnlyList<int> Skin { get; }

	/// <summary>Main, shadow, highlight.</summary>
	public IReadOnlyList<int> Clothes { get; }

	/// <summary>Main, shadow, highlight (all -1 for a ROM that has no secondary colour table).</summary>
	public IReadOnlyList<int> Secondary { get; }

	public string GenderName
	{
		get
		{
			if (Gender != 0)
			{
				return "Girl";
			}
			return "Boy";
		}
	}

	public CharacterRole(int gender, int context, IReadOnlyList<int> skin, IReadOnlyList<int> clothes, IReadOnlyList<int> secondary = null)
	{
		Gender = gender;
		Context = context;
		Skin = Pad(skin, 4);
		Clothes = Pad(clothes, 3);
		Secondary = Pad(secondary, 3);
	}

	private static int[] Pad(IReadOnlyList<int> slots, int length)
	{
		int[] result = new int[length];
		for (int i = 0; i < length; i++)
		{
			result[i] = ((slots != null && i < slots.Count) ? slots[i] : (-1));
		}
		return result;
	}

	public static string ContextName(int context)
	{
		return context switch
		{
			0 => "overworld sprites", 
			1 => "trainer pictures (front and back)", 
			2 => "reflection in water", 
			_ => $"picture type {context}", 
		};
	}

	/// <summary>
	/// The darkest skin colour, the outline of the skin parts. The game makes it from the shadow: nine sixteenths of every channel, in whole GBA steps.
	/// </summary>
	public static ushort OutlineFromShadow(ushort shadow)
	{
		var (red, green, blue) = GbaColor.Unpack(shadow);
		return GbaColor.Pack(red * 9 >> 4, green * 9 >> 4, blue * 9 >> 4);
	}

	/// <summary>
	/// The palette the picture is drawn with after the skin tone and the clothes colour were applied.
	/// Row 0 of either table is the original look: the game does not recolour then, so neither does this.
	/// </summary>
	public short[] Apply(IReadOnlyList<short> palette, CharacterColorRow skin, CharacterColorRow clothes)
	{
		return Apply(palette, skin, clothes, null);
	}

	/// <summary>
	/// The palette the picture is drawn with after the skin tone, the clothes colour and the secondary colour (the red parts) were applied.
	/// Row 0 of any table is the original look: the game does not recolour then, so neither does this. A null row is the same as row 0.
	/// </summary>
	public short[] Apply(IReadOnlyList<short> palette, CharacterColorRow skin, CharacterColorRow clothes, CharacterColorRow secondary)
	{
		short[] result = palette.ToArray();
		if (skin != null && skin.Index != 0)
		{
			ushort[] colors = new ushort[4]
			{
				skin.Colors[0],
				skin.Colors[1],
				skin.Colors[2],
				OutlineFromShadow(skin.Colors[1])
			};
			Paint(result, Skin, colors);
		}
		if (clothes != null && clothes.Index != 0)
		{
			Paint(result, Clothes, clothes.Colors);
		}
		if (secondary != null && secondary.Index != 0)
		{
			Paint(result, Secondary, secondary.Colors);
		}
		return result;
	}

	private static void Paint(short[] palette, IReadOnlyList<int> slots, IReadOnlyList<ushort> colors)
	{
		for (int i = 0; i < slots.Count && i < colors.Count; i++)
		{
			int slot = slots[i];
			if (slot >= 0 && slot < palette.Length)
			{
				palette[slot] = GbaColor.ToDisplay(colors[i]);
			}
		}
	}

	/// <summary>"3" for one slot, "1-3" for a run of slots, "1-4, 10" for several: sorted, without repeats.</summary>
	public static string FormatSlots(IEnumerable<int> slots)
	{
		List<int> sorted = (from slot in slots.Where((int slot) => slot >= 0).Distinct()
			orderby slot
			select slot).ToList();
		List<string> parts = new List<string>();
		int i;
		for (i = 0; i < sorted.Count; i++)
		{
			int end;
			for (end = i; end + 1 < sorted.Count && sorted[end + 1] == sorted[end] + 1; end++)
			{
			}
			parts.Add((end > i) ? $"{sorted[i]}-{sorted[end]}" : sorted[i].ToString());
			i = end;
		}
		return string.Join(", ", parts);
	}

	/// <summary>"palette slots 1-4 are painted with the skin tone, slots 10-11 with the clothes colour, slots 12-13 with the secondary colour"</summary>
	public string Describe()
	{
		List<(string, string)> parts = new List<(string, string)>();
		string skin = FormatSlots(Skin);
		string clothes = FormatSlots(Clothes);
		string secondary = FormatSlots(Secondary);
		if (skin.Length > 0)
		{
			parts.Add((skin, "the skin tone"));
		}
		if (clothes.Length > 0)
		{
			parts.Add((clothes, "the clothes colour"));
		}
		if (secondary.Length > 0)
		{
			parts.Add((secondary, "the secondary colour"));
		}
		if (parts.Count == 0)
		{
			return "no palette slots are painted";
		}
		List<string> texts = new List<string>();
		for (int i = 0; i < parts.Count; i++)
		{
			texts.Add((i == 0) ? $"{Slots(parts[i].Item1, "palette ")} {Verb(parts[i].Item1)} painted with {parts[i].Item2}" : (Slots(parts[i].Item1, "") + " with " + parts[i].Item2));
		}
		return string.Join(", ", texts);
	}

	/// <summary>"Skin: main slot 2, shadow slot 3, highlight slot 1, outline slot 4 (made from the shadow). Clothes: main slot 10, shadow slot 11. Secondary: main slot 12, shadow slot 13." Only the slots that are used.</summary>
	public string DescribeSlots()
	{
		string skin = List(Skin, new string[4] { "main", "shadow", "highlight", "outline" });
		string clothes = List(Clothes, new string[3] { "main", "shadow", "highlight" });
		string secondary = List(Secondary, new string[3] { "main", "shadow", "highlight" });
		List<string> sentences = new List<string>();
		if (skin.Length > 0)
		{
			sentences.Add("Skin: " + skin + ".");
		}
		if (clothes.Length > 0)
		{
			sentences.Add("Clothes: " + clothes + ".");
		}
		if (secondary.Length > 0)
		{
			sentences.Add("Secondary: " + secondary + ".");
		}
		if (sentences.Count != 0)
		{
			return string.Join(" ", sentences);
		}
		return "No palette slot is painted.";
		static string List(IReadOnlyList<int> slots, string[] names)
		{
			List<string> parts = new List<string>();
			for (int i = 0; i < slots.Count && i < names.Length; i++)
			{
				if (slots[i] >= 0)
				{
					parts.Add($"{names[i]} slot {slots[i]}" + ((names[i] == "outline") ? " (made from the shadow)" : string.Empty));
				}
			}
			return string.Join(", ", parts);
		}
	}

	private static bool IsMany(string slots)
	{
		if (!slots.Contains('-'))
		{
			return slots.Contains(',');
		}
		return true;
	}

	private static string Slots(string slots, string prefix)
	{
		return prefix + (IsMany(slots) ? "slots " : "slot ") + slots;
	}

	private static string Verb(string slots)
	{
		if (!IsMany(slots))
		{
			return "is";
		}
		return "are";
	}
}
