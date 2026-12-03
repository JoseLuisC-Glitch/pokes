using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Input;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.Models.Sound;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.ViewModels;

/// <summary>
/// The "Sound" tab: a Pokémon cry editor (play / export / import WAV) and a music tool (view, export and insert Sappy/mid2agb .s songs and MIDI files).
/// </summary>
public class SoundTab : ViewModelCore, ITabContent, INotifyPropertyChanged
{
	/// <summary>What happened to a song put into the ROM.</summary>
	private class InsertedSong
	{
		public int Index { get; init; }

		public int Address { get; init; }

		public int Size { get; init; }

		public int Tracks { get; init; }

		/// <summary>The label of the song header in the assembly text.</summary>
		public string AssembledName { get; init; }

		/// <summary>The name the song has in the song name list now, or null if it was not named.</summary>
		public string Name { get; init; }

		public string VoicegroupMessage { get; init; } = string.Empty;

		/// <summary>The title of the voicegroup a song made from a MIDI file was made for (null for songs from text).</summary>
		public string PlayedWith { get; set; }

		/// <summary>What the General MIDI conversion did to the file (channels left out, volumes), or empty.</summary>
		public string Notes { get; set; } = string.Empty;

		/// <summary>The new address of the song table if inserting the song made it move (to get room for the new entry), otherwise -1.</summary>
		public int TableMovedTo { get; init; } = -1;

		/// <summary>A problem that did not stop the insertion (the song is in, but something extra could not be done), or null.</summary>
		public string Warning { get; init; }
	}

	public const string CryTable = "sound.pokemon.cry.normal";

	public const string GrowlTable = "sound.pokemon.cry.growl";

	public const string SongTable = "sound.tracks";

	public const string SongNamesList = "songnames";

	public const string SongFileDescription = "Song assembly (Sappy / mid2agb)";

	/// <summary>The name of the insert-song dialog's file filter: it lists the .s files and the MIDI files together.</summary>
	public const string SongInsertDescription = "Songs (*.s, *.mid, ...)";

	/// <summary>The anchor of the "All Instruments" voicegroup (instruments of many games), which MIDI files made for the GBA are usually meant for. A ROM may not have it.</summary>
	public const string AllInstrumentsAnchor = "sound.voicegroups.all_instruments";

	/// <summary>A GBA song has at most this many tracks (the engine's limit); a MIDI file that uses more channels cannot be a song.</summary>
	public const int MaxSongTracks = 16;

	/// <summary>The music player for songs (gMPlayTable[0]) of the unmodified game plays this many tracks of a song, whatever the song has. Hacks change it: NUM_TRACKS_BGM in pokeemerald-expansion.</summary>
	public const int UnmodifiedBgmTracks = 10;

	/// <summary>The name a song added with 'Add new song' gets, followed by a number: song names can't have spaces, so this is "New song 1" with an underscore.</summary>
	public const string NewSongNamePrefix = "New_song_";

	/// <summary>The extensions the insert-song dialog offers, in order. The first is the dialog's default filter, so .s files are listed right away; the MIDI files are in the same entry.</summary>
	public static readonly string[] SongFileExtensions = new string[6] { "s", "mid", "midi", "asm", "inc", "txt" };

	private readonly IFileSystem fileSystem;

	private readonly ViewPort viewPort;

	private readonly IDataModel model;

	private readonly StubCommand close = new StubCommand();

	private string status = string.Empty;

	private StubCommand refresh;

	private string cryFilter = string.Empty;

	private CryItem selectedCry;

	private string cryDetails = string.Empty;

	private IPixelViewModel cryWaveform = RenderWaveform(Array.Empty<sbyte>(), 320, 72);

	private bool compressImportedCries = true;

	private int importSampleRateLimit = 22050;

	private StubCommand playCry;

	private StubCommand exportCry;

	private StubCommand importCry;

	private StubCommand gotoCry;

	private string songFilter = string.Empty;

	private SongItem selectedSong;

	private SongLoopEditor loop;

	private string songDetails = string.Empty;

	private string songText = string.Empty;

	private VoicegroupItem selectedVoicegroup;

	private bool voicegroupPickedByUser;

	private bool overrideVoicegroup;

	private bool insertAsNewSong;

	private bool insertWithNewVoicegroup;

	private bool newSongsGetOwnVoicegroup = true;

	private int insertMusicPlayer;

	private StubCommand exportSong;

	private StubCommand insertSong;

	private StubCommand gotoSong;

	private StubCommand playSong;

	private StubCommand exportSongWav;

	private StubCommand stopSong;

	private StubCommand addNewSong;

	private int midiVolume = 80;

	private bool midiReverbOn = true;

	private int midiReverb = 50;

	private int midiPriority;

	private bool midiGeneralMidi = true;

	private bool midiBalanceVolumes = true;

	private bool midiExactGateTime = true;

	private AllInstrumentsStatus allInstruments;

	/// <summary>What the Sound tab says when the ROM has no General MIDI instrument bank (no All Instruments voicegroup).</summary>
	public const string NoGeneralMidiBankNote = "This ROM has no General MIDI instrument bank; pick one of the voicegroups of the game";

	/// <summary>The instruments of this ROM for the General MIDI programs, gathered once per load (the voicegroups do not change while a file is inserted).</summary>
	private GeneralMidiBank generalMidiBank;

	/// <summary>What the General MIDI conversion of the file being inserted needs after the song is written: the voicegroup made from the bank. Null outside that conversion.</summary>
	private (GeneralMidiBank bank, List<int> programs, bool drums) pendingMidiVoicegroup;

	private bool updatingVoicegroupSelection;

	private VoicegroupItem songVoicegroup;

	private string voicegroupNote = string.Empty;

	private VoicegroupItem newVoicegroupSource;

	private StubCommand newVoicegroup;

	private StubCommand gotoVoicegroup;

	private StubCommand previewSlot;

	private StubCommand previewInstrument;

	private StubCommand useInstrument;

	private int previewKey = 60;

	private InstrumentItem selectedSlot;

	private VoicegroupItem instrumentSourceGroup;

	private InstrumentItem selectedInstrument;

	private int syncedSongIndex = -1;

	private int choicesSourceAddress = -1;

	public string Name => "Sound";

	public bool SpartanMode { get; set; }

	public IDataModel Model => model;

	public bool IsMetadataOnlyChange => false;

	public ICommand Save { get; }

	public ICommand SaveAs { get; }

	public ICommand ExportBackup { get; } = new StubCommand();

	public ICommand Undo { get; }

	public ICommand Redo { get; }

	public ICommand Copy { get; } = new StubCommand();

	public ICommand DeepCopy { get; } = new StubCommand();

	public ICommand Diff => null;

	public ICommand DiffLeft => null;

	public ICommand DiffRight => null;

	public ICommand Clear { get; } = new StubCommand();

	public ICommand SelectAll { get; } = new StubCommand();

	public ICommand Goto { get; } = new StubCommand();

	public ICommand ResetAlignment { get; } = new StubCommand();

	public ICommand Back { get; } = new StubCommand();

	public ICommand Forward { get; } = new StubCommand();

	public ICommand Close => close;

	public bool CanDuplicate => false;

	public bool CanIpsPatchRight => false;

	public bool CanUpsPatchRight => false;

	public string Status
	{
		get
		{
			return status;
		}
		private set
		{
			Set(ref status, value, "Status");
		}
	}

	public bool HasCries => model.GetTable("sound.pokemon.cry.normal") != null;

	public bool HasSongs => model.GetTable("sound.tracks") != null;

	public ICommand Refresh => StubCommand(ref refresh, Reload, () => true);

	public ObservableCollection<CryItem> Cries { get; } = new ObservableCollection<CryItem>();

	public string CryFilter
	{
		get
		{
			return cryFilter;
		}
		set
		{
			if (!TryUpdate(ref cryFilter, value, "CryFilter"))
			{
				return;
			}
			foreach (CryItem cry in Cries)
			{
				cry.MatchToFilter(cryFilter);
			}
		}
	}

	public CryItem SelectedCry
	{
		get
		{
			return selectedCry;
		}
		set
		{
			if (selectedCry != value)
			{
				if (selectedCry != null)
				{
					selectedCry.Selected = false;
				}
				selectedCry = value;
				if (selectedCry != null)
				{
					selectedCry.Selected = true;
				}
				NotifyPropertyChanged("SelectedCry");
				NotifyPropertyChanged("HasSelectedCry");
				UpdateCryDetails();
				playCry?.RaiseCanExecuteChanged();
				exportCry?.RaiseCanExecuteChanged();
				importCry?.RaiseCanExecuteChanged();
				gotoCry?.RaiseCanExecuteChanged();
			}
		}
	}

	public bool HasSelectedCry => selectedCry?.Sample != null;

	public string CryDetails
	{
		get
		{
			return cryDetails;
		}
		private set
		{
			Set(ref cryDetails, value, "CryDetails");
		}
	}

	public IPixelViewModel CryWaveform
	{
		get
		{
			return cryWaveform;
		}
		private set
		{
			cryWaveform = value;
			NotifyPropertyChanged("CryWaveform");
		}
	}

	/// <summary>Store imported cries with DPCM compression (half the size, slightly lossy). This is what the games use for all cries.</summary>
	public bool CompressImportedCries
	{
		get
		{
			return compressImportedCries;
		}
		set
		{
			Set(ref compressImportedCries, value, "CompressImportedCries");
		}
	}

	/// <summary>WAV files with a higher sample rate are resampled down to this rate on import (0 = keep the file's rate).</summary>
	public int ImportSampleRateLimit
	{
		get
		{
			return importSampleRateLimit;
		}
		set
		{
			Set(ref importSampleRateLimit, Math.Max(0, value), "ImportSampleRateLimit");
		}
	}

	public ICommand PlayCry => StubCommand(ref playCry, ExecutePlayCry, () => HasSelectedCry);

	public ICommand ExportCry => StubCommand(ref exportCry, ExecuteExportCry, () => HasSelectedCry);

	public ICommand ImportCry => StubCommand(ref importCry, ExecuteImportCry, () => selectedCry != null);

	public ICommand GotoCry => StubCommand(ref gotoCry, ExecuteGotoCry, () => selectedCry != null);

	public ObservableCollection<SongItem> Songs { get; } = new ObservableCollection<SongItem>();

	public ObservableCollection<VoicegroupItem> Voicegroups { get; } = new ObservableCollection<VoicegroupItem>();

	public ObservableCollection<string> MusicPlayers { get; } = new ObservableCollection<string> { "0: Music (BGM)", "1: Sound effect 1", "2: Sound effect 2", "3: Sound effect 3" };

	public string SongFilter
	{
		get
		{
			return songFilter;
		}
		set
		{
			if (!TryUpdate(ref songFilter, value, "SongFilter"))
			{
				return;
			}
			foreach (SongItem song in Songs)
			{
				song.MatchToFilter(songFilter);
			}
		}
	}

	public SongItem SelectedSong
	{
		get
		{
			return selectedSong;
		}
		set
		{
			if (selectedSong != value)
			{
				if (selectedSong != null)
				{
					selectedSong.Selected = false;
				}
				selectedSong = value;
				if (selectedSong != null)
				{
					selectedSong.Selected = true;
				}
				NotifyPropertyChanged("SelectedSong");
				NotifyPropertyChanged("HasSelectedSong");
				NotifyPropertyChanged("SelectedSongName");
				NotifyPropertyChanged("CanRenameSong");
				UpdateSongDetails();
				LoadLoopEditor();
				exportSong?.RaiseCanExecuteChanged();
				gotoSong?.RaiseCanExecuteChanged();
				playSong?.RaiseCanExecuteChanged();
				exportSongWav?.RaiseCanExecuteChanged();
			}
		}
	}

	public bool HasSelectedSong => selectedSong?.Header != null;

	/// <summary>The loop editor: the selected song on a timeline, with its loop start and end.</summary>
	public SongLoopEditor Loop
	{
		get
		{
			if (loop == null)
			{
				loop = new SongLoopEditor(model, () => viewPort.CurrentChange, GetGeneralMidiBank);
				loop.OnError += (object? sender, string e) =>
				{
					OnError?.Invoke(this, e);
				};
				loop.SongWritten += (object? sender, int newHeader) =>
				{
					int num = selectedSong?.Index ?? (-1);
					string text = loop.Status;
					viewPort.ChangeHistory.ChangeCompleted();
					viewPort.Refresh();
					LoadSongs();
					if (num >= 0 && num < Songs.Count)
					{
						SelectedSong = Songs[num];
					}
					loop.Status = text;
					Status = text + " Undo (Ctrl+Z) takes it back.";
				};
				loop.RequestPlayFrom += (object? sender, int tick) =>
				{
					PlayEditedSongFrom(tick);
				};
				loop.SongName = selectedSong?.Name;
				loop.Load(selectedSong?.Header);
			}
			return loop;
		}
	}

	/// <summary>Songs can be given a name whether or not their header is readable (a custom track inserted by hand has none yet).</summary>
	public bool CanRenameSong
	{
		get
		{
			ValidationList nameArray;
			if (selectedSong != null)
			{
				return model.TryGetList("songnames", out nameArray);
			}
			return false;
		}
	}

	/// <summary>
	/// The selected song's name, as the song name list (shown in the music dropdowns and the table) has it.
	/// Editing it updates that list in the ROM's metadata (.toml); the ROM itself doesn't store song names.
	/// </summary>
	public string SelectedSongName
	{
		get
		{
			return selectedSong?.Name ?? string.Empty;
		}
		set
		{
			RenameSelectedSong(value);
		}
	}

	public string SongDetails
	{
		get
		{
			return songDetails;
		}
		private set
		{
			Set(ref songDetails, value, "SongDetails");
		}
	}

	/// <summary>The selected song, disassembled into mid2agb .s format.</summary>
	public string SongText
	{
		get
		{
			return songText;
		}
		private set
		{
			Set(ref songText, value, "SongText");
		}
	}

	/// <summary>
	/// The voicegroup songs are inserted with. Selecting a song and reading the lists choose it too (the song's own voicegroup, or All Instruments at first);
	/// a MIDI file only follows that automatic choice when the ROM has no All Instruments voicegroup (see ChooseVoicegroupForMidi).
	/// </summary>
	public VoicegroupItem SelectedVoicegroup
	{
		get
		{
			return selectedVoicegroup;
		}
		set
		{
			if (value != null && value != selectedVoicegroup)
			{
				voicegroupPickedByUser = true;
			}
			selectedVoicegroup = value;
			NotifyPropertyChanged("SelectedVoicegroup");
		}
	}

	/// <summary>When set, inserted songs always use the selected voicegroup, even if the .s file names one.</summary>
	public bool OverrideVoicegroup
	{
		get
		{
			return overrideVoicegroup;
		}
		set
		{
			Set(ref overrideVoicegroup, value, "OverrideVoicegroup");
		}
	}

	/// <summary>When set, inserted songs are appended to the song table as a new entry instead of replacing the selected song.</summary>
	public bool InsertAsNewSong
	{
		get
		{
			return insertAsNewSong;
		}
		set
		{
			Set(ref insertAsNewSong, value, (bool old) =>
			{
				NotifyPropertyChanged("InsertReplacesSong");
			}, "InsertAsNewSong");
		}
	}

