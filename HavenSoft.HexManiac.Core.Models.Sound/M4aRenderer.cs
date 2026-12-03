using System;
using System.Collections.Generic;
using System.Linq;

namespace HavenSoft.HexManiac.Core.Models.Sound;

/// <summary>
/// A software version of the GBA's m4a ("Sappy") music engine: it runs a song's tracks the way MPlayMain does,
/// plays DirectSound samples and the four CGB channels (square 1/2, programmable wave, noise), and writes the mix to a WAV.
/// It's meant for previewing songs in the editor, so it favours clarity over cycle accuracy.
/// </summary>
public class M4aRenderer
{
	private class Tone
	{
		public int Address;

		public int Type;

		public int Key;

		public int Length;

		public int PanSweep;

		public int Wav;

		public int Attack;

		public int Decay;

		public int Sustain;

		public int Release;

		public bool IsCgb
		{
			get
			{
				if ((Type & 7) != 0)
				{
					return (Type & 0xC0) == 0;
				}
				return false;
			}
		}

		public int CgbChannel => Type & 7;
	}

	private class Track
	{
		public bool Exists = true;

		public int Pc;

		public int Wait;

		public int RunningStatus;

		public int Key;

		public int Velocity;

		public int GateTime;

		public Tone Tone;

		public int Vol;

		public int Pan;

		public int Bend;

		public int BendRange = 2;

		public int Tune;

		public int KeyShift;

		public int Priority;

		public int LfoSpeed = 22;

		public int LfoDelay;

		public int LfoDelayC;

		public int LfoSpeedC;

		public int Mod;

		public int ModT;

		public int ModM;

		public int VolX = 64;

		public int KeyM;

		public int PitM;

		public int VolML;

		public int VolMR;

		public bool VolChanged;

		public bool PitChanged;

		public readonly int[] PatternStack = new int[4];

		public int PatternLevel;

		public int RepN;

		public int Loops;

		public int Start;

		public readonly List<Channel> Channels = new List<Channel>();

		public int EchoVolume;

		public int EchoLength;
	}

	private enum Envelope
	{
		Release,
		Sustain,
		Decay,
		Attack
	}

	private class Channel
	{
		public Track Track;

		public bool On;

		public bool Starting;

		public bool Stopping;

		public bool Echo;

		public Envelope Phase;

		public int Type;

		public int Key;

		public int MidiKey;

		public int Priority;

		public int RhythmPan;

		public int GateTime;

		public int VelocityAtStart;

		public int Attack;

		public int Decay;

		public int Sustain;

		public int Release;

		public int EnvVolume;

		public int RightVolume;

		public int LeftVolume;

		public int EchoVolume;

		public int EchoLength;

		public double Age;

		public sbyte[] Data;

		public double Position;

		public double Step;

		public double SampleRate;

		public bool Loop;

		public int LoopStart;

		public int CgbNumber;

		public int EnvGoal;

		public int SustainGoal;

		public int EnvCounter;

		public int Length;

		public int LengthCounter;

		public int FrequencyRegister;

		public int Duty;

		public byte[] Wave;

		public int NoiseMode;

		public int Lfsr = 32767;

		public double Oscillator;

		public double NoiseCounter;
	}

	private class Player
	{
		public readonly List<Track> Tracks = new List<Track>();

		public int TempoD = 150;

		public int TempoI = 150;

		public int TempoU = 256;

		public int TempoC;

		public int Voicegroup;

		public int Priority;

		public readonly byte[] MemAcc = new byte[16];

		public readonly List<Channel> DirectSound = new List<Channel>();

		public readonly Channel[] Cgb = new Channel[5];

		public int C15;

		/// <summary>How many ticks of the sequence have passed (24 to a beat): the clock every track runs on.</summary>
		public int Ticks;
	}

	public const int OutputRate = 32768;

	private const double FramesPerSecond = 59.7275;

	private const int EngineRate = 13379;

	private const int MaxDirectSoundChannels = 12;

	private static readonly int[] ClockTable = MPlayDef.ClockTable;

	private readonly IDataModel model;

	private readonly Dictionary<int, GbaSample> sampleHeaders = new Dictionary<int, GbaSample>();

	private readonly Dictionary<int, sbyte[]> sampleData = new Dictionary<int, sbyte[]>();

	private static readonly int[] NoiseTable = new int[60]
	{
		215, 214, 213, 212, 199, 198, 197, 196, 183, 182,
		181, 180, 167, 166, 165, 164, 151, 150, 149, 148,
		135, 134, 133, 132, 119, 118, 117, 116, 103, 102,
		101, 100, 87, 86, 85, 84, 71, 70, 69, 68,
		55, 54, 53, 52, 39, 38, 37, 36, 23, 22,
		21, 20, 7, 6, 5, 4, 3, 2, 1, 0
	};

	private static readonly double[][] DutyCycles = new double[4][]
	{
		new double[1] { 0.125 },
		new double[1] { 0.25 },
		new double[1] { 0.5 },
		new double[1] { 0.75 }
	};

	/// <summary>How long the rendered song may be, including one repeat of its loop.</summary>
	public double MaxSeconds { get; set; } = 150.0;

	/// <summary>Seconds of fade-out added once every track has looped.</summary>
	public double FadeSeconds { get; set; } = 4.0;

