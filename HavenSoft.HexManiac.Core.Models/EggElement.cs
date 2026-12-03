using System;
using System.Collections.Generic;
using System.Dynamic;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.Models;

public class EggElement : DynamicObject
{
	private readonly IDataModel model;

	private readonly int address;

	private readonly Func<ModelDelta> tokenFactory;

	private readonly EggMoveRun eggRun;

	public bool is_pokemon => eggRun.CreateDataFormat(model, address) is EggSection;

	public bool is_move => eggRun.CreateDataFormat(model, address) is EggItem;

	public int Address => address;

	public string name
	{
		get
		{
			IDataFormat format = eggRun.CreateDataFormat(model, address);
			if (format is EggSection { SectionName: var sectionName })
			{
				return sectionName.Trim('[', ']');
			}
			if (format is EggItem item)
			{
				return item.ItemName;
			}
			throw new NotImplementedException();
		}
		set
		{
			bool preferPokemon = value.StartsWith("[") || value.EndsWith("]");
			value = value.Trim('[', ']');
			IReadOnlyList<string> pokeOptions = model.GetOptions("data.pokemon.names");
			IReadOnlyList<string> moveOptions = model.GetOptions("data.pokemon.moves.names");
			IList<int> pokeMatches = value.FindMatches(pokeOptions);
			IList<int> moveMatches = value.FindMatches(moveOptions);
			if (moveMatches.Count > 0 && !preferPokemon)
			{
				model.WriteMultiByteValue(address, 2, tokenFactory(), moveMatches[0]);
				return;
			}
			if (pokeMatches.Count > 0)
			{
				model.WriteMultiByteValue(address, 2, tokenFactory(), pokeMatches[0] + 20000);
				return;
			}
			throw new InvalidOperationException("Could not convert " + value + " to a move name or pokemon name.");
		}
	}

	public EggElement(IDataModel model, int address, Func<ModelDelta> tokenFactory, EggMoveRun eggRun)
	{
		this.model = model;
		this.address = address;
		this.tokenFactory = tokenFactory;
		this.eggRun = eggRun;
	}
}
