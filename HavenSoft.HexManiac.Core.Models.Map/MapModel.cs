using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.ViewModels.Map;

namespace HavenSoft.HexManiac.Core.Models.Map;

public record MapModel(ModelArrayElement Element, int Group = -1, int Map = -1)
{
	public LayoutModel Layout
	{
		get
		{
			if (!Element.TryGetSubTable(Format.Layout, out ModelTable table))
			{
				return new LayoutModel(null);
			}
			return new LayoutModel(table[0]);
		}
	}

	public EventGroupModel Events
	{
		get
		{
			if (!Element.TryGetSubTable(Format.Events, out ModelTable table))
			{
				return new EventGroupModel(null);
			}
			return new EventGroupModel(table[0]);
		}
	}

	public int NameIndex
	{
		get
		{
			int offset = (Element.Model.GetShortGameCode().IsAny(1163022402, 1162301506, 1230131266) ? 88 : 0);
			if (!Element.TryGetValue("regionSectionID", out var value))
			{
				return -1;
			}
			return value - offset;
		}
		set
		{
			if (Element.HasField("regionSectionID"))
			{
				int offset = (Element.Model.GetShortGameCode().IsAny(1163022402, 1162301506, 1230131266) ? 88 : 0);
				Element.SetValue("regionSectionID", value + offset);
			}
		}
	}

	public IList<ConnectionModel> Connections
	{
		get
		{
			if (Group < 0 || Map < 0)
			{
				throw new InvalidOperationException("bank/map location unknown.");
			}
			if (!Element.TryGetSubTable(Format.Connections, out ModelTable outerTable))
			{
				return null;
			}
			if (!outerTable[0].TryGetSubTable(Format.Connections, out ModelTable innerTable))
			{
				return null;
			}
			return innerTable.Select((ModelArrayElement e) => new ConnectionModel(e, Group, Map)).ToList();
		}
	}

	public BlockCells Blocks
	{
		get
		{
			LayoutModel layout = Layout;
			if (layout == null)
			{
				return null;
			}
			return layout.BlockMap;
		}
	}

	public ModelTable MapScripts => Element.GetSubTable("mapscripts");

	public override string ToString()
	{
		return $"({Group}, {Map})";
	}
}