	/// <summary>
	/// After Render: for each frame of the rendered song, the sample it starts at and the tick of the sequence the player was at (24 ticks to a beat).
	/// It is how a playing song is followed on the timeline. The tick keeps counting past the loop, like the player's clock does.
	/// </summary>
	public IReadOnlyList<(int sample, int tick)> TickMap { get; private set; } = Array.Empty<(int, int)>();

	public M4aRenderer(IDataModel model)
	{
		this.model = model;
	}

	public byte[] RenderWav(SongHeader header)
	{
		var (left, right) = Render(header);
		return ToWav(left, right, 32768);
	}

	/// <summary>
	/// Plays a single note of one instrument (the 12 byte ToneData at 'toneAddress') so it can be auditioned without a song:
	/// held for 'holdSeconds', then released, for at most 'maxSeconds'. Key splits and drum kits pick their sub-instrument from 'key', like in a song.
	/// </summary>
	public byte[] RenderPreviewNote(int toneAddress, int key = 60, int velocity = 100, double holdSeconds = 0.9, double maxSeconds = 3.0)
	{
		var (left, right) = RenderPreview(toneAddress, key, velocity, holdSeconds, maxSeconds);
		return ToWav(left, right, 32768);
	}

	public (float[] left, float[] right) RenderPreview(int toneAddress, int key = 60, int velocity = 100, double holdSeconds = 0.9, double maxSeconds = 3.0)
	{
		Tone tone = ReadTone(toneAddress);
		Player player = new Player
		{
			Priority = 0
		};
		for (int i = 1; i <= 4; i++)
		{
			player.Cgb[i] = new Channel
			{
				CgbNumber = i
			};
		}
		Track track = new Track
		{
			Tone = tone,
			Wait = 1073741823,
			Vol = 100,
			Key = key,
			Velocity = velocity,
			GateTime = (int)Math.Round(holdSeconds * 59.7275)
		};
		track.VolChanged = (track.PitChanged = true);
		TrkVolPitSet(track);
		player.Tracks.Add(track);
		StartNote(player, track);
		List<float> left = new List<float>();
		List<float> right = new List<float>();
		double sampleCarry = 0.0;
		int maxFrames = (int)(maxSeconds * 59.7275);
		for (int frame = 0; frame < maxFrames; frame++)
		{
			MPlayMain(player);
			sampleCarry += 548.6250052320958;
			int samples = (int)sampleCarry;
			sampleCarry -= (double)samples;
			(double[] left, double[] right) tuple = MixFrame(player, samples);
			double[] l = tuple.left;
			double[] r = tuple.right;
			for (int j = 0; j < samples; j++)
			{
				left.Add((float)l[j]);
				right.Add((float)r[j]);
			}
			if (!player.DirectSound.Any((Channel c) => c.On) && !player.Cgb.Skip(1).Any((Channel c) => c.On))
			{
				break;
			}
		}
		float[] leftArray = left.ToArray();
		float[] rightArray = right.ToArray();
		float peak = 0f;
		for (int i2 = 0; i2 < leftArray.Length; i2++)
		{
			peak = Math.Max(peak, Math.Abs(leftArray[i2]));
			peak = Math.Max(peak, Math.Abs(rightArray[i2]));
		}
		float scale = ((peak > 0.95f) ? (0.95f / peak) : 1f);
		if (scale != 1f)
		{
			for (int i3 = 0; i3 < leftArray.Length; i3++)
			{
				leftArray[i3] *= scale;
				rightArray[i3] *= scale;
			}
		}
		return (left: leftArray, right: rightArray);
	}

	private Tone ReadTone(int address)
	{
		if (address < 0 || address + 12 > model.Count)
		{
			return null;
		}
		return new Tone
		{
			Address = address,
			Type = model[address],
			Key = model[address + 1],
			Length = model[address + 2],
			PanSweep = model[address + 3],
			Wav = model.ReadMultiByteValue(address + 4, 4),
			Attack = model[address + 8],
			Decay = model[address + 9],
			Sustain = model[address + 10],
			Release = model[address + 11]
		};
	}

	private int ToRomAddress(int value)
	{
		return value - 134217728;
	}

	private (GbaSample header, sbyte[] data) ReadSample(int pointerValue)
	{
		int address = ToRomAddress(pointerValue);
		if (!sampleHeaders.TryGetValue(address, out GbaSample header))
		{
			header = (GbaSample.TryRead(model, address, out GbaSample sample) ? sample : null);
			sampleHeaders[address] = header;
			if (header != null)
			{
				try
				{
					sampleData[address] = header.Decode(model);
				}
				catch
				{
					sampleData[address] = null;
					sampleHeaders[address] = null;
					header = null;
				}
			}
		}
		return (header: header, data: (header == null) ? null : sampleData[address]);
	}

	private byte[] ReadWave(int pointerValue)
	{
		int address = ToRomAddress(pointerValue);
		if (address < 0 || address + 16 > model.Count)
		{
			return null;
		}
		byte[] wave = new byte[16];
		for (int i = 0; i < 16; i++)
		{
			wave[i] = model[address + i];
		}
		return wave;
	}

