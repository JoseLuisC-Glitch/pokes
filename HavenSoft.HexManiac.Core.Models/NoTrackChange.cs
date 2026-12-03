namespace HavenSoft.HexManiac.Core.Models;

public class NoTrackChange : ModelDelta
{
	public override bool ChangeData(IDataModel model, int index, byte data)
	{
		if (model.Count > index && model[index] == data)
		{
			return false;
		}
		if (model.Count <= index)
		{
			model.ExpandData(this, index);
		}
		bool result = model[index] != data;
		model[index] = data;
		if (!HasDataChange)
		{
			HasDataChange = true;
			NotifyOnNewChange();
		}
		return result;
	}
}
