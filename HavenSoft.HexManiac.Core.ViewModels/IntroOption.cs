namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>One choice of a list: a Pokémon, a song, a picture. 'Available' is false for the ones the game's code can't store (the list shows them greyed out).</summary>
public class IntroOption : ViewModelCore
{
	public int Value { get; }

	public string Text { get; }

	public bool Available { get; }

	/// <summary>Why the choice can't be used (a tooltip), or empty.</summary>
	public string Reason { get; }

	/// <summary>What was typed in the search box is matched with this: the name and the number.</summary>
	internal string SearchText { get; }

	public IntroOption(int value, string text, bool available = true, string reason = "")
	{
		int num = value;
		bool flag = available;
		string text2 = reason ?? string.Empty;
		Value = num;
		Text = text;
		Available = flag;
		Reason = text2;
		SearchText = (text + " " + value).ToLowerInvariant();
	}

	public override string ToString()
	{
		return Text;
	}
}
