using System;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

public class MakeItemsExpandable : IQuickEditItem
{
	public string Name => "Make Items Expandable";

	public string Description => "The initial games have functions that do out-of-bounds checks on item IDs using a hard-coded number of items." + Environment.NewLine + "This change will allow HexManiac to update those functions as you to expand the number of items in the game.";

	public string WikiLink
	{
		get
		{
			throw new NotImplementedException();
		}
	}

	public event EventHandler CanRunChanged;

	public static int GetPrimaryEditAddress(string gameCode)
	{
		switch (gameCode)
		{
		case "BPRE0":
			return 632996;
		case "BPGE0":
			return 632952;
		case "AXVE0":
		case "AXPE0":
			return 694460;
		case "BPEE0":
			return 11367516;
		default:
			return -1;
		}
	}

	public bool CanRun(IViewPort viewPortInterface)
	{
		if (!(viewPortInterface is ViewPort))
		{
			return false;
		}
		IDataModel model = viewPortInterface.Model;
		int start = GetPrimaryEditAddress(model.GetGameCode());
		if (start == -1)
		{
			return false;
		}
		return !(model.GetNextRun(start) is WordRun);
	}

	public Task<ErrorInfo> Run(IViewPort viewPortInterface)
	{
		ViewPort viewPort = (ViewPort)viewPortInterface;
		string gameCode = viewPortInterface.Model.GetGameCode();
		int start = GetPrimaryEditAddress(gameCode);
		viewPort.Edit($"@{start:X6} 00 B5 00 04 00 0C 03 49 08 45 00 DB 00 20 02 BC 08 47 00 00 ::{"data.items.stats"} ");
		switch (gameCode)
		{
		case "BPRE0":
			viewPort.Edit("@098983 DB @098998 ::data.items.stats ");
			break;
		case "BPGE0":
			viewPort.Edit("@098967 DB @09896C ::data.items.stats ");
			break;
		case "BPEE0":
			viewPort.Edit("@1B0014 ::data.items.stats ");
			break;
		}
		CanRunChanged?.Invoke(this, EventArgs.Empty);
		return Task.FromResult(ErrorInfo.NoError);
	}

	public void TabChanged()
	{
		CanRunChanged?.Invoke(this, EventArgs.Empty);
	}
}
