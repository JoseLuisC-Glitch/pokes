using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// Writes a song back from its timeline with a loop between two ticks: each track plays to the loop end and jumps back to the loop start (GOTO), or plays once and ends (FINE) when there is no loop.
/// Patterns and repeats are written out in full (the song may grow a little), notes are written with their key and velocity, waits as the engine's wait commands.
/// The result is the whole song: the tracks, then the header; 'headerOffset' says where the header is in it.
/// </summary>
public static class SongLoopWriter
{
	/// <summary>One track: its commands and notes in time order, waits between them, the loop label at loopStart and GOTO at loopEnd.</summary>
	/// <summary>The volume a track plays at now: its first VOL, or the engine's default when it never sets one.</summary>
	public const int DefaultVolume = 127;

	/// <param name="trackVolumes">The volume (0-127) each track is to play at, or -1 to keep its own: every VOL of the track is scaled so that its first one becomes this (a track that is silent now, or never sets one, gets exactly this). Null: unchanged.</param>
	/// <param name="trackPrograms">The instrument (slot of the voicegroup) each track is to play, or -1 to keep its own: every VOICE of the track selects it. Null: unchanged.</param>
	/// <param name="deletedTracks">True for each track that is left out of the written song. Null: none.</param>
	/// <param name="voicegroup">The voicegroup the written header points at, or -1 for the song's own.</param>
	public static byte[] Write(SongTimeline timeline, int loopStart, int loopEnd, int baseAddress, out int headerOffset, int[] trackVolumes = null, int[] trackPrograms = null, int voicegroup = -1, bool[] deletedTracks = null)
	{
		SongHeader header = timeline.Header;
		List<int> trackOffsets = new List<int>();
		List<byte> all = new List<byte>();
		bool loops = loopStart >= 0 && loopEnd > loopStart;
		foreach (TimelineTrack track in timeline.Tracks)
		{
			if (deletedTracks == null || track.Index >= deletedTracks.Length || !deletedTracks[track.Index])
			{
				trackOffsets.Add(all.Count);
				int volume = ((trackVolumes != null && track.Index < trackVolumes.Length) ? trackVolumes[track.Index] : (-1));
				int program = ((trackPrograms != null && track.Index < trackPrograms.Length) ? trackPrograms[track.Index] : (-1));
				byte[] bytes = WriteTrack(track, loops ? loopStart : (-1), loops ? loopEnd : (-1), baseAddress + all.Count, volume, program);
				all.AddRange(bytes);
			}
		}
		while (all.Count % 4 != 0)
		{
			all.Add(0);
		}
		headerOffset = all.Count;
		all.Add((byte)trackOffsets.Count);
		all.Add((byte)header.BlockCount);
		all.Add((byte)header.Priority);
		all.Add((byte)header.Reverb);
		AddPointer(all, ((voicegroup >= 0) ? voicegroup : header.Voicegroup) + 134217728);
		foreach (int offset in trackOffsets)
		{
			AddPointer(all, baseAddress + offset + 134217728);
		}
		return all.ToArray();
	}

	private static void AddPointer(List<byte> bytes, int value)
	{
		bytes.Add((byte)value);
		bytes.Add((byte)(value >> 8));
		bytes.Add((byte)(value >> 16));
		bytes.Add((byte)(value >> 24));
	}

	public static int CurrentVolume(TimelineTrack track)
	{
		TimelineCommand? timelineCommand = track.Commands.FirstOrDefault((TimelineCommand command) => command.Command == 190);
		if (timelineCommand == null)
		{
			return 127;
		}
		return timelineCommand.Bytes[1];
	}

