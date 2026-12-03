namespace HavenSoft.HexManiac.Core.Models.Runs;

public class AutocompleteItem
{
	public string Text { get; }

	public string LineText { get; }

	public int CharacterOffset { get; set; }

	public AutocompleteItem(string text, string lineText)
	{
		Text = text;
		LineText = lineText;
	}
}
