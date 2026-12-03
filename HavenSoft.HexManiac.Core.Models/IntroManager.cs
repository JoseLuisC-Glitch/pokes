using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// The intro of the game: what happens before the player has a name. It can be Professor Birch with a Lotad (Emerald and the games built on it, like CUBE) or with an Azurill (Ruby and Sapphire) or Professor Oak with a Nidoran (FireRed).
/// All the settings are found by reading the game's code (which function calls which, how a number is built before a call), not by fixed addresses:
/// they are found again wherever the code is, in the original games and in games that were changed or expanded.
/// </summary>
public class IntroManager
{
	public const string UnsupportedMessage = "The Intro Manager works on Pokémon Ruby, Sapphire, Emerald, FireRed and LeafGreen (and games made from them, like CUBE). It could not recognize this ROM's new game intro, so there is nothing to edit here.";

	public IDataModel Model { get; }

	public IntroGame Game { get; private set; }

	public string ProfessorName
	{
		get
		{
			if (Game != IntroGame.FireRed)
			{
				return "Professor Birch";
			}
			return "Professor Oak";
		}
	}

	public string ProfessorShortName
	{
		get
		{
			if (Game != IntroGame.FireRed)
			{
				return "Birch";
			}
			return "Oak";
		}
	}

	/// <summary>The Pokémon of the speech: its picture appears in the speech and its cry plays. Null if its code was not found.</summary>
	public IntroSetting Species { get; private set; }

	public IntroSetting ProfessorMusic { get; private set; }

	public IntroSetting TitleMusic { get; private set; }

	/// <summary>The Pokémon whose cry plays on the title screen (FireRed only).</summary>
	public IntroSetting TitleCry { get; private set; }

	public IntroPicture Picture { get; private set; }

	/// <summary>What could not be found and why (one sentence each).</summary>
	public IReadOnlyList<string> Problems { get; private set; } = Array.Empty<string>();

	public bool Found
	{
		get
		{
			if (Species == null && ProfessorMusic == null && TitleMusic == null && TitleCry == null)
			{
				return Picture != null;
			}
			return true;
		}
	}

	public IEnumerable<IntroSetting> Settings => new IntroSetting[4] { Species, ProfessorMusic, TitleMusic, TitleCry }.Where((IntroSetting setting) => setting != null);

	private IntroManager(IDataModel model)
	{
		Model = model;
	}

	/// <summary>A quick check from the game code in the header: Emerald, FireRed or LeafGreen. Whether the intro code can really be found is only known after <see cref="M:HavenSoft.HexManiac.Core.Models.IntroManager.Find(HavenSoft.HexManiac.Core.Models.IDataModel)" />.</summary>
	public static bool IsSupported(IDataModel model)
	{
		if (model == null || model.Count < 1024)
		{
			return false;
		}
		string code = model.GetGameCode();
		if (!code.StartsWith("BPE") && !code.StartsWith("BPR") && !code.StartsWith("BPG") && !code.StartsWith("AXV"))
		{
			return code.StartsWith("AXP");
		}
		return true;
	}

	/// <summary>Reads the ROM's code and finds everything. Never throws: whatever is not found is listed in <see cref="P:HavenSoft.HexManiac.Core.Models.IntroManager.Problems" />.</summary>
	public static IntroManager Find(IDataModel model)
	{
		IntroManager manager = new IntroManager(model);
		List<string> problems = new List<string>();
		try
		{
			byte[] data = model.RawData;
			string code = model.GetGameCode();
			if (code.StartsWith("AXV") || code.StartsWith("AXP"))
			{
				IntroFinder.FindRubySapphire(manager, data, problems);
			}
			else if (!IntroFinder.FindEmerald(manager, data, problems))
			{
				List<string> emeraldProblems = problems.ToList();
				problems.Clear();
				if (!IntroFinder.FindFireRed(manager, data, problems))
				{
					problems.Clear();
					if (!IntroFinder.FindRubySapphire(manager, data, problems))
					{
						problems.Clear();
						problems.AddRange(emeraldProblems);
						problems.Add("The FireRed and Ruby/Sapphire intro code was not found either.");
					}
				}
			}
		}
		catch (Exception ex)
		{
			problems.Add("Reading the code failed: " + ex.Message);
		}
		manager.Problems = problems;
		return manager;
	}

	internal void Set(IntroGame game, IntroSetting species, IntroSetting professorMusic, IntroSetting titleMusic, IntroSetting titleCry, IntroPicture picture)
	{
		IntroGame introGame = (Game = game);
		IntroSetting introSetting = (Species = species);
		introSetting = (ProfessorMusic = professorMusic);
		introSetting = (TitleMusic = titleMusic);
		introSetting = (TitleCry = titleCry);
		IntroPicture introPicture = (Picture = picture);
	}
}