	private static byte[] WriteTrack(TimelineTrack track, int loopStart, int loopEnd, int trackAddress, int volume = -1, int program = -1)
	{
		int end = ((loopEnd >= 0) ? loopEnd : track.End);
		List<(int, int, byte[])> events = new List<(int, int, byte[])>();
		int current = CurrentVolume(track);
		bool setVolume = volume >= 0 && volume != current;
		double factor = ((current > 0) ? ((double)volume / (double)current) : 0.0);
		foreach (TimelineCommand command in track.Commands)
		{
			if (command.Time <= end)
			{
				byte[] commandBytes = command.Bytes;
				if (setVolume && command.Command == 190)
				{
					commandBytes = new byte[2]
					{
						190,
						(byte)Clamp((current > 0 && command.Bytes[1] > 0) ? ((int)Math.Round((double)(int)command.Bytes[1] * factor)) : volume)
					};
				}
				if (program >= 0 && command.Command == 189)
				{
					commandBytes = new byte[2]
					{
						189,
						(byte)Clamp(program)
					};
				}
				events.Add((command.Time, 0, commandBytes));
			}
		}
		if (program >= 0 && !track.Commands.Any((TimelineCommand timelineCommand) => timelineCommand.Command == 189))
		{
			events.Add((0, 0, new byte[2]
			{
				189,
				(byte)Clamp(program)
			}));
		}
		if (setVolume && !track.Commands.Any((TimelineCommand timelineCommand) => timelineCommand.Command == 190 && timelineCommand.Time <= Math.Max(0, (track.Notes.Count != 0) ? track.Notes.Min((TimelineNote timelineNote) => timelineNote.Start) : 0)))
		{
			events.Add((0, 0, new byte[2]
			{
				190,
				(byte)Clamp(volume)
			}));
		}
		foreach (TimelineNote note in track.Notes)
		{
			if (note.Start >= end)
			{
				continue;
			}
			int length = Math.Min(note.Length, end - note.Start);
			if (length > 0)
			{
				if (length <= 96)
				{
					events.Add((note.Start, 2, ShortNote(note.Key, note.Velocity, length)));
					continue;
				}
				events.Add((note.Start, 2, new byte[3]
				{
					207,
					(byte)Clamp(note.Key),
					(byte)Clamp(note.Velocity)
				}));
				events.Add((note.Start + length, 1, new byte[2]
				{
					206,
					(byte)Clamp(note.Key)
				}));
			}
		}
		List<(int, int, byte[])> list = events.OrderBy(((int time, int order, byte[] bytes) e) => e.time).ThenBy(((int time, int order, byte[] bytes) e) => e.order).ToList();
		List<byte> bytes = new List<byte>();
		int time = 0;
		int loopLabel = ((loopStart != 0) ? (-1) : 0);
		foreach (var (eventTime, _, data) in list)
		{
			Advance(Math.Min(eventTime, end));
			bytes.AddRange(data);
		}
		Advance(end);
		if (loopStart >= 0 && loopLabel < 0)
		{
			loopLabel = bytes.Count;
		}
		if (loopStart >= 0)
		{
			bytes.Add(178);
			AddPointer(bytes, trackAddress + loopLabel + 134217728);
		}
		bytes.Add(177);
		return bytes.ToArray();
		void Advance(int to)
		{
			if (loopStart >= 0 && loopLabel < 0 && time < loopStart && loopStart < to)
			{
				Wait(loopStart);
				loopLabel = bytes.Count;
			}
			Wait(to);
			if (loopStart >= 0 && loopLabel < 0 && time >= loopStart)
			{
				loopLabel = bytes.Count;
			}
		}
		void Wait(int to)
		{
			int index;
			for (; time < to; time += MPlayDef.ClockTable[index])
			{
				int step = Math.Min(96, to - time);
				index = Array.FindLastIndex(MPlayDef.ClockTable, (int clock) => clock <= step && clock > 0);
				bytes.Add((byte)(128 + index));
			}
		}
	}

	private static int Clamp(int value)
	{
		return Math.Max(0, Math.Min(127, value));
	}

	/// <summary>N01..N96 key velocity: a length the engine has no command for takes the next shorter one, plus the difference as the gate time argument.</summary>
	private static byte[] ShortNote(int key, int velocity, int length)
	{
		int index = Array.IndexOf(MPlayDef.ClockTable, length);
		if (index <= 0)
		{
			index = Array.FindLastIndex(MPlayDef.ClockTable, (int clock) => clock < length && clock > 0);
			return new byte[4]
			{
				(byte)(207 + index),
				(byte)Clamp(key),
				(byte)Clamp(velocity),
				(byte)Math.Min(127, length - MPlayDef.ClockTable[index])
			};
		}
		return new byte[3]
		{
			(byte)(207 + index),
			(byte)Clamp(key),
			(byte)Clamp(velocity)
		};
	}
}
