using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

/// <param name="IdOffset">What to subtract from a setberrytree berry id to index BerryOptions (see Flags.BerryIdOffset).</param>
public record BerryInfo(IDictionary<int, BerrySpot> BerryMap, ObservableCollection<string> BerryOptions, int IdOffset = 1);
