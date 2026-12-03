using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

public class GameReferenceConstants : IReadOnlyList<ReferenceConstant>, IEnumerable<ReferenceConstant>, IEnumerable, IReadOnlyCollection<ReferenceConstant>
{
	private readonly IReadOnlyList<ReferenceConstant> core;

	public ReferenceConstant this[string name] => core.FirstOrDefault((ReferenceConstant table) => table.Name == name);

	public ReferenceConstant this[int index] => core[index];

	public int Count => core.Count;

	public GameReferenceConstants(IReadOnlyList<ReferenceConstant> list)
	{
		core = list;
	}

	public IEnumerator<ReferenceConstant> GetEnumerator()
	{
		return core.GetEnumerator();
	}

	IEnumerator IEnumerable.GetEnumerator()
	{
		return core.GetEnumerator();
	}
}
