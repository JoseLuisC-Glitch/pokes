namespace HavenSoft.HexManiac.Core.Models.Map;

public record SignpostEventModel(ModelArrayElement Element) : BaseEventModel(Element), IScriptEventModel, IEventModel
{
	public int Kind => Element.GetValue("kind");

	public int Arg => Element.GetValue("arg");

	public bool HasScript => Kind < 5;

	public bool IsHiddenItem => Kind.IsAny(5, 6, 7);

	public int ItemValue => HiddenItemEncoding.GetItem(Element.Model, Element.Start + 8);

	public int HiddenItemFlag => HiddenItemEncoding.GetFlagOffset(Element.Model, Element.Start + 8);

	public int HiddenItemCount => Element.Model[Element.Start + 11];

	public int ScriptAddress => Element.Model.ReadPointer(Element.Start + 8);
}