	/// <summary>The opposite of InsertAsNewSong, for binding a pair of radio buttons.</summary>
	public bool InsertReplacesSong
	{
		get
		{
			return !insertAsNewSong;
		}
		set
		{
			InsertAsNewSong = !value;
		}
	}

	/// <summary>
	/// When set, an inserted song gets its own new voicegroup (a copy of the one it would have used) so any instrument of the game can be put in it,
	/// instead of being tied to a voicegroup other songs share.
	/// </summary>
	public bool InsertWithNewVoicegroup
	{
		get
		{
			return insertWithNewVoicegroup;
		}
		set
		{
			Set(ref insertWithNewVoicegroup, value, "InsertWithNewVoicegroup");
		}
	}

	/// <summary>
	/// When set (it starts set), a song put into an empty slot (one that 'Add new song' made, or any song without tracks) gets a voicegroup of its own, made from the instruments the song uses. A MIDI file's General MIDI programs, or the voices a .s file selects, are taken from the voicegroup the song would have used, and every other slot is filled with a blank instrument.
	/// Replacing a song that has tracks never does this on its own (InsertWithNewVoicegroup is the way to ask for it).
	/// </summary>
	public bool NewSongsGetOwnVoicegroup
	{
		get
		{
			return newSongsGetOwnVoicegroup;
		}
		set
		{
			Set(ref newSongsGetOwnVoicegroup, value, "NewSongsGetOwnVoicegroup");
		}
	}

	/// <summary>The size the ROM may grow to when a song needs more room than the free space has: the size of a GBA cartridge.</summary>
	public int MaxRomLength { get; set; } = 33554432;

	public int InsertMusicPlayer
	{
		get
		{
			return insertMusicPlayer;
		}
		set
		{
			Set(ref insertMusicPlayer, value.LimitToRange(0, 3), "InsertMusicPlayer");
		}
	}

	public ICommand ExportSong => StubCommand(ref exportSong, ExecuteExportSong, () => HasSelectedSong);

	/// <summary>Render the selected song with a software version of the game's music engine and play it.</summary>
	public ICommand PlaySong => StubCommand(ref playSong, ExecutePlaySong, () => HasSelectedSong);

	public ICommand ExportSongWav => StubCommand(ref exportSongWav, ExecuteExportSongWav, () => HasSelectedSong);

	public ICommand StopSong => StubCommand(ref stopSong, () =>
	{
		RequestStopPlayback?.Invoke(this, EventArgs.Empty);
	}, () => true);

	/// <summary>For the song that was rendered last: the tick of the sequence at each sample of the recording (see M4aRenderer.TickMap). Null when what plays is not a song.</summary>
	public IReadOnlyList<(int sample, int tick)> PlaybackTickMap { get; private set; }

	/// <summary>The sample of that recording the playing starts at (playing from the middle of the song): the position of the playhead is this plus the time played.</summary>
	public int PlaybackStartSample { get; private set; }

	public ICommand InsertSong => StubCommand(ref insertSong, ExecuteInsertSong, () => HasSongs);

	public ICommand GotoSong => StubCommand(ref gotoSong, ExecuteGotoSong, () => selectedSong != null);

	/// <summary>Adds an empty song at the end of the song table and selects it. The song plays nothing until a song file is inserted into it (that gives it its own voicegroup).</summary>
	public ICommand AddNewSong => StubCommand(ref addNewSong, ExecuteAddNewSong, () => HasSongs);

	/// <summary>
	/// The master volume (0-127) a MIDI file's song is made with. MIDI files are usually mixed for loudness: at 127 most of them crackle on the GBA,
	/// so the default is lower, as the music packs for the All Instruments voicegroup advise.
	/// </summary>
	public int MidiVolume
	{
		get
		{
			return midiVolume;
		}
		set
		{
			SetClamped(ref midiVolume, value, 0, 127, "MidiVolume");
		}
	}

	/// <summary>Add reverb to songs made from MIDI files. Off leaves the song dry, which is what mid2agb does unless it is told otherwise.</summary>
	public bool MidiReverbOn
	{
		get
		{
			return midiReverbOn;
		}
		set
		{
			Set(ref midiReverbOn, value, "MidiReverbOn");
		}
	}

	/// <summary>The reverb amount (0-127) when it is on. The songs of the original games use 50.</summary>
	public int MidiReverb
	{
		get
		{
			return midiReverb;
		}
		set
		{
			SetClamped(ref midiReverb, value, 0, 127, "MidiReverb");
		}
	}

	/// <summary>The priority of a song made from a MIDI file (0-255): when the engine runs out of channels, tracks of a song with a lower priority give way first.</summary>
	public int MidiPriority
	{
		get
		{
			return midiPriority;
		}
		set
		{
			SetClamped(ref midiPriority, value, 0, 255, "MidiPriority");
		}
	}

	/// <summary>
	/// Play a MIDI file with the instruments of this ROM that match its General MIDI programs (gathered from every voicegroup, see GeneralMidiBank), in a voicegroup of its own.
	/// A channel whose instrument the ROM does not have is left out. Off, the file is converted for the voicegroup chosen under 'Insert with voicegroup', as mid2agb would.
	/// </summary>
	public bool MidiGeneralMidi
	{
		get
		{
			return midiGeneralMidi;
		}
		set
		{
			Set(ref midiGeneralMidi, value, "MidiGeneralMidi");
		}
	}

	/// <summary>
	/// Bring the volumes of a MIDI file to the levels of the games' own music (see MidiVolumeBalance): each channel toward the volume the games give its instrument,
	/// expression folded into volume, and the master volume set so the loudest moment matches a song of the games. Off, the file's volumes are kept and 'volume' below is the master volume.
	/// </summary>
	public bool MidiBalanceVolumes
	{
		get
		{
			return midiBalanceVolumes;
		}
		set
		{
			Set(ref midiBalanceVolumes, value, "MidiBalanceVolumes");
		}
	}

	/// <summary>Keep the exact length of every note (like the songs of the original games do) instead of rounding them to the lengths the sound engine has a command for.</summary>
	public bool MidiExactGateTime
	{
		get
		{
			return midiExactGateTime;
		}
		set
		{
			Set(ref midiExactGateTime, value, "MidiExactGateTime");
		}
	}

	/// <summary>Whether the ROM has the All Instruments patch, said in a sentence that is shown under the description of the music section.</summary>
	public string AllInstrumentsNote => allInstruments?.Summary ?? string.Empty;

	/// <summary>What the patch is and what was found, for a tooltip.</summary>
	public string AllInstrumentsDetails => allInstruments?.Details ?? string.Empty;

	/// <summary>True when the ROM has the All Instruments voicegroup.</summary>
	public bool HasAllInstruments => allInstruments?.IsApplied ?? false;

	/// <summary>Is a MIDI file played with the instruments of the ROM that match its programs (true), or converted for the chosen voicegroup like mid2agb (false)?</summary>
	private bool UsesGeneralMidiBank
	{
		get
		{
			if (MidiGeneralMidi && !voicegroupPickedByUser)
			{
				return !OverrideVoicegroup;
			}
			return false;
		}
	}

	/// <summary>
	/// The voicegroup in the selected song's header. Choosing another one rewrites the header's pointer (undoable);
	/// the next Play uses it.
	/// </summary>
	public VoicegroupItem SongVoicegroup
	{
		get
		{
			return songVoicegroup;
		}
		set
		{
			if (value != songVoicegroup)
			{
				if (updatingVoicegroupSelection)
				{
					songVoicegroup = value;
					NotifyPropertyChanged("SongVoicegroup");
				}
				else if (value != null && CanChangeVoicegroup)
				{
					ChangeSongVoicegroup(value);
				}
			}
		}
	}

	/// <summary>The voicegroup choices are only meaningful for a song with a readable header and tracks (an empty slot shares its header with the game's other unused slots).</summary>
	public bool CanChangeVoicegroup
	{
		get
		{
			if (HasSelectedSong)
			{
				return selectedSong.Header.TrackCount > 0;
			}
			return false;
		}
	}

	/// <summary>Says whether other songs share the selected song's voicegroup.</summary>
	public string VoicegroupNote
	{
		get
		{
			return voicegroupNote;
		}
		private set
		{
			Set(ref voicegroupNote, value, "VoicegroupNote");
		}
	}

	/// <summary>The voicegroup a new voicegroup is copied from (it starts out as the selected song's own).</summary>
	public VoicegroupItem NewVoicegroupSource
	{
		get
		{
			return newVoicegroupSource;
		}
		set
		{
			UpdateReference(ref newVoicegroupSource, value, "NewVoicegroupSource");
		}
	}

	/// <summary>Gives the selected song a new voicegroup of its own: a copy of NewVoicegroupSource with room for all 128 instruments.</summary>
	public ICommand NewVoicegroup => StubCommand(ref newVoicegroup, ExecuteNewVoicegroup, () => CanChangeVoicegroup);

	public ICommand GotoVoicegroup => StubCommand(ref gotoVoicegroup, ExecuteGotoVoicegroup, () => songVoicegroup != null && HasSelectedSong);

	/// <summary>Plays the instrument in the chosen slot of the song's voicegroup.</summary>
	public ICommand PreviewSlot => StubCommand(ref previewSlot, ExecutePreviewSlot, () => selectedSlot != null && HasSelectedSong);

	/// <summary>Plays the instrument chosen in the picker.</summary>
	public ICommand PreviewInstrument => StubCommand(ref previewInstrument, ExecutePreviewInstrument, () => selectedInstrument != null);

	/// <summary>Copies the instrument chosen in the picker into the chosen slot of the song's voicegroup.</summary>
	public ICommand UseInstrument => StubCommand(ref useInstrument, ExecuteUseInstrument, () => selectedInstrument != null && selectedSlot != null && CanChangeVoicegroup);

	/// <summary>The note (0-127, 60 is middle C) played by the instrument previews. Drum kits and key splits answer with a different instrument for every note.</summary>
	public int PreviewKey
	{
		get
		{
			return previewKey;
		}
		set
		{
			Set(ref previewKey, value.LimitToRange(0, 127), "PreviewKey");
		}
	}

	public ObservableCollection<InstrumentItem> SongInstruments { get; } = new ObservableCollection<InstrumentItem>();

	/// <summary>The slot (the number a song's VOICE command asks for) that UseInstrument writes to.</summary>
	public InstrumentItem SelectedSlot
	{
		get
		{
			return selectedSlot;
		}
		set
		{
			if (UpdateReference(ref selectedSlot, value, "SelectedSlot"))
			{
				previewSlot?.RaiseCanExecuteChanged();
				useInstrument?.RaiseCanExecuteChanged();
			}
		}
	}

	public ObservableCollection<InstrumentItem> InstrumentChoices { get; } = new ObservableCollection<InstrumentItem>();

	/// <summary>The voicegroup the picker lists the instruments of.</summary>
	public VoicegroupItem InstrumentSourceGroup
	{
		get
		{
			return instrumentSourceGroup;
		}
		set
		{
			if (UpdateReference(ref instrumentSourceGroup, value, "InstrumentSourceGroup"))
			{
				RebuildInstrumentChoices();
			}
		}
	}

	public InstrumentItem SelectedInstrument
	{
		get
		{
			return selectedInstrument;
		}
		set
		{
			if (UpdateReference(ref selectedInstrument, value, "SelectedInstrument"))
			{
				previewInstrument?.RaiseCanExecuteChanged();
				useInstrument?.RaiseCanExecuteChanged();
			}
		}
	}

	public event EventHandler<string> OnError;

	public event EventHandler<string> OnMessage;

	public event EventHandler Closed;

	public event EventHandler<TabChangeRequestedEventArgs> RequestTabChange;

	event EventHandler ITabContent.ClearMessage
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<Action> ITabContent.RequestDelayedWork
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler ITabContent.RequestMenuClose
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<Direction> ITabContent.RequestDiff
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<CanDiffEventArgs> ITabContent.RequestCanDiff
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<CanPatchEventArgs> ITabContent.RequestCanCreatePatch
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler<CanPatchEventArgs> ITabContent.RequestCreatePatch
	{
		add
		{
		}
		remove
		{
		}
	}

	event EventHandler ITabContent.RequestRefreshGotoShortcuts
	{
		add
		{
		}
		remove
		{
		}
	}

	/// <summary>
	/// Raised when the user wants to hear a cry. The payload is a complete RIFF/WAVE file. The view plays it.
	/// </summary>
	public event EventHandler<byte[]> RequestPlayWav;

	public event EventHandler RequestStopPlayback;

	/// <summary>MIDI files are converted to a song (like mid2agb does) before they are inserted. Everything else is read as the song's assembly text.</summary>
	public static bool IsMidiFile(string fileName)
	{
		if (fileName != null)
		{
			if (!fileName.EndsWith(".mid", StringComparison.OrdinalIgnoreCase))
			{
				return fileName.EndsWith(".midi", StringComparison.OrdinalIgnoreCase);
			}
			return true;
		}
		return false;
	}

	public static bool IsSupported(IDataModel model)
	{
		if (model.GetTable("sound.pokemon.cry.normal") == null)
		{
			return model.GetTable("sound.tracks") != null;
		}
		return true;
	}

	public void Duplicate()
	{
	}

	public void IpsPatchRight()
	{
	}

	public void UpsPatchRight()
	{
	}

	void ITabContent.Refresh()
	{
		Reload();
	}

