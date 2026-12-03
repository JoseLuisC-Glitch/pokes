using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Images;
using HexManiac.Core.Models.Runs.Sprites;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class BlocksetOption : ViewModelCore
{
	private readonly Lazy<IPixelViewModel> render;

	public IDataModel Model { get; }

	public int Address { get; }

	public string NameHint { get; }

	public IPixelViewModel Render => render?.Value;

	public string AddressText => Address.ToAddress() + NameHint;

	public BlocksetOption(IDataModel model, int address)
	{
		BlocksetOption blocksetOption = this;
		Model = model;
		Address = address;
		NameHint = (from s in (from source in (model.GetNextRun(address)?.PointerSources ?? Enumerable.Empty<int>()).Select((int source) => model.GetNextRun(source)).Distinct().SelectMany((IFormattedRun run) =>
				{
					IEnumerable<int> enumerable = run?.PointerSources;
					return enumerable ?? Enumerable.Empty<int>();
				})
				select model.GetNextRun(source) into run
				where model.GetAnchorFromAddress(-1, run.Start) != "data.maps.layouts" && run is ITableRun
				select new ModelTable(model, (ITableRun)run)[0] into element
				where element.HasField("regionSectionID")
				select element.GetEnumValue("regionSectionID")).Distinct()
			orderby s
			select s).FirstOrDefault() ?? string.Empty;
		if (NameHint != string.Empty)
		{
			NameHint = " (ex. " + NameHint + ")";
		}
		if (!model.SpartanMode)
		{
			render = new Lazy<IPixelViewModel>(() => new BlocksetModel(blocksetOption.Model, blocksetOption.Address).RenderBlockset(0.5));
		}
	}
}
