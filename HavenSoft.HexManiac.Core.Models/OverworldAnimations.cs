using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models;

/// <summary>
/// The animation table of an overworld sprite (the info's anims pointer): a list of pointers, one per animation, to sequences of commands.
/// Read and written straight from the ROM data so that it works whatever the metadata says about those bytes. Only the numbers inside a command are
/// ever changed (the picture, the duration, the flips, a loop count or a jump target): the sequences keep their length, so nothing else needs to move.
/// </summary>
public static class OverworldAnimations
{
	public const int MaxSequences = 64;

	private const int MaxCommands = 128;

	private static readonly string[] Directions = new string[4] { "south", "north", "west", "east" };

	private static readonly string[] StandardKinds = new string[5] { "stand facing", "walk", "walk fast", "walk faster", "walk fastest" };

	/// <summary>
	/// The name the game's own code gives animation number <paramref name="index" /> of the player's walking sheet (ANIM_STD_FACE_SOUTH ... ANIM_RUN_SOUTH ... ANIM_SPIN_EAST).
	/// The first 20 animations are the same in every sprite that walks; the others differ per sprite, so they are only named for the player's sheet (<paramref name="playerSheet" />).
	/// </summary>
	public static string Name(int index, bool playerSheet)
	{
		if (index < 0)
		{
			return $"animation {index}";
		}
		if (index < 20)
		{
			return StandardKinds[index / 4] + " " + Directions[index % 4];
		}
		if (playerSheet && index < 24)
		{
			return "run " + Directions[index - 20];
		}
		if (!playerSheet || index >= 28)
		{
			return $"animation {index}";
		}
		return "spin " + Directions[index - 24];
	}

	/// <summary>
	/// The sequences of the table at <paramref name="table" />. Reads until an entry stops being a pointer into the data, the table reaches <paramref name="limit" /> bytes
	/// (pass the room up to the next anchor, or 0 for no limit), or <see cref="F:HavenSoft.HexManiac.Core.Models.OverworldAnimations.MaxSequences" />. Returns an empty list if the address is not a table of sequences.
	/// </summary>
	public static IReadOnlyList<OverworldAnimSequence> Read(IDataModel model, int table, int limit = 0, bool playerSheet = false)
	{
		List<OverworldAnimSequence> result = new List<OverworldAnimSequence>();
		if (table < 0 || table + 4 > model.Count)
		{
			return result;
		}
		int entries = 64;
		if (limit > 0)
		{
			entries = Math.Min(entries, limit / 4);
		}
		for (int i = 0; i < entries && table + 4 * i + 4 <= model.Count; i++)
		{
			int address = model.ReadPointer(table + 4 * i);
			if (address < 0 || address + 4 > model.Count)
			{
				break;
			}
			List<OverworldAnimCommand> commands = new List<OverworldAnimCommand>();
			for (int c = 0; c < 128 && address + 4 * c + 4 <= model.Count; c++)
			{
				OverworldAnimCommand command = OverworldAnimCommand.Decode(model.ReadMultiByteValue(address + 4 * c, 4));
				commands.Add(command);
				if (command.Kind == OverworldAnimCommandKind.Jump || command.Kind == OverworldAnimCommandKind.End)
				{
					break;
				}
			}
			result.Add(new OverworldAnimSequence(i, address, Name(i, playerSheet), commands));
		}
		return result;
	}

	/// <summary>The biggest picture number any of the sequences shows, or -1 if none show one.</summary>
	public static int BiggestFrame(IEnumerable<OverworldAnimSequence> sequences)
	{
		int biggest = -1;
		foreach (OverworldAnimSequence sequence in sequences)
		{
			foreach (int frame in sequence.Frames)
			{
				biggest = Math.Max(biggest, frame);
			}
		}
		return biggest;
	}

	/// <summary>Which animations show picture <paramref name="frame" />, and for how long ("run south (5 ticks)").</summary>
	public static IReadOnlyList<string> DescribeFrameUse(IEnumerable<OverworldAnimSequence> sequences, int frame)
	{
		List<string> result = new List<string>();
		foreach (OverworldAnimSequence sequence in sequences)
		{
			List<OverworldAnimCommand> shown = sequence.Commands.Where((OverworldAnimCommand c) => c.Kind == OverworldAnimCommandKind.Frame && c.Frame == frame).ToList();
			if (shown.Count != 0)
			{
				result.Add(sequence.Name + " (" + string.Join("/", shown.Select((OverworldAnimCommand c) => c.Duration).Distinct()) + " ticks)");
			}
		}
		return result;
	}

	/// <summary>
	/// Changes command <paramref name="commandIndex" /> of a sequence in place. Returns false (and writes nothing) if the command is not in the sequence,
	/// the kind would change, or a number does not fit (picture 0 to 32766, duration 0 to 63, argument 0 to 255).
	/// </summary>
	public static bool TrySetCommand(IDataModel model, ModelDelta token, OverworldAnimSequence sequence, int commandIndex, OverworldAnimCommand replacement)
	{
		if (sequence == null || replacement == null || commandIndex < 0 || commandIndex >= sequence.Commands.Count)
		{
			return false;
		}
		if (sequence.Commands[commandIndex].Kind != replacement.Kind)
		{
			return false;
		}
		if (replacement.Kind == OverworldAnimCommandKind.Frame && (replacement.Frame < 0 || replacement.Frame > 32766 || replacement.Duration < 0 || replacement.Duration > 63))
		{
			return false;
		}
		if (replacement.Kind != OverworldAnimCommandKind.Frame && replacement.Kind != OverworldAnimCommandKind.End && (replacement.Argument < 0 || replacement.Argument > 255))
		{
			return false;
		}
		int address = sequence.Address + 4 * commandIndex;
		if (address + 4 > model.Count)
		{
			return false;
		}
		int word = replacement.Encode();
		word |= model.ReadMultiByteValue(address, 4) & -16777216;
		for (int i = 0; i < 4; i++)
		{
			byte value = (byte)(word >> 8 * i);
			if (model[address + i] != value)
			{
				token.ChangeData(model, address + i, value);
			}
		}
		return true;
	}
}