	public (float[] left, float[] right) Render(SongHeader header)
	{
		Player player = new Player
		{
			Voicegroup = header.Voicegroup,
			Priority = header.Priority
		};
		List<(int, int)> tickMap = new List<(int, int)>();
		for (int i = 0; i < header.TrackCount; i++)
		{
			player.Tracks.Add(new Track
			{
				Pc = header.Tracks[i],
				Start = header.Tracks[i]
			});
		}
		for (int j = 1; j <= 4; j++)
		{
			player.Cgb[j] = new Channel
			{
				CgbNumber = j
			};
		}
		List<float> left = new List<float>();
		List<float> right = new List<float>();
		double sampleCarry = 0.0;
		int maxFrames = (int)(MaxSeconds * 59.7275);
		int fadeStart = -1;
		for (int frame = 0; frame < maxFrames; frame++)
		{
			tickMap.Add((left.Count, player.Ticks));
			MPlayMain(player);
			sampleCarry += 548.6250052320958;
			int samples = (int)sampleCarry;
			sampleCarry -= (double)samples;
			(double[] left, double[] right) tuple = MixFrame(player, samples);
			double[] l = tuple.left;
			double[] r = tuple.right;
			double fade = 1.0;
			if (fadeStart >= 0)
			{
				fade = Math.Max(0.0, 1.0 - (double)(frame - fadeStart) / (FadeSeconds * 59.7275));
			}
			for (int k = 0; k < samples; k++)
			{
				left.Add((float)(l[k] * fade));
				right.Add((float)(r[k] * fade));
			}
			bool flag = player.Tracks.Any((Track t) => t.Exists);
			bool anySound = player.DirectSound.Any((Channel c) => c.On) || player.Cgb.Skip(1).Any((Channel c) => c.On);
			if (!flag && !anySound)
			{
				break;
			}
			if (fadeStart < 0 && player.Tracks.Where((Track t) => t.Exists).All((Track t) => t.Loops > 0) && player.Tracks.Any((Track t) => t.Exists))
			{
				fadeStart = frame;
			}
			if (fadeStart >= 0 && fade <= 0.0)
			{
				break;
			}
		}
		TickMap = tickMap;
		float peak = 0f;
		for (int i2 = 0; i2 < left.Count; i2++)
		{
			peak = Math.Max(peak, Math.Abs(left[i2]));
			peak = Math.Max(peak, Math.Abs(right[i2]));
		}
		float scale = ((peak > 0.95f) ? (0.95f / peak) : 1f);
		float[] leftArray = left.ToArray();
		float[] rightArray = right.ToArray();
		if (scale != 1f)
		{
			for (int i3 = 0; i3 < leftArray.Length; i3++)
			{
				leftArray[i3] *= scale;
				rightArray[i3] *= scale;
			}
		}
		return (left: leftArray, right: rightArray);
	}

	private void MPlayMain(Player player)
	{
		player.TempoC += player.TempoI;
		while (player.TempoC >= 150)
		{
			player.TempoC -= 150;
			player.Ticks++;
			foreach (Track track in player.Tracks)
			{
				if (!track.Exists)
				{
					continue;
				}
				foreach (Channel chan in track.Channels.ToList())
				{
					if (!chan.On)
					{
						track.Channels.Remove(chan);
					}
					else if (chan.GateTime > 0)
					{
						chan.GateTime--;
						if (chan.GateTime == 0)
						{
							chan.Stopping = true;
						}
					}
				}
				if (track.Wait > 0)
				{
					track.Wait--;
				}
				int guard = 10000;
				while (track.Wait == 0 && track.Exists && guard-- > 0)
				{
					RunCommand(player, track);
				}
				if (track.LfoSpeed == 0 || track.Mod == 0)
				{
					continue;
				}
				if (track.LfoDelayC != 0)
				{
					track.LfoDelayC--;
					continue;
				}
				track.LfoSpeedC = (track.LfoSpeedC + track.LfoSpeed) & 0xFF;
				int c = track.LfoSpeedC;
				int r = ((((c - 64) & 0x80) != 0) ? ((sbyte)c) : (128 - c));
				int modM = (sbyte)(track.Mod * r >> 6);
				if (modM != track.ModM)
				{
					track.ModM = modM;
					if (track.ModT == 0)
					{
						track.PitChanged = true;
					}
					else
					{
						track.VolChanged = true;
					}
				}
			}
		}
		foreach (Track track2 in player.Tracks)
		{
			if (!track2.Exists || (!track2.VolChanged && !track2.PitChanged))
			{
				continue;
			}
			bool vol = track2.VolChanged;
			bool pit = track2.PitChanged;
			TrkVolPitSet(track2);
			foreach (Channel chan2 in track2.Channels)
			{
				if (chan2.On)
				{
					if (vol)
					{
						ChnVolSet(chan2, track2);
					}
					if (pit)
					{
						SetFrequency(chan2, track2);
					}
				}
			}
		}
	}

	private void TrkVolPitSet(Track track)
	{
		if (track.VolChanged)
		{
			int x = track.Vol * track.VolX >> 5;
			if (track.ModT == 1)
			{
				x = x * (track.ModM + 128) >> 7;
			}
			int y = 2 * track.Pan;
			if (track.ModT == 2)
			{
				y += track.ModM;
			}
			y = Math.Clamp(y, -128, 127);
			track.VolMR = (y + 128) * x >> 8;
			track.VolML = (127 - y) * x >> 8;
		}
		if (track.PitChanged)
		{
			int bend = track.Bend * track.BendRange;
			int x2 = (track.Tune + bend) * 4 + (track.KeyShift << 8);
			if (track.ModT == 0)
			{
				x2 += 16 * track.ModM;
			}
			track.KeyM = x2 >> 8;
			track.PitM = x2 & 0xFF;
		}
		track.VolChanged = (track.PitChanged = false);
	}

