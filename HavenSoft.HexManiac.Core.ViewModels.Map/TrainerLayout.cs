using HavenSoft.HexManiac.Core.Models.Runs;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

/// <summary>
/// Where the fields the trainer editors care about live inside a trainer record.
/// Vanilla: [structType. class. introMusic. sprite. name""12 ... pokemonCount:: pokemon(pointer)] (class +1, sprite +3, name +4, team +36).
/// Other layouts (decomp hacks) are read from the table's segment names: class, sprite, name, pokemon.
/// </summary>
public record TrainerLayout(int ClassOffset, int SpriteOffset, int NameOffset, int NameLength, int TeamOffset)
{
	public static readonly TrainerLayout Vanilla = new TrainerLayout(1, 3, 4, 12, 36);

	public static TrainerLayout For(ITableRun trainers)
	{
		if (trainers == null)
		{
			return Vanilla;
		}
		int classOffset = -1;
		int spriteOffset = -1;
		int nameOffset = -1;
		int nameLength = 12;
		int teamOffset = -1;
		int offset = 0;
		foreach (ArrayRunElementSegment segment in trainers.ElementContent)
		{
			switch (segment.Name)
			{
			case "class":
				classOffset = offset;
				break;
			case "sprite":
				spriteOffset = offset;
				break;
			case "name":
				nameOffset = offset;
				nameLength = segment.Length;
				break;
			case "pokemon":
				if (segment.Type == ElementContentType.Pointer)
				{
					teamOffset = offset;
				}
				break;
			}
			offset += segment.Length;
		}
		if (classOffset < 0 || spriteOffset < 0 || nameOffset < 0 || teamOffset < 0)
		{
			return Vanilla;
		}
		return new TrainerLayout(classOffset, spriteOffset, nameOffset, nameLength, teamOffset);
	}
}
