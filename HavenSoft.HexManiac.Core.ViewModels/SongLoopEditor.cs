using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Sound;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The loop editor of the Sound tab: the selected song on a timeline (every note of every track against bars and beats), with a loop start and a loop end that can be
/// dragged on the timeline or typed as bar:beat:tick, and written into the song (each track then jumps back from the end to the start, like the '[' and ']' markers of mid2agb).
/// </summary>
public class SongLoopEditor : ViewModelCore
{
	private readonly IDataModel model;

	private readonly Func<ModelDelta> tokenFactory;

	private readonly Func<GeneralMidiBank> bankFactory;

	private List<InstrumentChoice> instruments;

	public const int TicksPerBeat = 24;

	public const int TicksPerBar = 96;

	private SongTimeline timeline;

	private bool hasSong;

	private int length;

	private int tempo;

	private int loopStart = -1;

	private int loopEnd = -1;

	private int snap = 24;

	private double pixelsPerBeat = 12.0;

	private int cursorTick;

	private StubCommand playFromCursor;

	private StubCommand playFromStart;

	private int playheadTick = -1;

	private StubCommand startAtPlayhead;

	private StubCommand endAtPlayhead;

	private string status = string.Empty;

	private StubCommand applyLoop;

	private StubCommand removeLoop;

	private StubCommand revertLoop;

	/// <summary>The instruments a track can be given: "keep" and every General MIDI program this ROM has an instrument for (see GeneralMidiBank).</summary>
	public IReadOnlyList<InstrumentChoice> Instruments
	{
		get
		{
			if (instruments != null)
			{
				return instruments;
			}
			instruments = new List<InstrumentChoice>
			{
				new InstrumentChoice(-1, "(keep)")
			};
			GeneralMidiBank bank = bankFactory?.Invoke();
			if (bank != null)
			{
				for (int program = 1; program < 128; program++)
				{
					if (bank.Has(program))
					{
						instruments.Add(new InstrumentChoice(program, GeneralMidiBank.ProgramName(program)));
					}
				}
				if (bank.HasDrumKit)
				{
					instruments.Add(new InstrumentChoice(0, "drum kit"));
				}
			}
			return instruments;
		}
	}

	public SongTimeline Timeline => timeline;

	/// <summary>The name of the song on the timeline (for naming a voicegroup made for it).</summary>
	public string SongName { get; set; }

	public ObservableCollection<TimelineTrackItem> Tracks { get; } = new ObservableCollection<TimelineTrackItem>();

	/// <summary>Is there a song on the timeline?</summary>
	public bool HasSong
	{
		get
		{
			return hasSong;
		}
		private set
		{
			Set(ref hasSong, value, "HasSong");
		}
	}

	/// <summary>The length of the song in ticks (the last note or the end of the longest track).</summary>
	public int Length
	{
		get
		{
			return length;
		}
		private set
		{
			if (TryUpdate(ref length, value, "Length"))
			{
				NotifyPropertyChanged("Bars");
				NotifyPropertyChanged("LengthText");
			}
		}
	}

	public int Bars => (Length + 96 - 1) / 96;

	public string LengthText
	{
		get
		{
			if (timeline != null)
			{
				return $"{Bars} bars, {timeline.Describe(Length)} ({(double)Length * timeline.SecondsPerTick:0.0} s at {timeline.Tempo} bpm)";
			}
			return string.Empty;
		}
	}

	public int Tempo
	{
		get
		{
			return tempo;
		}
		private set
		{
			Set(ref tempo, value, "Tempo");
		}
	}

	/// <summary>The tick the song jumps back to, or -1 for no loop.</summary>
	public int LoopStart
	{
		get
		{
			return loopStart;
		}
		set
		{
			value = ClampTick(value);
			if (TryUpdate(ref loopStart, value, "LoopStart"))
			{
				if (loopEnd >= 0 && loopEnd <= loopStart)
				{
					LoopEnd = Math.Min(Length, loopStart + 96);
				}
				else if (loopStart >= 0 && loopEnd < 0)
				{
					LoopEnd = Length;
				}
				LoopChanged();
			}
		}
	}

