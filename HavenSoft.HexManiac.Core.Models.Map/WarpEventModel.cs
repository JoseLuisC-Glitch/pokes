namespace HavenSoft.HexManiac.Core.Models.Map;

public record WarpEventModel(ModelArrayElement Element) : BaseEventModel(Element)
{
	public MapModel? TargetMap
	{
		get
		{
			MapBankModel bank = AllMapsModel.Create(Element.Model, () => Element.Token)[Bank];
			if (bank == null)
			{
				return null;
			}
			return bank[Map];
		}
	}

	public int WarpID => Element.GetValue("warpID");

	public int Bank => Element.GetValue("bank");

	public int Map => Element.GetValue("map");

	public WarpEventModel TargetWarp
	{
		get
		{
			MapBankModel bank = AllMapsModel.Create(Element.Model)[Bank];
			if (bank == null)
			{
				return null;
			}
			MapModel map = bank[Map];
			if (map == null)
			{
				return null;
			}
			if (map.Events.Warps.Count <= WarpID)
			{
				return null;
			}
			return map.Events.Warps[WarpID];
		}
	}
}
