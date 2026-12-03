using System;

namespace HavenSoft.HexManiac.Core.Models;

public class NoDataChangeDeltaModel : ModelDelta
{
	public override bool ChangeData(IDataModel model, int index, byte data)
	{
		throw new InvalidOperationException("This operation is not allowed to change model data!");
	}
}