	public bool TryImport(LoadedFile file, IFileSystem fileSystem)
	{
		if (file == null)
		{
			return false;
		}
		if (file.Name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
		{
			ImportCryFromFile(file);
			return true;
		}
		if (file.Name.EndsWith(".s", StringComparison.OrdinalIgnoreCase) || IsMidiFile(file.Name))
		{
			InsertSongFile(file);
			return true;
		}
		return false;
	}

	public SoundTab(IFileSystem fileSystem, ViewPort viewPort)
	{
		this.fileSystem = fileSystem;
		this.viewPort = viewPort;
		model = viewPort.Model;
		Save = viewPort.Save;
		SaveAs = viewPort.SaveAs;
		Undo = ReloadAfter(viewPort.Undo);
		Redo = ReloadAfter(viewPort.Redo);
		close.CanExecute = (object arg) => true;
		close.Execute = (object arg) =>
		{
			Closed?.Invoke(this, EventArgs.Empty);
		};
		Reload();
	}

	/// <summary>
	/// Undo and redo change the ROM behind this tab's back: the lists (songs, voicegroups, slots) have to be read again afterwards.
	/// </summary>
	private ICommand ReloadAfter(ICommand command)
	{
		StubCommand wrapper = new StubCommand
		{
			CanExecute = (object arg) => command.CanExecute(arg),
			Execute = (object arg) =>
			{
				command.Execute(arg);
				Reload();
			}
		};
		command.CanExecuteChanged += (object? sender, EventArgs e) =>
		{
			wrapper.RaiseCanExecuteChanged();
		};
		return wrapper;
	}

	public void Reload()
	{
		int selectedCry = SelectedCry?.Index ?? (-1);
		int selectedSong = SelectedSong?.Index ?? (-1);
		LoadCries();
		LoadSongs();
		NotifyPropertyChanged("HasCries");
		NotifyPropertyChanged("HasSongs");
		if (selectedCry >= 0 && selectedCry < Cries.Count)
		{
			SelectedCry = Cries[selectedCry];
		}
		if (selectedSong >= 0 && selectedSong < Songs.Count)
		{
			SelectedSong = Songs[selectedSong];
		}
		Status = $"{Cries.Count} cries, {Songs.Count} songs, {Voicegroups.Count} voicegroups";
	}

	private void LoadCries()
	{
		Cries.Clear();
		ITableRun table = model.GetTable("sound.pokemon.cry.normal");
		if (table == null)
		{
			return;
		}
		IReadOnlyList<string> names = BuildCryNames(table);
		for (int i = 0; i < table.ElementCount; i++)
		{
			int entry = table.Start + table.ElementLength * i;
			int sampleAddress = model.ReadPointer(entry + 4);
			GbaSample.TryRead(model, sampleAddress, out GbaSample sample);
			string name = ((i < names.Count) ? names[i] : string.Empty);
			Cries.Add(new CryItem(i, name, entry, sampleAddress, sample));
		}
		foreach (CryItem cry in Cries)
		{
			cry.MatchToFilter(cryFilter);
		}
	}

	/// <summary>
	/// Work out a display name for each cry.
	/// Expansion ROMs name the cry table with a list. Vanilla ROMs map species to cries: species-1 for the first 251, then the hoenn conversion table.
	/// Decomp ROMs with a 'cry' field in the species table map through that field.
	/// </summary>
	private IReadOnlyList<string> BuildCryNames(ITableRun cryTable)
	{
		IReadOnlyList<string> options = model.GetOptions("sound.pokemon.cry.normal");
		if (options != null && options.Count >= cryTable.ElementCount)
		{
			return options;
		}
		string[] names = new string[cryTable.ElementCount];
		if (model.GetTable("data.pokemon.names") == null)
		{
			model.GetTable("data.pokemon.stats");
		}
		IReadOnlyList<string> speciesNames = model.GetOptions("data.pokemon.names");
		if (speciesNames == null || speciesNames.Count == 0)
		{
			speciesNames = model.GetOptions("data.pokemon.stats");
		}
		if (speciesNames == null || speciesNames.Count == 0)
		{
			return names;
		}
		ITableRun stats = model.GetTable("data.pokemon.stats");
		ArrayRunElementSegment crySegment = stats?.ElementContent.FirstOrDefault((ArrayRunElementSegment segment) => segment.Name == "cry");
		if (stats != null && crySegment != null)
		{
			int offset = stats.ElementContent.Until((ArrayRunElementSegment segment) => segment == crySegment).Sum((ArrayRunElementSegment segment) => segment.Length);
			int valueOffset = ((!(crySegment is ArrayRunEnumSegment enumSegment)) ? 1 : enumSegment.ValueOffset);
			for (int s = 0; s < stats.ElementCount && s < speciesNames.Count; s++)
			{
				int cry = model.ReadMultiByteValue(stats.Start + stats.ElementLength * s + offset, crySegment.Length) - valueOffset;
				if (cry >= 0 && cry < names.Length && names[cry] == null)
				{
					names[cry] = speciesNames[s];
				}
			}
		}
		else
		{
			for (int s2 = 1; s2 <= 251 && s2 < speciesNames.Count && s2 - 1 < names.Length; s2++)
			{
				names[s2 - 1] = speciesNames[s2];
			}
			ITableRun conversion = model.GetTable("sound.pokemon.cry.hoennconversion");
			if (conversion != null)
			{
				for (int i = 0; i < conversion.ElementCount; i++)
				{
					int cry2 = model.ReadMultiByteValue(conversion.Start + conversion.ElementLength * i, conversion.ElementContent[0].Length);
					int s3 = 277 + i;
					if (cry2 >= 0 && cry2 < names.Length && s3 < speciesNames.Count && names[cry2] == null)
					{
						names[cry2] = speciesNames[s3];
					}
				}
			}
		}
		for (int i2 = 0; i2 < names.Length; i2++)
		{
			ref string reference = ref names[i2];
			if (reference == null)
			{
				reference = string.Empty;
			}
		}
		return names;
	}

	private void UpdateCryDetails()
	{
		if (selectedCry == null)
		{
			CryDetails = string.Empty;
			CryWaveform = RenderWaveform(Array.Empty<sbyte>(), 320, 72);
			return;
		}
		StringBuilder sb = new StringBuilder();
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(4, 2, stringBuilder);
		handler.AppendLiteral("Cry ");
		handler.AppendFormatted(selectedCry.Index);
		handler.AppendFormatted(string.IsNullOrEmpty(selectedCry.Name) ? "" : (": " + selectedCry.Name));
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(17, 3, stringBuilder);
		handler.AppendLiteral("Table entry: ");
		handler.AppendFormatted("sound.pokemon.cry.normal");
		handler.AppendLiteral("/");
		handler.AppendFormatted(selectedCry.Index);
		handler.AppendLiteral(" (");
		handler.AppendFormatted(selectedCry.EntryAddress, "X6");
		handler.AppendLiteral(")");
		stringBuilder3.AppendLine(ref handler);
		byte type = model[selectedCry.EntryAddress];
		stringBuilder = sb;
		StringBuilder stringBuilder4 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(36, 6, stringBuilder);
		handler.AppendLiteral("Entry type: ");
		handler.AppendFormatted(type, "X2");
		handler.AppendLiteral(" (");
		handler.AppendFormatted(((type & 0x20) != 0) ? "compressed" : "uncompressed");
		handler.AppendFormatted(((type & 0x10) != 0) ? ", reversed" : "");
		handler.AppendLiteral("), key ");
		handler.AppendFormatted(model[selectedCry.EntryAddress + 1]);
		handler.AppendLiteral(", length ");
		handler.AppendFormatted(model[selectedCry.EntryAddress + 2]);
		handler.AppendLiteral(", pan ");
		handler.AppendFormatted(model[selectedCry.EntryAddress + 3]);
		stringBuilder4.AppendLine(ref handler);
		ITableRun growl = model.GetTable("sound.pokemon.cry.growl");
		if (growl != null && selectedCry.Index < growl.ElementCount)
		{
			int growlSample = model.ReadPointer(growl.Start + growl.ElementLength * selectedCry.Index + 4);
			sb.AppendLine((growlSample == selectedCry.SampleAddress) ? "Growl (reverse) entry: same sample" : $"Growl (reverse) entry: different sample at {growlSample:X6}");
		}
		if (selectedCry.Sample == null)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(43, 1, stringBuilder);
			handler.AppendLiteral("Sample at ");
			handler.AppendFormatted(selectedCry.SampleAddress, "X6");
			handler.AppendLiteral(": not a valid DirectSound sample.");
			stringBuilder5.AppendLine(ref handler);
			CryDetails = sb.ToString();
			CryWaveform = RenderWaveform(Array.Empty<sbyte>(), 320, 72);
			return;
		}
		GbaSample sample = selectedCry.Sample;
		stringBuilder = sb;
		StringBuilder stringBuilder6 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(10, 3, stringBuilder);
		handler.AppendLiteral("Sample: ");
		handler.AppendFormatted(sample.Address, "X6");
		handler.AppendLiteral(", ");
		handler.AppendFormatted(sample.IsCompressed ? "DPCM compressed" : "8-bit PCM");
		handler.AppendFormatted(sample.IsLooped ? $", loops from {sample.LoopStart}" : "");
		stringBuilder6.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder7 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(39, 4, stringBuilder);
		handler.AppendLiteral("Sample rate: ");
		handler.AppendFormatted(sample.SampleRate, "0");
		handler.AppendLiteral(" Hz, ");
		handler.AppendFormatted(sample.SampleCount);
		handler.AppendLiteral(" samples (");
		handler.AppendFormatted(sample.DurationSeconds, "0.00");
		handler.AppendLiteral(" s), ");
		handler.AppendFormatted(sample.TotalLength);
		handler.AppendLiteral(" bytes");
		stringBuilder7.AppendLine(ref handler);
		CryDetails = sb.ToString();
		try
		{
			CryWaveform = RenderWaveform(sample.Decode(model), 320, 72);
		}
		catch (Exception)
		{
			CryWaveform = RenderWaveform(Array.Empty<sbyte>(), 320, 72);
		}
	}

	public static IPixelViewModel RenderWaveform(sbyte[] samples, int width, int height)
	{
		short[] pixels = new short[width * height];
		for (int i = 0; i < pixels.Length; i++)
		{
			pixels[i] = 3171;
		}
		for (int x = 0; x < width; x++)
		{
			pixels[height / 2 * width + x] = 10570;
		}
		if (samples.Length == 0)
		{
			return new ReadonlyPixelViewModel(width, height, pixels, -1);
		}
		for (int j = 0; j < width; j++)
		{
			int start = (int)((long)j * (long)samples.Length / width);
			int end = (int)((long)(j + 1) * (long)samples.Length / width);
			if (end <= start)
			{
				end = start + 1;
			}
			int min = 127;
			int max = -128;
			for (int k = start; k < end && k < samples.Length; k++)
			{
				if (samples[k] < min)
				{
					min = samples[k];
				}
				if (samples[k] > max)
				{
					max = samples[k];
				}
			}
			int value = height / 2 - max * (height / 2 - 1) / 128;
			int yBottom = height / 2 - min * (height / 2 - 1) / 128;
			for (int y = Math.Clamp(value, 0, height - 1); y <= Math.Clamp(yBottom, 0, height - 1); y++)
			{
				pixels[y * width + j] = 32640;
			}
		}
		return new ReadonlyPixelViewModel(width, height, pixels, -1);
	}

