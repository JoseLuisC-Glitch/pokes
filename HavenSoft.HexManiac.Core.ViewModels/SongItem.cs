using System;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Sound;

namespace HavenSoft.HexManiac.Core.ViewModels;

public class SongItem : ViewModelCore
{
	private string name;

	private bool isFilteredOut;

	private bool selected;

	public int Index { get; }

	public string Name
	{
		get
		{
			return name;
		}
		set
		{
			if (TryUpdate(ref name, value ?? string.Empty, "Name"))
			{
				NotifyPropertyChanged("Label");
			}
		}
	}

	public int EntryAddress { get; }

	public int HeaderAddress { get; }

	public SongHeader Header { get; private set; }

	public int MusicPlayer { get; }

	public string Label
	{
		get
		{
			if (!string.IsNullOrEmpty(Name))
			{
				return $"{Index} {Name}";
			}
			return Index.ToString();
		}
	}

	public string Summary
	{
		get
		{
			if (Header != null)
			{
				if (Header.TrackCount != 0)
				{
					return $"{Header.TrackCount} track{((Header.TrackCount == 1) ? "" : "s")}";
				}
				return "no tracks";
			}
			return "(invalid)";
		}
	}

	public bool IsFilteredOut
	{
		get
		{
			return isFilteredOut;
		}
		set
		{
			TryUpdate(ref isFilteredOut, value, "IsFilteredOut");
		}
	}

	public bool Selected
	{
		get
		{
			return selected;
		}
		set
		{
			TryUpdate(ref selected, value, "Selected");
		}
	}

	/// <summary>The ROM was edited (for example the song got another voicegroup): use the header as it reads now.</summary>
	public void SetHeader(SongHeader header)
	{
		Header = header;
		NotifyPropertyChanged("Header");
		NotifyPropertyChanged("Summary");
	}

	public SongItem(int index, string name, int entryAddress, int headerAddress, SongHeader header, int musicPlayer)
	{
		string text = name ?? string.Empty;
		Index = index;
		this.name = text;
		EntryAddress = entryAddress;
		HeaderAddress = headerAddress;
		SongHeader songHeader = (Header = header);
		MusicPlayer = musicPlayer;
	}

	public void MatchToFilter(string filter)
	{
		if (string.IsNullOrWhiteSpace(filter))
		{
			IsFilteredOut = false;
			return;
		}
		string[] terms = filter.Split(' ', StringSplitOptions.RemoveEmptyEntries);
		IsFilteredOut = !Enumerable.All(terms, (string term) => Index.ToString() == term || Name.Contains(term, StringComparison.OrdinalIgnoreCase));
	}
}