	/// <summary>The tick the song jumps back from (the end of the loop), or -1.</summary>
	public int LoopEnd
	{
		get
		{
			return loopEnd;
		}
		set
		{
			value = ClampTick(value);
			if (TryUpdate(ref loopEnd, value, "LoopEnd"))
			{
				if (loopStart >= 0 && loopStart >= loopEnd)
				{
					LoopStart = Math.Max(0, loopEnd - 96);
				}
				LoopChanged();
			}
		}
	}

	public bool HasLoop
	{
		get
		{
			if (loopStart >= 0)
			{
				return loopEnd > loopStart;
			}
			return false;
		}
	}

	/// <summary>The loop the song has in the ROM right now (what the timeline read), to tell an edit from the original.</summary>
	public int SavedLoopStart { get; private set; } = -1;

	public int SavedLoopEnd { get; private set; } = -1;

	public bool IsChanged
	{
		get
		{
			if (HasSong)
			{
				if (loopStart == SavedLoopStart && loopEnd == SavedLoopEnd)
				{
					return Tracks.Any((TimelineTrackItem track) => track.IsVolumeChanged || track.IsInstrumentChanged || track.IsDeleted);
				}
				return true;
			}
			return false;
		}
	}

	public bool HasVolumeChanges => Tracks.Any((TimelineTrackItem track) => track.IsVolumeChanged);

	public bool HasInstrumentChanges => Tracks.Any((TimelineTrackItem track) => !track.IsDeleted && track.IsInstrumentChanged);

	public bool HasDeletedTracks => Tracks.Any((TimelineTrackItem track) => track.IsDeleted);

	private int[] TrackVolumes => Tracks.Select((TimelineTrackItem track) => track.WrittenVolume).ToArray();

	private int[] TrackPrograms => Tracks.Select((TimelineTrackItem track) => track.Program).ToArray();

	private bool[] DeletedTracks => Tracks.Select((TimelineTrackItem track) => track.IsDeleted).ToArray();

	public string LoopStartText
	{
		get
		{
			if (loopStart >= 0 && timeline != null)
			{
				return timeline.Describe(loopStart);
			}
			return string.Empty;
		}
		set
		{
			if (SongTimeline.TryParsePosition(value, out var tick))
			{
				LoopStart = tick;
			}
			else if (string.IsNullOrWhiteSpace(value))
			{
				LoopStart = -1;
			}
			NotifyPropertyChanged("LoopStartText");
		}
	}

	public string LoopEndText
	{
		get
		{
			if (loopEnd >= 0 && timeline != null)
			{
				return timeline.Describe(loopEnd);
			}
			return string.Empty;
		}
		set
		{
			if (SongTimeline.TryParsePosition(value, out var tick))
			{
				LoopEnd = tick;
			}
			else if (string.IsNullOrWhiteSpace(value))
			{
				LoopEnd = ((loopStart >= 0) ? Length : (-1));
			}
			NotifyPropertyChanged("LoopEndText");
		}
	}

	public string LoopSummary
	{
		get
		{
			if (!HasSong)
			{
				return string.Empty;
			}
			if (!HasLoop)
			{
				return "No loop: the song plays once and stops." + (IsChanged ? " Changes not written yet." : string.Empty);
			}
			double seconds = (double)(loopEnd - loopStart) * timeline.SecondsPerTick;
			return $"Loops from {timeline.Describe(loopStart)} back from {timeline.Describe(loopEnd)}: {(double)(loopEnd - loopStart) / 96.0:0.##} bars ({seconds:0.0} s){(IsChanged ? " - changes not written yet" : string.Empty)}.";
		}
	}

	/// <summary>The grid the markers snap to when dragged: 96 a bar, 24 a beat, 12 an eighth, 6 a sixteenth, 1 free.</summary>
	public int Snap
	{
		get
		{
			return snap;
		}
		set
		{
			Set(ref snap, Math.Max(1, value), "Snap");
		}
	}

	public IReadOnlyList<SnapChoice> SnapChoices { get; } = new SnapChoice[5]
	{
		new SnapChoice("bar", 96),
		new SnapChoice("beat", 24),
		new SnapChoice("1/8", 12),
		new SnapChoice("1/16", 6),
		new SnapChoice("tick", 1)
	};

	/// <summary>The zoom of the timeline.</summary>
	public double PixelsPerBeat
	{
		get
		{
			return pixelsPerBeat;
		}
		set
		{
			Set(ref pixelsPerBeat, Math.Max(2.0, Math.Min(96.0, value)), "PixelsPerBeat");
		}
	}