	private void ExecutePlayCry()
	{
		if (selectedCry?.Sample == null)
		{
			return;
		}
		try
		{
			sbyte[] pcm = selectedCry.Sample.Decode(model);
			PlaybackTickMap = null;
			RequestPlayWav?.Invoke(this, GbaSample.ToWav(pcm, (int)Math.Round(selectedCry.Sample.SampleRate)));
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, "Could not decode the cry: " + ex.Message);
		}
	}

	private void ExecuteExportCry()
	{
		if (selectedCry?.Sample == null)
		{
			return;
		}
		string defaultName = (string.IsNullOrEmpty(selectedCry.Name) ? $"cry_{selectedCry.Index}" : selectedCry.Name.ToLower().Replace(' ', '_'));
		string name = fileSystem.RequestNewName(defaultName + ".wav", "Wave audio", "wav");
		if (!string.IsNullOrEmpty(name))
		{
			byte[] wav = GbaSample.ToWav(selectedCry.Sample.Decode(model), (int)Math.Round(selectedCry.Sample.SampleRate));
			if (fileSystem.Save(new LoadedFile(name, wav)))
			{
				Status = $"Exported cry {selectedCry.Index} to {name}";
			}
		}
	}

	private void ExecuteImportCry()
	{
		if (selectedCry != null)
		{
			LoadedFile file = fileSystem.OpenFile("Wave audio", "wav");
			if (file != null)
			{
				ImportCryFromFile(file);
			}
		}
	}

	private void ImportCryFromFile(LoadedFile file)
	{
		if (selectedCry == null)
		{
			OnError?.Invoke(this, "Select a cry to replace first.");
			return;
		}
		if (!GbaSample.TryReadWav(file.Contents, out double[] samples, out int rate, out string error))
		{
			OnError?.Invoke(this, error);
			return;
		}
		if (samples.Length == 0)
		{
			OnError?.Invoke(this, "The WAV file has no audio.");
			return;
		}
		if (ImportSampleRateLimit > 0 && rate > ImportSampleRateLimit)
		{
			samples = GbaSample.Resample(samples, rate, ImportSampleRateLimit);
			rate = ImportSampleRateLimit;
		}
		sbyte[] pcm = GbaSample.Quantize(samples);
		byte[] bytes = GbaSample.Build(pcm, rate, CompressImportedCries);
		ModelDelta token = viewPort.CurrentChange;
		if (!VoicegroupEditor.TryAllocate(model, token, bytes.Length, out int newAddress, out string allocationError))
		{
			OnError?.Invoke(this, allocationError);
			return;
		}
		token.ChangeData(model, newAddress, bytes);
		int oldSample = selectedCry.SampleAddress;
		int index = selectedCry.Index;
		RepointCry("sound.pokemon.cry.normal", index, newAddress, CompressImportedCries, token);
		RepointCry("sound.pokemon.cry.growl", index, newAddress, CompressImportedCries, token);
		if (GbaSample.TryRead(model, oldSample, out GbaSample old) && !AnyCryUses(oldSample))
		{
			model.ClearFormatAndData(token, old.Address, old.TotalLength);
		}
		viewPort.ChangeHistory.ChangeCompleted();
		viewPort.Refresh();
		LoadCries();
		SelectedCry = ((index < Cries.Count) ? Cries[index] : null);
		Status = $"Imported {file.Name} as cry {index}: {pcm.Length} samples at {rate} Hz, {bytes.Length} bytes at {newAddress:X6}.";
		OnMessage?.Invoke(this, Status);
	}

	private void RepointCry(string tableName, int index, int sampleAddress, bool compressed, ModelDelta token)
	{
		ITableRun table = model.GetTable(tableName);
		if (table != null && index < table.ElementCount)
		{
			ModelArrayElement modelArrayElement = new ModelArrayElement(model, table.Start, index, () => token, table);
			byte type = model[table.Start + table.ElementLength * index];
			type = (byte)((type & 0x10) | (compressed ? 32 : 0));
			modelArrayElement.SetValue("type", type);
			modelArrayElement.SetAddress("p", sampleAddress);
		}
	}

	private bool AnyCryUses(int sampleAddress)
	{
		string[] array = new string[2] { "sound.pokemon.cry.normal", "sound.pokemon.cry.growl" };
		foreach (string tableName in array)
		{
			ITableRun table = model.GetTable(tableName);
			if (table == null)
			{
				continue;
			}
			for (int j = 0; j < table.ElementCount; j++)
			{
				if (model.ReadPointer(table.Start + table.ElementLength * j + 4) == sampleAddress)
				{
					return true;
				}
			}
		}
		return false;
	}

	private void ExecuteGotoCry()
	{
		if (selectedCry != null)
		{
			viewPort.Goto.Execute($"{"sound.pokemon.cry.normal"}/{selectedCry.Index}");
			RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(viewPort));
		}
	}

	private void LoadLoopEditor()
	{
		if (loop != null)
		{
			loop.SongName = selectedSong?.Name;
			loop.Load(selectedSong?.Header);
		}
	}

	private void RenameSelectedSong(string name)
	{
		if (selectedSong == null)
		{
			return;
		}
		if (!model.TryGetList("songnames", out ValidationList list))
		{
			OnError?.Invoke(this, "This ROM's metadata has no song name list to update.");
			return;
		}
		string cleaned = CleanSongName(name);
		int index = selectedSong.Index;
		if (string.IsNullOrEmpty(cleaned))
		{
			cleaned = index.ToString();
		}
		List<string> names = list.ToList();
		while (names.Count <= index)
		{
			names.Add(names.Count.ToString());
		}
		if (names[index] == cleaned)
		{
			NotifyPropertyChanged("SelectedSongName");
			return;
		}
		names[index] = cleaned;
		model.SetList(viewPort.CurrentChange, "songnames", names, list.Comments, StoredList.GenerateHash(names));
		model.ClearCacheScope();
		viewPort.ChangeHistory.ChangeCompleted();
		selectedSong.Name = cleaned;
		NotifyPropertyChanged("SelectedSongName");
		UpdateSongDetails();
		Status = $"Song {index} is now called {cleaned}.";
	}

	/// <summary>
	/// List entries can't have spaces (they are used as identifiers in dropdowns and scripts), and the metadata file they are saved in is made of lines:
	/// '#' starts a comment there, ''' ends a value, and a line break would split the name (and move every name after it by one).
	/// </summary>
	public static string CleanSongName(string name)
	{
		string cleaned = new string((from c in (name ?? string.Empty).Trim()
			select (c != ' ' && c != '#' && !char.IsControl(c)) ? c : '_').ToArray());
		while (cleaned.Contains("'''"))
		{
			cleaned = cleaned.Replace("'''", "''");
		}
		return cleaned;
	}

	/// <summary>Chooses the voicegroup without it counting as a choice of the user.</summary>
	private void SelectVoicegroupAutomatically(VoicegroupItem item)
	{
		selectedVoicegroup = item;
		NotifyPropertyChanged("SelectedVoicegroup");
	}

	/// <summary>
	/// Plays the song as the loop editor has it (its loop and volumes, written or not) from a tick. The editor's bytes go into a copy of the ROM for the renderer,
	/// so the ROM itself is not touched; the recording is cut at the sample the tick is reached at, and the playhead starts there.
	/// </summary>
	private void PlayEditedSongFrom(int tick)
	{
		if (loop == null || !loop.HasSong || selectedSong?.Header == null)
		{
			return;
		}
		byte[] wav;
		try
		{
			byte[] data = new byte[model.Count + 262144];
			Array.Copy(model.RawData, data, model.Count);
			for (int i = model.Count; i < data.Length; i++)
			{
				data[i] = byte.MaxValue;
			}
			int address = (model.Count + 3) / 4 * 4;
			byte[] bytes = loop.EditedSongBytes(address, out var headerOffset);
			if (bytes == null || bytes.Length > 262140)
			{
				OnError?.Invoke(this, "The song is too long to preview.");
				return;
			}
			Array.Copy(bytes, 0, data, address, bytes.Length);
			PokemonModel preview = new PokemonModel(data);
			if (!SongHeader.TryRead(preview, address + headerOffset, out SongHeader header))
			{
				OnError?.Invoke(this, "The edited song could not be read back.");
				return;
			}
			M4aRenderer m4aRenderer = new M4aRenderer(preview);
			(float[] left, float[] right) tuple = m4aRenderer.Render(header);
			float[] left = tuple.left;
			float[] right = tuple.right;
			IReadOnlyList<(int, int)> map = m4aRenderer.TickMap;
			int start = 0;
			for (int j = 0; j < map.Count; j++)
			{
				if (map[j].Item2 >= tick)
				{
					start = map[j].Item1;
					break;
				}
			}
			if (start >= left.Length)
			{
				start = 0;
			}
			float[] cutLeft = new float[left.Length - start];
			float[] cutRight = new float[right.Length - start];
			Array.Copy(left, start, cutLeft, 0, cutLeft.Length);
			Array.Copy(right, start, cutRight, 0, cutRight.Length);
			wav = M4aRenderer.ToWav(cutLeft, cutRight, 32768);
			PlaybackTickMap = map;
			PlaybackStartSample = start;
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, "Could not play the song: " + ex.Message);
			return;
		}
		Status = $"Playing song {selectedSong.Index}{(string.IsNullOrEmpty(selectedSong.Name) ? "" : (" (" + selectedSong.Name + ")"))} from {loop.Timeline.Describe(tick)} as the track editor has it{(loop.IsChanged ? " (changes not written yet)" : string.Empty)}: {(double)(wav.Length - 44) / 4.0 / 32768.0:0.#} seconds (to the end of one loop, then a fade).";
		RequestPlayWav?.Invoke(this, wav);
	}

	private byte[] RenderSelectedSong()
	{
		if (selectedSong?.Header == null)
		{
			return null;
		}
		if (selectedSong.Header.TrackCount == 0)
		{
			OnError?.Invoke(this, "This song has no tracks.");
			return null;
		}
		try
		{
			M4aRenderer renderer = new M4aRenderer(model);
			byte[] result = renderer.RenderWav(selectedSong.Header);
			PlaybackTickMap = renderer.TickMap;
			PlaybackStartSample = 0;
			return result;
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, "Could not render the song: " + ex.Message);
			return null;
		}
	}

	private void ExecutePlaySong()
	{
		if (loop != null && loop.HasSong && (loop.CursorTick > 0 || loop.IsChanged))
		{
			PlayEditedSongFrom(Math.Max(0, loop.CursorTick));
			return;
		}
		byte[] wav = RenderSelectedSong();
		if (wav != null)
		{
			Status = $"Playing song {selectedSong.Index}{(string.IsNullOrEmpty(selectedSong.Name) ? "" : (" (" + selectedSong.Name + ")"))}: {(double)(wav.Length - 44) / 4.0 / 32768.0:0.#} seconds (one loop, then a fade). This is a preview: the real game may sound a little different.";
			RequestPlayWav?.Invoke(this, wav);
		}
	}

	private void ExecuteExportSongWav()
	{
		if (selectedSong?.Header == null)
		{
			return;
		}
		string defaultName = (string.IsNullOrEmpty(selectedSong.Name) ? $"song_{selectedSong.Index}" : selectedSong.Name.ToLower());
		string name = fileSystem.RequestNewName(defaultName + ".wav", "Wave audio", "wav");
		if (!string.IsNullOrEmpty(name))
		{
			byte[] wav = RenderSelectedSong();
			if (wav != null && fileSystem.Save(new LoadedFile(name, wav)))
			{
				Status = $"Exported song {selectedSong.Index} to {name}";
			}
		}
	}

	private void LoadSongs()
	{
		int? keepInsertVoicegroup = ((!voicegroupPickedByUser) ? ((int?)null) : selectedVoicegroup?.Address);
		Songs.Clear();
		Voicegroups.Clear();
		ITableRun table = model.GetTable("sound.tracks");
		if (table == null)
		{
			SelectedSong = null;
			UpdateAllInstruments();
			return;
		}
		IReadOnlyList<string> names = model.GetOptions("sound.tracks");
		if ((names == null || names.Count == 0) && model.TryGetList("songnames", out ValidationList songNames))
		{
			names = songNames;
		}
		List<(int, string)> usages = new List<(int, string)>();
		for (int i = 0; i < table.ElementCount; i++)
		{
			int entry = table.Start + table.ElementLength * i;
			int headerAddress = model.ReadPointer(entry);
			SongHeader.TryRead(model, headerAddress, out SongHeader header);
			string name = ((names != null && i < names.Count) ? names[i] : string.Empty);
			int musicPlayer = model.ReadMultiByteValue(entry + 4, 2);
			Songs.Add(new SongItem(i, name, entry, headerAddress, header, musicPlayer));
			if (header != null && header.TrackCount > 0)
			{
				usages.Add((header.Voicegroup, string.IsNullOrEmpty(name) ? i.ToString() : name));
			}
		}
		foreach (VoicegroupInfo info in VoicegroupCatalog.Scan(model, usages))
		{
			Voicegroups.Add(new VoicegroupItem(model, info));
		}
		generalMidiBank = null;
		UpdateAllInstruments();
		foreach (SongItem song in Songs)
		{
			song.MatchToFilter(songFilter);
		}
		SelectVoicegroupAutomatically(((!keepInsertVoicegroup.HasValue) ? null : FindVoicegroupItem(keepInsertVoicegroup.Value)) ?? FindAllInstrumentsVoicegroup() ?? DefaultVoicegroup());
		if (selectedSong != null && !Songs.Contains(selectedSong))
		{
			SelectedSong = null;
		}
	}

	private void UpdateSongDetails()
	{
		if (selectedSong == null)
		{
			SongDetails = string.Empty;
			SongText = string.Empty;
			SyncVoicegroupSelection();
			return;
		}
		StringBuilder sb = new StringBuilder();
		StringBuilder stringBuilder = sb;
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(5, 2, stringBuilder);
		handler.AppendLiteral("Song ");
		handler.AppendFormatted(selectedSong.Index);
		handler.AppendFormatted(string.IsNullOrEmpty(selectedSong.Name) ? "" : (": " + selectedSong.Name));
		stringBuilder2.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder3 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(32, 4, stringBuilder);
		handler.AppendLiteral("Table entry: ");
		handler.AppendFormatted("sound.tracks");
		handler.AppendLiteral("/");
		handler.AppendFormatted(selectedSong.Index);
		handler.AppendLiteral(" (");
		handler.AppendFormatted(selectedSong.EntryAddress, "X6");
		handler.AppendLiteral("), music player ");
		handler.AppendFormatted(selectedSong.MusicPlayer);
		stringBuilder3.AppendLine(ref handler);
		if (selectedSong.Header == null)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder4 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(38, 1, stringBuilder);
			handler.AppendLiteral("Header at ");
			handler.AppendFormatted(selectedSong.HeaderAddress, "X6");
			handler.AppendLiteral(" is not a valid song header.");
			stringBuilder4.AppendLine(ref handler);
			SongDetails = sb.ToString();
			SongText = string.Empty;
			SyncVoicegroupSelection();
			return;
		}
		SongHeader header = selectedSong.Header;
		if (header.TrackCount == 0)
		{
			stringBuilder = sb;
			StringBuilder stringBuilder5 = stringBuilder;
			handler = new StringBuilder.AppendInterpolatedStringHandler(58, 1, stringBuilder);
			handler.AppendLiteral("Header: ");
			handler.AppendFormatted(header.Address, "X6");
			handler.AppendLiteral(", no tracks: this slot is empty and plays nothing.");
			stringBuilder5.AppendLine(ref handler);
			sb.AppendLine(NewSongsGetOwnVoicegroup ? "Insert a song file into it ('Insert song…'): it then gets its own voicegroup, made from the instruments the song uses." : "Insert a song file into it ('Insert song…').");
			SongDetails = sb.ToString();
			SyncVoicegroupSelection();
			SongText = "(no tracks)";
			return;
		}
		stringBuilder = sb;
		StringBuilder stringBuilder6 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(37, 4, stringBuilder);
		handler.AppendLiteral("Header: ");
		handler.AppendFormatted(header.Address, "X6");
		handler.AppendLiteral(", ");
		handler.AppendFormatted(header.TrackCount);
		handler.AppendLiteral(" tracks, priority ");
		handler.AppendFormatted(header.Priority);
		handler.AppendLiteral(", reverb ");
		handler.AppendFormatted(header.Reverb);
		stringBuilder6.AppendLine(ref handler);
		stringBuilder = sb;
		StringBuilder stringBuilder7 = stringBuilder;
		handler = new StringBuilder.AppendInterpolatedStringHandler(12, 1, stringBuilder);
		handler.AppendLiteral("Voicegroup: ");
		handler.AppendFormatted(DescribeVoicegroup(header.Voicegroup));
		stringBuilder7.AppendLine(ref handler);
		SongDetails = sb.ToString();
		SyncVoicegroupSelection();
		try
		{
			string name = (string.IsNullOrEmpty(selectedSong.Name) ? $"song_{selectedSong.Index}" : selectedSong.Name.ToLower());
			SongText = new SongDisassembler(model).Disassemble(header, name);
			VoicegroupItem match = Voicegroups.FirstOrDefault((VoicegroupItem group) => group.Address == header.Voicegroup);
			if (match != null)
			{
				SelectVoicegroupAutomatically(match);
			}
		}
		catch (Exception ex)
		{
			SongText = "Could not disassemble this song: " + ex.Message;
		}
	}

	private void ExecuteExportSong()
	{
		if (selectedSong?.Header == null)
		{
			return;
		}
		if (selectedSong.Header.TrackCount == 0)
		{
			OnError?.Invoke(this, "This song has no tracks, so there is nothing to export.");
			return;
		}
		string defaultName = (string.IsNullOrEmpty(selectedSong.Name) ? $"song_{selectedSong.Index}" : selectedSong.Name.ToLower());
		string name = fileSystem.RequestNewName(defaultName + ".s", "Song assembly (Sappy / mid2agb)", "s");
		if (!string.IsNullOrEmpty(name) && fileSystem.Save(new LoadedFile(name, Encoding.UTF8.GetBytes(SongText))))
		{
			Status = $"Exported song {selectedSong.Index} to {name}";
		}
	}

	private void ExecuteInsertSong()
	{
		IReadOnlyList<LoadedFile> files = fileSystem.OpenFiles("Songs (*.s, *.mid, ...)", SongFileExtensions);
		if (files != null && files.Count != 0)
		{
			if (files.Count == 1)
			{
				InsertSongFile(files[0]);
			}
			else
			{
				InsertSongFiles(files);
			}
		}
	}

	private void InsertSongFile(LoadedFile file)
	{
		if (IsMidiFile(file.Name))
		{
			InsertMidiFromFile(file);
		}
		else
		{
			InsertSongFromFile(file);
		}
	}

	/// <summary>A reminder when a song has more tracks than the music player of the original game plays, or an empty string.</summary>
	private static string TrackLimitNote(int tracks, int musicPlayer)
	{
		if (musicPlayer != 0 || tracks <= 10)
		{
			return string.Empty;
		}
		return $" Note: it has {tracks} tracks, but the music player of the original game plays only {10}. A game with a bigger music player (NUM_TRACKS_BGM in pokeemerald-expansion) plays more.";
	}

	private void InsertSongFromFile(LoadedFile file)
	{
		bool asNew = InsertAsNewSong;
		int musicPlayer = (asNew ? InsertMusicPlayer : (selectedSong?.MusicPlayer ?? 0));
		InsertedSong song = InsertSongFromText(DecodeSongText(file.Contents), SongNameFromFileName(file.Name), asNew, finish: true, null, null, out string error);
		if (song == null)
		{
			OnError?.Invoke(this, error);
			return;
		}
		if (song.Warning != null)
		{
			OnError?.Invoke(this, song.Warning);
		}
		if (song.TableMovedTo >= 0)
		{
			OnMessage?.Invoke(this, $"The song table was moved to {song.TableMovedTo:X6} to make room.");
		}
		Status = $"Inserted {file.Name} ({song.AssembledName}, {song.Size} bytes) at {song.Address:X6} as song {song.Index}.{song.VoicegroupMessage}";
		OnMessage?.Invoke(this, Status + (asNew ? $" Play it with 'playbgm {song.Index}' / 'playse {song.Index}'." : string.Empty) + TrackLimitNote(song.Tracks, musicPlayer));
	}

	/// <summary>
	/// Assembles song text (a mid2agb .s file) into free space and puts it in the song table, as a new song or over the selected one.
	/// This is the one place that writes songs into the ROM: .s files and MIDI files (converted to .s text first) both come through here.
	/// </summary>
	/// <param name="songName">The name a new song gets in the song name list (null: none). Replaced songs keep their name.</param>
	/// <param name="finish">Complete the change (one undo step) and read the lists again. A batch passes false until the last file.</param>
	/// <param name="knownSymbols">Symbols the text uses that are already known (a MIDI conversion knows its voicegroup), or null.</param>
	/// <param name="voicegroup">The voicegroup the song is inserted with, or null for the selected one.</param>
	/// <returns>The inserted song, or null with the reason in 'error'; the ROM is not changed when null is returned for a reason found before the data is written.</returns>
	private InsertedSong InsertSongFromText(string text, string songName, bool asNewSong, bool finish, IReadOnlyDictionary<string, int> knownSymbols, VoicegroupItem voicegroup, out string error)
	{
		error = null;
		if (voicegroup == null)
		{
			voicegroup = selectedVoicegroup;
		}
		ITableRun table = model.GetTable("sound.tracks");
		if (table == null)
		{
			error = "This ROM has no sound.tracks table.";
			return null;
		}
		if (!asNewSong && selectedSong == null)
		{
			error = "Select a song to replace, or choose 'add as new song'.";
			return null;
		}
		bool makesOwnVoicegroup = !InsertWithNewVoicegroup && NewSongsGetOwnVoicegroup && !asNewSong && IsEmptySlot(selectedSong);
		Dictionary<string, int> externals = new Dictionary<string, int>();
		if (knownSymbols != null)
		{
			foreach (KeyValuePair<string, int> pair in knownSymbols)
			{
				externals[pair.Key] = pair.Value;
			}
		}
		SongAssembler.Result result = SongAssembler.Assemble(text, 134217728, externals);
		if (!result.Success && result.UndefinedSymbols.Count > 0)
		{
			if (voicegroup == null)
			{
				error = "The song needs these symbols, but no voicegroup is selected: " + string.Join(", ", result.UndefinedSymbols);
				return null;
			}
			List<string> unresolved = new List<string>();
			foreach (string symbol in result.UndefinedSymbols)
			{
				if (symbol == result.VoicegroupSymbol || symbol.Contains("grp", StringComparison.OrdinalIgnoreCase) || symbol.Contains("voice", StringComparison.OrdinalIgnoreCase))
				{
					externals[symbol] = (voicegroupNamedInFile(symbol) ?? voicegroup).Address + 134217728;
				}
				else
				{
					unresolved.Add(symbol);
				}
			}
			if (unresolved.Count > 0)
			{
				error = "The song uses symbols this ROM doesn't know: " + string.Join(", ", unresolved) + ".";
				if (unresolved.Any((string text2) => text2.EndsWith("_B0", StringComparison.Ordinal)))
				{
					error += " mid2agb writes a jump to a loop that does not exist when a MIDI file has a loop end marker ']' before any loop start marker '['.";
				}
				return null;
			}
			result = SongAssembler.Assemble(text, 134217728, externals);
		}
		if (!result.Success)
		{
			error = "Could not assemble the song: " + result.Error;
			return null;
		}
		if (!HeaderPointsIntoTheRom(result, !OverrideVoicegroup, out string pointerError))
		{
			error = pointerError;
			return null;
		}
		if (asNewSong && !HasRoomForNewEntry(table, result.Bytes.Length, out string roomError))
		{
			error = roomError;
			return null;
		}
		ModelDelta token = viewPort.CurrentChange;
		if (!VoicegroupEditor.TryAllocate(model, token, result.Bytes.Length + 4, out int address, out string allocationError))
		{
			error = allocationError;
			return null;
		}
		for (; address % 4 != 0; address++)
		{
		}
		result = SongAssembler.Assemble(text, address + 134217728, externals);
		if (!result.Success)
		{
			error = "Could not assemble the song: " + result.Error;
			return null;
		}
		byte[] bytes = result.Bytes;
		if (OverrideVoicegroup && voicegroup != null)
		{
			int pointer = voicegroup.Address + 134217728;
			for (int i = 0; i < 4; i++)
			{
				bytes[result.HeaderOffset + 4 + i] = (byte)(pointer >> 8 * i);
			}
		}
		token.ChangeData(model, address, bytes);
		int headerAddress = address + result.HeaderOffset;
		string voicegroupMessage = string.Empty;
		string warning = null;
		if (pendingMidiVoicegroup.bank != null)
		{
			string voicegroupSongName;
			if (string.IsNullOrEmpty(result.SongName))
			{
				voicegroupSongName = ((!string.IsNullOrEmpty(songName)) ? songName : selectedSong?.Name);
			}
			else
			{
				voicegroupSongName = result.SongName;
			}
			voicegroupMessage = CreateVoicegroupFromBank(token, headerAddress, voicegroupSongName, out warning);
		}
		else if (InsertWithNewVoicegroup)
		{
			SongHeader.TryRead(model, headerAddress, out SongHeader insertedHeader);
			int sourceAddress = insertedHeader?.Voicegroup ?? voicegroup?.Address ?? (-1);
			VoicegroupInfo source = FindVoicegroupItem(sourceAddress)?.Info ?? VoicegroupCatalog.Inspect(model, sourceAddress);
			string voicegroupSongName2 = ((!string.IsNullOrEmpty(result.SongName)) ? result.SongName : selectedSong?.Name);
			if (VoicegroupEditor.TryCreateCopy(model, token, source, voicegroupSongName2, out int voicegroupAddress, out string voicegroupAnchor, out string voicegroupError))
			{
				VoicegroupEditor.AssignToSong(model, token, headerAddress, voicegroupAddress);
				voicegroupMessage = $" It has its own new voicegroup at {voicegroupAddress:X6}{((voicegroupAnchor == null) ? string.Empty : (" (" + voicegroupAnchor + ")"))}.";
			}
			else
			{
				warning = "The song is inserted, but it could not get its own voicegroup: " + voicegroupError;
			}
		}
		else if (makesOwnVoicegroup)
		{
			string voicegroupSongName3;
			if (string.IsNullOrEmpty(result.SongName))
			{
				voicegroupSongName3 = ((!string.IsNullOrEmpty(songName)) ? songName : selectedSong?.Name);
			}
			else
			{
				voicegroupSongName3 = result.SongName;
			}
			voicegroupMessage = CreateVoicegroupFromSongInstruments(token, headerAddress, address, bytes.Length, voicegroupSongName3, FindVoicegroupHint(text), out warning);
		}
		int tableMovedTo = -1;
		int index;
		if (asNewSong)
		{
			table = AppendSongTableEntry(token, table, out index, out tableMovedTo);
		}
		else
		{
			index = selectedSong.Index;
		}
		WriteSongTableEntry(token, table, index, headerAddress, asNewSong ? InsertMusicPlayer : (-1));
		string givenName = ((asNewSong || IsPlaceholderSongName(selectedSong?.Name, selectedSong?.Index ?? (-1))) ? TryNameNewSong(token, index, songName) : null);
		if (finish)
		{
			viewPort.ChangeHistory.ChangeCompleted();
			viewPort.Refresh();
			LoadSongs();
			SelectedSong = ((index < Songs.Count) ? Songs[index] : null);
		}
		return new InsertedSong
		{
			Index = index,
			Address = address,
			Size = bytes.Length,
			Tracks = bytes[result.HeaderOffset],
			AssembledName = result.SongName,
			Name = givenName,
			VoicegroupMessage = voicegroupMessage,
			Warning = warning,
			TableMovedTo = tableMovedTo
		};
		VoicegroupItem voicegroupNamedInFile(string symbol2)
		{
			if (!makesOwnVoicegroup || knownSymbols != null || OverrideVoicegroup || voicegroupPickedByUser)
			{
				return null;
			}
			VoicegroupInfo info = VoicegroupEditor.FindByName(Voicegroups.Select((VoicegroupItem group) => group.Info), symbol2);
			if (info != null)
			{
				return Voicegroups.FirstOrDefault((VoicegroupItem group) => group.Address == info.Address);
			}
			return null;
		}
	}

	/// <summary>
	/// A number in the song header (a track or voicegroup pointer written as a number, not a label) is written as it is. If it isn't an address of this ROM
	/// the song can't be played, and the Sound tab can't read its header: -1 or 0 from a typing mistake, for example. Refused before anything is written.
	/// </summary>
	private bool HeaderPointsIntoTheRom(SongAssembler.Result assembled, bool checkVoicegroup, out string error)
	{
		error = null;
		byte[] bytes = assembled.Bytes;
		long limit = (long)model.Count + (long)bytes.Length;
		int trackCount = bytes[assembled.HeaderOffset];
		for (int i = -1; i < trackCount; i++)
		{
			if (i != -1 || (checkVoicegroup && trackCount != 0))
			{
				int at = assembled.HeaderOffset + ((i == -1) ? 4 : (8 + 4 * i));
				long pointer = (long)(uint)(bytes[at] | (bytes[at + 1] << 8) | (bytes[at + 2] << 16) | (bytes[at + 3] << 24)) - 134217728L;
				if (pointer < 0 || pointer >= limit)
				{
					error = $"The song header's {((i == -1) ? "voicegroup" : ("track " + (i + 1)))} points to 0x{pointer + 134217728:X8}, which is no address of this ROM, so the game could not play it.";
					return false;
				}
			}
		}
		return true;
	}

	/// <summary>
	/// Whether a new song of 'songBytes' and one more entry in the song table fit. The table grows where it is when the bytes behind it are free, otherwise it moves
	/// to free space, and without any it would make the ROM grow: past the size of a cartridge, if the song already used the last room. This is asked before anything is written.
	/// </summary>
	private bool HasRoomForNewEntry(ITableRun table, int songBytes, out string error)
	{
		error = null;
		int grownLength = table.Length + table.ElementLength;
		int tableEnd = table.Start + table.Length;
		IFormattedRun behind = model.GetNextRun(tableEnd);
		if (behind.Start == tableEnd && behind.Length == 0)
		{
			behind = model.GetNextRun(tableEnd + 1);
		}
		bool staysInPlace = tableEnd + table.ElementLength < model.Count && behind.Start >= tableEnd + table.ElementLength;
		int i = tableEnd;
		while (staysInPlace && i < tableEnd + table.ElementLength)
		{
			staysInPlace = model[i] == byte.MaxValue || model[i] == 0;
			i++;
		}
		if (staysInPlace)
		{
			return true;
		}
		if (model.FindFreeSpace(model.FreeSpaceStart, songBytes + 4 + grownLength + 128) >= 0)
		{
			return true;
		}
		if ((model.Count + 3) / 4 * 4 + songBytes + 4 + grownLength + 4 <= MaxRomLength)
		{
			return true;
		}
		error = $"There is no room for the song ({songBytes} bytes) and the bigger song table ({grownLength} bytes), and the ROM can't grow past {((MaxRomLength % 1048576 == 0) ? (MaxRomLength / 1048576 + "MB") : (MaxRomLength + " bytes"))}.";
		return false;
	}

	/// <summary>A slot without a song: its header is missing or has no tracks (the game's unused slots all share one such header).</summary>
	private static bool IsEmptySlot(SongItem song)
	{
		if (song != null)
		{
			if (song.Header != null)
			{
				return song.Header.TrackCount == 0;
			}
			return true;
		}
		return false;
	}

	/// <summary>Whether a name is only a stand-in for a song that was not named: nothing, its number, 'unnamed12', 'dummy_song_header' or a name made by 'Add new song'.</summary>
	public static bool IsPlaceholderSongName(string name, int index)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return true;
		}
		if (name == index.ToString())
		{
			return true;
		}
		if (name.Equals("dummy_song_header", StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		string[] array = new string[2] { "New_song_", "unnamed" };
		foreach (string prefix in array)
		{
			if (name.Length > prefix.Length && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && name.Skip(prefix.Length).All((char c) => c >= '0' && c <= '9'))
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>"New_song_1", or the first of New_song_2, New_song_3... that no song is called yet. Null when the ROM has no song name list.</summary>
	private string NextNewSongName()
	{
		if (!model.TryGetList("songnames", out ValidationList list))
		{
			return null;
		}
		HashSet<string> taken = new HashSet<string>(list, StringComparer.OrdinalIgnoreCase);
		int n = 1;
		string name;
		while (true)
		{
			name = "New_song_" + n;
			if (!taken.Contains(name))
			{
				break;
			}
			n++;
		}
		return name;
	}

	/// <summary>
	/// The header an empty song points at: the one the game itself uses for the slots that have no song (an 8 byte header without tracks that many entries of the song table share).
	/// The most shared one is taken, so a new slot costs the entry in the table and nothing else. Returns -1 when the song table has none.
	/// </summary>
	private int FindEmptySongHeader(ITableRun table)
	{
		Dictionary<int, int> counts = new Dictionary<int, int>();
		for (int i = 0; i < table.ElementCount; i++)
		{
			int headerAddress = model.ReadPointer(table.Start + table.ElementLength * i);
			if (headerAddress >= 0 && SongHeader.TryRead(model, headerAddress, out SongHeader header) && header.TrackCount == 0)
			{
				counts[headerAddress] = ((!counts.TryGetValue(headerAddress, out var count)) ? 1 : (count + 1));
			}
		}
		if (counts.Count == 0)
		{
			return -1;
		}
		return (from pair in counts
			orderby pair.Value descending, pair.Key
			select pair).First().Key;
	}

	/// <summary>A song header without tracks (4 zero bytes, then a voicegroup pointer for tools that look at it), for a ROM whose song table has none to share.</summary>
	private bool TryCreateEmptySongHeader(ModelDelta token, out int address, out string error)
	{
		if (!VoicegroupEditor.TryAllocate(model, token, 12, out address, out error))
		{
			return false;
		}
		while (address % 4 != 0)
		{
			address++;
		}
		token.ChangeData(model, address, new byte[8]);
		VoicegroupItem voicegroup = Voicegroups.FirstOrDefault((VoicegroupItem group) => !group.IsCustom);
		if (voicegroup != null)
		{
			model.WritePointer(token, address + 4, voicegroup.Address);
			model.ObserveRunWritten(token, new PointerRun(address + 4));
		}
		return true;
	}

	/// <summary>Makes room for one more entry at the end of the song table (it moves when the bytes behind it are in use) and adds the entry. Returns the table, which may be somewhere else now.</summary>
	private ITableRun AppendSongTableEntry(ModelDelta token, ITableRun table, out int index, out int tableMovedTo)
	{
		int originalStart = table.Start;
		table = model.RelocateForExpansion(token, table, table.Length + table.ElementLength);
		table = table.Append(token, 1);
		model.ObserveRunWritten(token, table);
		index = table.ElementCount - 1;
		tableMovedTo = ((table.Start != originalStart) ? table.Start : (-1));
		return table;
	}

	/// <summary>Points entry 'index' of the song table at a song header. A music player of 0 or more is written too (new entries); -1 leaves the entry's player as it is.</summary>
	private void WriteSongTableEntry(ModelDelta token, ITableRun table, int index, int headerAddress, int musicPlayer)
	{
		ModelArrayElement element = new ModelArrayElement(model, table.Start, index, () => token, table);
		element.SetAddress("pointer", headerAddress);
		if (musicPlayer >= 0)
		{
			element.SetValue("musicplayer", musicPlayer);
			element.SetValue("unknown", musicPlayer);
		}
	}

	private void ExecuteAddNewSong()
	{
		ITableRun table = model.GetTable("sound.tracks");
		if (table == null)
		{
			OnError?.Invoke(this, "This ROM has no sound.tracks table.");
			return;
		}
		int headerAddress = FindEmptySongHeader(table);
		if (!HasRoomForNewEntry(table, (headerAddress < 0) ? 12 : 0, out string roomError))
		{
			OnError?.Invoke(this, roomError);
			return;
		}
		ModelDelta token = viewPort.CurrentChange;
		if (headerAddress < 0 && !TryCreateEmptySongHeader(token, out headerAddress, out string headerError))
		{
			OnError?.Invoke(this, headerError);
			return;
		}
		table = AppendSongTableEntry(token, table, out var index, out var tableMovedTo);
		WriteSongTableEntry(token, table, index, headerAddress, InsertMusicPlayer);
		string name = TryNameNewSong(token, index, NextNewSongName());
		viewPort.ChangeHistory.ChangeCompleted();
		viewPort.Refresh();
		SongFilter = string.Empty;
		LoadSongs();
		SelectedSong = ((index < Songs.Count) ? Songs[index] : null);
		InsertAsNewSong = false;
		string player = ((InsertMusicPlayer == 0) ? "playbgm" : "playse");
		Status = $"Added song {index}{(string.IsNullOrEmpty(name) ? string.Empty : (" (" + name + ")"))}: an empty song that plays nothing. Use 'Insert song…' to put a MIDI or .s file in it{(NewSongsGetOwnVoicegroup ? "; it then gets a voicegroup of its own, made from the instruments the song uses" : string.Empty)}. Scripts play it with '{player} {index}'.";
		OnMessage?.Invoke(this, Status + ((tableMovedTo >= 0) ? $" The song table was moved to {tableMovedTo:X6} to make room." : string.Empty));
	}

	/// <summary>
	/// Gives the song that was just written (its header is at 'headerAddress', the whole song at 'songAddress') a voicegroup of its own that holds only the instruments it uses.
	/// The voices are what the song's VOICE commands select (a MIDI file's General MIDI programs, or what the .s file asks for); each one is copied from the same slot of the voicegroup the song was written with.
	/// Every other slot is the games' blank instrument. Returns the sentence for the status line. 'warning' says why it could not be made (the song then keeps the voicegroup it was written with).
	/// </summary>
	private string CreateVoicegroupFromSongInstruments(ModelDelta token, int headerAddress, int songAddress, int songLength, string songName, string voicegroupHint, out string warning)
	{
		warning = null;
		if (!SongHeader.TryRead(model, headerAddress, out SongHeader header) || header.TrackCount == 0)
		{
			return string.Empty;
		}
		if (header.Voicegroup >= songAddress && header.Voicegroup < songAddress + songLength)
		{
			return " It brings its own voicegroup, so none was made.";
		}
		SortedSet<int> voices = new SongDisassembler(model).FindVoices(header);
		if (voices.Count == 0)
		{
			return " It selects no instrument, so it keeps the voicegroup it was written with.";
		}
		VoicegroupItem sourceItem = FindVoicegroupItem(header.Voicegroup);
		VoicegroupInfo source = sourceItem?.Info ?? VoicegroupCatalog.Inspect(model, header.Voicegroup);
		string sourceTitle = sourceItem?.Title ?? source.Name ?? header.Voicegroup.ToString("X6");
		string caution = null;
		VoicegroupInfo named = (string.IsNullOrEmpty(voicegroupHint) ? null : VoicegroupEditor.FindByName(Voicegroups.Select((VoicegroupItem group) => group.Info), voicegroupHint));
		VoicegroupItem namedItem = ((named == null) ? null : Voicegroups.FirstOrDefault((VoicegroupItem group) => group.Address == named.Address));
		if (namedItem != null && (sourceItem == null || sourceItem.Address != namedItem.Address))
		{
			sourceItem = namedItem;
			source = namedItem.Info;
			sourceTitle = namedItem.Title;
			caution = $" The file's voicegroup address ({header.Voicegroup + 134217728:X8}) is not that voicegroup in this ROM (the file was probably saved from another version of it), so the voicegroup it names, {voicegroupHint}, was used.";
		}
		else if (sourceItem == null && ((!source.IsCustom) ? VoicegroupCatalog.CountRealInstruments(model, header.Voicegroup, source.EntryCount) : 0) < 2)
		{
			VoicegroupItem fallback = selectedVoicegroup ?? DefaultVoicegroup();
			if (fallback != null)
			{
				sourceItem = fallback;
				source = fallback.Info;
				sourceTitle = fallback.Title;
				caution = $" The file's voicegroup address ({header.Voicegroup + 134217728:X8}) is not a voicegroup of this ROM, so the instruments were taken from {sourceTitle}: they may not be the ones the song was written for.";
			}
		}
		if (!VoicegroupEditor.TryCreateForVoices(model, token, source, voices, songName, out int address, out string anchorName, out IReadOnlyList<int> missing, out string error))
		{
			warning = "The song is inserted, but it could not get its own voicegroup: " + error;
			return string.Empty;
		}
		VoicegroupEditor.AssignToSong(model, token, headerAddress, address);
		string message = $" It has its own new voicegroup at {address:X6}{((anchorName == null) ? string.Empty : (" (" + anchorName + ")"))}: the {voices.Count} instrument{((voices.Count == 1) ? string.Empty : "s")} the song uses (slot{((voices.Count == 1) ? " " : "s ")}{DescribeNumbers(voices)}) taken from {sourceTitle}, the other slots blank.";
		if (missing.Count > 0)
		{
			message += $" {sourceTitle} has no instrument in slot{((missing.Count == 1) ? " " : "s ")}{DescribeNumbers(missing)}, so {((missing.Count == 1) ? "that slot stays" : "those slots stay")} blank.";
		}
		if (caution != null)
		{
			message += caution;
			warning = caution.Trim();
		}
		return message;
	}

	/// <summary>The voicegroup name that a song exported by this tool gives next to its voicegroup address (".equ song_grp, 0x0909C7E8   @ voicegroup vs_gym_leader"), or null.</summary>
	public static string FindVoicegroupHint(string songText)
	{
		if (string.IsNullOrEmpty(songText))
		{
			return null;
		}
		Match match = Regex.Match(songText, "^[ \\t]*\\.equ[ \\t]+\\S+_grp[ \\t]*,[^@\\r\\n]*@[ \\t]*voicegroup[ \\t]+([A-Za-z0-9_.]+)", RegexOptions.Multiline);
		if (!match.Success)
		{
			return null;
		}
		return match.Groups[1].Value;
	}

	private static string DescribeNumbers(IEnumerable<int> numbers)
	{
		List<int> list = numbers.ToList();
		return string.Join(", ", list.Take(8)) + ((list.Count > 8) ? ", ..." : string.Empty);
	}

	/// <summary>
	/// The text of a song file. Editors save text in different ways: UTF-8 with or without a byte order mark (Notepad adds one), and UTF-16 (the "Unicode" of Notepad, and the &gt; of Windows PowerShell).
	/// The assembler needs plain text, so the mark is taken off and UTF-16 is converted. Anything else is read as UTF-8.
	/// </summary>
	public static string DecodeSongText(byte[] contents)
	{
		if (contents == null || contents.Length == 0)
		{
			return string.Empty;
		}
		if (contents.Length >= 3 && contents[0] == 239 && contents[1] == 187 && contents[2] == 191)
		{
			return Encoding.UTF8.GetString(contents, 3, contents.Length - 3);
		}
		if (contents.Length >= 2 && contents[0] == byte.MaxValue && contents[1] == 254)
		{
			return Encoding.Unicode.GetString(contents, 2, contents.Length - 2);
		}
		if (contents.Length >= 2 && contents[0] == 254 && contents[1] == byte.MaxValue)
		{
			return Encoding.BigEndianUnicode.GetString(contents, 2, contents.Length - 2);
		}
		int zerosEven = 0;
		int zerosOdd = 0;
		int length = Math.Min(contents.Length, 256);
		for (int i = 0; i < length; i++)
		{
			if (contents[i] == 0)
			{
				if (i % 2 == 0)
				{
					zerosEven++;
				}
				else
				{
					zerosOdd++;
				}
			}
		}
		if (length >= 8 && zerosOdd * 4 >= length && zerosEven == 0)
		{
			return Encoding.Unicode.GetString(contents);
		}
		if (length >= 8 && zerosEven * 4 >= length && zerosOdd == 0)
		{
			return Encoding.BigEndianUnicode.GetString(contents);
		}
		return Encoding.UTF8.GetString(contents);
	}

	/// <summary>
	/// Turns a file name (with or without its folder and extension) into something that works as a song name: the song name list can't hold spaces
	/// (names are identifiers in dropdowns and scripts), so anything but letters, digits and underscores becomes an underscore.
	/// </summary>
	public static string SongNameFromFileName(string fileName)
	{
		string name = fileName ?? string.Empty;
		int slash = Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\'));
		if (slash >= 0)
		{
			name = name.Substring(slash + 1);
		}
		int dot = name.LastIndexOf('.');
		if (dot > 0)
		{
			name = name.Substring(0, dot);
		}
		StringBuilder sb = new StringBuilder();
		string text = name.Trim();
		foreach (char c in text)
		{
			if (c < '\u0080' && (char.IsLetterOrDigit(c) || c == '_'))
			{
				sb.Append(c);
			}
			else if (sb.Length > 0 && sb[sb.Length - 1] != '_')
			{
				sb.Append('_');
			}
		}
		return sb.ToString().Trim('_');
	}

	/// <summary>
	/// Writes the name of a new song into the song name list of the metadata, as part of the change being made (so undo takes it back).
	/// The name is made unique: a second "Route 101" becomes "Route_101_2". Returns the name used, or null if the ROM has no name list or there is no usable name.
	/// </summary>
	private string TryNameNewSong(ModelDelta token, int index, string name)
	{
		if (string.IsNullOrEmpty(name) || !model.TryGetList("songnames", out ValidationList list))
		{
			return null;
		}
		List<string> names = list.ToList();
		while (names.Count <= index)
		{
			names.Add(names.Count.ToString());
		}
		string unique = name;
		int i = 2;
		while (names.Where((string other, int otherIndex) => otherIndex != index).Any((string other) => string.Equals(other, unique, StringComparison.OrdinalIgnoreCase)))
		{
			unique = name + "_" + i;
			i++;
		}
		names[index] = unique;
		model.SetList(token, "songnames", names, list.Comments, StoredList.GenerateHash(names));
		model.ClearCacheScope();
		return unique;
	}

	private void SetClamped(ref int field, int value, int lower, int upper, [CallerMemberName] string propertyName = null)
	{
		int limited = value.LimitToRange(lower, upper);
		if (field != limited)
		{
			field = limited;
			NotifyPropertyChanged(propertyName);
		}
		else if (limited != value)
		{
			NotifyPropertyChanged(propertyName);
		}
	}

	private void UpdateAllInstruments()
	{
		allInstruments = ((model.GetTable("sound.tracks") == null) ? null : AllInstrumentsPatch.Inspect(model, Voicegroups.Select((VoicegroupItem group) => group.Info)));
		NotifyPropertyChanged("AllInstrumentsNote");
		NotifyPropertyChanged("AllInstrumentsDetails");
		NotifyPropertyChanged("HasAllInstruments");
	}

	/// <summary>
	/// The voicegroup that is picked for inserting songs when the ROM has no All Instruments one: of the voicegroups that hold a real set of instruments
	/// (the small voicegroups that 'Add new song' makes for one song each, with a few instruments and filler in every other slot, are not a good start for the next song),
	/// the one that the most songs of the game use (the first of them when several are used equally often), or else the first voicegroup of the list.
	/// </summary>
	private VoicegroupItem DefaultVoicegroup()
	{
		List<VoicegroupItem> list = Voicegroups.Where((VoicegroupItem voicegroupItem) => !voicegroupItem.Info.IsCustom && VoicegroupCatalog.CountRealInstruments(model, voicegroupItem.Address, voicegroupItem.Info.EntryCount) >= 16).ToList();
		VoicegroupItem best = null;
		foreach (VoicegroupItem group in list)
		{
			if (best == null || group.Info.UsedBy.Count > best.Info.UsedBy.Count)
			{
				best = group;
			}
		}
		return best ?? Voicegroups.FirstOrDefault();
	}

	/// <summary>The All Instruments voicegroup (anchored as sound.voicegroups.all_instruments), if the ROM has it.</summary>
	private VoicegroupItem FindAllInstrumentsVoicegroup()
	{
		if (allInstruments == null || !allInstruments.IsApplied)
		{
			return null;
		}
		return Voicegroups.FirstOrDefault((VoicegroupItem group) => group.Address == allInstruments.Address && !group.Info.IsCustom);
	}

	/// <summary>
	/// The voicegroup a MIDI file is played with. The instruments of a MIDI file are General MIDI programs, which the All Instruments voicegroup is laid out for,
	/// but selecting a song selects the voicegroup of that song. So the All Instruments voicegroup (if the ROM has one) is used,
	/// unless the user picked another voicegroup, or ticked 'always use this one'.
	/// </summary>
	private VoicegroupItem ChooseVoicegroupForMidi()
	{
		if (voicegroupPickedByUser || OverrideVoicegroup)
		{
			return selectedVoicegroup;
		}
		return FindAllInstrumentsVoicegroup() ?? DefaultVoicegroup() ?? selectedVoicegroup;
	}

	/// <summary>The options of the conversion, from the settings of the tab and the voicegroup the song is made for.</summary>
	private MidiToAgbOptions BuildMidiOptions(string fileName, VoicegroupItem voicegroup)
	{
		string voicegroupName = voicegroup?.Info.Name;
		string symbolName = (string.IsNullOrEmpty(voicegroupName) ? "000" : ("_" + new string(voicegroupName.Select((char c) => (c >= '\u0080' || (!char.IsLetterOrDigit(c) && c != '_')) ? '_' : c).ToArray())));
		return new MidiToAgbOptions
		{
			Label = MidiToAgb.LabelFromFileName(fileName),
			VoiceGroup = symbolName,
			MasterVolume = MidiVolume,
			Priority = MidiPriority,
			Reverb = (MidiReverbOn ? MidiReverb : (-1)),
			ExactGateTime = MidiExactGateTime,
			AddMissingVoice = true
		};
	}

	private void InsertMidiFromFile(LoadedFile file)
	{
		bool asNew = InsertAsNewSong;
		int musicPlayer = (asNew ? InsertMusicPlayer : (selectedSong?.MusicPlayer ?? 0));
		bool general = !voicegroupPickedByUser && !OverrideVoicegroup && FindAllInstrumentsVoicegroup() != null;
		InsertedSong song = ConvertAndInsertMidi(file, asNew, finish: true, out string error);
		if (song == null)
		{
			OnError?.Invoke(this, error);
			return;
		}
		if (song.Warning != null)
		{
			OnError?.Invoke(this, song.Warning);
		}
		if (song.TableMovedTo >= 0)
		{
			OnMessage?.Invoke(this, $"The song table was moved to {song.TableMovedTo:X6} to make room.");
		}
		Status = $"Converted {file.Name}: {song.Tracks} track{((song.Tracks == 1) ? string.Empty : "s")}, {ToneData.FormatSize(song.Size)}; inserted as song {song.Index}{(string.IsNullOrEmpty(song.Name) ? string.Empty : (" (" + song.Name + ")"))} at {song.Address:X6}, instruments from {song.PlayedWith}.{song.VoicegroupMessage}{song.Notes}";
		if (UsesGeneralMidiBank)
		{
			Status += " Its instruments are General MIDI programs, matched to the instruments of this ROM. If the file comes from a game's own folder (its programs are slots of that game's voicegroup), undo, pick that voicegroup under 'Insert with voicegroup' and insert the file again.";
		}
		else if (!general && !voicegroupPickedByUser && !OverrideVoicegroup && allInstruments != null && !allInstruments.IsApplied)
		{
			Status += $" {"This ROM has no General MIDI instrument bank; pick one of the voicegroups of the game"} ('Insert with voicegroup'): this song uses {song.PlayedWith}, the voicegroup most songs of the game use, so its instruments may not be the ones the MIDI file was written for. Undo, pick another voicegroup and insert the file again if it sounds wrong.";
		}
		if (general && !UsesGeneralMidiBank)
		{
			Status += " Its instruments are General MIDI programs. If the file comes from a game's own folder (its programs are slots of that game's voicegroup), undo, pick that voicegroup under 'Insert with voicegroup' and insert the file again.";
		}
		OnMessage?.Invoke(this, Status + (asNew ? $" Play it with 'playbgm {song.Index}' / 'playse {song.Index}'." : string.Empty) + TrackLimitNote(song.Tracks, musicPlayer));
	}

	private GeneralMidiBank GetGeneralMidiBank()
	{
		return generalMidiBank ?? (generalMidiBank = GeneralMidiBank.Build(model, Voicegroups.Select((VoicegroupItem group) => group.Info), allInstruments));
	}

	/// <summary>Converts a MIDI file to song text with the settings of the tab and puts the song in the ROM, like a .s file.</summary>
	private InsertedSong ConvertAndInsertMidi(LoadedFile file, bool asNewSong, bool finish, out string error)
	{
		error = null;
		VoicegroupItem voicegroup = ChooseVoicegroupForMidi();
		if (voicegroup == null)
		{
			error = "There is no voicegroup to play the MIDI file with. Pick one under 'Insert with voicegroup'.";
			return null;
		}
		MidiToAgbOptions options = BuildMidiOptions(file.Name, voicegroup);
		StringBuilder notes = new StringBuilder();
		MidiSummary summary = null;
		try
		{
			if (UsesGeneralMidiBank || MidiBalanceVolumes)
			{
				summary = MidiSummary.Read(file.Contents);
			}
		}
		catch (MidiConversionException ex)
		{
			error = "Could not convert " + file.Name + ": " + ex.Message;
			return null;
		}
		GeneralMidiBank bank = null;
		List<int> programs = new List<int>();
		bool drums = false;
		if (summary != null && UsesGeneralMidiBank)
		{
			bank = GetGeneralMidiBank();
			List<string> skipped = new List<string>();
			HashSet<int> skip = new HashSet<int>();
			foreach (MidiChannelInfo channel in summary.PlayingChannels)
			{
				if (channel.IsDrums)
				{
					if (bank.HasDrumKit)
					{
						drums = true;
						continue;
					}
					skip.Add(channel.Channel);
					skipped.Add("channel 10 (drums): this ROM has no drum kit");
					continue;
				}
				int program = Math.Max(0, channel.Program);
				if (!bank.Has(program))
				{
					skip.Add(channel.Channel);
					skipped.Add($"channel {channel.Channel + 1} ({GeneralMidiBank.ProgramName(program)}): not in this ROM");
					continue;
				}
				programs.Add(program);
				foreach (int other in channel.Programs)
				{
					if (other != program && other != 0 && bank.Has(other))
					{
						programs.Add(other);
					}
				}
				List<int> later = channel.Programs.Where((int num) => num != program && num != 0 && !bank.Has(num)).ToList();
				if (later.Count > 0)
				{
					skipped.Add($"channel {channel.Channel + 1} changes to {string.Join(", ", later.Select(GeneralMidiBank.ProgramName))}, which this ROM does not have: those parts stay silent");
				}
			}
			if (programs.Count == 0 && !drums)
			{
				error = file.Name + " plays only instruments this ROM does not have (" + string.Join("; ", skipped) + "), so nothing of it can be inserted.";
				return null;
			}
			options.SkipChannels = skip;
			if (drums)
			{
				options.DrumChannelProgram = GeneralMidiBank.DrumSlotFor(programs);
			}
			if (skipped.Count > 0)
			{
				notes.Append(" Left out: " + string.Join("; ", skipped) + ".");
			}
		}
		if (summary != null && MidiBalanceVolumes)
		{
			double[] scales = MidiVolumeBalance.ChannelScales(summary);
			MidiSummary shaped = MidiSummary.Read(file.Contents, scales);
			options.ChannelVolumeScale = scales;
			options.FoldExpression = true;
			options.MasterVolume = MidiVolumeBalance.MasterVolume(shaped.PeakLoudness);
			StringBuilder stringBuilder = notes;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(104, 3, stringBuilder);
			handler.AppendLiteral(" Volumes brought to the games' levels (master volume ");
			handler.AppendFormatted(options.MasterVolume);
			handler.AppendLiteral("; the file peaked at ");
			handler.AppendFormatted(summary.PeakLoudness, "0.0");
			handler.AppendLiteral(", the games' songs at about ");
			handler.AppendFormatted(3.0, "0.0");
			handler.AppendLiteral(").");
			stringBuilder.Append(ref handler);
		}
		MidiConversionResult conversion;
		try
		{
			conversion = MidiToAgb.Convert(file.Contents, options);
		}
		catch (MidiConversionException ex2)
		{
			error = "Could not convert " + file.Name + ": " + ex2.Message;
			return null;
		}
		if (conversion.TrackCount == 0)
		{
			error = file.Name + " has no notes to play.";
			return null;
		}
		if (conversion.TrackCount > 16)
		{
			error = $"{file.Name} plays notes on {conversion.TrackCount} channels, but a GBA song can have at most {16} tracks. Remove or merge some of its tracks in a MIDI editor and try again.";
			return null;
		}
		Dictionary<string, int> symbols = new Dictionary<string, int> { ["voicegroup" + options.VoiceGroup] = voicegroup.Address + 134217728 };
		pendingMidiVoicegroup = ((bank == null) ? default((GeneralMidiBank, List<int>, bool)) : (bank: bank, programs: programs, drums: drums));
		InsertedSong song;
		try
		{
			song = InsertSongFromText(conversion.Text, SongNameFromFileName(file.Name), asNewSong, finish, symbols, voicegroup, out string insertError);
			if (song == null)
			{
				error = "Could not insert " + file.Name + ": " + insertError;
			}
		}
		finally
		{
			pendingMidiVoicegroup = default;
		}
		if (song != null)
		{
			InsertedSong insertedSong = song;
			string playedWith;
			if (bank == null)
			{
				playedWith = voicegroup.Title;
			}
			else
			{
				playedWith = (bank.FromAllInstruments ? "the All Instruments voicegroup" : "the instruments of this ROM for its General MIDI programs");
			}
			insertedSong.PlayedWith = playedWith;
			song.Notes = notes.ToString();
		}
		return song;
	}

	/// <summary>
	/// The voicegroup of a song made from a General MIDI file: the instruments of the ROM for the programs it plays (and the drum kit), every other slot blank.
	/// Returns the sentence for the status line.
	/// </summary>
	private string CreateVoicegroupFromBank(ModelDelta token, int headerAddress, string songName, out string warning)
	{
		warning = null;
		(GeneralMidiBank, List<int>, bool) tuple = pendingMidiVoicegroup;
		GeneralMidiBank bank = tuple.Item1;
		List<int> programs = tuple.Item2;
		bool drums = tuple.Item3;
		List<int> missing = new List<int>();
		byte[] bytes = bank.BuildVoicegroup(programs, drums ? GeneralMidiBank.DrumSlotFor(programs) : (-1), missing);
		if (!VoicegroupEditor.TryCreateFromBytes(model, token, bytes, songName, out int address, out string anchorName, out string error))
		{
			warning = "The song is inserted, but it could not get its own voicegroup: " + error;
			return string.Empty;
		}
		VoicegroupEditor.AssignToSong(model, token, headerAddress, address);
		List<string> names = (from program in (from program in programs.Distinct()
				orderby program
				select program).ToList()
			select GeneralMidiBank.ProgramName(program) + " (from " + (bank.Source(program) ?? "the ROM") + ")").ToList();
		if (drums)
		{
			names.Insert(0, "drum kit (from " + (bank.DrumSource ?? "the ROM") + ")");
		}
		return $" It has its own new voicegroup at {address:X6}{((anchorName == null) ? string.Empty : (" (" + anchorName + ")"))} with {names.Count} instrument{((names.Count == 1) ? string.Empty : "s")}: {string.Join(", ", names.Take(12))}{((names.Count > 12) ? ", ..." : string.Empty)}; the other slots are blank.";
	}

	/// <summary>Inserts several songs (.mid and .s files) at once, every one as a new song at the end of the song table. A file that can't be inserted is skipped and named in the result.</summary>
	private void InsertSongFiles(IReadOnlyList<LoadedFile> files)
	{
		if (model.GetTable("sound.tracks") == null)
		{
			OnError?.Invoke(this, "This ROM has no sound.tracks table.");
			return;
		}
		int tableStart = model.GetTable("sound.tracks").Start;
		List<string> failures = new List<string>();
		List<InsertedSong> inserted = new List<InsertedSong>();
		List<string> warnings = new List<string>();
		for (int i = 0; i < files.Count; i++)
		{
			LoadedFile file = files[i];
			Status = $"Inserting song {i + 1} of {files.Count}: {file.Name}";
			InsertedSong song = ((!IsMidiFile(file.Name)) ? InsertSongFromText(DecodeSongText(file.Contents), SongNameFromFileName(file.Name), asNewSong: true, finish: false, null, null, out string error) : ConvertAndInsertMidi(file, asNewSong: true, finish: false, out error));
			if (song == null)
			{
				failures.Add(file.Name + ": " + error);
				continue;
			}
			inserted.Add(song);
			if (song.Warning != null)
			{
				warnings.Add(file.Name + ": " + song.Warning);
			}
		}
		viewPort.ChangeHistory.ChangeCompleted();
		viewPort.Refresh();
		LoadSongs();
		if (inserted.Count > 0)
		{
			SelectedSong = ((Songs.Count > inserted[inserted.Count - 1].Index) ? Songs[inserted[inserted.Count - 1].Index] : null);
		}
		int size = inserted.Sum((InsertedSong insertedSong) => insertedSong.Size);
		Status = ((inserted.Count == 0) ? $"None of the {files.Count} files could be inserted." : $"Inserted {inserted.Count} of {files.Count} songs as songs {inserted.Min((InsertedSong insertedSong) => insertedSong.Index)} to {inserted.Max((InsertedSong insertedSong) => insertedSong.Index)} ({ToneData.FormatSize(size)} in all).{((failures.Count > 0) ? $" {failures.Count} could not be inserted." : string.Empty)}");
		List<string> problems = failures.Concat(warnings).ToList();
		if (problems.Count > 0)
		{
			OnError?.Invoke(this, string.Join(Environment.NewLine, problems.Take(6)) + ((problems.Count > 6) ? $"{Environment.NewLine}... and {problems.Count - 6} more." : string.Empty));
		}
		int tableEnd = model.GetTable("sound.tracks").Start;
		if (tableEnd != tableStart)
		{
			OnMessage?.Invoke(this, $"The song table was moved to {tableEnd:X6} to make room.");
		}
		int tooManyTracks = ((InsertMusicPlayer == 0) ? Enumerable.Count(inserted, (InsertedSong insertedSong) => insertedSong.Tracks > 10) : 0);
		string trackNote = ((tooManyTracks == 0) ? string.Empty : $" {tooManyTracks} of them have more than {10} tracks, the most the music player of the original game plays (a game with a bigger music player, NUM_TRACKS_BGM in pokeemerald-expansion, plays more).");
		if (inserted.Count > 0)
		{
			OnMessage?.Invoke(this, Status + " Undo (Ctrl+Z) takes them all back." + trackNote);
		}
	}

	private void ExecuteGotoSong()
	{
		if (selectedSong != null)
		{
			viewPort.Goto.Execute($"{"sound.tracks"}/{selectedSong.Index}");
			RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(viewPort));
		}
	}

	/// <summary>TryUpdate for view model objects, which are compared by reference.</summary>
	private bool UpdateReference<T>(ref T field, T value, [CallerMemberName] string propertyName = null) where T : class
	{
		if (field == value)
		{
			return false;
		}
		field = value;
		NotifyPropertyChanged(propertyName);
		return true;
	}

	private void RaiseVoicegroupCommandsChanged()
	{
		newVoicegroup?.RaiseCanExecuteChanged();
		gotoVoicegroup?.RaiseCanExecuteChanged();
		previewSlot?.RaiseCanExecuteChanged();
		previewInstrument?.RaiseCanExecuteChanged();
		useInstrument?.RaiseCanExecuteChanged();
	}

	private VoicegroupItem FindVoicegroupItem(int address)
	{
		return Voicegroups.FirstOrDefault((VoicegroupItem group) => group.Address == address);
	}

	private VoicegroupItem EnsureVoicegroupItem(int address)
	{
		VoicegroupItem item = FindVoicegroupItem(address);
		if (item != null)
		{
			return item;
		}
		item = new VoicegroupItem(model, VoicegroupCatalog.Inspect(model, address));
		Voicegroups.Add(item);
		return item;
	}

	private string DescribeVoicegroup(int address)
	{
		VoicegroupItem item = FindVoicegroupItem(address);
		if (item != null)
		{
			return $"{item.Title} ({address:X6})";
		}
		return $"{address:X6}";
	}

	/// <summary>
	/// Shows the selected song's voicegroup in every voicegroup control and rebuilds the slot and instrument lists.
	/// The "copy from" and picker voicegroups follow the song when another song is selected, but stay as the user set them while the same song is edited.
	/// </summary>
	private void SyncVoicegroupSelection()
	{
		SongHeader header = selectedSong?.Header;
		int num;
		int? num2;
		if (selectedSong != null)
		{
			num = ((selectedSong.Index == syncedSongIndex) ? 1 : 0);
			if (num != 0)
			{
				num2 = newVoicegroupSource?.Address;
				goto IL_005e;
			}
		}
		else
		{
			num = 0;
		}
		num2 = null;
		goto IL_005e;
		IL_005e:
		int? keepNewSource = num2;
		int? keepPickerSource = ((num == 0) ? ((int?)null) : instrumentSourceGroup?.Address);
		syncedSongIndex = selectedSong?.Index ?? (-1);
		updatingVoicegroupSelection = true;
		try
		{
			VoicegroupItem item = (SongVoicegroup = ((header == null || header.TrackCount == 0) ? null : EnsureVoicegroupItem(header.Voicegroup)));
			NewVoicegroupSource = ((!keepNewSource.HasValue) ? null : FindVoicegroupItem(keepNewSource.Value)) ?? item;
			InstrumentSourceGroup = ((!keepPickerSource.HasValue) ? null : FindVoicegroupItem(keepPickerSource.Value)) ?? item;
		}
		finally
		{
			updatingVoicegroupSelection = false;
		}
		RebuildSongInstruments();
		RebuildInstrumentChoices();
		UpdateVoicegroupNote();
		NotifyPropertyChanged("CanChangeVoicegroup");
		RaiseVoicegroupCommandsChanged();
	}

	private void UpdateVoicegroupNote()
	{
		VoicegroupItem item = songVoicegroup;
		if (item == null || selectedSong?.Header == null)
		{
			VoicegroupNote = string.Empty;
			return;
		}
		List<SongItem> others = OtherSongsUsing(item, selectedSong);
		StringBuilder sb = new StringBuilder();
		if (item.IsCustom)
		{
			StringBuilder stringBuilder = sb;
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(96, 1, stringBuilder);
			handler.AppendLiteral("The data at ");
			handler.AppendFormatted(item.Address, "X6");
			handler.AppendLiteral(" doesn't look like a voicegroup. A new voicegroup can still be made as a copy of it.");
			stringBuilder2.Append(ref handler);
		}
		else if (others.Count > 0)
		{
			StringBuilder stringBuilder = sb;
			StringBuilder stringBuilder3 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(120, 4, stringBuilder);
			handler.AppendFormatted(others.Count);
			handler.AppendLiteral(" other song");
			handler.AppendFormatted((others.Count == 1) ? " uses" : "s use");
			handler.AppendLiteral(" this voicegroup too (");
			handler.AppendFormatted(string.Join(", ", others.Take(4).Select(SongLabel)));
			handler.AppendFormatted((others.Count > 4) ? ", ..." : "");
			handler.AppendLiteral("). Changing an instrument gives this song its own copy first, so they stay as they are.");
			stringBuilder3.Append(ref handler);
		}
		else
		{
			sb.Append("Only this song uses this voicegroup, so changing an instrument changes it in place.");
		}
		if (!item.IsCustom && item.EntryCount < 128)
		{
			StringBuilder stringBuilder = sb;
			StringBuilder stringBuilder4 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(59, 2, stringBuilder);
			handler.AppendLiteral(" It holds ");
			handler.AppendFormatted(item.EntryCount);
			handler.AppendLiteral(" instruments; a new voicegroup has room for all ");
			handler.AppendFormatted(128);
			handler.AppendLiteral(".");
			stringBuilder4.Append(ref handler);
		}
		VoicegroupNote = sb.ToString().Trim();
	}

	private static string SongLabel(SongItem song)
	{
		if (!string.IsNullOrEmpty(song.Name))
		{
			return song.Name;
		}
		return song.Index.ToString();
	}

	/// <summary>The songs, other than 'song', whose header points at the voicegroup.</summary>
	private List<SongItem> OtherSongsUsing(VoicegroupItem group, SongItem song)
	{
		return Songs.Where((SongItem other) => other != song && other.Header != null && other.Header.TrackCount > 0 && other.Header.Voicegroup == group.Address).ToList();
	}

	private void RebuildSongInstruments()
	{
		int keepSlot = selectedSlot?.Slot ?? (-1);
		SongInstruments.Clear();
		if (songVoicegroup != null && HasSelectedSong)
		{
			for (int slot = 0; slot < 128; slot++)
			{
				int address = songVoicegroup.Address + slot * 12;
				bool beyondEnd = !songVoicegroup.IsCustom && slot >= songVoicegroup.EntryCount;
				SongInstruments.Add(new InstrumentItem(model, slot, address, beyondEnd));
			}
		}
		SelectedSlot = ((keepSlot >= 0 && keepSlot < SongInstruments.Count) ? SongInstruments[keepSlot] : SongInstruments.FirstOrDefault());
	}

	private void RebuildInstrumentChoices()
	{
		int keepSlot = selectedInstrument?.Slot ?? (-1);
		string keepBytes = selectedInstrument?.BytesKey;
		int keepSource = choicesSourceAddress;
		InstrumentChoices.Clear();
		VoicegroupItem source = instrumentSourceGroup;
		choicesSourceAddress = source?.Address ?? (-1);
		List<InstrumentItem> choices = new List<InstrumentItem>();
		if (source != null && !source.IsCustom)
		{
			Dictionary<string, InstrumentItem> byBytes = new Dictionary<string, InstrumentItem>();
			for (int slot = 0; slot < Math.Min(source.CopyCount, 128); slot++)
			{
				int address = source.Address + slot * 12;
				InstrumentItem item = new InstrumentItem(model, slot, address, beyondEnd: false);
				if (item.IsValid)
				{
					if (byBytes.TryGetValue(item.BytesKey, out var first))
					{
						first.AddSameSlot(slot);
						continue;
					}
					byBytes[item.BytesKey] = item;
					choices.Add(item);
				}
			}
		}
		foreach (InstrumentItem choice in choices)
		{
			InstrumentChoices.Add(choice);
		}
		InstrumentItem keep = ((keepSource != choicesSourceAddress || keepSlot < 0) ? null : (choices.FirstOrDefault((InstrumentItem instrumentItem) => instrumentItem.BytesKey == keepBytes) ?? choices.FirstOrDefault((InstrumentItem instrumentItem) => instrumentItem.Slot == keepSlot)));
		SelectedInstrument = keep ?? choices.FirstOrDefault();
	}

	/// <summary>After the ROM changed: read the selected song's header again (so the music engine sees the new pointer) and refresh what depends on it.</summary>
	private void RefreshSelectedSongHeader()
	{
		if (selectedSong != null)
		{
			SongHeader.TryRead(model, selectedSong.HeaderAddress, out SongHeader header);
			selectedSong.SetHeader(header);
			RecomputeVoicegroupUsage();
			UpdateSongDetails();
		}
	}

	private void RecomputeVoicegroupUsage()
	{
		Dictionary<int, List<string>> users = new Dictionary<int, List<string>>();
		foreach (SongItem song in Songs)
		{
			if (song.Header != null && song.Header.TrackCount != 0)
			{
				if (!users.TryGetValue(song.Header.Voicegroup, out var list))
				{
					list = (users[song.Header.Voicegroup] = new List<string>());
				}
				list.Add(SongLabel(song));
			}
		}
		foreach (VoicegroupItem group in Voicegroups)
		{
			IReadOnlyList<string> usedBy;
			if (!users.TryGetValue(group.Address, out var list3))
			{
				IReadOnlyList<string> readOnlyList = Array.Empty<string>();
				usedBy = readOnlyList;
			}
			else
			{
				IReadOnlyList<string> readOnlyList = list3;
				usedBy = readOnlyList;
			}
			group.UsedBy = usedBy;
		}
	}

	/// <summary>Re-reads every song and voicegroup (a voicegroup was added) and selects the same song and slot again.</summary>
	private void ReloadSongsKeepingSelection()
	{
		int index = selectedSong?.Index ?? (-1);
		int slot = selectedSlot?.Slot ?? (-1);
		int? pickerSource = instrumentSourceGroup?.Address;
		LoadSongs();
		SelectedSong = ((index >= 0 && index < Songs.Count) ? Songs[index] : null);
		if (slot >= 0 && slot < SongInstruments.Count)
		{
			SelectedSlot = SongInstruments[slot];
		}
		VoicegroupItem keptPicker = ((!pickerSource.HasValue) ? null : FindVoicegroupItem(pickerSource.Value));
		if (keptPicker != null)
		{
			InstrumentSourceGroup = keptPicker;
		}
	}

	/// <summary>
	/// Voicegroups are found through the songs that use them (and through named anchors). When the song stops using a voicegroup nothing else uses,
	/// give that voicegroup a name, so it stays in the list and the song can go back to it.
	/// </summary>
	private void KeepVoicegroupListed(SongItem song, VoicegroupItem old, ModelDelta token)
	{
		if (old != null && !old.IsCustom && old.Info.AnchorName == null && OtherSongsUsing(old, song).Count <= 0 && string.IsNullOrEmpty(model.GetAnchorFromAddress(-1, old.Address)))
		{
			string songName = (string.IsNullOrEmpty(song.Name) ? $"song_{song.Index}" : song.Name);
			VoicegroupEditor.NameVoicegroup(model, token, old.Address, VoicegroupEditor.UniqueAnchorName(model, songName + "_original"));
		}
	}

	private void ChangeSongVoicegroup(VoicegroupItem chosen)
	{
		SongItem song = selectedSong;
		SongHeader header = song.Header;
		if (header.Voicegroup != chosen.Address)
		{
			ModelDelta token = viewPort.CurrentChange;
			KeepVoicegroupListed(song, FindVoicegroupItem(header.Voicegroup), token);
			VoicegroupEditor.AssignToSong(model, token, header.Address, chosen.Address);
			viewPort.ChangeHistory.ChangeCompleted();
			viewPort.Refresh();
			RefreshSelectedSongHeader();
			Status = $"{SongLabel(song)} now uses voicegroup {chosen.Title} ({chosen.Address:X6}). Press Play to hear it.";
		}
	}

	private void ExecuteNewVoicegroup()
	{
		SongItem song = selectedSong;
		if (song?.Header != null && song.Header.TrackCount != 0)
		{
			VoicegroupItem source = newVoicegroupSource ?? songVoicegroup;
			ModelDelta token = viewPort.CurrentChange;
			if (!CreatePrivateVoicegroup(song, source, token, out int address, out string anchorName))
			{
				viewPort.ChangeHistory.ChangeCompleted();
				return;
			}
			viewPort.ChangeHistory.ChangeCompleted();
			viewPort.Refresh();
			ReloadSongsKeepingSelection();
			Status = $"{SongLabel(song)} now has its own voicegroup at {address:X6}{((anchorName == null) ? string.Empty : (" (" + anchorName + ")"))}, a copy of {source?.Title ?? "nothing"}. It sounds the same for now: change its instruments below.";
			OnMessage?.Invoke(this, Status);
		}
	}

	/// <summary>Allocates a new voicegroup (a copy of 'source') and assigns it to the song, all in 'token'. Reports the problem and changes nothing when there is no room.</summary>
	private bool CreatePrivateVoicegroup(SongItem song, VoicegroupItem source, ModelDelta token, out int address, out string anchorName)
	{
		string name = (string.IsNullOrEmpty(song.Name) ? $"song_{song.Index}" : song.Name);
		if (!VoicegroupEditor.TryCreateCopy(model, token, source?.Info, name, out address, out anchorName, out string error))
		{
			OnError?.Invoke(this, "Could not make a new voicegroup: " + error);
			return false;
		}
		KeepVoicegroupListed(song, FindVoicegroupItem(song.Header.Voicegroup), token);
		VoicegroupEditor.AssignToSong(model, token, song.Header.Address, address);
		return true;
	}

	private void ExecuteGotoVoicegroup()
	{
		if (songVoicegroup != null)
		{
			viewPort.Goto.Execute(songVoicegroup.Info.AnchorName ?? songVoicegroup.Address.ToString("X6"));
			RequestTabChange?.Invoke(this, new TabChangeRequestedEventArgs(viewPort));
		}
	}

	private void ExecutePreviewSlot()
	{
		if (selectedSlot != null)
		{
			PlayTone(selectedSlot.Address, $"slot {selectedSlot.Slot}");
		}
	}

	private void ExecutePreviewInstrument()
	{
		if (selectedInstrument != null)
		{
			PlayTone(selectedInstrument.Address, $"{instrumentSourceGroup?.Title} #{selectedInstrument.Slot}");
		}
	}

	private void PlayTone(int toneAddress, string what)
	{
		byte[] wav;
		try
		{
			wav = new M4aRenderer(model).RenderPreviewNote(toneAddress, PreviewKey);
		}
		catch (Exception ex)
		{
			OnError?.Invoke(this, "Could not play the instrument: " + ex.Message);
			return;
		}
		if (IsSilent(wav))
		{
			Status = $"Nothing to hear for {what} at note {PreviewKey}: the instrument is empty, or has no sound for that note.";
		}
		else
		{
			PlaybackTickMap = null;
			Status = $"Playing {what} at note {PreviewKey}.";
			RequestPlayWav?.Invoke(this, wav);
		}
	}

	private static bool IsSilent(byte[] wav)
	{
		for (int i = 44; i + 1 < wav.Length; i += 2)
		{
			if (Math.Abs((short)(wav[i] | (wav[i + 1] << 8))) > 80)
			{
				return false;
			}
		}
		return true;
	}

	private void ExecuteUseInstrument()
	{
		SongItem song = selectedSong;
		if (song?.Header == null || song.Header.TrackCount == 0 || selectedSlot == null || selectedInstrument == null || songVoicegroup == null)
		{
			return;
		}
		int slot = selectedSlot.Slot;
		InstrumentItem instrument = selectedInstrument;
		VoicegroupItem group = songVoicegroup;
		ModelDelta token = viewPort.CurrentChange;
		bool shared = OtherSongsUsing(group, song).Count > 0;
		bool needsCopy = shared || group.IsCustom || slot >= group.EntryCount;
		int targetAddress = group.Address;
		string copyMessage = string.Empty;
		if (needsCopy)
		{
			if (!CreatePrivateVoicegroup(song, group, token, out targetAddress, out string anchorName))
			{
				viewPort.ChangeHistory.ChangeCompleted();
				return;
			}
			copyMessage = (shared ? $" {SongLabel(song)} shared its voicegroup with other songs, so it got its own copy ({anchorName ?? targetAddress.ToString("X6")}) first." : $" {SongLabel(song)} now has its own voicegroup ({anchorName ?? targetAddress.ToString("X6")}) with room for every slot.");
		}
		if (!VoicegroupEditor.TryCopyTone(model, token, targetAddress, slot, instrument.Address, out string error))
		{
			viewPort.ChangeHistory.ChangeCompleted();
			OnError?.Invoke(this, error);
			return;
		}
		viewPort.ChangeHistory.ChangeCompleted();
		viewPort.Refresh();
		if (needsCopy)
		{
			ReloadSongsKeepingSelection();
		}
		else
		{
			RefreshSelectedSongHeader();
			RebuildSongInstruments();
			RebuildInstrumentChoices();
		}
		if (slot < SongInstruments.Count)
		{
			SelectedSlot = SongInstruments[slot];
		}
		Status = $"Slot {slot} now plays {instrument.Description} (from {instrumentSourceGroup?.Title} #{instrument.Slot}).{copyMessage} Press Play to hear it in the song.";
		OnMessage?.Invoke(this, Status);
	}
}
