using System;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.ViewModels.DataFormats;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class WarpEventViewModel : BaseEventViewModel
{
	private readonly Action<int, int> gotoMap;

	private bool ignoreUpdateBankMap;

	private string bankMap;

	public int WarpID
	{
		get
		{
			return element.GetValue("warpID") + 1;
		}
		set
		{
			element.SetValue("warpID", value - 1);
		}
	}

	public int Bank
	{
		get
		{
			return element.GetValue("bank");
		}
		set
		{
			element.SetValue("bank", value);
			NotifyPropertyChanged("Bank");
			if (!ignoreUpdateBankMap)
			{
				bankMap = null;
			}
			NotifyPropertiesChanged("BankMap", "TargetMapName", "CanGotoBankMap");
		}
	}

	public int Map
	{
		get
		{
			return element.GetValue("map");
		}
		set
		{
			element.SetValue("map", value);
			NotifyPropertyChanged("Map");
			if (!ignoreUpdateBankMap)
			{
				bankMap = null;
			}
			NotifyPropertiesChanged("BankMap", "TargetMapName", "CanGotoBankMap");
		}
	}

	public string BankMap
	{
		get
		{
			if (bankMap == null)
			{
				bankMap = $"({Bank}, {Map})";
			}
			return bankMap;
		}
		set
		{
			bankMap = value;
			string[] parts = value.Split(new char[4] { ',', ' ', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length == 2)
			{
				ignoreUpdateBankMap = true;
				if (parts[0].TryParseInt(out var bank))
				{
					Bank = bank;
				}
				if (parts[1].TryParseInt(out var map))
				{
					Map = map;
				}
				ignoreUpdateBankMap = false;
				NotifyPropertyChanged("CanGotoBankMap");
			}
		}
	}

	public string TargetMapName => BlockMapViewModel.MapIDToText(element.Model, Bank, Map);

	public WarpEventModel WarpModel => new WarpEventModel(element);

	public bool CanGotoBankMap
	{
		get
		{
			AllMapsModel maps = AllMapsModel.Create(element.Model);
			if ((object)maps != null && maps.Count > Bank)
			{
				return maps[Bank].Count > Map;
			}
			return false;
		}
	}

	public WarpEventViewModel(ModelArrayElement warpEvent, Action<int, int> gotoMap)
		: base(warpEvent, "warpCount")
	{
		this.gotoMap = gotoMap;
	}

	public void GotoBankMap()
	{
		gotoMap(Bank, Map);
	}

	public override void Render(IDataModel model, LayoutModel layout)
	{
		if (WarpIsOnWarpableBlock(model, layout))
		{
			EventRender = BaseEventViewModel.BuildEventRender(UncompressedPaletteColor.Pack(0, 0, 31));
		}
		else
		{
			EventRender = BaseEventViewModel.BuildEventRender(UncompressedPaletteColor.Pack(0, 0, 31), indentSides: true);
		}
	}

	public bool WarpIsOnWarpableBlock(IDataModel model, LayoutModel layout)
	{
		if (!model.TryGetList("MapAttributeBehaviors", out ValidationList list))
		{
			return false;
		}
		int primaryBlockCount = (model.IsFRLG() ? 640 : 512);
		if (X < 0 || Y < 0 || X >= layout.Width || Y >= layout.Height)
		{
			return false;
		}
		BlockCell cell = layout.BlockMap[X, Y];
		if (cell == null)
		{
			return true;
		}
		int tile = cell.Tile;
		MiniBlocksetModel blockset = layout.PrimaryBlockset;
		if (tile >= primaryBlockCount)
		{
			tile -= primaryBlockCount;
			blockset = layout.SecondaryBlockset;
		}
		TileAttribute attribute = blockset?.Attribute(tile);
		if (attribute == null)
		{
			return true;
		}
		int behavior = attribute.Behavior;
		if (behavior < 0 || list.Count <= behavior)
		{
			return false;
		}
		string behaviorName = list[behavior];
		if (behaviorName == null)
		{
			return false;
		}
		return new string[5] { "Warp", "Door", "Stairs", "Ladder", "Escalator" }.Any(behaviorName.Contains);
	}
}
