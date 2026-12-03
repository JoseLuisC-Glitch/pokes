using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class ConnectionModel
{
	private readonly ModelArrayElement connection;

	private readonly int sourceGroup;

	private readonly int sourceMap;

	public IDataModel Model => connection.Model;

	public Func<ModelDelta> Tokens => () => connection.Token;

	public MapDirection Direction
	{
		get
		{
			return (MapDirection)connection.GetValue("direction");
		}
		set
		{
			connection.SetValue("direction", (int)value);
		}
	}

	public ITableRun Table => connection.Table;

	public int Offset
	{
		get
		{
			return connection.GetValue("offset");
		}
		set
		{
			connection.SetValue("offset", value);
		}
	}

	public int MapGroup
	{
		get
		{
			return connection.GetValue("mapGroup");
		}
		set
		{
			connection.SetValue("mapGroup", value);
		}
	}

	public int MapNum
	{
		get
		{
			return connection.GetValue("mapNum");
		}
		set
		{
			connection.SetValue("mapNum", value);
		}
	}

	public int Unused
	{
		get
		{
			return connection.GetValue("unused");
		}
		set
		{
			connection.SetValue("unused", value);
		}
	}

	public ConnectionModel(ModelArrayElement connection, int sourceGroup, int sourceMap)
	{
		this.connection = connection;
		this.sourceGroup = sourceGroup;
		this.sourceMap = sourceMap;
	}

	public ConnectionModel GetInverse()
	{
		MapDirection direction = Direction.Reverse();
		IReadOnlyList<ConnectionModel> neighbors = BlockMapViewModel.GetConnections(BlockMapViewModel.GetMapModel(Model, MapGroup, MapNum, Tokens), MapGroup, MapNum);
		if (neighbors == null)
		{
			return null;
		}
		return neighbors.FirstOrDefault((ConnectionModel c) => c.MapGroup == sourceGroup && c.MapNum == sourceMap && c.Direction == direction);
	}

	public void Clear(IDataModel model, ModelDelta token)
	{
		token.ChangeData(model, connection.Start, connection.Length.Range((int i) => byte.MaxValue).ToList());
	}
}
