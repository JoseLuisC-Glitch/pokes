using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using HavenSoft.HexManiac.Core.Models;
using HavenSoft.HexManiac.Core.Models.Map;
using HavenSoft.HexManiac.Core.Models.Runs;
using HavenSoft.HexManiac.Core.ViewModels.Tools;

namespace HavenSoft.HexManiac.Core.ViewModels.Map;

public class MapHeaderViewModel : ViewModelCore, INotifyPropertyChanged
{
	/// <summary>
	/// The songs that the music dropdown offers. A ROM's song list can be sparse: pokeemerald-expansion names song 0, 350-ish, 32767 and 65535,
	/// so the list is 65536 entries long and almost all of them are empty. The dropdown only offers the songs that have a name
	/// (a few hundred, not 65536: building and filling a 65536-item drop-down is what froze the map editor).
	/// All headers of one ROM share one list, it is only built again when the ROM's list changes.
	/// </summary>
	private sealed class SongChoices
	{
		private static readonly ConditionalWeakTable<ValidationList, SongChoices> cache = new ConditionalWeakTable<ValidationList, SongChoices>();

		private readonly int sourceCount;

		public List<ComboOption> Options { get; } = new List<ComboOption>();

		/// <summary>song number to position in Options</summary>
		public Dictionary<int, int> Position { get; } = new Dictionary<int, int>();

		private SongChoices(IReadOnlyList<string> songnames)
		{
			sourceCount = songnames.Count;
			for (int i = 0; i < songnames.Count; i++)
			{
				if (!string.IsNullOrEmpty(songnames[i]))
				{
					Position[i] = Options.Count;
					Options.Add(new ComboOption(songnames[i], i));
				}
			}
		}

		public static SongChoices Get(ValidationList songnames)
		{
			lock (cache)
			{
				if (cache.TryGetValue(songnames, out SongChoices existing) && existing.sourceCount == songnames.Count)
				{
					return existing;
				}
				SongChoices created = new SongChoices(songnames);
				cache.Remove(songnames);
				cache.Add(songnames, created);
				return created;
			}
		}
	}

	private ModelArrayElement map;

	private readonly Func<ModelDelta> tokenFactory;

	private readonly Format format;

	private static readonly ObservableCollection<string> weatherOptions;

	private static readonly ObservableCollection<string> caveOptions;

	private static readonly ObservableCollection<string> caveFlagOptions;

	private static readonly ObservableCollection<string> battleOptions;

	private readonly SongChoices songChoices;

	private List<ComboOption> unnamedSongOptions;

	private int unnamedSong = -1;

	private int unnamedSongPosition;

	private bool updatingMusicFilter;

	private int primaryIndex;

	private int secondaryIndex;

	public ObservableCollection<string> WeatherOptions => weatherOptions;

	/// <summary>The choices for the cave field: three for the vanilla byte, two for the single bit that the expansion uses.</summary>
	public ObservableCollection<string> CaveOptions
	{
		get
		{
			if (!CaveIsFlagBit)
			{
				return caveOptions;
			}
			return caveFlagOptions;
		}
	}

	public ObservableCollection<string> BattleOptions => battleOptions;

	/// <summary>The music dropdown: type part of a song's name to narrow the list, or pick from it.</summary>
	public FilteringComboOptions MusicFilter { get; } = new FilteringComboOptions();

	public bool HasMusicOptions
	{
		get
		{
			if (songChoices != null)
			{
				return songChoices.Options.Count > 0;
			}
			return false;
		}
	}

	public ObservableCollection<BlocksetOption> PrimaryOptions { get; } = new ObservableCollection<BlocksetOption>();

	public ObservableCollection<BlocksetOption> SecondaryOptions { get; } = new ObservableCollection<BlocksetOption>();

	public int PrimaryIndex
	{
		get
		{
			return primaryIndex;
		}
		set
		{
			if (primaryIndex != value && value != -1)
			{
				primaryIndex = value;
				UpdateBlocksets();
				NotifyPropertyChanged("PrimaryIndex");
			}
		}
	}

