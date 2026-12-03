namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public record ScriptFlagContext(int Address, int Bank, int Map, int Script) : FlagContext(Address, Bank, Map);
