using System.Collections.Generic;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public record WaveNeighbors(List<CollapseProbability> Left, List<CollapseProbability> Right, List<CollapseProbability> Up, List<CollapseProbability> Down, List<CollapseProbability> UpLeft, List<CollapseProbability> UpRight, List<CollapseProbability> DownLeft, List<CollapseProbability> DownRight);
