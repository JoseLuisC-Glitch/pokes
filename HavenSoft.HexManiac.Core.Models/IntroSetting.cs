using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// One thing of the intro that the Intro Manager changes with a single choice: the Pokémon of the speech, a song... It is a number that the game's code uses at one or more places
/// (the picture of the Pokémon and the cry, for example): all places always hold the same number.
/// </summary>
public class IntroSetting
{
	public string Id { get; }

	public string Title { get; }

	public string Description { get; }

	public IntroValueKind Kind { get; }

	public IReadOnlyList<IntroConstant> Constants { get; }

	/// <summary>True if a number stored in a literal is also loaded by other code: editing it would change something that is not part of the intro.</summary>
	public bool IsShared => Constants.OfType<IntroLiteral>().Any((IntroLiteral literal) => literal.Loads > 1);

	public int MaxValue
	{
		get
		{
			if (Constants.Count != 0)
			{
				return Constants.Min((IntroConstant constant) => constant.MaxValue);
			}
			return 0;
		}
	}

	/// <summary>Where the number is stored, for the 'Show in the main tab' button and the details line.</summary>
	public IEnumerable<int> Addresses => Constants.Select((IntroConstant constant) => constant.Address);

	public IntroSetting(string id, string title, string description, IntroValueKind kind, IEnumerable<IntroConstant> constants)
	{
		Id = id;
		Title = title;
		Description = description;
		Kind = kind;
		Constants = constants.ToList();
	}

	/// <summary>The numbers in the ROM now. Normally they are all the same.</summary>
	public IReadOnlyList<int> ReadAll(byte[] data)
	{
		return Constants.Select((IntroConstant constant) => constant.Read(data)).ToList();
	}

	/// <summary>The number the ROM uses now (the first place's number), or -1 if the places don't agree on one that makes sense.</summary>
	public int Read(byte[] data, out bool consistent)
	{
		IReadOnlyList<int> values = ReadAll(data);
		consistent = values.All((int value) => value == values[0]);
		if (values.Count != 0)
		{
			return values[0];
		}
		return -1;
	}

	public bool CanHold(int value, out string reason)
	{
		foreach (IntroConstant constant in Constants)
		{
			if (!constant.CanHold(value))
			{
				reason = "The game's code can only store " + constant.Limit + " at this place.";
				return false;
			}
		}
		reason = null;
		return true;
	}

	/// <summary>Writes the number at every place. The caller closes the undo step.</summary>
	public void Write(IDataModel model, ModelDelta token, int value)
	{
		if (!CanHold(value, out string reason))
		{
			throw new InvalidOperationException(reason);
		}
		foreach (IntroConstant constant in Constants)
		{
			constant.Write(model, token, value);
		}
	}
}
