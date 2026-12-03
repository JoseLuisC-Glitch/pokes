using System.Collections.ObjectModel;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public abstract class MapSlider : ViewModelCore
{
	public const int SliderSize = 20;

	protected readonly int id;

	private MapSliderIcons icon;

	private bool anchorLeftEdge;

	private bool anchorTopEdge;

	private int anchorX;

	private int anchorY;

	public abstract string Tooltip { get; }

	public MapSliderIcons Icon
	{
		get
		{
			return icon;
		}
		set
		{
			SetEnum(ref icon, value, "Icon");
		}
	}

	public bool EnableContextMenu => ContextItems.Count > 0;

	public ObservableCollection<IMenuCommand> ContextItems { get; } = new ObservableCollection<IMenuCommand>();

	public bool AnchorLeftEdge
	{
		get
		{
			return anchorLeftEdge;
		}
		set
		{
			Set(ref anchorLeftEdge, value, "AnchorLeftEdge");
		}
	}

	public bool AnchorTopEdge
	{
		get
		{
			return anchorTopEdge;
		}
		set
		{
			Set(ref anchorTopEdge, value, "AnchorTopEdge");
		}
	}

	public int AnchorPositionX
	{
		get
		{
			return anchorX;
		}
		set
		{
			Set(ref anchorX, value, "AnchorPositionX");
		}
	}

	public int AnchorPositionY
	{
		get
		{
			return anchorY;
		}
		set
		{
			Set(ref anchorY, value, "AnchorPositionY");
		}
	}

	public MapSlider(int id, MapSliderIcons icon, int left = int.MinValue, int top = int.MinValue, int right = int.MinValue, int bottom = int.MinValue)
	{
		AnchorPositionX = left;
		AnchorLeftEdge = AnchorPositionX != int.MinValue;
		if (!AnchorLeftEdge)
		{
			AnchorPositionX = -right;
		}
		AnchorPositionY = top;
		AnchorTopEdge = AnchorPositionY != int.MinValue;
		if (!AnchorTopEdge)
		{
			AnchorPositionY = -bottom;
		}
		Icon = icon;
		this.id = id;
	}

	public abstract void Move(int x, int y);

	public virtual bool TryUpdate(MapSlider? other)
	{
		if (other.id != id)
		{
			return false;
		}
		AnchorLeftEdge = other.AnchorLeftEdge;
		AnchorTopEdge = other.AnchorTopEdge;
		AnchorPositionX = other.AnchorPositionX;
		AnchorPositionY = other.AnchorPositionY;
		Icon = other.Icon;
		ContextItems.Clear();
		foreach (IMenuCommand item in other.ContextItems)
		{
			ContextItems.Add(item);
		}
		return true;
	}
}