	private static void ChnVolSet(Channel chan, Track track)
	{
		int velocity = chan.VelocityAtStart;
		int right = (128 + chan.RhythmPan) * velocity * track.VolMR >> 14;
		int left = (127 - chan.RhythmPan) * velocity * track.VolML >> 14;
		chan.RightVolume = Math.Min(255, right);
		chan.LeftVolume = Math.Min(255, left);
		if (chan.CgbNumber != 0)
		{
			CgbModVol(chan);
		}
	}

	private int ReadArg(Track track)
	{
		if (track.Pc < 0 || track.Pc >= model.Count)
		{
			track.Exists = false;
			return 0;
		}
		return model[track.Pc++];
	}

	private int ReadPointerArg(Track track)
	{
		if (track.Pc < 0 || track.Pc + 4 > model.Count)
		{
			track.Exists = false;
			return -1;
		}
		int result = model.ReadPointer(track.Pc);
		track.Pc += 4;
		return result;
	}

	private void RunCommand(Player player, Track track)
	{
		if (track.Pc < 0 || track.Pc >= model.Count)
		{
			StopTrack(track);
			return;
		}
		int cmd = model[track.Pc];
		if (cmd < 128)
		{
			cmd = track.RunningStatus;
			if (cmd < 128)
			{
				track.Pc++;
				return;
			}
		}
		else
		{
			track.Pc++;
			if (cmd >= 189)
			{
				track.RunningStatus = cmd;
			}
		}
		if (cmd >= 207)
		{
			PlayNote(player, track, cmd - 207);
			return;
		}
		if (cmd <= 176)
		{
			track.Wait = ClockTable[cmd - 128];
			return;
		}
		switch (cmd)
		{
		case 177:
			StopTrack(track);
			break;
		case 178:
		{
			int target2 = ReadPointerArg(track);
			if (target2 < 0 || target2 >= model.Count)
			{
				StopTrack(track);
				break;
			}
			if (target2 <= track.Pc - 5)
			{
				track.Loops++;
			}
			track.Pc = target2;
			break;
		}
		case 179:
		{
			int target = ReadPointerArg(track);
			if (target < 0 || target >= model.Count)
			{
				StopTrack(track);
			}
			else if (track.PatternLevel < 3)
			{
				track.PatternStack[track.PatternLevel++] = track.Pc;
				track.Pc = target;
			}
			break;
		}
		case 180:
			if (track.PatternLevel > 0)
			{
				track.Pc = track.PatternStack[--track.PatternLevel];
			}
			break;
		case 181:
		{
			int count = ReadArg(track);
			int target4 = ReadPointerArg(track);
			if (target4 < 0 || target4 >= model.Count)
			{
				StopTrack(track);
			}
			else if (count == 0)
			{
				if (target4 <= track.Pc - 6)
				{
					track.Loops++;
				}
				track.Pc = target4;
			}
			else
			{
				track.RepN++;
				if (track.RepN < count)
				{
					track.Pc = target4;
				}
				else
				{
					track.RepN = 0;
				}
			}
			break;
		}
		case 185:
		{
			int op = ReadArg(track);
			int index = ReadArg(track) & 0xF;
			int data = ReadArg(track);
			byte[] mem = player.MemAcc;
			bool jump = false;
			switch (op)
			{
			default:
				return;
			case 0:
				mem[index] = (byte)data;
				return;
			case 1:
				mem[index] += (byte)data;
				return;
			case 2:
				mem[index] -= (byte)data;
				return;
			case 3:
				mem[index] = mem[data & 0xF];
				return;
			case 4:
				mem[index] += mem[data & 0xF];
				return;
			case 5:
				mem[index] -= mem[data & 0xF];
				return;
			case 6:
				jump = mem[index] == data;
				break;
			case 7:
				jump = mem[index] != data;
				break;
			case 8:
				jump = mem[index] > data;
				break;
			case 9:
				jump = mem[index] >= data;
				break;
			case 10:
				jump = mem[index] <= data;
				break;
			case 11:
				jump = mem[index] < data;
				break;
			case 12:
				jump = mem[index] == mem[data & 0xF];
				break;
			case 13:
				jump = mem[index] != mem[data & 0xF];
				break;
			case 14:
				jump = mem[index] > mem[data & 0xF];
				break;
			case 15:
				jump = mem[index] >= mem[data & 0xF];
				break;
			case 16:
				jump = mem[index] <= mem[data & 0xF];
				break;
			case 17:
				jump = mem[index] < mem[data & 0xF];
				break;
			}
			if (jump)
			{
				int target3 = ReadPointerArg(track);
				if (target3 >= 0 && target3 < model.Count)
				{
					if (target3 <= track.Pc - 4)
					{
						track.Loops++;
					}
					track.Pc = target3;
				}
			}
			else
			{
				track.Pc += 4;
			}
			break;
		}
		case 186:
			track.Priority = ReadArg(track);
			break;
		case 187:
			player.TempoD = ReadArg(track) * 2;
			player.TempoI = player.TempoD * player.TempoU >> 8;
			break;
		case 188:
			track.KeyShift = (sbyte)ReadArg(track);
			track.PitChanged = true;
			break;
		case 189:
		{
			int voice = ReadArg(track);
			track.Tone = ReadTone(player.Voicegroup + voice * 12);
			break;
		}
		case 190:
			track.Vol = ReadArg(track);
			track.VolChanged = true;
			break;
		case 191:
			track.Pan = ReadArg(track) - 64;
			track.VolChanged = true;
			break;
		case 192:
			track.Bend = ReadArg(track) - 64;
			track.PitChanged = true;
			break;
		case 193:
			track.BendRange = ReadArg(track);
			track.PitChanged = true;
			break;
		case 194:
			track.LfoSpeed = ReadArg(track);
			track.LfoSpeedC = 0;
			ClearModM(track);
			break;
		case 195:
			track.LfoDelay = ReadArg(track);
			break;
		case 196:
			track.Mod = ReadArg(track);
			if (track.Mod == 0)
			{
				ClearModM(track);
			}
			break;
		case 197:
		{
			int t = ReadArg(track);
			if (t != track.ModT)
			{
				track.ModT = t;
				track.VolChanged = true;
				track.PitChanged = true;
			}
			break;
		}
		case 200:
			track.Tune = ReadArg(track) - 64;
			track.PitChanged = true;
			break;
		case 205:
		{
			int sub = ReadArg(track);
			int value = ReadArg(track);
			switch (sub)
			{
			case 8:
				track.EchoVolume = value;
				break;
			case 9:
				track.EchoLength = value;
				break;
			}
			break;
		}
		case 206:
			EndTie(track);
			break;
		case 182:
		case 183:
		case 184:
		case 198:
		case 199:
		case 201:
		case 202:
		case 203:
		case 204:
			ReadArg(track);
			break;
		}
	}

