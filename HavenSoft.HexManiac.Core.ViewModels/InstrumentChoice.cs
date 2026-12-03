namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>An instrument a track can be given: a General MIDI program the ROM has an instrument for.</summary>
public class InstrumentChoice
{
	public int Program { get; }

	public string Name { get; }

	public InstrumentChoice(int program, string name)
	{
		Program = program;
		Name = name;
	}

	public override string ToString()
	{
		return Name;
	}
}
