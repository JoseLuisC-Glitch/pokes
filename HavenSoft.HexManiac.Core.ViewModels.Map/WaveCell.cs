using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public record WaveCell(IList<CollapseProbability> Probabilities, Func<int, int> GetCollision)
{
	public bool HasRestrictions => Probabilities != null;

	public int Collapse(Random rnd)
	{
		int totalOptions = Probabilities.Sum((CollapseProbability cp) => cp.Count);
		int selection = rnd.Next(totalOptions);
		int index;
		for (index = 0; selection >= Probabilities[index].Count; index++)
		{
			selection -= Probabilities[index].Count;
		}
		int block = Probabilities[index].Block;
		return (GetCollision(block) << 10) | block;
	}
}
