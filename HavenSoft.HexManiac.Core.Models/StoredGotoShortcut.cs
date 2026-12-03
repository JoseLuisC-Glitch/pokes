namespace HavenSoft.HexManiac.Core.Models;

public class StoredGotoShortcut
{
	public string Display { get; }

	public string Image { get; }

	public string Anchor { get; }

	public StoredGotoShortcut(string name, string image, string destination)
	{
		Display = name;
		Image = image;
		Anchor = destination;
	}
}