	private static void ClearModM(Track track)
	{
		track.ModM = 0;
		if (track.ModT == 0)
		{
			track.PitChanged = true;
		}
		else
		{
			track.VolChanged = true;
		}
	}

	private void StopTrack(Track track)
	{
		track.Exists = false;
		foreach (Channel chan in track.Channels)
		{
			if (chan.On)
			{
				chan.Stopping = true;
			}
		}
	}

	private void EndTie(Track track)
	{
		int key = ((track.Pc < model.Count && model[track.Pc] < 128) ? model[track.Pc++] : track.Key);
		foreach (Channel chan in track.Channels)
		{
			if (chan.On && !chan.Stopping && chan.MidiKey == key)
			{
				chan.Stopping = true;
				break;
			}
		}
	}

	private void PlayNote(Player player, Track track, int clockIndex)
	{
		track.GateTime = ((clockIndex < ClockTable.Length) ? ClockTable[clockIndex] : 0);
		if (track.Pc < model.Count && model[track.Pc] < 128)
		{
			track.Key = model[track.Pc++];
			if (track.Pc < model.Count && model[track.Pc] < 128)
			{
				track.Velocity = model[track.Pc++];
				if (track.Pc < model.Count && model[track.Pc] < 128)
				{
					track.GateTime += model[track.Pc++];
				}
			}
		}
		StartNote(player, track);
	}

	/// <summary>Starts the track's current key/velocity/gate time on a channel, using the track's current tone.</summary>
	private void StartNote(Player player, Track track)
	{
		Tone tone = track.Tone;
		if (tone == null)
		{
			return;
		}
		int key = track.Key;
		int rhythmPan = 0;
		if ((tone.Type & 0xC0) != 0)
		{
			int index = key;
			if ((tone.Type & 0x40) != 0)
			{
				int table = ToRomAddress(tone.Attack | (tone.Decay << 8) | (tone.Sustain << 16) | (tone.Release << 24));
				if (table < 0 || table + key >= model.Count)
				{
					return;
				}
				index = model[table + key];
			}
			Tone sub = ReadTone(ToRomAddress(tone.Wav) + index * 12);
			if (sub == null || (sub.Type & 0xC0) != 0)
			{
				return;
			}
			if ((tone.Type & 0x80) != 0)
			{
				if ((sub.PanSweep & 0x80) != 0)
				{
					rhythmPan = (sub.PanSweep - 192) * 2;
				}
				key = sub.Key;
			}
			tone = sub;
		}
		int priority = Math.Min(255, track.Priority + player.Priority);
		Channel chan;
		if ((tone.Type & 7) != 0)
		{
			chan = player.Cgb[tone.Type & 7];
			if (chan.On && !chan.Stopping && chan.Priority > priority)
			{
				return;
			}
			chan.Track?.Channels.Remove(chan);
		}
		else
		{
			chan = AllocateDirectSound(player, priority);
			if (chan == null)
			{
				return;
			}
		}
		if (chan.Track != null)
		{
			chan.Track.Channels.Remove(chan);
		}
		track.Channels.Add(chan);
		chan.Track = track;
		track.LfoDelayC = track.LfoDelay;
		if (track.LfoDelay != 0)
		{
			ClearModM(track);
		}
		track.VolChanged = (track.PitChanged = true);
		TrkVolPitSet(track);
		chan.On = true;
		chan.Starting = true;
		chan.Stopping = false;
		chan.Echo = false;
		chan.Age = 0.0;
		chan.GateTime = track.GateTime;
		chan.Priority = priority;
		chan.Key = key;
		chan.MidiKey = track.Key;
		chan.RhythmPan = rhythmPan;
		chan.Type = tone.Type;
		chan.VelocityAtStart = track.Velocity;
		chan.Attack = tone.Attack;
		chan.Decay = tone.Decay;
		chan.Sustain = tone.Sustain;
		chan.Release = tone.Release;
		chan.EchoVolume = track.EchoVolume;
		chan.EchoLength = track.EchoLength;
		ChnVolSet(chan, track);
		if (chan.CgbNumber != 0)
		{
			chan.Length = tone.Length;
			chan.Duty = tone.Wav & 3;
			if (chan.CgbNumber == 3)
			{
				chan.Wave = ReadWave(tone.Wav);
			}
			if (chan.CgbNumber == 4)
			{
				chan.NoiseMode = tone.Wav & 1;
			}
			chan.Oscillator = 0.0;
			chan.Lfsr = 32767;
		}
		else
		{
			var (header, data) = ReadSample(tone.Wav);
			if (header == null || data == null || data.Length == 0)
			{
				chan.On = false;
				track.Channels.Remove(chan);
				return;
			}
			chan.Data = data;
			chan.SampleRate = header.SampleRate;
			chan.Loop = header.IsLooped;
			chan.LoopStart = Math.Clamp(header.LoopStart, 0, data.Length);
			chan.Position = 0.0;
		}
		SetFrequency(chan, track);
	}