	/// <summary>Where playing starts from (a tick): click on the timeline to put it somewhere, 'Play from here' plays from there.</summary>
	public int CursorTick
	{
		get
		{
			return cursorTick;
		}
		set
		{
			value = Math.Max(0, Math.Min(Math.Max(0, Length), value));
			if (TryUpdate(ref cursorTick, value, "CursorTick"))
			{
				NotifyPropertyChanged("CursorText");
			}
		}
	}

	public string CursorText
	{
		get
		{
			if (timeline != null)
			{
				return timeline.Describe(cursorTick);
			}
			return string.Empty;
		}
	}

	public ICommand PlayFromCursor => StubCommand(ref playFromCursor, () =>
	{
		RequestPlayFrom?.Invoke(this, cursorTick);
	}, () => HasSong);

	public ICommand PlayFromStart => StubCommand(ref playFromStart, () =>
	{
		RequestPlayFrom?.Invoke(this, 0);
	}, () => HasSong);

	/// <summary>Where the song is while it plays (a tick, 24 to a beat), or -1 when nothing plays. A song past its loop end shows inside the loop, where the player is.</summary>
	public int PlayheadTick
	{
		get
		{
			return playheadTick;
		}
		set
		{
			if (value >= 0 && HasLoop && value >= loopEnd)
			{
				value = loopStart + (value - loopStart) % Math.Max(1, loopEnd - loopStart);
			}
			if (TryUpdate(ref playheadTick, value, "PlayheadTick"))
			{
				NotifyPropertyChanged("IsPlaying");
				NotifyPropertyChanged("PlayheadText");
				startAtPlayhead?.RaiseCanExecuteChanged();
				endAtPlayhead?.RaiseCanExecuteChanged();
			}
		}
	}

	public bool IsPlaying => playheadTick >= 0;

	public string PlayheadText
	{
		get
		{
			if (playheadTick >= 0 && timeline != null)
			{
				return timeline.Describe(playheadTick);
			}
			return string.Empty;
		}
	}

	/// <summary>Puts the loop start where the song is playing right now, on the snap grid.</summary>
	public ICommand StartAtPlayhead => StubCommand(ref startAtPlayhead, () =>
	{
		int num = SnapTick(playheadTick);
		if (loopEnd >= 0 && num >= loopEnd)
		{
			LoopEnd = -1;
		}
		LoopStart = num;
	}, () => IsPlaying);

	/// <summary>Puts the loop end where the song is playing right now, on the snap grid.</summary>
	public ICommand EndAtPlayhead => StubCommand(ref endAtPlayhead, () =>
	{
		int num = SnapTick(playheadTick);
		if (num > Math.Max(0, loopStart))
		{
			if (loopStart < 0)
			{
				LoopStart = 0;
			}
			LoopEnd = num;
		}
	}, () => IsPlaying);

	public string Status
	{
		get
		{
			return status;
		}
		set
		{
			Set(ref status, value, "Status");
		}
	}

	public ICommand ApplyLoop => StubCommand(ref applyLoop, () =>
	{
		Write(loopStart, loopEnd);
	}, () => HasSong && IsChanged && (HasLoop || loopStart < 0));

	public ICommand RemoveLoop => StubCommand(ref removeLoop, () =>
	{
		LoopStart = -1;
		LoopEnd = -1;
	}, () => HasSong && (loopStart >= 0 || loopEnd >= 0));

	public ICommand RevertLoop => StubCommand(ref revertLoop, () =>
	{
		loopStart = SavedLoopStart;
		loopEnd = SavedLoopEnd;
		foreach (TimelineTrackItem track in Tracks)
		{
			track.Reset();
		}
		NotifyPropertyChanged("LoopStart");
		NotifyPropertyChanged("LoopEnd");
		LoopChanged();
	}, () => IsChanged);

	/// <summary>Raised to play the song as the editor has it (loop and volumes, written or not) from a tick.</summary>
	public event EventHandler<int> RequestPlayFrom;

	public event EventHandler<string> OnError;

	/// <summary>Raised after the loop is written: the song's bytes moved, so the Sound tab reads its songs again.</summary>
	public event EventHandler<int> SongWritten;

	public SongLoopEditor(IDataModel model, Func<ModelDelta> tokenFactory, Func<GeneralMidiBank> bankFactory = null)
	{
		this.model = model;
		this.tokenFactory = tokenFactory;
		this.bankFactory = bankFactory;
	}

