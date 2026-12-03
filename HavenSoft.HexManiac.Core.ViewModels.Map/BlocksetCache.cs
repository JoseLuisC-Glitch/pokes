using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public record BlocksetCache(ObservableCollection<BlocksetOption> Primary, ObservableCollection<BlocksetOption> Secondary)
{
	public void CalculateBlocksetOptions(IDataModel model)
	{
		Primary.Clear();
		Secondary.Clear();
		HashSet<int> primary = new HashSet<int>();
		HashSet<int> secondary = new HashSet<int>();
		foreach (MapBankModel item in AllMapsModel.Create(model))
		{
			foreach (MapModel map in item)
			{
				if (map == null)
				{
					continue;
				}
				LayoutModel layout = map.Layout;
				if (!(layout == null))
				{
					if (layout.PrimaryBlockset != null)
					{
						primary.Add(layout.PrimaryBlockset.Start);
					}
					if (layout.SecondaryBlockset != null)
					{
						secondary.Add(layout.SecondaryBlockset.Start);
					}
				}
			}
		}
		Primary.AddRange(from s in primary
			orderby s
			select new BlocksetOption(model, s));
		Secondary.AddRange(from s in secondary
			orderby s
			select new BlocksetOption(model, s));
	}
}