	private Channel AllocateDirectSound(Player player, int priority)
	{
		Channel free = player.DirectSound.FirstOrDefault((Channel c) => !c.On);
		if (free != null)
		{
			return free;
		}
		if (player.DirectSound.Count < 12)
		{
			Channel chan = new Channel();
			player.DirectSound.Add(chan);
			return chan;
		}
		Channel victim = (from c in player.DirectSound
			where c.Stopping
			orderby c.Age descending
			select c).FirstOrDefault();
		if (victim == null)
		{
			victim = (from c in player.DirectSound
				orderby c.Priority, c.Age descending
				select c).First();
		}
		if (victim.Priority > priority)
		{
			return null;
		}
		victim.On = false;
		return victim;
	}

	private void SetFrequency(Channel chan, Track track)
	{
		int key = Math.Max(0, chan.Key + track.KeyM);
		double fine = (double)track.PitM / 256.0;
		if (chan.CgbNumber != 0)
		{
			chan.FrequencyRegister = MidiKeyToCgbFreq(chan.CgbNumber, key, fine);
			return;
		}
		if ((chan.Type & 8) != 0)
		{
			chan.Step = 13379.0 / 32768.0;
			return;
		}
		if (key > 178)
		{
			key = 178;
			fine = 1.0;
		}
		double rate = chan.SampleRate * Math.Pow(2.0, ((double)key + fine - 60.0) / 12.0);
		chan.Step = rate / 32768.0;
	}

	private static int MidiKeyToCgbFreq(int channel, int key, double fine)
	{
		if (channel == 4)
		{
			key = ((key > 20) ? Math.Min(59, key - 21) : 0);
			return NoiseTable[key];
		}
		double f = 440.0 * Math.Pow(2.0, ((double)key + fine - 69.0) / 12.0);
		return Math.Clamp((int)Math.Round(2048.0 - 131072.0 / f), 0, 2047);
	}

	private (double[] left, double[] right) MixFrame(Player player, int samples)
	{
		double[] left = new double[samples];
		double[] right = new double[samples];
		foreach (Channel chan in player.DirectSound)
		{
			if (chan.On)
			{
				UpdateDirectSoundEnvelope(chan);
				if (chan.On)
				{
					MixDirectSound(chan, left, right);
					chan.Age++;
				}
			}
		}
		bool twice = player.C15 == 0;
		player.C15 = ((player.C15 == 0) ? 14 : (player.C15 - 1));
		for (int i = 1; i <= 4; i++)
		{
			Channel chan2 = player.Cgb[i];
			if (chan2.On)
			{
				UpdateCgbEnvelope(chan2);
				if (chan2.On & twice)
				{
					UpdateCgbEnvelope(chan2);
				}
				if (chan2.On)
				{
					MixCgb(chan2, left, right);
					chan2.Age++;
				}
			}
		}
		return (left: left, right: right);
	}

	private static void UpdateDirectSoundEnvelope(Channel chan)
	{
		if (chan.Starting)
		{
			chan.Starting = false;
			if (chan.Stopping)
			{
				chan.On = false;
				return;
			}
			chan.Phase = Envelope.Attack;
			chan.EnvVolume = 0;
			chan.EnvVolume += chan.Attack;
			if (chan.EnvVolume >= 255)
			{
				chan.EnvVolume = 255;
				chan.Phase = Envelope.Decay;
			}
		}
		else if (chan.Echo)
		{
			chan.EchoLength--;
			if (chan.EchoLength <= 0)
			{
				chan.On = false;
			}
		}
		else if (chan.Stopping)
		{
			chan.EnvVolume = chan.EnvVolume * chan.Release >> 8;
			if (chan.EnvVolume <= chan.EchoVolume)
			{
				chan.EnvVolume = chan.EchoVolume;
				if (chan.EnvVolume == 0)
				{
					chan.On = false;
				}
				else
				{
					chan.Echo = true;
				}
			}
		}
		else if (chan.Phase == Envelope.Decay)
		{
			chan.EnvVolume = chan.EnvVolume * chan.Decay >> 8;
			if (chan.EnvVolume > chan.Sustain)
			{
				return;
			}
			chan.EnvVolume = chan.Sustain;
			if (chan.EnvVolume == 0)
			{
				chan.EnvVolume = chan.EchoVolume;
				if (chan.EnvVolume == 0)
				{
					chan.On = false;
				}
				else
				{
					chan.Echo = true;
				}
			}
			else
			{
				chan.Phase = Envelope.Sustain;
			}
		}
		else if (chan.Phase == Envelope.Attack)
		{
			chan.EnvVolume += chan.Attack;
			if (chan.EnvVolume >= 255)
			{
				chan.EnvVolume = 255;
				chan.Phase = Envelope.Decay;
			}
		}
	}