	private int ClampTick(int tick)
	{
		if (tick >= 0)
		{
			return Math.Max(0, Math.Min(Math.Max(Length, 1), tick));
		}
		return -1;
	}

	/// <summary>
	/// The song as the editor has it, to be put at 'address': when a track was given another instrument, first a copy of the song's voicegroup with that instrument in the slot
	/// the track now selects (so the song keeps every other instrument and no other song is changed), then the tracks and the header (at address + headerOffset).
	/// </summary>
	public byte[] EditedSongBytes(int address, out int headerOffset)
	{
		headerOffset = 0;
		if (timeline == null)
		{
			return null;
		}
		List<byte> all = new List<byte>();
		int voicegroup = -1;
		if (HasInstrumentChanges)
		{
			GeneralMidiBank bank = bankFactory?.Invoke();
			byte[] copy = new byte[1536];
			byte[] filler = VoicegroupCatalog.FillerTone();
			for (int slot = 0; slot < 128; slot++)
			{
				int source = timeline.Header.Voicegroup + slot * 12;
				for (int i = 0; i < 12; i++)
				{
					copy[slot * 12 + i] = ((source + i < model.Count && source >= 0) ? model[source + i] : filler[i]);
				}
			}
			foreach (TimelineTrackItem track in Tracks)
			{
				if (track.IsInstrumentChanged && !track.IsDeleted)
				{
					byte[] tone = ((track.Program != 0) ? bank?.Tone(track.Program) : bank?.DrumKit);
					if (tone != null)
					{
						Array.Copy(tone, 0, copy, track.Program * 12, tone.Length);
					}
				}
			}
			all.AddRange(copy);
			voicegroup = address;
		}
		int songStart = address + all.Count;
		byte[] song = SongLoopWriter.Write(timeline, loopStart, loopEnd, songStart, out var songHeaderOffset, TrackVolumes, TrackPrograms, voicegroup, DeletedTracks);
		all.AddRange(song);
		headerOffset = all.Count - song.Length + songHeaderOffset;
		return all.ToArray();
	}

	private void LoopChanged()
	{
		NotifyPropertyChanged("HasLoop");
		NotifyPropertyChanged("IsChanged");
		NotifyPropertyChanged("LoopStartText");
		NotifyPropertyChanged("LoopEndText");
		NotifyPropertyChanged("LoopSummary");
		applyLoop?.RaiseCanExecuteChanged();
		removeLoop?.RaiseCanExecuteChanged();
		revertLoop?.RaiseCanExecuteChanged();
	}

	public int SnapTick(int tick)
	{
		if (Snap > 1)
		{
			return (int)Math.Round((double)tick / (double)Snap) * Snap;
		}
		return tick;
	}

	/// <summary>Puts a song on the timeline (null clears it).</summary>
	public void Load(SongHeader header, IReadOnlyList<string> trackNames = null)
	{
		Tracks.Clear();
		timeline = null;
		PlayheadTick = -1;
		int savedLoopStart;
		if (header == null || header.TrackCount == 0)
		{
			HasSong = false;
			Length = 0;
			Tempo = 0;
			loopStart = (loopEnd = -1);
			savedLoopStart = (SavedLoopEnd = -1);
			SavedLoopStart = savedLoopStart;
			Status = string.Empty;
			LoopChanged();
			return;
		}
		try
		{
			timeline = SongTimeline.Read(model, header);
		}
		catch (Exception ex)
		{
			HasSong = false;
			Status = "The song could not be read: " + ex.Message;
			LoopChanged();
			return;
		}
		for (int i = 0; i < timeline.Tracks.Count; i++)
		{
			TimelineTrack track = timeline.Tracks[i];
			int voice = track.Voice;
			string name = ((trackNames != null && i < trackNames.Count) ? trackNames[i] : $"Track {i + 1}");
			int firstVolume = SongLoopWriter.CurrentVolume(track);
			TimelineTrackItem item = new TimelineTrackItem
			{
				Index = i,
				Name = name,
				Notes = track.Notes,
				LowestKey = track.LowestKey,
				HighestKey = track.HighestKey,
				Voice = voice,
				CurrentVolume = firstVolume,
				Instruments = Instruments
			};
			item.SelectedInstrument = Instruments[0];
			item.PropertyChanged += (object? sender, PropertyChangedEventArgs e) =>
			{
				switch (e.PropertyName)
				{
				case "Volume":
				case "SelectedInstrument":
				case "IsDeleted":
					LoopChanged();
					break;
				}
			};
			Tracks.Add(item);
		}
		cursorTick = 0;
		NotifyPropertyChanged("CursorTick");
		NotifyPropertyChanged("CursorText");
		Length = timeline.Length;
		Tempo = timeline.Tempo;
		savedLoopStart = (SavedLoopStart = (timeline.HasLoop ? timeline.LoopStart : (-1)));
		loopStart = savedLoopStart;
		savedLoopStart = (SavedLoopEnd = (timeline.HasLoop ? timeline.LoopEnd : (-1)));
		loopEnd = savedLoopStart;
		HasSong = true;
		Status = string.Empty;
		NotifyPropertyChanged("LoopStart");
		NotifyPropertyChanged("LoopEnd");
		NotifyPropertyChanged("LengthText");
		LoopChanged();
	}

