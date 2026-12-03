using System;
using System.Collections.Generic;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models.Sound;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>A track as the timeline draws it: its notes, its key range, a name, and the volume change the editor will write for it.</summary>
public class TimelineTrackItem : ViewModelCore
{
	private int currentVolume = 127;

	private InstrumentChoice selectedInstrument;

	private int volume = 127;

	private bool isDeleted;

	private StubCommand toggleDelete;

	public int Index { get; init; }

	public string Name { get; init; }

	public IReadOnlyList<TimelineNote> Notes { get; init; } = Array.Empty<TimelineNote>();

	public int LowestKey { get; init; }

	public int HighestKey { get; init; }

	/// <summary>The instrument the track selects first (a General MIDI program number in a song made from a MIDI file), or -1.</summary>
	public int Voice { get; init; }

	/// <summary>The name shown on the timeline: the instrument when it is known, the track's name otherwise.</summary>
	public string Label
	{
		get
		{
			if (Voice >= 0 && Voice < 128)
			{
				string name = GeneralMidiBank.ProgramName(Voice);
				return $"{Index + 1}: {name.Substring(name.IndexOf(' ') + 1)}";
			}
			return $"{Index + 1}: {Name}";
		}
	}

	/// <summary>The volume the track plays at in the ROM right now (its first VOL, or the engine's default 127), 0-127.</summary>
	public int CurrentVolume
	{
		get
		{
			return currentVolume;
		}
		init
		{
			currentVolume = value;
			volume = value;
		}
	}

	/// <summary>The instruments the track can be given (the ones this ROM has), the first being "keep".</summary>
	public IReadOnlyList<InstrumentChoice> Instruments { get; init; } = Array.Empty<InstrumentChoice>();

	/// <summary>The instrument the track will be written with: null or the "keep" choice (program -1) leaves it as it is.</summary>
	public InstrumentChoice SelectedInstrument
	{
		get
		{
			return selectedInstrument;
		}
		set
		{
			if (selectedInstrument != value)
			{
				selectedInstrument = value;
				NotifyPropertyChanged("SelectedInstrument");
				NotifyPropertyChanged("IsInstrumentChanged");
			}
		}
	}

	public int Program => selectedInstrument?.Program ?? (-1);

	public bool IsInstrumentChanged => Program >= 0;

	/// <summary>The volume (0-127) the track will be written with: its swells and fades are scaled so that it starts at this. Starts at CurrentVolume.</summary>
	public int Volume
	{
		get
		{
			return volume;
		}
		set
		{
			value = Math.Max(0, Math.Min(127, value));
			if (TryUpdate(ref volume, value, "Volume"))
			{
				NotifyPropertyChanged("VolumeText");
				NotifyPropertyChanged("IsVolumeChanged");
			}
		}
	}

	public bool IsVolumeChanged => volume != currentVolume;

	public string VolumeText => volume.ToString();

	/// <summary>What the writer gets: -1 (keep) when the volume is what the song has.</summary>
	public int WrittenVolume
	{
		get
		{
			if (!IsVolumeChanged)
			{
				return -1;
			}
			return volume;
		}
	}

	/// <summary>The track is left out when the song is written (and when it is played from here).</summary>
	public bool IsDeleted
	{
		get
		{
			return isDeleted;
		}
		set
		{
			if (TryUpdate(ref isDeleted, value, "IsDeleted"))
			{
				NotifyPropertyChanged("DeleteText");
			}
		}
	}

	public string DeleteText
	{
		get
		{
			if (!isDeleted)
			{
				return "✕";
			}
			return "undo";
		}
	}

	public ICommand ToggleDelete => StubCommand(ref toggleDelete, () =>
	{
		IsDeleted = !IsDeleted;
	});

	public void Reset()
	{
		Volume = currentVolume;
		SelectedInstrument = ((Instruments.Count > 0) ? Instruments[0] : null);
		IsDeleted = false;
	}
}