	private static void MixDirectSound(Channel chan, double[] left, double[] right)
	{
		sbyte[] data = chan.Data;
		double gainRight = (double)(chan.EnvVolume * chan.RightVolume) / 65280.0 / 128.0;
		double gainLeft = (double)(chan.EnvVolume * chan.LeftVolume) / 65280.0 / 128.0;
		double position = chan.Position;
		double step = chan.Step;
		int length = data.Length;
		int loopLength = length - chan.LoopStart;
		for (int i = 0; i < left.Length; i++)
		{
			if (position >= (double)length)
			{
				if (!chan.Loop || loopLength <= 0)
				{
					chan.On = false;
					break;
				}
				position -= (double)loopLength;
				if (position >= (double)length)
				{
					position = chan.LoopStart;
				}
			}
			int index = (int)position;
			double frac = position - (double)index;
			double a = data[index];
			double b;
			if (index + 1 < length)
			{
				b = data[index + 1];
			}
			else
			{
				b = ((chan.Loop && loopLength > 0) ? ((double)data[chan.LoopStart]) : a);
			}
			double sample = a + (b - a) * frac;
			left[i] += sample * gainLeft;
			right[i] += sample * gainRight;
			position += step;
		}
		chan.Position = position;
	}

	private static void CgbModVol(Channel chan)
	{
		chan.EnvGoal = Math.Min(15, (chan.LeftVolume + chan.RightVolume) / 16);
		chan.SustainGoal = chan.EnvGoal * chan.Sustain + 15 >> 4;
	}

	private static void UpdateCgbEnvelope(Channel chan)
	{
		if (chan.Starting)
		{
			chan.Starting = false;
			if (chan.Stopping)
			{
				chan.On = false;
				return;
			}
			chan.Phase = Envelope.Attack;
			CgbModVol(chan);
			ref int lengthCounter = ref chan.LengthCounter;
			int num;
			if (chan.Length != 0)
			{
				num = ((chan.CgbNumber == 3) ? (256 - chan.Length) : (64 - chan.Length));
			}
			else
			{
				num = -1;
			}
			lengthCounter = num;
			chan.EnvCounter = chan.Attack;
			if (chan.Attack != 0)
			{
				chan.EnvVolume = 0;
				chan.EnvCounter--;
			}
			else
			{
				StartCgbDecay(chan);
			}
			return;
		}
		if (chan.Echo)
		{
			chan.EchoLength--;
			if (chan.EchoLength <= 0)
			{
				chan.On = false;
			}
			return;
		}
		if (chan.Stopping && chan.Phase != Envelope.Release)
		{
			chan.Phase = Envelope.Release;
			chan.EnvCounter = chan.Release;
			if (chan.Release == 0)
			{
				CgbEcho(chan);
			}
			else
			{
				chan.EnvCounter--;
			}
			return;
		}
		if (chan.LengthCounter > 0)
		{
			chan.LengthCounter -= 4;
			if (chan.LengthCounter <= 0)
			{
				chan.On = false;
				return;
			}
		}
		if (chan.EnvCounter == 0)
		{
			CgbModVol(chan);
			switch (chan.Phase)
			{
			case Envelope.Release:
				chan.EnvVolume--;
				if (chan.EnvVolume <= 0)
				{
					CgbEcho(chan);
					return;
				}
				chan.EnvCounter = chan.Release;
				break;
			case Envelope.Sustain:
				chan.EnvVolume = chan.SustainGoal;
				chan.EnvCounter = 7;
				break;
			case Envelope.Decay:
				chan.EnvVolume--;
				if (chan.EnvVolume <= chan.SustainGoal)
				{
					if (chan.Sustain == 0)
					{
						CgbEcho(chan);
						return;
					}
					chan.Phase = Envelope.Sustain;
					chan.EnvVolume = chan.SustainGoal;
					chan.EnvCounter = 7;
				}
				else
				{
					chan.EnvCounter = chan.Decay;
				}
				break;
			case Envelope.Attack:
				chan.EnvVolume++;
				if (chan.EnvVolume >= chan.EnvGoal)
				{
					StartCgbDecay(chan);
					return;
				}
				chan.EnvCounter = chan.Attack;
				break;
			}
		}
		chan.EnvCounter--;
	}

	private static void StartCgbDecay(Channel chan)
	{
		chan.Phase = Envelope.Decay;
		chan.EnvCounter = chan.Decay;
		chan.EnvVolume = chan.EnvGoal;
		if (chan.Decay == 0)
		{
			if (chan.Sustain == 0)
			{
				CgbEcho(chan);
				return;
			}
			chan.Phase = Envelope.Sustain;
			chan.EnvVolume = chan.SustainGoal;
			chan.EnvCounter = 7;
		}
		chan.EnvCounter--;
	}