	public int SecondaryIndex
	{
		get
		{
			return secondaryIndex;
		}
		set
		{
			if (secondaryIndex != value && value != -1)
			{
				secondaryIndex = value;
				UpdateBlocksets();
				NotifyPropertyChanged("SecondaryIndex");
			}
		}
	}

	public int Music
	{
		get
		{
			return GetValue("Music");
		}
		set
		{
			SetValue(value, "Music");
			SyncMusicFilter();
		}
	}

	public int LayoutID
	{
		get
		{
			return GetValue("LayoutID");
		}
		set
		{
			SetValue(value, "LayoutID");
		}
	}

	public int RegionSectionID
	{
		get
		{
			return GetValue("RegionSectionID");
		}
		set
		{
			SetValue(value, "RegionSectionID");
		}
	}

	/// <summary>
	/// 0 = normal, 1 = flash usable (vanilla also has 2 = flash not usable).
	/// Vanilla headers have a byte called 'cave'. pokeemerald-expansion headers have no such byte: 'cave' is one bit of the 'flags' tuple,
	/// which used to leave the dropdown blank (the field was simply not found).
	/// </summary>
	public int Cave
	{
		get
		{
			if (!CaveIsFlagBit)
			{
				return GetValue("Cave");
			}
			return GetFlags().GetValue("cave");
		}
		set
		{
			if (value >= 0)
			{
				if (CaveIsFlagBit)
				{
					SetCaveFlag(value);
				}
				else if (map.HasField("cave"))
				{
					SetValue(value, "Cave");
				}
			}
		}
	}

	/// <summary>True when this ROM's header keeps 'cave' as a bit inside its 'flags' tuple instead of as a field of its own.</summary>
	private bool CaveIsFlagBit
	{
		get
		{
			if (map != null && !map.HasField("cave"))
			{
				return GetFlags()?.HasField("cave") ?? false;
			}
			return false;
		}
	}

	public int Weather
	{
		get
		{
			return GetValue("Weather");
		}
		set
		{
			SetValue(value, "Weather");
		}
	}

	public int MapType
	{
		get
		{
			return GetValue("MapType");
		}
		set
		{
			SetValue(value, "MapType");
		}
	}

	public bool AllowBiking
	{
		get
		{
			return GetBool("AllowBiking");
		}
		set
		{
			SetBool(value, "AllowBiking");
		}
	}

	public bool AllowEscaping
	{
		get
		{
			return GetBool("AllowEscaping");
		}
		set
		{
			SetBool(value, "AllowEscaping");
		}
	}

	public bool AllowRunning
	{
		get
		{
			return GetBool("AllowRunning");
		}
		set
		{
			SetBool(value, "AllowRunning");
		}
	}

	public bool ShowMapName
	{
		get
		{
			return GetBool("ShowMapName");
		}
		set
		{
			SetBool(value, "ShowMapName");
		}
	}

	public int FloorNum
	{
		get
		{
			return GetValue("FloorNum");
		}
		set
		{
			SetValue(value, "FloorNum");
		}
	}

	public int BattleType
	{
		get
		{
			return GetValue("BattleType");
		}
		set
		{
			SetValue(value, "BattleType");
		}
	}

	public bool ShowFloorNumField => map.HasField("floorNum");

	public bool ShowAllowBikingField
	{
		get
		{
			if (!map.HasField("allowBiking"))
			{
				if (map.HasField("flags"))
				{
					return map.GetTuple("flags").HasField("allowBiking");
				}
				return false;
			}
			return true;
		}
	}

	public bool HasMapTypeOptions => MapTypeOptions.Count > 0;

	public ObservableCollection<string> MapTypeOptions { get; } = new ObservableCollection<string>();

