namespace HavenSoft.HexManiac.Core.ViewModels.Map;

/// <param name="Address">Where the setberrytree command is.</param>
/// <param name="BerryID">Index into the berry table (data.items.berry.stats).</param>
/// <param name="Stage">The growth stage argument of the command (1 = planted ... 5 = berries).</param>
public record BerrySpot(int Address, int BerryID, int Stage);
