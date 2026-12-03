namespace HavenSoft.HexManiac.Core.Models.Map;

public record ScriptEventModel(ModelArrayElement Element) : BaseEventModel(Element), IScriptEventModel, IEventModel
{
	public int ScriptAddress => Element.GetAddress("script");
}