	static MapHeaderViewModel()
	{
		weatherOptions = new ObservableCollection<string>();
		caveOptions = new ObservableCollection<string>();
		caveFlagOptions = new ObservableCollection<string>();
		battleOptions = new ObservableCollection<string>();
		weatherOptions.Add("Indoor");
		weatherOptions.Add("Sunny Clouds");
		weatherOptions.Add("Outdoor");
		weatherOptions.Add("Rain");
		weatherOptions.Add("Snow");
		weatherOptions.Add("Thunderstorm");
		weatherOptions.Add("Fog - Horizontal");
		weatherOptions.Add("Ash");
		weatherOptions.Add("Sandstorm");
		weatherOptions.Add("Fog - Diagonal");
		weatherOptions.Add("Underwater");
		weatherOptions.Add("Shade");
		weatherOptions.Add("Drought");
		weatherOptions.Add("Downpour");
		weatherOptions.Add("Underwater - Bubbles");
		weatherOptions.Add("Alternating Storm");
		weatherOptions.Add("16 - Unused");
		weatherOptions.Add("17 - Unused");
		weatherOptions.Add("18 - Unused");
		weatherOptions.Add("19 - Unused");
		weatherOptions.Add("Cycle - Route 119");
		weatherOptions.Add("Cycle - Route 123");
		caveOptions.Add("Normal");
		caveOptions.Add("Flash Usable");
		caveOptions.Add("Flash Not Usable");
		caveFlagOptions.Add("Normal");
		caveFlagOptions.Add("Flash Usable");
		battleOptions.Add("Normal");
		battleOptions.Add("Gym");
		battleOptions.Add("Indoor 1 (Magma)");
		battleOptions.Add("Indoor 2 (Aqua)");
		battleOptions.Add("Elite 1");
		battleOptions.Add("Elite 2");
		battleOptions.Add("Elite 3");
		battleOptions.Add("Elite 4");
		battleOptions.Add("Big Red Poké ball");
	}

	public MapHeaderViewModel(ModelArrayElement element, Format format, Func<ModelDelta> tokens)
	{
		map = element;
		this.format = format;
		tokenFactory = tokens;
		if (element == null)
		{
			return;
		}
		if (element.Model.TryGetList("songnames", out ValidationList songnames))
		{
			songChoices = SongChoices.Get(songnames);
			MusicFilter.Bind("ModelValue", (FilteringComboOptions filter, PropertyChangedEventArgs args) =>
			{
				if (!updatingMusicFilter)
				{
					Music = filter.ModelValue;
				}
			});
			SyncMusicFilter();
		}
		if (element.Model.TryGetList("maptypes", out ValidationList mapTypes))
		{
			foreach (string name in mapTypes)
			{
				MapTypeOptions.Add(name);
			}
		}
		Refresh();
	}

	private void SyncMusicFilter()
	{
		if (songChoices == null || map == null)
		{
			return;
		}
		int song = Music;
		if (!songChoices.Position.TryGetValue(song, out var position))
		{
			position = -1;
		}
		IReadOnlyList<ComboOption> options = songChoices.Options;
		if (position < 0 && song >= 0)
		{
			if (unnamedSongOptions == null || unnamedSong != song)
			{
				unnamedSongOptions = new List<ComboOption>(songChoices.Options);
				unnamedSongPosition = unnamedSongOptions.FindIndex((ComboOption option) => option.Index > song);
				if (unnamedSongPosition < 0)
				{
					unnamedSongPosition = unnamedSongOptions.Count;
				}
				unnamedSongOptions.Insert(unnamedSongPosition, new ComboOption($"song_{song}", song));
				unnamedSong = song;
			}
			options = unnamedSongOptions;
			position = unnamedSongPosition;
		}
		updatingMusicFilter = true;
		try
		{
			MusicFilter.Update(options, position);
		}
		finally
		{
			updatingMusicFilter = false;
		}
	}

