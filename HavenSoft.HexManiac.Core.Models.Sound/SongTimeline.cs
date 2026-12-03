using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// A song laid out in time: every note of every track with its start tick, so the song can be drawn, and its loop (where it jumps back from and to).
/// The ticks are the engine's: 24 to a quarter note, 96 to a whole note (what mid2agb writes with its default time base).
/// Patterns (PATT) and repeats (REPT) are unrolled, so the timeline is what the player hears; a GOTO back to an earlier point of the track is the loop and ends the walk.
/// </summary>
public class SongTimeline
{
	public const int TicksPerBeat = 24;

	public const int BeatsPerBar = 4;

	public const int TicksPerBar = 96;

	private const int MaxEvents = 200000;

	public SongHeader Header { get; init; }

	public IReadOnlyList<TimelineTrack> Tracks { get; init; } = Array.Empty<TimelineTrack>();

	/// <summary>The first tempo of the song in beats per minute (the game's default is 150 when a song never sets one).</summary>
	public int Tempo { get; init; } = 150;

	/// <summary>The tick the longest track ends at.</summary>
	public int Length
	{
		get
		{
			if (Tracks.Count != 0)
			{
				return Tracks.Max((TimelineTrack track) => Math.Max(track.End, (track.Notes.Count != 0) ? track.Notes.Max((TimelineNote note) => note.End) : 0));
			}
			return 0;
		}
	}

	/// <summary>The loop of the song: where the tracks jump back to and from (the first track that loops decides; -1 when the song plays once).</summary>
	public int LoopStart { get; init; } = -1;

	public int LoopEnd { get; init; } = -1;

	public bool HasLoop
	{
		get
		{
			if (LoopStart >= 0)
			{
				return LoopEnd > LoopStart;
			}
			return false;
		}
	}

	public IEnumerable<TimelineNote> AllNotes => Tracks.SelectMany((TimelineTrack track) => track.Notes);

	public double SecondsPerTick => 60.0 / (double)Math.Max(1, Tempo) / 24.0;

	public string Describe(int tick)
	{
		return $"{tick / 96 + 1}:{tick % 96 / 24 + 1}:{tick % 24:D2}";
	}

	/// <summary>Parses "bar:beat:tick" (1-based bar and beat), "bar:beat", or a plain tick count.</summary>
	public static bool TryParsePosition(string text, out int tick)
	{
		tick = 0;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		string[] parts = text.Trim().Split(':', '.');
		if (parts.Length == 1)
		{
			if (int.TryParse(parts[0], out tick))
			{
				return tick >= 0;
			}
			return false;
		}
		if (!int.TryParse(parts[0], out var bar) || bar < 1)
		{
			return false;
		}
		int beat = 1;
		int rest = 0;
		if (parts.Length > 1 && (!int.TryParse(parts[1], out beat) || beat < 1 || beat > 4))
		{
			return false;
		}
		if (parts.Length > 2 && (!int.TryParse(parts[2], out rest) || rest < 0 || rest >= 24))
		{
			return false;
		}
		tick = (bar - 1) * 96 + (beat - 1) * 24 + rest;
		return true;
	}

	/// <summary>Reads the song at a header. The walk is bounded, so a damaged song gives a short or empty timeline rather than an endless one.</summary>
	public static SongTimeline Read(IDataModel model, SongHeader header)
	{
		List<TimelineTrack> tracks = new List<TimelineTrack>();
		int loopStart = -1;
		int loopEnd = -1;
		int tempo = 150;
		bool tempoSet = false;
		for (int i = 0; i < header.TrackCount; i++)
		{
			TimelineTrack track = new TimelineTrack
			{
				Index = i
			};
			ReadTrack(model, header.Tracks[i], track, out var firstTempo);
			if (!tempoSet && firstTempo > 0)
			{
				tempo = firstTempo;
				tempoSet = true;
			}
			if (loopStart < 0 && track.LoopStart >= 0 && track.LoopEnd > track.LoopStart)
			{
				loopStart = track.LoopStart;
				loopEnd = track.LoopEnd;
			}
			tracks.Add(track);
		}
		return new SongTimeline
		{
			Header = header,
			Tracks = tracks,
			Tempo = tempo,
			LoopStart = loopStart,
			LoopEnd = loopEnd
		};
	}

