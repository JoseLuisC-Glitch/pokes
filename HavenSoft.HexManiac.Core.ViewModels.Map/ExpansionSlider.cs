using System;
using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class ExpansionSlider : MapSlider
{
	private Action<MapDirection, int> resize;

	public override string Tooltip => "Drag to change the " + (Icon.IsAny(MapSliderIcons.ExtendLeft, MapSliderIcons.ExtendRight) ? "width" : "height") + " of the map." + Environment.NewLine + "Right-Click to add or remove a connection.";

	public ExpansionSlider(Action<MapDirection, int> resize, int id, MapSliderIcons icon, IEnumerable<IMenuCommand> contextItems, int left = int.MinValue, int top = int.MinValue, int right = int.MinValue, int bottom = int.MinValue)
		: base(id, icon, left, top, right, bottom)
	{
		foreach (IMenuCommand item in contextItems)
		{
			ContextItems.Add(item);
		}
		this.resize = resize;
	}

	public override void Move(int x, int y)
	{
		if (Icon == MapSliderIcons.ExtendLeft && !AnchorLeftEdge)
		{
			resize(MapDirection.Left, -x);
		}
		else if (Icon == MapSliderIcons.ExtendRight && AnchorLeftEdge)
		{
			resize(MapDirection.Right, x);
		}
		else if (Icon == MapSliderIcons.ExtendUp && !AnchorTopEdge)
		{
			resize(MapDirection.Up, -y);
		}
		else if (Icon == MapSliderIcons.ExtendDown && AnchorTopEdge)
		{
			resize(MapDirection.Down, y);
		}
	}

	public override bool TryUpdate(MapSlider? that)
	{
		if (!(that is ExpansionSlider other))
		{
			return false;
		}
		if (!base.TryUpdate(other))
		{
			return false;
		}
		resize = other.resize;
		NotifyPropertyChanged("Tooltip");
		return true;
	}
}
