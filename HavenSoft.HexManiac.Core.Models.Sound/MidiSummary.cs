using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>A quick read of a MIDI file for the Sound tab: the channels and what they play, the loop markers, and how loud the file gets.</summary>
public class MidiSummary
{
	public int Format { get; init; }

	public int TicksPerBeat { get; init; }

	public IReadOnlyList<MidiChannelInfo> Channels { get; init; } = Array.Empty<MidiChannelInfo>();

	/// <summary>The time (in ticks) of the '[' and ']' markers mid2agb loops between, or -1.</summary>
	public int LoopStart { get; init; } = -1;

	public int LoopEnd { get; init; } = -1;

	public int LastNoteEnd { get; init; }

	/// <summary>
	/// The loudest moment: the sum over the notes sounding at once of volume x expression x velocity (each 0-1). A song of the games peaks at about 3 after its master volume;
	/// a file mixed for a soundcard at 7 or more clips on the GBA and sounds torn.
	/// </summary>
	public double PeakLoudness { get; init; }

	public IEnumerable<MidiChannelInfo> PlayingChannels => Channels.Where((MidiChannelInfo channel) => channel.Notes > 0);

	/// <summary>Reads the file. Throws MidiConversionException on a file that is not a MIDI file.</summary>
	public static MidiSummary Read(byte[] data)
	{
		return Read(data, null);
	}