	/// <summary>Writes the song back with the loop: the new bytes go to free space, the song table entry points at the new header.</summary>
	public bool Write(int start, int end)
	{
		if (timeline == null)
		{
			return false;
		}
		if ((start >= 0 || end >= 0) && (start < 0 || end <= start))
		{
			OnError?.Invoke(this, "The loop end must come after the loop start.");
			return false;
		}
		ModelDelta token = tokenFactory();
		loopStart = start;
		loopEnd = end;
		byte[] bytes = EditedSongBytes(0, out var _);
		if (!VoicegroupEditor.TryAllocate(model, token, bytes.Length + 4, out int address, out string error))
		{
			OnError?.Invoke(this, "Could not find room for the song: " + error);
			return false;
		}
		for (; address % 4 != 0; address++)
		{
		}
		bytes = EditedSongBytes(address, out var headerOffset2);
		token.ChangeData(model, address, bytes);
		string voicegroupName = null;
		if (HasInstrumentChanges)
		{
			voicegroupName = VoicegroupEditor.NameWrittenVoicegroup(model, token, address, SongName ?? "song");
		}
		int oldHeader = timeline.Header.Address;
		int newHeader = address + headerOffset2;
		IFormattedRun run = model.GetNextRun(oldHeader);
		List<int> sources = ((run == null || run.Start != oldHeader) ? null : run.PointerSources?.ToList());
		if (sources == null || sources.Count == 0)
		{
			sources = FindPointersTo(oldHeader);
		}
		foreach (int source in sources)
		{
			model.WritePointer(token, source, newHeader);
		}
		List<string> changedVolumes = (from track in Tracks
			where !track.IsDeleted && track.IsVolumeChanged
			select $"track {track.Index + 1} at {track.VolumeText}").ToList();
		List<string> changedInstruments = (from track in Tracks
			where !track.IsDeleted && track.IsInstrumentChanged
			select $"track {track.Index + 1} plays {track.SelectedInstrument.Name}").ToList();
		List<string> deleted = (from track in Tracks
			where track.IsDeleted
			select (track.Index + 1).ToString()).ToList();
		Status = ((start < 0) ? "The song plays once and stops." : $"The loop is written: from {timeline.Describe(start)} back from {timeline.Describe(end)}.") + ((deleted.Count > 0) ? $" Tracks removed: {string.Join(", ", deleted)} (the song has {Tracks.Count - deleted.Count} now)." : string.Empty) + ((changedVolumes.Count > 0) ? (" Volumes: " + string.Join(", ", changedVolumes) + ".") : string.Empty) + ((changedInstruments.Count > 0) ? $" Instruments: {string.Join(", ", changedInstruments)}; the song got a copy of its voicegroup with them at {address:X6}{((voicegroupName == null) ? string.Empty : (" (" + voicegroupName + ")"))}." : string.Empty);
		SongWritten?.Invoke(this, newHeader);
		return true;
	}

	private List<int> FindPointersTo(int address)
	{
		List<int> result = new List<int>();
		int pointer = address + 134217728;
		for (int i = 0; i + 4 <= model.Count; i += 4)
		{
			if (model.ReadMultiByteValue(i, 4) == pointer)
			{
				result.Add(i);
			}
		}
		return result;
	}
}
