using System;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class ConnectionSlider : MapSlider
{
	private readonly MapTutorialsViewModel tutorials;

	private Action notify;

	private ConnectionModel connection;

	public override string Tooltip => "Drag to adjust the connection between the maps.";

	public ConnectionSlider(ConnectionModel connection, (int group, int num) sourceMapInfo, Action notify, int id, MapSliderIcons icon, MapTutorialsViewModel tutorials, int left = int.MinValue, int top = int.MinValue, int right = int.MinValue, int bottom = int.MinValue)
		: base(id, icon, left, top, right, bottom)
	{
		this.notify = notify;
		this.connection = connection;
		this.tutorials = tutorials;
		_ = connection.MapGroup;
		_ = connection.MapNum;
	}

	public override void Move(int x, int y)
	{
		ConnectionModel inverse = connection.GetInverse();
		if (Icon == MapSliderIcons.LeftRight)
		{
			connection.Offset += x;
			if (inverse != null)
			{
				inverse.Offset = -connection.Offset;
			}
			if (x != 0)
			{
				notify();
				tutorials.Complete(Tutorial.DragButtons_AdjustConnection);
			}
			return;
		}
		if (Icon == MapSliderIcons.UpDown)
		{
			connection.Offset += y;
			if (inverse != null)
			{
				inverse.Offset = -connection.Offset;
			}
			if (y != 0)
			{
				notify();
				tutorials.Complete(Tutorial.DragButtons_AdjustConnection);
			}
			return;
		}
		throw new NotImplementedException();
	}

	public override bool TryUpdate(MapSlider? that)
	{
		if (!(that is ConnectionSlider other))
		{
			return false;
		}
		if (other.connection.MapNum != connection.MapNum || other.connection.MapGroup != connection.MapGroup)
		{
			return false;
		}
		if (!base.TryUpdate(other))
		{
			return false;
		}
		notify = other.notify;
		connection = other.connection;
		return true;
	}
}
