using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Sound;

public class TimelineTrack
{
	public int Index { get; init; }

	public List<TimelineNote> Notes { get; } = new List<TimelineNote>();

	public List<TimelineCommand> Commands { get; } = new List<TimelineCommand>();

	/// <summary>The tick the track ends at (its FINE, or the GOTO that loops it).</summary>
	public int End { get; set; }

	/// <summary>The ticks of the track's own loop (the GOTO at its end and the place it jumps to), or -1.</summary>
	public int LoopStart { get; set; } = -1;

	public int LoopEnd { get; set; } = -1;

	/// <summary>The first instrument the track selects, or -1.</summary>
	public int Voice
	{
		get
		{
			TimelineCommand? timelineCommand = Commands.FirstOrDefault((TimelineCommand command) => command.Command == 189);
			return ((int?)((timelineCommand != null) ? new byte?(timelineCommand.Bytes[1]) : ((byte?)null))) ?? (-1);
		}
	}

	public int LowestKey
	{
		get
		{
			if (Notes.Count != 0)
			{
				return Notes.Min((TimelineNote note) => note.Key);
			}
			return 60;
		}
	}

	public int HighestKey
	{
		get
		{
			if (Notes.Count != 0)
			{
				return Notes.Max((TimelineNote note) => note.Key);
			}
			return 60;
		}
	}
}
