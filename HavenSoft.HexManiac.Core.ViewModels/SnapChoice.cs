namespace HavenSoft.HexManiac.Core.ViewModels;

public class SnapChoice
{
	public string Name { get; }

	public int Ticks { get; }

	public SnapChoice(string name, int ticks)
	{
		Name = name;
		Ticks = ticks;
	}

	public override string ToString()
	{
		return Name;
	}
}