	/// <summary>Reads the file; 'volumeScale' (per channel, 0-15) and 'foldExpression' say how the channels will be shaped, so PeakLoudness is the loudness after shaping.</summary>
	public static MidiSummary Read(byte[] data, double[] volumeScale, bool foldExpression = true)
	{
		if (data == null || data.Length < 14 || data[0] != 77 || data[1] != 84 || data[2] != 104 || data[3] != 100)
		{
			throw new MidiConversionException("This is not a MIDI file (it does not start with MThd).");
		}
		int format = (data[8] << 8) | data[9];
		int trackCount = (data[10] << 8) | data[11];
		int division = (data[12] << 8) | data[13];
		List<(int, int, int, int, int)> events = new List<(int, int, int, int, int)>();
		int loopStart = -1;
		int loopEnd = -1;
		int position = 14;
		for (int track = 0; track < trackCount; track++)
		{
			if (position + 8 > data.Length)
			{
				break;
			}
			if (data[position] != 77)
			{
				break;
			}
			if (data[position + 1] != 84)
			{
				break;
			}
			if (data[position + 2] != 114)
			{
				break;
			}
			if (data[position + 3] != 107)
			{
				break;
			}
			int length = (data[position + 4] << 24) | (data[position + 5] << 16) | (data[position + 6] << 8) | data[position + 7];
			int p = position + 8;
			int end = Math.Min(data.Length, p + length);
			int status = 0;
			int time = 0;
			while (p < end)
			{
				time += ReadVlq(data, ref p, end);
				if (p >= end)
				{
					break;
				}
				int b = data[p];
				switch (b)
				{
				case 255:
				{
					if (p + 2 > end)
					{
						break;
					}
					byte b2 = data[p + 1];
					p += 2;
					int metaLength = ReadVlq(data, ref p, end);
					if (b2 == 6 && metaLength >= 1 && p < end)
					{
						string text = Encoding.ASCII.GetString(data, p, Math.Min(metaLength, end - p)).Trim();
						if (text == "[" && loopStart < 0)
						{
							loopStart = time;
						}
						if (text == "]" && loopEnd < 0)
						{
							loopEnd = time;
						}
					}
					p += metaLength;
					continue;
				}
				case 240:
				case 247:
				{
					p++;
					int sysex = ReadVlq(data, ref p, end);
					p += sysex;
					continue;
				}
				default:
				{
					if ((b & 0x80) != 0)
					{
						status = b;
						p++;
					}
					int kind = status & 0xF0;
					int channel = status & 0xF;
					switch (kind)
					{
					case 128:
					case 144:
					case 160:
					case 176:
					case 224:
						if (p + 2 <= end)
						{
							int a = data[p];
							int c = data[p + 1];
							p += 2;
							if (kind == 144 && c == 0)
							{
								kind = 128;
							}
							events.Add((time, kind, channel, a, c));
							continue;
						}
						break;
					case 192:
					case 208:
						if (p + 1 <= end)
						{
							events.Add((time, kind, channel, data[p], 0));
							p++;
							continue;
						}
						break;
					}
					break;
				}
				}
				break;
			}
			position = end;
		}
		List<MidiChannelInfo> channels = new List<MidiChannelInfo>();
		int i;
		for (i = 0; i < 16; i++)
		{
			List<(int, int, int, int, int)> source = events.Where(((int time, int kind, int channel, int a, int b) tuple) => tuple.channel == i).ToList();
			List<int> programs = source.Where(((int time, int kind, int channel, int a, int b) tuple) => tuple.kind == 192).Select(((int time, int kind, int channel, int a, int b) tuple) => tuple.a).ToList();
			List<int> volumes = source.Where(((int time, int kind, int channel, int a, int b) tuple) => tuple.kind == 176 && tuple.a == 7).Select(((int time, int kind, int channel, int a, int b) tuple) => tuple.b).ToList();
			List<int> expressions = source.Where(((int time, int kind, int channel, int a, int b) tuple) => tuple.kind == 176 && tuple.a == 11).Select(((int time, int kind, int channel, int a, int b) tuple) => tuple.b).ToList();
			List<(int, int, int, int, int)> notes = source.Where(((int time, int kind, int channel, int a, int b) tuple) => tuple.kind == 144).ToList();
			channels.Add(new MidiChannelInfo
			{
				Channel = i,
				Program = ((programs.Count > 0) ? programs[0] : (-1)),
				Programs = programs.Distinct().ToList(),
				Notes = notes.Count,
				Volume = ((volumes.Count > 0) ? Median(volumes) : 127),
				Expression = ((expressions.Count > 0) ? Median(expressions) : 127),
				AverageVelocity = ((notes.Count > 0) ? notes.Average(((int time, int kind, int channel, int a, int b) tuple) => tuple.b) : 0.0),
				LowestNote = ((notes.Count > 0) ? notes.Min(((int time, int kind, int channel, int a, int b) tuple) => tuple.a) : 0),
				HighestNote = ((notes.Count > 0) ? notes.Max(((int time, int kind, int channel, int a, int b) tuple) => tuple.a) : 0)
			});
		}
		List<(int, int, int, int, int)> list = events.OrderBy(((int time, int kind, int channel, int a, int b) tuple) => tuple.time).ToList();
		double[] volume = Enumerable.Repeat(127.0, 16).ToArray();
		double[] expression = Enumerable.Repeat(127.0, 16).ToArray();
		Dictionary<(int, int), double> active = new Dictionary<(int, int), double>();
		double peak = 0.0;
		int lastNoteEnd = 0;
		foreach (var e in list)
		{
			if (e.Item2 == 176 && e.Item4 == 7)
			{
				volume[e.Item3] = e.Item5;
			}
			else if (e.Item2 == 176 && e.Item4 == 11)
			{
				expression[e.Item3] = e.Item5;
			}
			else if (e.Item2 == 144)
			{
				double scale = ((volumeScale != null && e.Item3 < volumeScale.Length) ? volumeScale[e.Item3] : 1.0);
				double level = Math.Min(127.0, volume[e.Item3] * scale * (foldExpression ? (expression[e.Item3] / 127.0) : 1.0)) / 127.0;
				active[(e.Item3, e.Item4)] = level * (double)e.Item5 / 127.0;
				peak = Math.Max(peak, active.Values.Sum());
			}
			else if (e.Item2 == 128)
			{
				active.Remove((e.Item3, e.Item4));
				lastNoteEnd = Math.Max(lastNoteEnd, e.Item1);
			}
		}
		return new MidiSummary
		{
			Format = format,
			TicksPerBeat = division,
			Channels = channels,
			LoopStart = loopStart,
			LoopEnd = loopEnd,
			PeakLoudness = peak,
			LastNoteEnd = lastNoteEnd
		};
	}

	private static int Median(List<int> values)
	{
		List<int> list = values.OrderBy((int value) => value).ToList();
		return list[list.Count / 2];
	}

	private static int ReadVlq(byte[] data, ref int p, int end)
	{
		int value = 0;
		for (int i = 0; i < 4; i++)
		{
			if (p >= end)
			{
				break;
			}
			int b = data[p++];
			value = (value << 7) | (b & 0x7F);
			if ((b & 0x80) == 0)
			{
				break;
			}
		}
		return value;
	}
}
