namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public record ObjectFlagContext(int Address, int Bank, int Map, int Object) : FlagContext(Address, Bank, Map);
