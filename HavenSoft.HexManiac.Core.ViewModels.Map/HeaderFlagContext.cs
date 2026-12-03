namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public record HeaderFlagContext(int Address, int Bank, int Map, int ScriptType) : FlagContext(Address, Bank, Map);
