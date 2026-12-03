namespace HavenSoft.HexManiac.Core.ViewModels;

public record MapOption(int Group, int Map, string Name)
{
	public string Label => $"{Group}-{Map} {Name}";

	public override string ToString()
	{
		return Label;
	}
}
