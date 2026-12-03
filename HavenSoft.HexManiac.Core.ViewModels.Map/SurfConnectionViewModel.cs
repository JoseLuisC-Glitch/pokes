using System;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Map;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class SurfConnectionViewModel : ViewModelCore
{
	private readonly IEditableViewPort viewPort;

	private readonly int group;

	private readonly int map;

	private bool canWarp;

	private bool canEmerge;

	public bool CanWarp
	{
		get
		{
			return canWarp;
		}
		set
		{
			Set(ref canWarp, value, (bool old) =>
			{
				NotifyPropertiesChanged("CanCreate", "CanRemoveConnection");
			}, "CanWarp");
		}
	}

	public bool CanEmerge
	{
		get
		{
			return canEmerge;
		}
		set
		{
			Set(ref canEmerge, value, "CanEmerge");
		}
	}

	public bool CanCreate => !CanWarp;

	public bool CanRemoveConnection => CanWarp;

	public event EventHandler<ChangeMapEventArgs> RequestChangeMap;

	public event EventHandler<ConnectionInfo> ConnectNewMap;

	public event EventHandler<ConnectionInfo> ConnectExistingMap;

	public event EventHandler RequestRemoveConnection;

	public SurfConnectionViewModel(IEditableViewPort viewPort, int group, int map)
	{
		this.viewPort = viewPort;
		this.group = group;
		this.map = map;
		ConnectionModel connection = AllMapsModel.Create(viewPort.Model, () => viewPort.ChangeHistory.CurrentChange)[group][map].Connections?.FirstOrDefault((ConnectionModel c) => c.Direction.IsAny(MapDirection.Dive, MapDirection.Emerge));
		if (connection == null)
		{
			canWarp = false;
			return;
		}
		canWarp = true;
		canEmerge = connection.Direction == MapDirection.Emerge;
	}

	public void FollowConnection()
	{
		ConnectionModel connection = AllMapsModel.Create(viewPort.Model, () => viewPort.ChangeHistory.CurrentChange)[group][map].Connections?.FirstOrDefault((ConnectionModel c) => c.Direction.IsAny(MapDirection.Dive, MapDirection.Emerge));
		if (connection != null)
		{
			RequestChangeMap?.Invoke(this, new ChangeMapEventArgs(connection.MapGroup, connection.MapNum));
		}
	}

	public void DiveExisting()
	{
		ConnectionInfo info = Make(MapDirection.Dive);
		ConnectExistingMap.Raise(this, info);
		RefreshFromModel();
	}

	public void EmergeExisting()
	{
		ConnectionInfo info = Make(MapDirection.Emerge);
		ConnectExistingMap.Raise(this, info);
		RefreshFromModel();
	}

	public void DiveNew()
	{
		ConnectionInfo info = Make(MapDirection.Dive);
		ConnectNewMap.Raise(this, info);
		RefreshFromModel();
	}

	public void EmergeNew()
	{
		ConnectionInfo info = Make(MapDirection.Emerge);
		ConnectNewMap.Raise(this, info);
		RefreshFromModel();
	}

	/// <summary>
	/// The connection may not have been made (the person can cancel the question), or may have been made or removed since (undo, redo), so ask the map.
	/// </summary>
	public void RefreshFromModel()
	{
		ConnectionModel connection = AllMapsModel.Create(viewPort.Model, () => viewPort.ChangeHistory.CurrentChange)[group]?[map]?.Connections?.FirstOrDefault((ConnectionModel c) => c.Direction.IsAny(MapDirection.Dive, MapDirection.Emerge));
		CanWarp = connection != null;
		CanEmerge = connection != null && connection.Direction == MapDirection.Emerge;
	}

	private ConnectionInfo Make(MapDirection direction)
	{
		LayoutModel layout = AllMapsModel.Create(viewPort.Model, () => viewPort.ChangeHistory.CurrentChange)[group][map].Layout;
		int width = layout.Width;
		int height = layout.Height;
		int width2 = width;
		int height2 = height;
		return new ConnectionInfo(width2, height2, direction);
	}

	public void RemoveConnection()
	{
		RequestRemoveConnection.Raise(this);
		CanWarp = false;
	}
}
