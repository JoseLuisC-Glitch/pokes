namespace HavenSoft.HexManiac.Core.Models.Map;

public record ObjectEventModel(ModelArrayElement Element) : BaseEventModel(Element), IScriptEventModel, IEventModel
{
	public int Graphics
	{
		get
		{
			if (!Element.TryGetValue("graphics", out var result))
			{
				return -1;
			}
			return result;
		}
	}

	public int ScriptAddress => Element.GetAddress("script");

	public int Flag => Element.GetAddress("flag");
}
