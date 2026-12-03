using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

public class OverworldAnimSequence
{
	public int Index { get; }

	/// <summary>Where the first command is stored.</summary>
	public int Address { get; }

	public string Name { get; }

	public IReadOnlyList<OverworldAnimCommand> Commands { get; }

	/// <summary>The pictures this sequence shows, in order.</summary>
	public IEnumerable<int> Frames => from c in Commands
		where c.Kind == OverworldAnimCommandKind.Frame
		select c.Frame;

	public OverworldAnimSequence(int index, int address, string name, IReadOnlyList<OverworldAnimCommand> commands)
	{
		Index = index;
		Address = address;
		Name = name;
		Commands = commands;
	}
}
