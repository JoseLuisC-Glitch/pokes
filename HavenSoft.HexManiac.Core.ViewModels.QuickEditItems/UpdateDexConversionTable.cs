using System;
using System.Threading.Tasks;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.QuickEditItems;

public class UpdateDexConversionTable : IQuickEditItem
{
	public string Name => "Update Dex Conversion Table";

	public string Description => "The games contain a table that converts regional dex entries to national dex entries." + Environment.NewLine + "HexManiacAdvance can update this automatically." + Environment.NewLine + "If you're using FireRed or LeafGreen, this probably doesn't matter for you.";

	public string WikiLink => "https://github.com/haven1433/HexManiacAdvance/wiki/Pokedex-Conversion-Explained";

	public event EventHandler CanRunChanged;

	public bool CanRun(IViewPort viewPortInterface)
	{
		NoDataChangeDeltaModel noChange = new NoDataChangeDeltaModel();
		if (!(viewPortInterface is ViewPort viewPort))
		{
			return false;
		}
		IDataModel model = viewPort.Model;
		ArrayRun regional = get("data.pokedex.regional");
		ArrayRun national = get("data.pokedex.national");
		ArrayRun convert = get("data.pokedex.hoennToNational");
		if (regional == null || national == null || convert == null)
		{
			return false;
		}
		if (regional.ElementContent.Count != 1 || national.ElementContent.Count != 1 || convert.ElementContent.Count != 1)
		{
			return false;
		}
		if (regional.ElementCount != national.ElementCount || regional.ElementCount != convert.ElementCount)
		{
			return false;
		}
		if (regional.ElementLength != 2 || national.ElementLength != 2 || convert.ElementLength != 2)
		{
			return false;
		}
		for (int i = 0; i < regional.ElementCount; i++)
		{
			int regionalIndex = model.ReadMultiByteValue(regional.Start + i * 2, 2);
			int num = model.ReadMultiByteValue(national.Start + i * 2, 2);
			int conversionIndex = model.ReadMultiByteValue(convert.Start + (regionalIndex - 1) * 2, 2);
			if (num != conversionIndex)
			{
				return true;
			}
		}
		return false;
		ArrayRun get(string name)
		{
			return model.GetNextRun(model.GetAddressFromAnchor(noChange, -1, name)) as ArrayRun;
		}
	}

	public Task<ErrorInfo> Run(IViewPort viewPortInterface)
	{
		new NoDataChangeDeltaModel();
		ViewPort viewPort = (ViewPort)viewPortInterface;
		IDataModel model = viewPort.Model;
		ModelDelta token = viewPort.CurrentChange;
		Run(model, token);
		return Task.FromResult(ErrorInfo.NoError);
	}

	public static void Run(IDataModel model, ModelDelta token)
	{
		ArrayRun regional = get("data.pokedex.regional");
		ArrayRun national = get("data.pokedex.national");
		ArrayRun convert = get("data.pokedex.hoennToNational");
		if (convert == null)
		{
			return;
		}
		for (int i = 0; i < regional.ElementCount; i++)
		{
			int regionalIndex = model.ReadMultiByteValue(regional.Start + i * 2, 2);
			int nationalIndex = model.ReadMultiByteValue(national.Start + i * 2, 2);
			int conversionIndex = model.ReadMultiByteValue(convert.Start + (regionalIndex - 1) * 2, 2);
			if (nationalIndex != conversionIndex)
			{
				model.WriteMultiByteValue(convert.Start + (regionalIndex - 1) * 2, 2, token, nationalIndex);
			}
		}
		ArrayRun get(string name)
		{
			return model.GetNextRun(model.GetAddressFromAnchor(token, -1, name)) as ArrayRun;
		}
	}

	public void TabChanged()
	{
		CanRunChanged?.Invoke(this, EventArgs.Empty);
	}
}
