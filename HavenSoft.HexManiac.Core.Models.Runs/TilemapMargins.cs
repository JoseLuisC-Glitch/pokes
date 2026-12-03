using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Runs;

public class TilemapMargins
{
	public static readonly TilemapMargins Default = new TilemapMargins(1, 0);

	public int LengthMultiplier { get; }

	public int Left { get; }

	public int Top { get; }

	public int Right { get; }

	public int Bottom { get; }

	public TilemapMargins(int multiplier, int uniform)
	{
		LengthMultiplier = multiplier;
		Left = uniform;
		Top = uniform;
		Right = uniform;
		Bottom = uniform;
	}

	public TilemapMargins(int multiplier, int left, int top, int right, int bottom)
	{
		LengthMultiplier = multiplier;
		Left = left;
		Top = top;
		Right = right;
		Bottom = bottom;
	}

	public static TilemapMargins ExtractMargins(ref string token)
	{
		if (string.IsNullOrWhiteSpace(token))
		{
			return Default;
		}
		string name = token;
		int[] separators = (from i in name.Length.Range()
			where name[i].IsAny("*+-".ToCharArray())
			select i).Concat(new int[1] { name.Length }).ToArray();
		if (separators.Length == 1)
		{
			return Default;
		}
		int multiplier = 1;
		if (name[separators[0]] == '*')
		{
			int tokenLength = separators[1] - separators[0];
			if (!int.TryParse(name.Substring(separators[0] + 1, tokenLength - 1), out multiplier))
			{
				multiplier = 1;
			}
			name = name.Substring(0, separators[0]) + name.Substring(separators[1]);
			token = name;
			separators = (from i in separators.Skip(1)
				select i - tokenLength).ToArray();
		}
		if (separators.Length != 5)
		{
			return new TilemapMargins(multiplier, 0);
		}
		if (separators.Take(4).Any((int i) => name[i] == '*'))
		{
			return new TilemapMargins(multiplier, 0);
		}
		int[] margins = (from i in 4.Range()
			select name.Substring(separators[i], separators[i + 1] - separators[i]) into str
			select int.TryParse(str, out var result) ? result : 0).ToArray();
		token = name.Substring(0, separators[0]);
		return new TilemapMargins(multiplier, margins[0], margins[1], margins[2], margins[3]);
	}

	public override string ToString()
	{
		string result = string.Empty;
		if (LengthMultiplier != 1)
		{
			result = result + "*" + LengthMultiplier;
		}
		if (Left == 0 && Top == 0 && Right == 0 && Bottom == 0)
		{
			return result;
		}
		int[] array = new int[4] { Left, Top, Right, Bottom };
		for (int i = 0; i < array.Length; i++)
		{
			int side = array[i];
			result += ((side < 0) ? side.ToString() : ("+" + side));
		}
		return result;
	}
}
