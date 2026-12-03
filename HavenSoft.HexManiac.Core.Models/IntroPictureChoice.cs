using System;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>One picture that can be chosen for the professor: a Pokémon's front picture or a trainer's front picture. Loaded when chosen.</summary>
public class IntroPictureChoice
{
	private readonly Func<IntroImage> load;

	public string Name { get; }

	public int Index { get; }

	public IntroPictureChoice(string name, int index, Func<IntroImage> load)
	{
		Name = name;
		Index = index;
		this.load = load;
	}

	public IntroImage Load()
	{
		try
		{
			return load();
		}
		catch (Exception)
		{
			return null;
		}
	}

	public override string ToString()
	{
		return Name;
	}
}