	private static void ReadTrack(IDataModel model, int start, TimelineTrack track, out int firstTempo)
	{
		firstTempo = 0;
		int pc = start;
		int time = 0;
		int runningStatus = 0;
		int key = 60;
		int velocity = 127;
		Stack<int> patternStack = new Stack<int>();
		Dictionary<int, int> repeats = new Dictionary<int, int>();
		Dictionary<int, int> ticksAt = new Dictionary<int, int>();
		Dictionary<int, TimelineNote> ties = new Dictionary<int, TimelineNote>();
		Dictionary<int, int> tiesStart = new Dictionary<int, int>();
		int guard = 200000;
		while (pc >= 0 && pc < model.Count && guard-- > 0)
		{
			if (patternStack.Count == 0 && !ticksAt.ContainsKey(pc))
			{
				ticksAt[pc] = time;
			}
			int command = model[pc];
			int argStart;
			if (command < 128)
			{
				command = runningStatus;
				if (command < 128)
				{
					pc++;
					continue;
				}
				argStart = pc;
			}
			else
			{
				argStart = pc + 1;
				if (command >= 189)
				{
					runningStatus = command;
				}
			}
			if (command <= 176)
			{
				time += MPlayDef.ClockTable[command - 128];
				pc = argStart;
				continue;
			}
			if (command >= 207)
			{
				int length = MPlayDef.ClockTable[command - 207];
				int args = 0;
				if (HasArg(0))
				{
					key = Arg(0);
					args = 1;
					if (HasArg(1))
					{
						velocity = Arg(1);
						args = 2;
						if (HasArg(2))
						{
							length += Arg(2);
							args = 3;
						}
					}
				}
				if (command == 207)
				{
					TimelineNote tie = new TimelineNote
					{
						Track = track.Index,
						Start = time,
						Length = 0,
						Key = key,
						Velocity = velocity
					};
					ties[key] = tie;
					tiesStart[key] = time;
				}
				else
				{
					track.Notes.Add(new TimelineNote
					{
						Track = track.Index,
						Start = time,
						Length = length,
						Key = key,
						Velocity = velocity
					});
				}
				pc = argStart + args;
				continue;
			}
			int num;
			switch (command)
			{
			case 177:
				track.End = time;
				EndTies(ties, tiesStart, time, track);
				return;
			case 178:
			{
				int target2 = model.ReadPointer(argStart);
				if (patternStack.Count == 0 && ticksAt.TryGetValue(target2, out var targetTick) && targetTick <= time)
				{
					track.LoopStart = targetTick;
					track.LoopEnd = time;
					track.End = time;
					EndTies(ties, tiesStart, time, track);
					return;
				}
				if (target2 < 0 || target2 >= model.Count)
				{
					track.End = time;
					return;
				}
				pc = target2;
				continue;
			}
			case 179:
			{
				int target = model.ReadPointer(argStart);
				if (target < 0 || target >= model.Count || patternStack.Count >= 3)
				{
					pc = argStart + 4;
					continue;
				}
				patternStack.Push(argStart + 4);
				pc = target;
				continue;
			}
			case 180:
				pc = ((patternStack.Count > 0) ? patternStack.Pop() : argStart);
				continue;
			case 181:
			{
				int count = Arg(0);
				int target3 = model.ReadPointer(argStart + 1);
				if (target3 < 0 || target3 >= model.Count)
				{
					pc = argStart + 5;
				}
				else if (count == 0)
				{
					if (ticksAt.TryGetValue(target3, out var targetTick2) && targetTick2 <= time)
					{
						track.LoopStart = targetTick2;
						track.LoopEnd = time;
						track.End = time;
						EndTies(ties, tiesStart, time, track);
						return;
					}
					pc = target3;
				}
				else
				{
					repeats.TryGetValue(pc, out var taken);
					taken++;
					if (taken < count)
					{
						repeats[pc] = taken;
						pc = target3;
					}
					else
					{
						repeats[pc] = 0;
						pc = argStart + 5;
					}
				}
				continue;
			}
			case 206:
			{
				int endKey = (HasArg(0) ? Arg(0) : key);
				if (ties.TryGetValue(endKey, out var tie2))
				{
					track.Notes.Add(new TimelineNote
					{
						Track = track.Index,
						Start = tiesStart[endKey],
						Length = Math.Max(1, time - tiesStart[endKey]),
						Key = tie2.Key,
						Velocity = tie2.Velocity
					});
					ties.Remove(endKey);
					tiesStart.Remove(endKey);
				}
				pc = argStart + (HasArg(0) ? 1 : 0);
				continue;
			}
			case 185:
				num = 3;
				break;
			case 205:
				num = 2;
				break;
			case 186:
			case 187:
			case 188:
			case 189:
			case 190:
			case 191:
			case 192:
			case 193:
			case 194:
			case 195:
			case 196:
			case 197:
			case 198:
			case 199:
			case 200:
			case 201:
			case 202:
			case 203:
			case 204:
				num = 1;
				break;
			case 182:
			case 183:
			case 184:
				num = 1;
				break;
			default:
				num = 0;
				break;
			}
			int argCount = num;
			byte[] bytes = new byte[1 + argCount];
			bytes[0] = (byte)command;
			for (int i = 0; i < argCount; i++)
			{
				bytes[1 + i] = (byte)Arg(i);
			}
			if (command == 187 && firstTempo == 0)
			{
				firstTempo = bytes[1] * 2;
			}
			track.Commands.Add(new TimelineCommand
			{
				Track = track.Index,
				Time = time,
				Bytes = bytes
			});
			pc = argStart + argCount;
			int Arg(int index)
			{
				if (argStart + index >= model.Count)
				{
					return 0;
				}
				return model[argStart + index];
			}
			bool HasArg(int index)
			{
				if (argStart + index < model.Count)
				{
					return model[argStart + index] < 128;
				}
				return false;
			}
		}
		track.End = time;
		EndTies(ties, tiesStart, time, track);
	}

	private static void EndTies(Dictionary<int, TimelineNote> ties, Dictionary<int, int> starts, int time, TimelineTrack track)
	{
		foreach (var (key, tie) in ties)
		{
			track.Notes.Add(new TimelineNote
			{
				Track = track.Index,
				Start = starts[key],
				Length = Math.Max(1, time - starts[key]),
				Key = tie.Key,
				Velocity = tie.Velocity
			});
		}
		ties.Clear();
		starts.Clear();
	}
}