	private static void CgbEcho(Channel chan)
	{
		chan.EnvVolume = chan.EnvGoal * chan.EchoVolume + 255 >> 8;
		if (chan.EnvVolume > 0 && chan.EchoLength > 0)
		{
			chan.Echo = true;
		}
		else
		{
			chan.On = false;
		}
	}

	private static void MixCgb(Channel chan, double[] left, double[] right)
	{
		double amplitude = (double)chan.EnvVolume / 15.0 * 0.4;
		bool panLeft = true;
		bool panRight = true;
		if (chan.RightVolume >= chan.LeftVolume)
		{
			if (chan.RightVolume / 2 >= chan.LeftVolume)
			{
				panLeft = false;
			}
		}
		else if (chan.LeftVolume / 2 >= chan.RightVolume)
		{
			panRight = false;
		}
		double gainLeft = (panLeft ? amplitude : 0.0);
		double gainRight = (panRight ? amplitude : 0.0);
		int register = chan.FrequencyRegister;
		switch (chan.CgbNumber)
		{
		case 1:
		case 2:
		{
			double increment3 = 131072.0 / (double)(2048 - register) / 32768.0;
			double duty = DutyCycles[chan.Duty & 3][0];
			double phase2 = chan.Oscillator;
			for (int k = 0; k < left.Length; k++)
			{
				double sample3 = ((phase2 < duty) ? 1 : (-1));
				left[k] += sample3 * gainLeft;
				right[k] += sample3 * gainRight;
				phase2 += increment3;
				if (phase2 >= 1.0)
				{
					phase2 -= Math.Floor(phase2);
				}
			}
			chan.Oscillator = phase2;
			break;
		}
		case 3:
		{
			if (chan.Wave == null)
			{
				break;
			}
			double increment2 = 2097152.0 / (double)(2048 - register) / 32768.0;
			double phase = chan.Oscillator;
			for (int j = 0; j < left.Length; j++)
			{
				int index = (int)phase & 0x1F;
				double sample2 = ((double)(((index & 1) == 0) ? (chan.Wave[index >> 1] >> 4) : (chan.Wave[index >> 1] & 0xF)) - 7.5) / 7.5;
				left[j] += sample2 * gainLeft;
				right[j] += sample2 * gainRight;
				phase += increment2;
				if (phase >= 32.0)
				{
					phase -= 32.0 * Math.Floor(phase / 32.0);
				}
			}
			chan.Oscillator = phase;
			break;
		}
		case 4:
		{
			int shift = (register >> 4) & 0xF;
			int divisor = register & 7;
			double r = ((divisor == 0) ? 0.5 : ((double)divisor));
			double increment = 524288.0 / r / Math.Pow(2.0, shift + 1) / 32768.0;
			bool narrow = chan.NoiseMode == 1;
			double counter = chan.NoiseCounter;
			int lfsr = chan.Lfsr;
			for (int i = 0; i < left.Length; i++)
			{
				counter += increment;
				while (counter >= 1.0)
				{
					counter--;
					int bit = (lfsr ^ (lfsr >> 1)) & 1;
					lfsr = (lfsr >> 1) | (bit << 14);
					if (narrow)
					{
						lfsr = (lfsr & -65) | (bit << 6);
					}
				}
				double sample = (((lfsr & 1) == 0) ? 1 : (-1));
				left[i] += sample * gainLeft;
				right[i] += sample * gainRight;
			}
			chan.NoiseCounter = counter;
			chan.Lfsr = lfsr;
			break;
		}
		}
	}

	public static byte[] ToWav(float[] left, float[] right, int sampleRate)
	{
		int frames = Math.Min(left.Length, right.Length);
		int dataLength = frames * 4;
		byte[] wav = new byte[44 + dataLength];
		Write(0, "RIFF");
		Write32(4, 36 + dataLength);
		Write(8, "WAVE");
		Write(12, "fmt ");
		Write32(16, 16);
		Write33(20, 1);
		Write33(22, 2);
		Write32(24, sampleRate);
		Write32(28, sampleRate * 4);
		Write33(32, 4);
		Write33(34, 16);
		Write(36, "data");
		Write32(40, dataLength);
		int o = 44;
		for (int i = 0; i < frames; i++)
		{
			short l = (short)Math.Clamp(Math.Round(left[i] * 32767f), -32768.0, 32767.0);
			short r = (short)Math.Clamp(Math.Round(right[i] * 32767f), -32768.0, 32767.0);
			wav[o++] = (byte)l;
			wav[o++] = (byte)(l >> 8);
			wav[o++] = (byte)r;
			wav[o++] = (byte)(r >> 8);
		}
		return wav;
		void Write(int offset, string text)
		{
			for (int j = 0; j < text.Length; j++)
			{
				wav[offset + j] = (byte)text[j];
			}
		}
		void Write32(int offset, int value)
		{
			wav[offset] = (byte)value;
			wav[offset + 1] = (byte)(value >> 8);
			wav[offset + 2] = (byte)(value >> 16);
			wav[offset + 3] = (byte)(value >> 24);
		}
		void Write33(int offset, int value)
		{
			wav[offset] = (byte)value;
			wav[offset + 1] = (byte)(value >> 8);
		}
	}
}
