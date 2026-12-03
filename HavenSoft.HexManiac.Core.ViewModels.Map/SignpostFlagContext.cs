namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public record SignpostFlagContext(int Address, int Bank, int Map, int Signpost) : FlagContext(Address, Bank, Map);
