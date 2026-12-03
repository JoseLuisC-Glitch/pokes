using System;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

public class ReorderDex : IQuickEditItem
{
	private readonly string displayName;

	private readonly string dexTableName;

	public string Name => "Reorder " + displayName + " Dex";

	public string Description => "Open a special UI for interactively reordering the " + displayName + " pokedex.";

	public string WikiLink => string.Empty;

	public event EventHandler CanRunChanged;

	public ReorderDex(string displayName, string dexTableName)
	{
		this.displayName = displayName;
		this.dexTableName = dexTableName;
	}

	public bool CanRun(IViewPort viewPortInterface)
	{
		if (!(viewPortInterface is ViewPort viewPort))
		{
			return false;
		}
		IDataModel model = viewPort.Model;
		ITableRun dexOrder = GetTable(model, dexTableName);
		ITableRun dexInfo = GetTable(model, "data.pokedex.stats");
		ITableRun pokenames = GetTable(model, "data.pokemon.names");
		ITableRun frontSprites = GetTable(model, "graphics.pokemon.sprites.front");
		ITableRun pokepalettes = GetTable(model, "graphics.pokemon.palettes.normal");
		if (dexOrder != null && pokenames != null && dexInfo != null && frontSprites != null && pokepalettes != null)
		{
			return true;
		}
		return ExpansionDex.IsExpansionLayout(model);
	}

	public Task<ErrorInfo> Run(IViewPort viewPortInterface)
	{
		ViewPort viewPort = (ViewPort)viewPortInterface;
		IDataModel model = viewPort.Model;
		if (GetTable(model, dexTableName) == null && ExpansionDex.IsExpansionLayout(model))
		{
			string reason = ExpansionDex.WhyUnavailable(model);
			if (reason != null)
			{
				return Task.FromResult(new ErrorInfo(reason));
			}
		}
		viewPort.OpenDexReorderTab(dexTableName);
		return Task.FromResult(ErrorInfo.NoError);
	}

	public void TabChanged()
	{
		CanRunChanged?.Invoke(this, EventArgs.Empty);
	}

	public static ITableRun GetTable(IDataModel model, string name)
	{
		int address = model.GetAddressFromAnchor(new NoDataChangeDeltaModel(), -1, name);
		return model.GetNextRun(address) as ITableRun;
	}
}