	public void UpdateFromModel()
	{
		SyncMusicFilter();
		if (primaryIndex == -1 || secondaryIndex == -1 || map == null)
		{
			return;
		}
		ModelTable layoutTable = map.GetSubTable(Format.Layout);
		if (layoutTable == null)
		{
			return;
		}
		ModelArrayElement layout = layoutTable[0];
		int primaryAddress = layout.GetAddress(Format.PrimaryBlockset);
		int secondaryAddress = layout.GetAddress(Format.SecondaryBlockset);
		int newPrimary = format.BlocksetCache.Primary.IndexOf(format.BlocksetCache.Primary.FirstOrDefault((BlocksetOption blockset) => blockset.Address == primaryAddress));
		int newSecondary = format.BlocksetCache.Secondary.IndexOf(format.BlocksetCache.Secondary.FirstOrDefault((BlocksetOption blockset) => blockset.Address == secondaryAddress));
		if (PrimaryOptions.SequenceEqual(format.BlocksetCache.Primary) && SecondaryOptions.SequenceEqual(format.BlocksetCache.Secondary) && primaryIndex == newPrimary && secondaryIndex == newSecondary)
		{
			return;
		}
		PrimaryOptions.Clear();
		SecondaryOptions.Clear();
		foreach (BlocksetOption item in format.BlocksetCache.Primary)
		{
			PrimaryOptions.Add(item);
		}
		foreach (BlocksetOption item2 in format.BlocksetCache.Secondary)
		{
			SecondaryOptions.Add(item2);
		}
		primaryIndex = -1;
		secondaryIndex = -1;
		NotifyPropertiesChanged("PrimaryIndex", "SecondaryIndex");
		int num = newPrimary;
		int num2 = newSecondary;
		primaryIndex = num;
		secondaryIndex = num2;
		NotifyPropertiesChanged("PrimaryIndex", "SecondaryIndex");
	}

	public void Refresh()
	{
		format.Refresh();
		UpdateFromModel();
	}

	private void UpdateBlocksets()
	{
		MapModel map = new MapModel(this.map);
		if (map.Layout.Element != null && primaryIndex.InRange(0, PrimaryOptions.Count) && secondaryIndex.InRange(0, SecondaryOptions.Count))
		{
			map.Layout.Element.SetAddress(Format.PrimaryBlockset, PrimaryOptions[primaryIndex].Address);
			map.Layout.Element.SetAddress(Format.SecondaryBlockset, SecondaryOptions[secondaryIndex].Address);
		}
	}

	/// <summary>The header's 'flags' tuple, or null if the header has no field of that name or the field is not a tuple.</summary>
	private ModelTupleElement GetFlags()
	{
		if (map == null || !map.HasField("flags"))
		{
			return null;
		}
		ArrayRunElementSegment segment = map.Table.ElementContent.FirstOrDefault((ArrayRunElementSegment s) => s.Name == "flags");
		if (!(segment is ArrayRunTupleSegment) && !(segment is ArrayRunBitArraySegment))
		{
			return null;
		}
		return map.GetTuple("flags");
	}

	private void SetCaveFlag(int value)
	{
		if (value.InRange(0, 2) && GetFlags().GetValue("cave") != value)
		{
			RefreshToken();
			GetFlags().SetValue("cave", value);
			NotifyPropertyChanged("Cave");
		}
	}

	private int GetValue([CallerMemberName] string name = null)
	{
		name = char.ToLower(name[0]) + name.Substring(1);
		if (!map.HasField(name))
		{
			return -1;
		}
		return map.GetValue(name);
	}

	private void RefreshToken()
	{
		map = new ModelArrayElement(map.Model, map.Table.Start, map.ArrayIndex, tokenFactory, map.Table);
	}

	private void SetValue(int value, [CallerMemberName] string name = null)
	{
		if (value != GetValue(name))
		{
			RefreshToken();
			string originalName = name;
			name = char.ToLower(name[0]) + name.Substring(1);
			map.SetValue(name, value);
			NotifyPropertyChanged(originalName);
		}
	}

	private bool GetBool([CallerMemberName] string name = null)
	{
		name = char.ToLower(name[0]) + name.Substring(1);
		if (map.HasField(name))
		{
			return map.GetValue(name) != 0;
		}
		if (map.HasField("flags"))
		{
			ModelTupleElement tuple = map.GetTuple("flags");
			if (!tuple.HasField(name))
			{
				return false;
			}
			return tuple.GetValue(name) != 0;
		}
		return false;
	}

	private void SetBool(bool value, [CallerMemberName] string name = null)
	{
		string originalName = name;
		name = char.ToLower(name[0]) + name.Substring(1);
		if (map.HasField(name))
		{
			map.SetValue(name, value ? 1 : 0);
			NotifyPropertyChanged(originalName);
		}
		else if (map.HasField("flags"))
		{
			ModelTupleElement tuple = map.GetTuple("flags");
			if (tuple.HasField(name))
			{
				tuple.SetValue(name, value ? 1 : 0);
				NotifyPropertyChanged(originalName);
			}
		}
	}
}
